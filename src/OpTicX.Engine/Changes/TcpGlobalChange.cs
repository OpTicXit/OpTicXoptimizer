using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // Windows' TCP settings through the NetTCPIP and NetAdapter cmdlets: netsh prints its values translated, these names never change.
    public class TcpGlobalChange : IChange
    {
        public static readonly IReadOnlyDictionary<string, string[]> Allowed = new Dictionary<string, string[]>
        {
            ["AutoTuningLevelLocal"] = new[] { "Disabled", "HighlyRestricted", "Restricted", "Normal", "Experimental" },
            ["EcnCapability"] = new[] { "Disabled", "Enabled" },
            ["Timestamps"] = new[] { "Disabled", "Enabled", "Allowed" },
            ["ReceiveSegmentCoalescing"] = new[] { "Disabled", "Enabled" },
        };

        // One listing for the four settings, so drawing the catalog starts PowerShell once.
        public const string ReadScript = "$t = Get-NetTCPSetting -SettingName Internet -ErrorAction Stop; foreach ($n in 'AutoTuningLevelLocal','EcnCapability','Timestamps') { $n + '=' + $t.$n }; "
            + "'ReceiveSegmentCoalescing=' + (Get-NetOffloadGlobalSetting -ErrorAction Stop).ReceiveSegmentCoalescing";

        readonly TcpGlobalSpec _spec;
        readonly ICommandRunner _runner;

        public TcpGlobalChange(TcpGlobalSpec spec, ICommandRunner runner) { _spec = spec; _runner = runner; }

        public string Key { get { return "tcp-global:" + _spec.Name; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        // False when Windows does not give a known value (an old build, or the cmdlets are missing).
        public bool TargetExists() { return Read() != null; }

        static readonly string[] Levels = { "Disabled", "HighlyRestricted", "Restricted", "Normal", "Experimental" }, Switch = { "Disabled", "Enabled" }, Stamps = { "Disabled", "Enabled", "Allowed" };

        /// <summary>What ReadScript prints, from the same two WMI classes the cmdlets read. A number Windows never documented throws, and PowerShell is asked.</summary>
        public static string Direct()
        {
            string N(string[] names, object v) => names[Convert.ToInt32(v)];
            var tcp = PowerShellCache.Row(@"root\StandardCimv2", "SELECT AutoTuningLevelLocal, EcnCapability, Timestamps FROM MSFT_NetTCPSetting WHERE SettingName='Internet'",
                o => "AutoTuningLevelLocal=" + N(Levels, o["AutoTuningLevelLocal"]) + "\r\nEcnCapability=" + N(Switch, o["EcnCapability"]) + "\r\nTimestamps=" + N(Stamps, o["Timestamps"]));
            var rsc = PowerShellCache.Row(@"root\StandardCimv2", "SELECT ReceiveSegmentCoalescing FROM MSFT_NetOffloadGlobalSetting", o => "ReceiveSegmentCoalescing=" + N(Switch, o["ReceiveSegmentCoalescing"]));
            return tcp == null || rsc == null ? null : tcp + "\r\n" + rsc;
        }

        string Read()
        {
            var r = PowerShellCache.Listing(_runner, ReadScript, Direct);
            if (r.ExitCode != 0) return null;
            var line = PowerShellCache.Lines(r.Output).FirstOrDefault(l => l.StartsWith(_spec.Name + "=", StringComparison.Ordinal));
            var v = line?.Substring(_spec.Name.Length + 1);
            return v != null && Allowed[_spec.Name].Contains(v) ? v : null;
        }

        public string ReadCurrent() { return Read() ?? throw new InvalidOperationException("cannot read TCP setting " + _spec.Name); }

        public void Write(string value)
        {
            if (!Allowed.TryGetValue(_spec.Name, out var ok) || !ok.Contains(value)) throw new ArgumentException("bad TCP value " + _spec.Name + "=" + value);
            var r = PowerShellCache.Run(_runner, _spec.Name == "ReceiveSegmentCoalescing"
                ? "Set-NetOffloadGlobalSetting -ReceiveSegmentCoalescing " + value + " -ErrorAction Stop"
                : "Set-NetTCPSetting -SettingName Internet -" + _spec.Name + " " + value + " -Confirm:$false -ErrorAction Stop");
            PowerShellCache.Clear(_runner);
            if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + r.Output);
            // A company policy can win over the local value: say so instead of showing it as applied.
            if (Read() != value) throw new InvalidOperationException("Windows kept " + _spec.Name + " = " + Read());
        }
    }
}
