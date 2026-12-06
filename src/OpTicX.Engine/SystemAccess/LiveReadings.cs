using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace OpTicX.Engine.SystemAccess
{
    public interface ILiveCounters { double? CpuPercent(); double? GpuPercent(); long? AvailableRamBytes(); }

    public class DriveUsage { public string Name; public long TotalBytes; public long FreeBytes; }

    public class LiveSample { public DateTime At; public double? Cpu; public double? Gpu; public long? AvailableRam; }

    /// <summary>Samples read-only counters once a second. Sampled is raised on a thread-pool thread.</summary>
    public class LiveReadings
    {
        private const int MaxHistory = 60;
        private readonly ILiveCounters _counters;
        private readonly Func<IReadOnlyList<DriveUsage>> _drives;
        private readonly Func<TimeSpan, Action, IDisposable> _timerFactory;
        private readonly object _gate = new object();
        private readonly List<LiveSample> _history = new List<LiveSample>();
        private IDisposable _timer;

        public LiveReadings(ILiveCounters counters, Func<IReadOnlyList<DriveUsage>> drives,
            Func<TimeSpan, Action, IDisposable> timer = null)
        {
            _counters = counters;
            _drives = drives ?? DefaultDrives;
            _timerFactory = timer ?? DefaultTimer;
        }

        public event EventHandler Sampled;

        public LiveSample Last { get { lock (_gate) return _history.Count == 0 ? null : _history[_history.Count - 1]; } }
        public IReadOnlyList<LiveSample> History { get { lock (_gate) return _history.ToList(); } }
        public bool IsRunning { get { lock (_gate) return _timer != null; } }

        public IReadOnlyList<DriveUsage> Drives()
        {
            try { return _drives(); } catch { return new List<DriveUsage>(); }
        }

        public void Start()
        {
            lock (_gate)
            {
                if (_timer != null) return;
                _timer = _timerFactory(TimeSpan.FromSeconds(1), Tick);
            }
            Tick();
        }

        public void Stop()
        {
            IDisposable t;
            lock (_gate) { t = _timer; _timer = null; }
            if (t != null) t.Dispose();
        }

        private void Tick()
        {
            lock (_gate) { if (_timer == null) return; }
            var s = new LiveSample
            {
                At = DateTime.Now,
                Cpu = Safe(_counters.CpuPercent),
                Gpu = Safe(_counters.GpuPercent),
                AvailableRam = Safe(_counters.AvailableRamBytes),
            };
            lock (_gate)
            {
                if (_timer == null) return;
                _history.Add(s);
                if (_history.Count > MaxHistory) _history.RemoveAt(0);
            }
            Sampled?.Invoke(this, EventArgs.Empty);
        }

        private static T? Safe<T>(Func<T?> read) where T : struct
        {
            try { return read(); } catch { return null; }
        }

        private static IReadOnlyList<DriveUsage> DefaultDrives()
        {
            return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d => new DriveUsage { Name = d.Name, TotalBytes = d.TotalSize, FreeBytes = d.AvailableFreeSpace }).ToList();
        }

        private static IDisposable DefaultTimer(TimeSpan period, Action a)
        {
            return new Timer(_ => a(), null, period, period);
        }
    }
}
