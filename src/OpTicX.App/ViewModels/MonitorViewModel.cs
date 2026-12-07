using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpTicX.App.Infrastructure;
using OpTicX.App.Monitor;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    /// <summary>Live monitor page: reads only. The one LiveReadings is owned by MainViewModel, which starts and stops it.</summary>
    public class MonitorViewModel : ObservableObject
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly Func<long> totalRam;
        readonly Localizer loc;
        readonly SynchronizationContext ui;
        MonitorFrame frame = new MonitorFrame();
        IReadOnlyList<string> drives = new string[0];

        public MonitorViewModel(LiveReadings live, Func<long> totalRam, Localizer loc)
        {
            Live = live; this.totalRam = totalRam; this.loc = loc;
            ui = SynchronizationContext.Current;
            live.Sampled += (s, e) => OnUi(Apply);
            loc.LanguageChanged += (s, e) => ReadDrives();
            Apply();
        }

        public LiveReadings Live { get; }
        public MonitorFrame Frame { get => frame; private set { if (Set(ref frame, value)) { Raise(nameof(HasGpuSensors)); Raise(nameof(HasDiskSensors)); } } }
        public bool HasGpuSensors => frame.Gpus.Any(g => g.Name != null);
        public bool HasDiskSensors => frame.Disks.Count > 0;
        public IReadOnlyList<string> Drives { get => drives; private set => Set(ref drives, value); }

        public void OnShown() { Live.Start(); ReadDrives(); }

        void OnUi(Action a) { if (ui != null) ui.Post(_ => a(), null); else a(); }

        void Apply()
        {
            long ram = 0; try { ram = totalRam(); } catch { }
            Frame = MonitorSeries.Build(Live.History, ram);
        }

        void ReadDrives() =>
            Drives = Live.Drives().Select(d => d.Name + "  " + string.Format(loc.Text("Monitor.Free"),
                (d.FreeBytes / 1073741824.0).ToString("0.0", Inv), (d.TotalBytes / 1073741824.0).ToString("0.0", Inv))).ToList();
    }
}
