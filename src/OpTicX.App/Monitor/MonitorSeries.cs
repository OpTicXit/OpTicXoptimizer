using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.Monitor
{
    // Value and Peak are "—" when there is no reading; Points run 0..1 and skip samples without a reading.
    public class Metric
    {
        public string Value { get; set; } = MonitorSeries.Dash;
        public string Peak { get; set; } = MonitorSeries.Dash;
        public IReadOnlyList<double> Points { get; set; } = new double[0];
        public bool HasData => Points.Count > 0;
    }

    // Name null = no GPU sensors: only the Windows counter load.
    public class GpuMetrics
    {
        public string Name { get; set; }
        public Metric Load { get; set; } = new Metric();
        public Metric Temp { get; set; } = new Metric();
        public Metric Hotspot { get; set; } = new Metric();
        public Metric Core { get; set; } = new Metric();
        public Metric Mem { get; set; } = new Metric();
        public Metric Power { get; set; } = new Metric();
        public Metric Fan { get; set; } = new Metric();
        public string Vram { get; set; } = MonitorSeries.Dash;
    }

    public class DiskMetrics { public string Name { get; set; } public string Temp { get; set; } public string Wear { get; set; } }

    public class MonitorFrame
    {
        public Metric CpuLoad { get; set; } = new Metric();
        public Metric CpuMhz { get; set; } = new Metric();
        public Metric CpuTemp { get; set; } = new Metric();
        public Metric Ram { get; set; } = new Metric();
        public string RamText { get; set; } = MonitorSeries.Dash;
        public List<GpuMetrics> Gpus { get; set; } = new List<GpuMetrics>();
        public List<DiskMetrics> Disks { get; set; } = new List<DiskMetrics>();
    }

    public static class MonitorSeries
    {
        public const string Dash = "—";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static MonitorFrame Build(IReadOnlyList<LiveSample> history, long totalRam)
        {
            var h = history ?? new LiveSample[0];
            var f = new MonitorFrame
            {
                CpuLoad = Make(h.Select(s => s.Cpu), "%", 100),
                CpuMhz = Make(h.Select(s => s.Sensors?.CpuMhz), "MHz", null),
                CpuTemp = Make(h.Select(s => s.Sensors?.CpuTempC), "°C", 100),
                Ram = totalRam > 0 ? Make(h.Select(s => s.AvailableRam.HasValue ? 100 * (1 - (double)s.AvailableRam.Value / totalRam) : (double?)null), "%", 100) : new Metric(),
            };
            var last = h.Count == 0 ? null : h[h.Count - 1];
            if (totalRam > 0 && last?.AvailableRam != null)
                f.RamText = Gb(totalRam - last.AvailableRam.Value) + " / " + Gb(totalRam) + " GB";

            var names = h.Where(s => s.Sensors != null).SelectMany(s => s.Sensors.Gpus).Select(g => g.Name).Distinct().ToList();
            if (names.Count == 0)
                f.Gpus.Add(new GpuMetrics { Name = null, Load = Make(h.Select(s => s.Gpu), "%", 100) });
            foreach (var name in names)
            {
                // A sample where this GPU is missing gives nulls, so the series of two cards never mix.
                var g = h.Select(s => s.Sensors?.Gpus.FirstOrDefault(x => x.Name == name)).ToList();
                var useRpm = !g.Any(x => x?.FanPercent != null);
                var lastG = last?.Sensors?.Gpus.FirstOrDefault(x => x.Name == name);
                f.Gpus.Add(new GpuMetrics
                {
                    Name = name,
                    Load = Make(g.Select((x, i) => x?.LoadPercent ?? (names.Count == 1 ? h[i].Gpu : null)), "%", 100), // Windows' own figure when the driver gives none
                    Temp = Make(g.Select(x => x?.TempC), "°C", 100),
                    Hotspot = Make(g.Select(x => x?.HotspotC), "°C", 100),
                    Core = Make(g.Select(x => x?.CoreMhz), "MHz", null),
                    Mem = Make(g.Select(x => x?.MemMhz), "MHz", null),
                    Power = Make(g.Select(x => x?.PowerW), "W", null),
                    Fan = useRpm ? Make(g.Select(x => x?.FanRpm), "RPM", null) : Make(g.Select(x => x?.FanPercent), "%", 100),
                    Vram = lastG?.VramTotalBytes > 0 ? Gb(lastG.VramUsedBytes.GetValueOrDefault()) + " / " + Gb(lastG.VramTotalBytes.Value) + " GB" : Dash,
                });
            }
            if (last?.Sensors != null)
                foreach (var d in last.Sensors.Disks)
                    f.Disks.Add(new DiskMetrics { Name = d.Name, Temp = d.TempC.HasValue ? N(d.TempC.Value) + " °C" : Dash, Wear = d.WearPercent.HasValue ? N(d.WearPercent.Value) + " %" : Dash });
            return f;
        }

        // scale null = the window's own maximum (clocks, watts, RPM).
        static Metric Make(IEnumerable<double?> values, string unit, double? scale)
        {
            var all = values.ToList();
            var got = all.Where(v => v.HasValue).Select(v => v.Value).ToList();
            if (got.Count == 0) return new Metric();
            var max = got.Max();
            var top = scale ?? max;
            var now = all[all.Count - 1];
            return new Metric
            {
                Value = now.HasValue ? N(now.Value) + " " + unit : Dash,
                Peak = N(max) + " " + unit,
                Points = got.Select(v => top > 0 ? Math.Max(0, Math.Min(1, v / top)) : 0).ToList(),
            };
        }

        static string N(double v) => v.ToString("0", Inv);
        static string Gb(long b) => (b / 1073741824.0).ToString("0.0", Inv);
    }
}
