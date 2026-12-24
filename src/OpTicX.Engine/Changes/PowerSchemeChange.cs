using System;
using System.Linq;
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

        /// <summary>A plan OpTicX creates: its name in the catalog and backups, and the Windows plans it is copied from, best first.</summary>
        public class OwnPlan { public string Alias, Guid, Name; public string[] Sources; }
        public static readonly OwnPlan[] OwnPlans =
        {
            new OwnPlan { Alias = "opticx", Guid = OpticxGuid, Name = OpticxName, Sources = new[] { HighGuid, BalancedGuid } },
            new OwnPlan { Alias = "equilibrio", Guid = "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b3", Name = "OpTicX Equilibrio", Sources = new[] { BalancedGuid } },
            new OwnPlan { Alias = "ultra", Guid = "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b4", Name = "OpTicX Ultra Max Performance", Sources = new[] { UltimateSource, HighGuid, BalancedGuid } },
        };
        public static OwnPlan Own(string aliasOrGuid) => OwnPlans.FirstOrDefault(p => p.Alias == aliasOrGuid || p.Guid == aliasOrGuid);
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
            var own = Own((v ?? "").Trim().ToLowerInvariant());
            if (own != null) return own.Guid;
            switch ((v ?? "").Trim().ToLowerInvariant())
            {
                case "balanced": return BalancedGuid;
                case "high-performance": return HighGuid;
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

        /// <summary>Laptops with modern standby leave every plan but Balanced and the active one out of /list, so one that is missing there is asked for by its GUID.</summary>
        public static bool Exists(ICommandRunner runner, OwnPlan plan) => PowercfgOk(runner, "/list").ToLowerInvariant().Contains(plan.Guid) || Answers(runner, plan);

        static bool Answers(ICommandRunner runner, OwnPlan plan)
        {
            var r = runner.Run("powercfg.exe", "/query " + plan.Guid);
            return r.ExitCode == 0 && (r.Output ?? "").ToLowerInvariant().Contains(plan.Guid);
        }

        /// <summary>The option would take the user off «OpTicX Equilibrio», which only gets active by choosing it on the Power page: profiles leave it alone.</summary>
        public static bool LeavesUsersPlan(TweakDefinition t, ICommandRunner runner)
        {
            if (runner == null || t?.Changes?.Any(c => c.PowerScheme?.Applied == "opticx") != true) return false;
            try { return ActiveGuid(runner) == Own("equilibrio").Guid; } catch (InvalidOperationException) { return false; }
        }

        // Creates the plan (a copy of the first Windows plan this PC allows) when missing; does not activate it.
        public static void Ensure(ICommandRunner runner, OwnPlan plan)
        {
            var list = PowercfgOk(runner, "/list");
            if (list.ToLowerInvariant().Contains(plan.Guid))
            {
                // Plans made before 0.7 keep their GUID and only get the new name.
                if (plan.Guid == OpticxGuid && list.IndexOf("OpTicX Alto rendimiento", StringComparison.OrdinalIgnoreCase) >= 0) runner.Run("powercfg.exe", "/changename " + OpticxGuid + " \"" + OpticxName + "\"");
                return;
            }
            if (Answers(runner, plan)) return; // there, only not listed
            if (plan.Sources.All(source => runner.Run("powercfg.exe", "/duplicatescheme " + source + " " + plan.Guid).ExitCode != 0))
                PowercfgOk(runner, "/query " + plan.Guid);
            PowercfgOk(runner, "/changename " + plan.Guid + " \"" + plan.Name + "\"");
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
            if (Own(guid) != null) Ensure(_runner, Own(guid));
            else if (!Powercfg("/list").ToLowerInvariant().Contains(guid)
                && _runner.Run("powercfg.exe", "/duplicatescheme " + (guid == UltimateGuid ? UltimateSource : guid) + " " + guid).ExitCode != 0)
                Powercfg("/query " + guid);
            Powercfg("/setactive " + guid);
            if (_spec.Applied == "ultimate" && guid != UltimateGuid) _runner.Run("powercfg.exe", "/delete " + UltimateGuid);
        }
    }
}
