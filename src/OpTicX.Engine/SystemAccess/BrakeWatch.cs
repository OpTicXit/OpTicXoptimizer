using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>When the computer itself held the graphics card back, for how long and how hot it was. Temperatures are the highest seen, null when nothing told them.</summary>
    public class BrakeEpisode
    {
        public DateTime At;
        public double Seconds;
        public double? CpuC, GpuC;

        public string Write() => string.Join("|", At.ToString("o", CultureInfo.InvariantCulture), Seconds.ToString("0", CultureInfo.InvariantCulture), Num(CpuC), Num(GpuC));
        static string Num(double? v) => v?.ToString("0", CultureInfo.InvariantCulture) ?? "";

        public static BrakeEpisode Parse(string text)
        {
            var p = (text ?? "").Trim().Split('|');
            if (p.Length != 4 || !DateTime.TryParse(p[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)) return null;
            double? N(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (double?)null;
            var secs = N(p[1]);
            return secs == null ? null : new BrakeEpisode { At = at, Seconds = secs.Value, CpuC = N(p[2]), GpuC = N(p[3]) };
        }
    }

    /// <summary>
    /// Notices the «hardware power brake»: a laptop's own electronics telling the NVIDIA card to slow down, usually because of heat or the charger.
    /// The card then still shows a normal clock and 100 % use, so only NVIDIA's counter of braked time gives it away.
    /// It only asks the card while a program fills the screen and the charger is in: asking keeps the card awake.
    /// </summary>
    public class BrakeWatch
    {
        public const int PeriodSeconds = 5;
        /// <summary>Shorter brakes are not worth a notice.</summary>
        public const double Enough = 10;
        static readonly TimeSpan Same = TimeSpan.FromMinutes(30);

        readonly Func<bool> playing, onBattery;
        readonly Func<ulong?> brakedNs;
        readonly Func<SensorSnapshot> sensors;
        readonly Func<DateTime> now;
        readonly Action rest;
        ulong? before; DateTime beforeAt, lastBraked;
        BrakeEpisode current; bool told;
        bool awake;
        int busy;

        public BrakeWatch(Func<bool> playing, Func<bool> onBattery, Func<ulong?> brakedNs, Func<SensorSnapshot> sensors = null, Func<DateTime> now = null, Action rest = null)
        { this.rest = rest; this.playing = playing; this.onBattery = onBattery; this.brakedNs = brakedNs; this.sensors = sensors; this.now = now ?? (() => DateTime.Now); }

        /// <summary>Once per episode, on the thread that ticks. Brakes less than half an hour apart are the same episode.</summary>
        public event Action<BrakeEpisode> Braked;
        /// <summary>The episode grew after it was told.</summary>
        public event Action<BrakeEpisode> Grew;

        public void Tick()
        {
            if (System.Threading.Interlocked.Exchange(ref busy, 1) != 0) return;
            try { TickCore(); } finally { System.Threading.Interlocked.Exchange(ref busy, 0); }
        }

        void TickCore()
        {
            if (!playing() || onBattery()) { if (awake) { awake = false; rest?.Invoke(); } before = null; return; }
            awake = true;
            var ns = brakedNs(); var at = now(); var was = before; var gap = (at - beforeAt).TotalSeconds;
            before = ns; beforeAt = at;
            // The counter goes back to zero when the card sleeps, and a long gap means the PC did.
            if (ns == null || was == null || ns < was || gap <= 0 || gap > PeriodSeconds * 4) return;
            var braked = Math.Min((ns.Value - was.Value) / 1e9, gap);
            if (braked < 0.5) return;
            if (current == null || at - lastBraked > Same) { current = new BrakeEpisode { At = at.AddSeconds(-braked) }; told = false; }
            lastBraked = at; current.Seconds += braked;
            var s = Try(sensors);
            if (s != null)
            {
                if (s.CpuTempC != null && !s.CpuTempFromBoard) current.CpuC = Math.Max(current.CpuC ?? 0, s.CpuTempC.Value);
                foreach (var g in s.Gpus) if (g.TempC != null) current.GpuC = Math.Max(current.GpuC ?? 0, g.TempC.Value);
            }
            if (current.Seconds < Enough) return;
            var copy = new BrakeEpisode { At = current.At, Seconds = current.Seconds, CpuC = current.CpuC, GpuC = current.GpuC };
            if (told) { Grew?.Invoke(copy); return; }
            told = true; Braked?.Invoke(copy);
        }

        static SensorSnapshot Try(Func<SensorSnapshot> read) { try { return read?.Invoke(); } catch { return null; } }
    }

    /// <summary>The last episode, kept so it can still be told after the app or the PC restarts.</summary>
    public static class BrakeFile
    {
        public static BrakeEpisode Read(string file) { try { return file != null && File.Exists(file) ? BrakeEpisode.Parse(File.ReadAllText(file)) : null; } catch { return null; } }
        public static void Write(string file, BrakeEpisode e) { if (file == null) return; Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, e.Write()); }
    }

    public static class PlayState
    {
        /// <summary>A program that is not this one fills a whole monitor. Read-only and cheap.</summary>
        public static bool FullScreen()
        {
            var w = GetForegroundWindow();
            if (w == IntPtr.Zero || w == GetShellWindow() || w == GetDesktopWindow()) return false;
            GetWindowThreadProcessId(w, out var pid);
            using (var me = System.Diagnostics.Process.GetCurrentProcess()) if (pid == me.Id) return false;
            var name = new System.Text.StringBuilder(64); GetClassName(w, name, name.Capacity);
            var cls = name.ToString(); if (cls == "WorkerW" || cls == "Progman") return false; // the desktop
            var m = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            return GetWindowRect(w, out var r) && GetMonitorInfo(MonitorFromWindow(w, 2), ref m)
                && r.Left <= m.All.Left && r.Top <= m.All.Top && r.Right >= m.All.Right && r.Bottom >= m.All.Bottom;
        }

        /// <summary>Running without the charger. Unknown counts as no.</summary>
        public static bool OnBattery() => GetSystemPowerStatus(out var s) && s.Line == 0;

        [StructLayout(LayoutKind.Sequential)] struct Power { public byte Line, Flag, Percent, Saver; public int Left, Full; }
        [DllImport("kernel32")] static extern bool GetSystemPowerStatus(out Power s);
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Rect All, Work; public uint Flags; }
        [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] static extern IntPtr GetShellWindow();
        [DllImport("user32")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")] static extern int GetClassName(IntPtr w, System.Text.StringBuilder s, int n);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr w, out Rect r);
        [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr w, uint flags);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);
    }
}
