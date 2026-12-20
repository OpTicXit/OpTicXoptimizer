using System;
using System.Globalization;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class PowerSchemeChange : IChange
    {
        static readonly Regex GuidRx = new Regex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        public const string OpticxGuid = "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1";
        public const string HighGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", BalancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
        // Windows hides its Ultimate Performance plan: OpTicX activates a copy with this GUID and deletes it when it goes back.
        public const string UltimateSource = "e9a42b02-d5df-448d-aa00-03f14749eb61", UltimateGuid = "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b2";
        public const string OpticxName = "OpTicXit Power plan";
        readonly PowerSchemeSpec _spec;
        readonly ICommandRunner _runner;

        public PowerSchemeChange(PowerSchemeSpec spec, ICommandRunner runner) { _spec = spec; _runner = runner; }

        // Its own key: the OpTicXit plan and Ultimate each keep the plan they found.
        public string Key { get { return _spec.Applied == "ultimate" ? "power-scheme:ultimate" : "power-scheme"; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return Resolve(_spec.Applied); } }
        public string DefaultValue { get { return Resolve(_spec.Default); } }
        public bool TargetExists() { return true; }

        static string Resolve(string v)
        {
            switch ((v ?? "").Trim().ToLowerInvariant())
            {
                case "balanced": return BalancedGuid;
                case "high-performance": return HighGuid;
                case "opticx": return OpticxGuid;
                case "ultimate": return UltimateGuid;
                case "power-saver": return "a1841308-3541-4fab-bc81-f71556f20b4a";
            }
            var m = GuidRx.Match(v ?? "");
            if (m.Success && m.Length == v.Trim().Length) return m.Value.ToLowerInvariant();
            throw new ArgumentException("Unknown power scheme: " + v);
        }

        string Powercfg(string args) => PowercfgOk(_runner, args);

        static string PowercfgOk(ICommandRunner runner, string args)
        {
            var r = runner.Run("powercfg.exe", args);
            if (r.ExitCode != 0) throw new InvalidOperationException("powercfg " + args + " failed (" + r.ExitCode + "): " + r.Output);
            return r.Output ?? "";
        }

        // True when the OpTicX scheme exists in powercfg /list.
        public static bool OpticxExists(ICommandRunner runner) => PowercfgOk(runner, "/list").ToLowerInvariant().Contains(OpticxGuid);

        // Creates the OpTicX scheme (copy of High performance, else Balanced) when missing; does not activate it.
        public static void EnsureOpticx(ICommandRunner runner)
        {
            var list = PowercfgOk(runner, "/list");
            if (list.ToLowerInvariant().Contains(OpticxGuid))
            {
                // Plans made before 0.7 keep their GUID and only get the new name.
                if (list.IndexOf("OpTicX Alto rendimiento", StringComparison.OrdinalIgnoreCase) >= 0) runner.Run("powercfg.exe", "/changename " + OpticxGuid + " \"" + OpticxName + "\"");
                return;
            }
            if (runner.Run("powercfg.exe", "/duplicatescheme " + HighGuid + " " + OpticxGuid).ExitCode != 0
                && runner.Run("powercfg.exe", "/duplicatescheme " + BalancedGuid + " " + OpticxGuid).ExitCode != 0)
                // Some laptops hide the plan from /list while it exists ("already exists"): use it if /query finds it.
                PowercfgOk(runner, "/query " + OpticxGuid);
            PowercfgOk(runner, "/changename " + OpticxGuid + " \"" + OpticxName + "\"");
        }

        public static string ActiveGuid(ICommandRunner runner)
        {
            var m = GuidRx.Match(PowercfgOk(runner, "/getactivescheme"));
            if (!m.Success) throw new InvalidOperationException("No scheme GUID in powercfg output");
            return m.Value.ToLowerInvariant();
        }

        public string ReadCurrent() { return ActiveGuid(_runner); }

        public void Write(string value)
        {
            var guid = Resolve(value);
            if (guid == OpticxGuid) EnsureOpticx(_runner);
            else if (!Powercfg("/list").ToLowerInvariant().Contains(guid)
                && _runner.Run("powercfg.exe", "/duplicatescheme " + (guid == UltimateGuid ? UltimateSource : guid) + " " + guid).ExitCode != 0)
                Powercfg("/query " + guid);
            Powercfg("/setactive " + guid);
            if (_spec.Applied == "ultimate" && guid != UltimateGuid) _runner.Run("powercfg.exe", "/delete " + UltimateGuid);
        }
    }
}
