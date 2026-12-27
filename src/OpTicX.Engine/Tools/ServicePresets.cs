using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>What this PC uses, so a preset keeps the services behind it. When something cannot be read, it counts as used.</summary>
    public class ServiceNeeds
    {
        public bool Laptop, Work, Printer, Bluetooth, Remote;

        static readonly string[] VirtualPrinters = { "microsoft", "onenote", "fax" };

        public static ServiceNeeds Detect(IRegistry reg, bool laptop)
        {
            bool Used(Func<bool> f) { try { return f(); } catch (Exception) { return true; } }
            const string sys = @"HKLM\SYSTEM\CurrentControlSet\";
            return new ServiceNeeds
            {
                Laptop = laptop,
                Work = Used(() => !string.IsNullOrEmpty(reg.GetValue(sys + @"Services\Tcpip\Parameters", "Domain") as string) || reg.GetSubKeyNames(sys + @"Control\CloudDomainJoin\JoinInfo").Count > 0),
                Printer = Used(() => reg.GetSubKeyNames(sys + @"Control\Print\Printers").Any(p => !VirtualPrinters.Any(v => p.StartsWith(v, StringComparison.OrdinalIgnoreCase)))),
                Bluetooth = Used(() => Convert.ToInt32(reg.GetValue(sys + @"Services\BTHUSB\Enum", "Count") ?? 0) > 0 || reg.GetSubKeyNames(sys + @"Services\BTHPORT\Parameters\Devices").Count > 0),
                Remote = Used(() => Convert.ToInt32(reg.GetValue(sys + @"Control\Terminal Server", "fDenyTSConnections") ?? 1) == 0),
            };
        }
    }

    public class ServicePlan
    {
        public List<ServiceItem> Off = new List<ServiceItem>(), Kept = new List<ServiceItem>();
        public bool Active => Off.Count > 0 && Off.All(s => s.Start == "disabled");
    }

    /// <summary>Two sets of services to turn off at once. Never a vital, Defender, Wi-Fi, update, sign-in, Xbox or anti-cheat service.</summary>
    public static class ServicePresets
    {
        static readonly Func<ServiceNeeds, bool> Never = n => false;
        // Service -> when this PC needs it, and so keeps it.
        static readonly Dictionary<string, Func<ServiceNeeds, bool>> BasicSet = new Dictionary<string, Func<ServiceNeeds, bool>>
        {
            ["DiagTrack"] = Never, ["dmwappushservice"] = n => n.Work, ["wuqisvc"] = Never, ["Fax"] = Never, ["RetailDemo"] = Never, ["MapsBroker"] = Never,
            ["WMPNetworkSvc"] = Never, ["AJRouter"] = Never, ["WalletService"] = Never, ["SEMgrSvc"] = n => n.Laptop, ["RemoteRegistry"] = n => n.Work,
        };
        static readonly Dictionary<string, Func<ServiceNeeds, bool>> ExtraSet = new Dictionary<string, Func<ServiceNeeds, bool>>
        {
            ["WerSvc"] = Never, ["PcaSvc"] = Never, ["WSearch"] = n => n.Work, ["TrkWks"] = n => n.Work, ["lfsvc"] = n => n.Laptop, ["Spooler"] = n => n.Printer,
            ["TermService"] = n => n.Remote || n.Work, ["SessionEnv"] = n => n.Remote || n.Work, ["UmRdpService"] = n => n.Remote || n.Work,
            ["LanmanServer"] = n => n.Work, ["fdPHost"] = n => n.Work, ["FDResPub"] = n => n.Work,
            ["bthserv"] = n => n.Bluetooth, ["BTAGService"] = n => n.Bluetooth, ["BthAvctpSvc"] = n => n.Bluetooth,
            ["SensorService"] = n => n.Laptop, ["SensrSvc"] = n => n.Laptop, ["SensorDataService"] = n => n.Laptop,
        };

        public static IEnumerable<string> Names(bool advanced) => advanced ? BasicSet.Keys.Concat(ExtraSet.Keys) : BasicSet.Keys;

        public static ServicePlan Plan(bool advanced, IEnumerable<ServiceItem> items, ServiceNeeds needs)
        {
            var plan = new ServicePlan(); var all = items.ToList();
            foreach (var rule in advanced ? BasicSet.Concat(ExtraSet) : BasicSet)
            {
                var s = all.FirstOrDefault(x => string.Equals(x.Name, rule.Key, StringComparison.OrdinalIgnoreCase));
                if (s != null) (rule.Value(needs) ? plan.Kept : plan.Off).Add(s);
            }
            return plan;
        }

        // The file lists what a preset turned off, so undoing it leaves alone what a profile or the user changed.
        static HashSet<string> Changed(string file) => new HashSet<string>(
            file != null && File.Exists(file) ? File.ReadAllLines(file).Where(l => l.Length > 0) : new string[0], StringComparer.OrdinalIgnoreCase);

        static void Save(CliContext ctx, HashSet<string> names)
        {
            if (ctx.ServicePresetFile == null) return;
            (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.ServicePresetFile));
            SafeFile.WriteLines(ctx.ServicePresetFile, names);
        }

        /// <summary>Turns off what is still on. One failure does not stop the rest; returns the names that failed.</summary>
        public static IReadOnlyList<string> Apply(CliContext ctx, ServicePlan plan)
        {
            var failed = new List<string>(); var mine = Changed(ctx.ServicePresetFile);
            foreach (var s in plan.Off.Where(s => s.Start != "disabled"))
            {
                // A service already changed by a profile or by hand keeps that owner. Written down first: a crash must not lose it.
                if (!ServiceSwitch.CanUndo(ctx.Engine, s.Name) && mine.Add(s.Name)) Save(ctx, mine);
                try { ServiceSwitch.Set(ctx.Engine, ctx.Registry, ctx.Commands, s.Name, "disabled"); }
                catch (Exception e) { failed.Add(s.DisplayName); ctx.Log?.Invoke("error | services-preset | " + s.Name + " | " + e.Message); }
            }
            return failed;
        }

        static List<string> Undoable(CliContext ctx, bool advanced, HashSet<string> mine) =>
            Names(advanced).Where(n => mine.Contains(n) && ServiceSwitch.CanUndo(ctx.Engine, n)).ToList();

        public static bool CanUndo(CliContext ctx, bool advanced) => Undoable(ctx, advanced, Changed(ctx.ServicePresetFile)).Count > 0;

        /// <summary>Puts back what the preset turned off; returns the names that failed.</summary>
        public static IReadOnlyList<string> Undo(CliContext ctx, bool advanced)
        {
            var failed = new List<string>(); var mine = Changed(ctx.ServicePresetFile);
            foreach (var n in Undoable(ctx, advanced, mine))
                try { ServiceSwitch.Undo(ctx.Engine, ctx.Registry, ctx.Commands, n); mine.Remove(n); }
                catch (Exception e) { failed.Add(n); ctx.Log?.Invoke("error | services-preset | " + n + " | " + e.Message); }
            mine.RemoveWhere(n => !ServiceSwitch.CanUndo(ctx.Engine, n)); // already put back from its row or by "Revert all"
            Save(ctx, mine);
            return failed;
        }
    }
}
