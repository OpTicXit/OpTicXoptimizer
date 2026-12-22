using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Engine
{
    public static class Compatibility
    {
        public static readonly Regex RamMin = new Regex(@"\Aram-min-([0-9]{1,4})\z", RegexOptions.CultureInvariant);

        public static bool IsCompatible(TweakDefinition t, SystemInfo s) => Failing(t, s) == null;

        /// <summary>What this PC does not meet: "windows" or the first condition that fails, as the catalog writes it. Null = compatible.</summary>
        public static string Failing(TweakDefinition t, SystemInfo s)
        {
            string failing = null;
            // Validate every condition before the build check so an unknown one always throws.
            foreach (var c in t.Conditions ?? Enumerable.Empty<string>())
            {
                var ok = true;
                var ram = RamMin.Match(c);
                if (ram.Success)
                {
                    var need = int.Parse(ram.Groups[1].Value, CultureInfo.InvariantCulture);
                    if (s.TotalRamBytes <= 0 || Math.Round(s.TotalRamBytes / 1073741824.0) < need) ok = false;
                }
                else switch (c)
                {
                    case "desktop-only": if (s.IsLaptop) ok = false; break;
                    case "laptop-warn": break;
                    case "undo-only": break; // still detected and undone; Apply refuses it
                    case "no-hdd-system": if (s.SystemOnHdd) ok = false; break;
                    case "tamper-off": if (s.TamperProtectionOn) ok = false; break;
                    case "no-printer": if (s.Needs?.Printer == true) ok = false; break;
                    case "no-bluetooth": if (s.Needs?.Bluetooth == true) ok = false; break;
                    case "no-work": if (s.Needs?.Work == true) ok = false; break;
                    case "no-remote": if (s.Needs?.Remote == true) ok = false; break;
                    case "nvidia": case "amd": case "intel":
                        if (!s.GpuVendors.Contains(c, StringComparer.OrdinalIgnoreCase)) ok = false; break;
                    // The processor, not the graphics card. An unknown name hides nothing.
                    case "cpu-intel": case "cpu-amd":
                        if (!string.IsNullOrWhiteSpace(s.CpuName) && s.CpuName.IndexOf(c.Substring(4), StringComparison.OrdinalIgnoreCase) < 0) ok = false; break;
                    default: throw new ArgumentException("Unknown condition '" + c + "' in tweak " + t.Id);
                }
                if (!ok) failing = failing ?? c;
            }
            if (t.Windows != null)
            {
                if (t.Windows.Min.HasValue && s.Build < t.Windows.Min.Value) return "windows";
                if (t.Windows.Max.HasValue && s.Build > t.Windows.Max.Value) return "windows";
            }
            return failing;
        }

        public static bool NeedsLaptopWarning(TweakDefinition t, SystemInfo s) =>
            s.IsLaptop && t.Conditions != null && t.Conditions.Contains("laptop-warn");

        // Raises power use or heat, or is meant for desktops only: a laptop used on battery is better without it.
        public static bool PowerHungry(TweakDefinition t) =>
            t.Conditions != null && (t.Conditions.Contains("laptop-warn") || t.Conditions.Contains("desktop-only"));

        /// <param name="disk">What the user says Windows is on: hdd, ssd, m2 (SATA), nvme or flash (eMMC, SD).</param>
        public static bool WrongForDisk(TweakDefinition t, string disk) =>
            disk == "hdd" && t.Conditions?.Contains("no-hdd-system") == true || disk != "nvme" && t.Id.StartsWith("nvme-", StringComparison.Ordinal);
    }
}
