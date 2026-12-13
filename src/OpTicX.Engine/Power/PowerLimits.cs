using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Analysis;

namespace OpTicX.Engine.Power
{
    public enum PowerColumn { ColdDesktop, WarmDesktop, Laptop, Hot }

    /// <summary>The plugged-in values that depend on how hot this PC gets. Everything else comes from the notes.</summary>
    public static class PowerLimits
    {
        const string Min = "893dee8e-2bef-41e0-89c6-b55d0929964", Epp = "36687f9e-e3a5-4dbf-b1dc-15eb381c686", Cores = "0cc5b647-c1df-4637-891a-dec35c31858",
            Boost = "be337238-0d82-4146-a960-4f3749d470c7";
        // Cold desktop, warm desktop, laptop, hot. Null = the Windows value. The first three cover every core class (last digit).
        static readonly Dictionary<string, uint?[]> Table = new Dictionary<string, uint?[]>
        {
            [Min] = new uint?[] { 100, null, null, null },
            [Epp] = new uint?[] { 0, 15, 25, null },
            [Cores] = new uint?[] { 100, 100, null, null },
            [Boost] = new uint?[] { 2, 2, null, null },
        };

        // No reliable reading: desktops are treated as warm and laptops as hot.
        public static PowerColumn Column(PcAnalysis a, bool laptop)
        {
            switch (a?.Cpu ?? ThermalState.NoData)
            {
                case ThermalState.Hot: return PowerColumn.Hot;
                case ThermalState.Cold: return laptop ? PowerColumn.Laptop : PowerColumn.ColdDesktop;
                case ThermalState.Warm: return laptop ? PowerColumn.Laptop : PowerColumn.WarmDesktop;
                default: return laptop ? PowerColumn.Hot : PowerColumn.WarmDesktop;
            }
        }

        /// <summary>True when the setting depends on this PC; value null means "the Windows one".</summary>
        public static bool TryGet(string settingGuid, PowerColumn column, out uint? value)
        {
            var g = (settingGuid ?? "").ToLowerInvariant();
            var key = Table.Keys.FirstOrDefault(k => g.StartsWith(k, StringComparison.Ordinal));
            value = key == null ? null : Table[key][(int)column];
            return key != null;
        }

        /// <summary>Puts this PC's values in the catalog entries profiles use. windowsAc(subgroup, setting): Windows' own value, null = unknown.
        /// Can be called again after a new analysis.</summary>
        public static void ApplyTo(Catalog.Catalog catalog, PowerColumn column, Func<string, string, uint?> windowsAc)
        {
            foreach (var s in catalog.Tweaks.SelectMany(t => t.Changes ?? new List<Catalog.ChangeSpec>()).Select(c => c.PowerSetting).Where(s => s != null && s.Scheme == "opticx" && s.Mode == "ac"))
                if (TryGet(s.Setting, column, out var v))
                {
                    s.Applied = (v ?? windowsAc?.Invoke(s.Subgroup, s.Setting))?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? s.Default;
                    s.ForThisPc = true;
                }
        }
    }
}
