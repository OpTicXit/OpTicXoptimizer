using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    // Text lines for the live sensor cards. A missing reading says why instead of showing a number.
    public static class SensorLines
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string N(double v) => v.ToString("0", Inv);

        public static IReadOnlyList<string> Temps(SensorSnapshot s, Func<string, string> t)
        {
            if (s == null) return new[] { t("Live.Waiting") };
            var l = new List<string> { "CPU: " + (s.CpuTempC.HasValue ? N(s.CpuTempC.Value) + " °C" : t("Live.NoCpuTemp")) };
            if (s.Gpus.Count == 0) l.Add(t("Live.NoGpuSensors"));
            foreach (var g in s.Gpus)
                l.Add(g.Name + ": " + (g.TempC.HasValue ? N(g.TempC.Value) + " °C" : "—")
                    + (g.HotspotC.HasValue ? " · " + t("Live.Hotspot") + " " + N(g.HotspotC.Value) + " °C" : ""));
            if (s.Disks.Count == 0) l.Add(t("Live.NoDiskSensors"));
            foreach (var d in s.Disks) l.Add(d.Name + ": " + (d.TempC.HasValue ? N(d.TempC.Value) + " °C" : "—"));
            return l;
        }

        public static IReadOnlyList<string> Clocks(SensorSnapshot s, Func<string, string> t)
        {
            if (s == null) return new[] { t("Live.Waiting") };
            var l = new List<string> { "CPU: " + (s.CpuMhz.HasValue ? N(s.CpuMhz.Value) + " MHz" : "—") };
            foreach (var g in s.Gpus)
            {
                var p = new List<string>();
                if (g.CoreMhz.HasValue) p.Add(t("Live.Core") + " " + N(g.CoreMhz.Value) + " MHz");
                if (g.MemMhz.HasValue) p.Add(t("Live.Memory") + " " + N(g.MemMhz.Value) + " MHz");
                if (g.PowerW.HasValue) p.Add(N(g.PowerW.Value) + " W");
                if (g.FanPercent.HasValue || g.FanRpm.HasValue)
                    p.Add(t("Live.Fan") + " " + string.Join(" / ", new[] { g.FanPercent.HasValue ? N(g.FanPercent.Value) + " %" : null, g.FanRpm.HasValue ? N(g.FanRpm.Value) + " RPM" : null }.Where(x => x != null)));
                if (g.LoadPercent.HasValue) p.Add(t("Live.Load") + " " + N(g.LoadPercent.Value) + " %");
                if (g.VramTotalBytes > 0) p.Add("VRAM " + (g.VramUsedBytes.GetValueOrDefault() / 1073741824.0).ToString("0.0", Inv) + "/" + (g.VramTotalBytes.Value / 1073741824.0).ToString("0.0", Inv) + " GB");
                l.Add(g.Name + ": " + (p.Count == 0 ? "—" : string.Join(" · ", p)));
            }
            foreach (var d in s.Disks.Where(d => d.WearPercent.HasValue)) l.Add(d.Name + ": " + t("Live.Wear") + " " + N(d.WearPercent.Value) + " %");
            return l;
        }
    }
}
