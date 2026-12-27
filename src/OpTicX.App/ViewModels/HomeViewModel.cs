using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;
using OpTicX.App.Infrastructure;
using OpTicX.App.Profiles;

namespace OpTicX.App.ViewModels
{
    public class InfoLine { public string LabelKey { get; set; } public string Value { get; set; } }

    /// <summary>One Home arc card: temperature when a sensor gives it, otherwise usage.</summary>
    public class Meter : ObservableObject
    {
        string title, model, big, unit, caption; double value;
        public string Title { get => title; set => Set(ref title, value); }
        public string Model { get => model; set => Set(ref model, value); }
        public double Value { get => value; set => Set(ref this.value, value); }
        public string Big { get => big; set { if (Set(ref big, value)) Raise(nameof(Label)); } }
        public string Unit { get => unit; set { if (Set(ref unit, value)) Raise(nameof(Label)); } }
        public string Caption { get => caption; set => Set(ref caption, value); }
        public string Label => string.IsNullOrEmpty(Unit) ? Big : Big + " " + Unit;
        /// <summary>Takes the figures of a new reading: only the texts that changed are drawn again, the card stays.</summary>
        public void Take(Meter m) { Title = m.Title; Model = m.Model; Value = m.Value; Big = m.Big; Unit = m.Unit; Caption = m.Caption; }
    }

    public class ReviewFact
    {
        public ReviewFact(string key, string value, Page? page) { Key = key; Value = value; Page = page; }
        public string Key { get; }
        public string Value { get; }
        public Page? Page { get; }
    }

    public class ReviewLine { public string Text { get; set; } public ICommand Open { get; set; } public bool HasPage { get; set; } }

    public class HomeViewModel : ObservableObject
    {
        readonly IReadOnlyList<TweakRowViewModel> rows;
        readonly string profileFile;
        readonly Localizer loc;
        string profileId;
        int applied, notApplied, reverted;
        bool customized;

        const string Dash = "\u2014";
        readonly ActivityLog activity;
        readonly IHardwareSource hardware;
        readonly Func<string> windowsName;
        readonly Action goToProfiles;
        readonly Action<string> openReview;
        readonly SynchronizationContext ui = SynchronizationContext.Current;
        long totalRam;
        HardwareInfo lastHw;
        IReadOnlyList<InfoLine> system;
        int gaugeApplied, gaugeTotal;
        string cpuText = Dash, gpuText = Dash, ramText = Dash;
        IReadOnlyList<double> cpuPoints = new double[0], gpuPoints = new double[0], ramPoints = new double[0];

        // First steps: shown on Home until the user dismisses it (remembered in the app options).
        AppOptions options;
        public AppOptions Options { get => options; set { options = value; Raise(nameof(ShowGuide)); } }
        public bool ShowGuide => options != null && !options.GuideSeen;
        public ICommand DismissGuide => new RelayCommand(_ => { if (options != null) { options.GuideSeen = true; Raise(nameof(ShowGuide)); } });

        public HomeViewModel(IEnumerable<TweakRowViewModel> rows, string profileFile, Localizer loc, Action goToProfiles,
            Action<string> openReview, LiveReadings live, ActivityLog activity, IHardwareSource hardware,
            Func<string> windowsName, string userName)
        {
            this.rows = rows.ToList(); this.profileFile = profileFile; this.loc = loc;
            this.goToProfiles = goToProfiles; this.openReview = openReview; Live = live; this.activity = activity;
            this.hardware = hardware; this.windowsName = windowsName; UserName = userName;
            Meters = BuildMeters(null, null, 0, null, loc.Text);
            ChangeProfile = new RelayCommand(_ => goToProfiles());
            Optimize = new RelayCommand(_ => { if (profileId != null) openReview(profileId); else goToProfiles(); });
            loc.LanguageChanged += (s, e) => { Raise(nameof(ProfileLabel)); Raise(nameof(GaugeCaption)); Raise(nameof(Greeting)); Raise(nameof(StateText)); BuildReview(); };
            Live.Sampled += (s, e) => OnUi(ApplySample);
            system = BuildSystem(null);
            var done = new TaskCompletionSource<bool>();
            SystemLoaded = done.Task; // completes after the UI update, not before
            Task.Run(() => { try { return hardware?.Read(); } catch { return null; } })
                .ContinueWith(t => OnUi(() => { lastHw = t.Result; totalRam = t.Result?.TotalRamBytes ?? 0; System = BuildSystem(t.Result); ApplySample(); done.SetResult(true); }));
            Refresh();
        }

        void OnUi(Action a) { if (ui != null) ui.Post(_ => a(), null); else a(); }

        public string UserName { get; }
        public string Greeting => string.Format(loc.Text("Home.Hello"), UserName);
        string stateKey = "Stable";
        public string StateText => loc.Text("Home.State." + stateKey);
        public LiveReadings Live { get; }
        public ICommand Optimize { get; }
        public Task SystemLoaded { get; }
        public IReadOnlyList<InfoLine> System { get => system; private set => Set(ref system, value); }
        public IReadOnlyList<ActivityEntry> Recent { get; private set; } = new List<ActivityEntry>();
        public IReadOnlyList<DriveUsage> Drives { get; private set; } = new List<DriveUsage>();
        public int GaugeApplied { get => gaugeApplied; private set => Set(ref gaugeApplied, value); }
        public int GaugeTotal { get => gaugeTotal; private set => Set(ref gaugeTotal, value); }
        public double GaugeValue => gaugeTotal == 0 ? 0 : (double)gaugeApplied / gaugeTotal;
        /// <summary>No profile yet: the card asks to choose one instead of showing an empty ring.</summary>
        public bool HasProfile => gaugeTotal > 0;
        public string GaugeLabel => gaugeTotal == 0 ? Dash : gaugeApplied + "/" + gaugeTotal;
        public string GaugeCaption => string.Format(loc.Text("Home.GaugeCaption"), ProfileLabel, gaugeApplied, gaugeTotal);
        public string CpuText { get => cpuText; private set => Set(ref cpuText, value); }
        public string GpuText { get => gpuText; private set => Set(ref gpuText, value); }
        public string RamText { get => ramText; private set => Set(ref ramText, value); }
        public IReadOnlyList<double> CpuPoints { get => cpuPoints; private set => Set(ref cpuPoints, value); }
        public IReadOnlyList<double> GpuPoints { get => gpuPoints; private set => Set(ref gpuPoints, value); }
        public IReadOnlyList<double> RamPoints { get => ramPoints; private set => Set(ref ramPoints, value); }
        IReadOnlyList<string> tempLines = new string[0];
        /// <summary>Always the same four cards: a reading changes their figures, never the cards.</summary>
        public IReadOnlyList<Meter> Meters { get; }

        public static IReadOnlyList<Meter> BuildMeters(LiveSample l, HardwareInfo hw, long totalRam, DriveUsage c, Func<string, string> t)
        {
            // The ring is always the use in %, so the four read alike; the temperature goes underneath.
            Meter M(string title, string model, double? temp, double? pct, string useKey, bool approx = false)
            {
                var m = new Meter { Title = title, Model = string.IsNullOrWhiteSpace(model) ? Dash : model.Trim() };
                var deg = temp.HasValue ? temp.Value.ToString("0", Inv) + " °C" + (approx ? " " + t("Home.Meter.Approx") : "") : null;
                if (pct.HasValue) { m.Value = Clamp(pct.Value / 100); m.Big = pct.Value.ToString("0", Inv); m.Unit = "%"; m.Caption = t(useKey) + (deg == null ? "" : " · " + deg); }
                else if (temp.HasValue) { m.Value = Clamp(temp.Value / 100); m.Big = temp.Value.ToString("0", Inv); m.Unit = "°C"; m.Caption = t(approx ? "Home.Meter.TempBoard" : "Home.Meter.Temp"); }
                else { m.Big = ""; m.Unit = ""; m.Caption = t("Home.Meter.NoData"); }
                return m;
            }
            // The card with a fan: with an integrated one as well, that one could come first and it is not the one in use.
            var gs = l?.Sensors?.Gpus?.OrderByDescending(g => g.FanPercent.HasValue || g.FanRpm.HasValue).ThenByDescending(g => g.TempC.HasValue).FirstOrDefault();
            double? ram = l?.AvailableRam == null || totalRam <= 0 ? (double?)null : Clamp(1 - (double)l.AvailableRam.Value / totalRam) * 100;
            double? disk = c == null || c.TotalBytes <= 0 ? (double?)null : 100.0 * (c.TotalBytes - c.FreeBytes) / c.TotalBytes;
            return new List<Meter>
            {
                M("CPU", hw?.Cpu?.Name, l?.Sensors?.CpuTempC, l?.Cpu, "Home.Meter.Use", l?.Sensors?.CpuTempFromBoard == true),
                // The name of the card whose temperature is shown, not the first one listed (often the integrated one).
                M("GPU", gs?.TempC != null && !string.IsNullOrWhiteSpace(gs.Name) ? gs.Name : hw?.Gpus?.FirstOrDefault(g => !string.IsNullOrEmpty(g.Name))?.Name ?? gs?.Name, gs?.TempC, l?.Gpu ?? gs?.LoadPercent, "Home.Meter.Use"),
                M("RAM", hw == null || hw.TotalRamBytes <= 0 ? null : Gb(hw.TotalRamBytes), null, ram, "Home.Meter.Use"),
                M(t("Home.Meter.Disk"), c == null ? null : "C: · " + Gb(c.TotalBytes), null, disk, "Home.Meter.Used"),
            };
        }

        public IReadOnlyList<string> TempLines { get => tempLines; private set { if (!tempLines.SequenceEqual(value)) Set(ref tempLines, value); } }
        public HomeToolsViewModel Tools { get; set; }

        // ---- «Por revisar»: facts only, never a score and never a suggestion to turn something risky on.
        public Func<HardwareInfo, IReadOnlyList<ReviewFact>> Facts { get; set; }
        public Action<Page> Open { get; set; }
        IReadOnlyList<ReviewFact> facts = new ReviewFact[0];
        IReadOnlyList<ReviewLine> review = new ReviewLine[0];
        string reviewSig;
        public IReadOnlyList<ReviewLine> Review { get => review; private set { if (Set(ref review, value)) Raise(nameof(NothingToReview)); } }
        public bool NothingToReview => review.Count == 0;
        public Task FactsLoaded { get; private set; } = Task.FromResult(0);

        void LoadFacts()
        {
            if (Facts == null) return;
            FactsLoaded = SystemLoaded.ContinueWith(_ => { try { return Facts(lastHw); } catch (Exception) { return new ReviewFact[0]; } }, TaskScheduler.Default)
                .ContinueWith(t => OnUi(() => { facts = t.Result; BuildReview(); }), TaskScheduler.Default);
        }

        // 30 one-second samples in a row at or over the limit.
        public static bool HotFor30(IReadOnlyList<LiveSample> last, Func<LiveSample, double?> temp, double limit) => last.Count >= 30 && last.All(s => temp(s) >= limit);

        void BuildReview()
        {
            var all = new List<ReviewFact>();
            var last = Live.Recent(30);
            if (HotFor30(last, s => s.Sensors?.CpuTempC, 90)) all.Add(new ReviewFact("CpuHot", last[last.Count - 1].Sensors.CpuTempC.Value.ToString("0", Inv), Page.Monitor));
            if (HotFor30(last, s => s.Sensors?.Gpus?.Max(g => g.TempC), 85)) all.Add(new ReviewFact("GpuHot", last[last.Count - 1].Sensors.Gpus.Max(g => g.TempC).Value.ToString("0", Inv), Page.Monitor));
            foreach (var d in Drives.Where(d => d.TotalBytes > 0 && d.FreeBytes * 10 < d.TotalBytes)) all.Add(new ReviewFact("Disk", d.Name, Page.Cleanup));
            all.AddRange(facts);
            var sig = loc.Language + string.Join("|", all.Select(f => f.Key + f.Value));
            if (sig == reviewSig) return; // called every second
            reviewSig = sig;
            Review = all.Select(f => new ReviewLine { Text = string.Format(loc.Text("Home.Review." + f.Key), f.Value), HasPage = f.Page.HasValue, Open = new RelayCommand(_ => { if (f.Page.HasValue) Open?.Invoke(f.Page.Value); }) }).ToList();
        }

        public void OnShown() { Live.Start(); Refresh(); LoadFacts(); }
        public void OnHidden() => Live.Stop();

        void ApplySample()
        {
            var h = Live.Recent(60);
            CpuPoints = h.Where(x => x.Cpu.HasValue).Select(x => Clamp(x.Cpu.Value / 100)).ToList();
            GpuPoints = h.Where(x => x.Gpu.HasValue).Select(x => Clamp(x.Gpu.Value / 100)).ToList();
            RamPoints = totalRam > 0 ? h.Where(x => x.AvailableRam.HasValue).Select(x => Clamp(1 - (double)x.AvailableRam.Value / totalRam)).ToList() : new List<double>();
            var l = Live.Last;
            CpuText = l?.Cpu == null ? Dash : l.Cpu.Value.ToString("0", Inv) + " %";
            GpuText = l?.Gpu == null ? Dash : l.Gpu.Value.ToString("0", Inv) + " %";
            TempLines = SensorLines.Temps(l?.Sensors, loc.Text);
            var now = BuildMeters(l, lastHw, totalRam, Drives.FirstOrDefault(d => d.Name != null && d.Name.StartsWith("C", StringComparison.OrdinalIgnoreCase)), loc.Text);
            for (int i = 0; i < Meters.Count; i++) Meters[i].Take(now[i]);
            BuildReview();
            RamText = l?.AvailableRam == null || totalRam <= 0 ? Dash : (Clamp(1 - (double)l.AvailableRam.Value / totalRam) * 100).ToString("0", Inv) + " %";
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static double Clamp(double v) => Math.Max(0, Math.Min(1, v));
        static string Gb(long b) => (b / 1073741824.0).ToString("0.#", Inv) + " GB";

        IReadOnlyList<InfoLine> BuildSystem(HardwareInfo hw)
        {
            string win = null; try { win = windowsName?.Invoke(); } catch { }
            var cDrive = Drives.FirstOrDefault(d => d.Name != null && d.Name.StartsWith("C", StringComparison.OrdinalIgnoreCase));
            var lines = HardwareLines(hw, win);
            lines.Add(new InfoLine { LabelKey = "Home.Sys.Drive", Value = cDrive == null ? Dash : Gb(cDrive.TotalBytes - cDrive.FreeBytes) + " / " + Gb(cDrive.TotalBytes) });
            return lines;
        }

        /// <summary>Windows, processor, memory and graphics lines; a dash for what is unknown. Shared with the Profiles side panel.</summary>
        public static List<InfoLine> HardwareLines(HardwareInfo hw, string windows)
        {
            var c = hw?.Cpu;
            var gpus = hw?.Gpus?.Where(g => !string.IsNullOrEmpty(g.Name)).Select(g => g.Name).ToList();
            return new List<InfoLine>
            {
                new InfoLine { LabelKey = "Home.Sys.Windows", Value = string.IsNullOrEmpty(windows) ? Dash : windows },
                new InfoLine { LabelKey = "Home.Sys.Cpu", Value = string.IsNullOrEmpty(c?.Name) ? Dash : c.Name.Trim() + (c.Cores > 0 ? " (" + c.Cores + "/" + c.Threads + ")" : "") },
                new InfoLine { LabelKey = "Home.Sys.Ram", Value = hw == null || hw.TotalRamBytes <= 0 ? Dash : Gb(hw.TotalRamBytes) },
                new InfoLine { LabelKey = "Home.Sys.Gpu", Value = gpus == null || gpus.Count == 0 ? Dash : string.Join(", ", gpus) },
            };
        }

        public string ProfileId { get => profileId; private set { if (Set(ref profileId, value)) Raise(nameof(ProfileLabel)); } }
        public int AppliedCount { get => applied; private set => Set(ref applied, value); }
        public int NotAppliedCount { get => notApplied; private set => Set(ref notApplied, value); }
        public int RevertedByWindowsCount { get => reverted; private set => Set(ref reverted, value); }
        public ICommand ChangeProfile { get; }

        public string ProfileLabel
        {
            get
            {
                if (profileId == null) return loc.Text("Home.Profile.None", "Ninguno", "None");
                var name = ProfileNames.Label(profileId, loc);
                return customized ? string.Format(loc.Text("Home.Profile.Customized", "{0} (personalizado)", "{0} (customized)"), name) : name;
            }
        }

        // Re-reads the profile file and the counters from the rows' current status.
        public void Refresh()
        {
            string id = null;
            try { if (File.Exists(profileFile)) id = File.ReadAllText(profileFile).Trim(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            customized = !string.IsNullOrEmpty(id) && ProfileMath.IsCustomized(rows, id);
            ProfileId = string.IsNullOrEmpty(id) ? null : id;
            Raise(nameof(ProfileLabel));
            AppliedCount = rows.Count(r => r.Counts && r.IsOn);
            NotAppliedCount = rows.Count(r => r.Counts && r.Status == RowStatus.NotApplied);
            RevertedByWindowsCount = rows.Count(r => r.Status == RowStatus.RevertedByWindows);
            stateKey = rows.Any(r => r.Status == RowStatus.Error) ? "Error" : rows.Any(r => r.Status == RowStatus.RevertedByWindows) ? "Review" : "Stable";
            Raise(nameof(StateText));
            var members = id == null ? new List<TweakRowViewModel>() : ProfileMath.Members(rows, id).ToList();
            GaugeTotal = members.Count;
            GaugeApplied = members.Count(r => r.Status == RowStatus.Applied);
            Raise(nameof(GaugeValue)); Raise(nameof(GaugeLabel)); Raise(nameof(GaugeCaption)); Raise(nameof(HasProfile));
            Recent = activity?.ReadLast(5) ?? new List<ActivityEntry>(); Raise(nameof(Recent));
            Drives = Live.Drives(); Raise(nameof(Drives));
            if (system != null) System = BuildSystem(lastHw);
        }
    }
}
