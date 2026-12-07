using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace OpTicX.Engine.SystemAccess
{
    public interface ILiveCounters { double? CpuPercent(); double? GpuPercent(); long? AvailableRamBytes(); }

    public class DriveUsage { public string Name { get; set; } public long TotalBytes { get; set; } public long FreeBytes { get; set; } }

    public class LiveSample { public DateTime At; public double? Cpu; public double? Gpu; public long? AvailableRam; public SensorSnapshot Sensors; }

    /// <summary>Samples read-only counters once a second. Sampled is raised on a thread-pool thread.</summary>
    public class LiveReadings : IDisposable
    {
        private const int MaxHistory = 300; // 5 minutes for the Live monitor; Home and Overclock draw Recent(60)
        private readonly ILiveCounters _counters;
        private readonly Func<IReadOnlyList<DriveUsage>> _drives;
        private readonly Func<TimeSpan, Action, IDisposable> _timerFactory;
        private readonly ISensorReader _sensors;
        private readonly object _gate = new object();
        private readonly List<LiveSample> _history = new List<LiveSample>();
        private IDisposable _timer;
        private bool _running;
        private bool _busy;
        private bool _warmed; // the first counter read after creation covers almost no time, so it is dropped

        public LiveReadings(ILiveCounters counters, Func<IReadOnlyList<DriveUsage>> drives,
            Func<TimeSpan, Action, IDisposable> timer = null, ISensorReader sensors = null)
        {
            _sensors = sensors;
            _counters = counters;
            _drives = drives ?? DefaultDrives;
            _timerFactory = timer ?? DefaultTimer;
        }

        public event EventHandler Sampled;

        public LiveSample Last { get { lock (_gate) return _history.Count == 0 ? null : _history[_history.Count - 1]; } }
        public IReadOnlyList<LiveSample> History { get { lock (_gate) return _history.ToList(); } }
        public IReadOnlyList<LiveSample> Recent(int n) { lock (_gate) return _history.Skip(Math.Max(0, _history.Count - n)).ToList(); }
        public bool IsRunning { get { lock (_gate) return _running; } }

        public IReadOnlyList<DriveUsage> Drives()
        {
            try { return _drives(); } catch { return new List<DriveUsage>(); }
        }

        public void Start()
        {
            lock (_gate)
            {
                if (_running) return;
                _running = true;
                _timer = _timerFactory(TimeSpan.FromSeconds(1), Tick); // first tick fires on the pool, never on the caller
            }
        }

        public void Dispose()
        {
            Stop();
            (_counters as IDisposable)?.Dispose();
            (_sensors as IDisposable)?.Dispose();
        }

        public void Stop()
        {
            IDisposable t;
            lock (_gate) { t = _timer; _timer = null; _running = false; }
            if (t != null) t.Dispose();
        }

        private void Tick()
        {
            lock (_gate) { if (!_running || _busy) return; _busy = true; }
            try { TickCore(); } finally { lock (_gate) _busy = false; }
        }

        private void TickCore()
        {
            if (!_warmed)
            {
                Safe(_counters.CpuPercent); Safe(_counters.GpuPercent);
                lock (_gate) _warmed = true;
                return;
            }
            var s = new LiveSample
            {
                At = DateTime.Now,
                Cpu = Safe(_counters.CpuPercent),
                Gpu = Safe(_counters.GpuPercent),
                AvailableRam = Safe(_counters.AvailableRamBytes),
            };
            if (_sensors != null) try { s.Sensors = _sensors.Read(); } catch { }
            lock (_gate)
            {
                if (!_running) return;
                _history.Add(s);
                if (_history.Count > MaxHistory) _history.RemoveAt(0);
            }
            try { Sampled?.Invoke(this, EventArgs.Empty); } catch { /* a bad subscriber must not kill the process */ }
        }

        private static T? Safe<T>(Func<T?> read) where T : struct
        {
            try { return read(); } catch { return null; }
        }

        private static IReadOnlyList<DriveUsage> DefaultDrives()
        {
            return Project(DriveInfo.GetDrives(), d =>
                d.DriveType == DriveType.Fixed && d.IsReady
                    ? new DriveUsage { Name = d.Name, TotalBytes = d.TotalSize, FreeBytes = d.AvailableFreeSpace }
                    : null);
        }

        /// <summary>Maps each item; one that throws or maps to null is skipped, the rest are kept.</summary>
        public static IReadOnlyList<DriveUsage> Project<T>(IEnumerable<T> items, Func<T, DriveUsage> map)
        {
            var list = new List<DriveUsage>();
            foreach (var i in items)
            {
                try { var u = map(i); if (u != null) list.Add(u); } catch { }
            }
            return list;
        }

        private static IDisposable DefaultTimer(TimeSpan period, Action a)
        {
            return new Timer(_ => a(), null, TimeSpan.Zero, period);
        }
    }
}
