using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.Tools;

namespace OpTicX.App.ViewModels
{
    public class SliceGroup { public string Title { get; set; } public IReadOnlyList<TweakRowViewModel> Rows { get; set; } }

    public class GpuCardRow { public string Name { get; set; } public string Kind { get; set; } public string Note { get; set; } }

    public class DiskCardRow : ObservableObject
    {
        string speed = "";
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Note { get; set; }
        public string Health { get; set; }
        public string Warning { get; set; }
        public bool HasWarning => !string.IsNullOrEmpty(Warning);
        public string Speed { get => speed; set => Set(ref speed, value ?? ""); }
        public bool CanUse { get; set; }
        public string OptimizeName { get; set; }
        public string TestName { get; set; }
        public ICommand Optimize { get; set; }
        public ICommand Test { get; set; }
    }

    /// <summary>Privacy, Graphics and Debloat: the catalog rows of that page, the same objects the Catalog shows.</summary>
    public class CatalogSliceViewModel : ObservableObject
    {
        static readonly string[] PrivacyGroups = { "data", "search", "voice", "ads", "ai" };
        readonly Page page;
        readonly CliContext ctx;
        readonly Localizer loc;
        readonly OperationRunner runner;
        readonly Func<string, bool> confirm;
        bool startupTab;
        string message = "";

        public CatalogSliceViewModel(Page page, IEnumerable<TweakRowViewModel> rows, CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, HomeToolsViewModel startup = null, Action<object> navigate = null)
        {
            Go = new RelayCommand(p => navigate?.Invoke(p));
            this.page = page; this.ctx = ctx; this.loc = loc; this.runner = runner; this.confirm = confirm; Startup = startup;
            rows = rows.ToList();
            Rows = rows.Where(r => Belongs(page, r)).ToList();
            if (IsDebloat)
            {
                copilot = Copilot.Select(id => rows.FirstOrDefault(r => r.Tweak.Id == id)).Where(r => r != null).ToList();
                foreach (var r in copilot) r.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(TweakRowViewModel.Status)) RaiseCopilot(); };
                loc.LanguageChanged += (s, e) => RaiseCopilot();
            }
            RemoveCopilot = new RelayCommand(_ => { var __ = CopilotAsync(true); });
            RestoreCopilot = new RelayCommand(_ => { var __ = CopilotAsync(false); });
            if (IsGraphics) { vendors = ctx.System?.GpuVendors ?? new List<string>(); Detecting = DetectAsync(); }
            if (IsDisks) Detecting = ReadDisksAsync();
            ApplyLow = new RelayCommand(_ => { var __ = ApplyLowAsync(); });
            ShowApps = new RelayCommand(_ => StartupTab = false);
            ShowStartup = new RelayCommand(_ => { StartupTab = true; Startup?.ShowStartup.Execute(null); });
            loc.LanguageChanged += (s, e) => { foreach (var n in new[] { nameof(Title), nameof(Subtitle), nameof(Groups), nameof(Cards), nameof(CardsTitle), nameof(DiskCards) }) Raise(n); Message = ""; };
        }

        public static bool Belongs(Page page, TweakRowViewModel r) => page == Page.Info ? r.IsInfo : page == Page.Privacy ? r.Category == "privacy" : page == Page.Graphics ? GraphicsGroup(r.Tweak) != null
            : page == Page.Disks ? DiskGroups.ContainsKey(r.Tweak.Id) : page == Page.Featured ? FeaturedGroups.ContainsKey(r.Tweak.Id) : r.Tweak.Id.StartsWith("appx-", StringComparison.Ordinal) || DebloatIds.Contains(r.Tweak.Id);
        static readonly string[] DebloatIds = { "store-auto-update-off", "edge-copilot-off", "notepad-paint-ai-off" };

        public IReadOnlyList<TweakRowViewModel> Rows { get; }
        public string Title => loc.Text(page == Page.Info ? "Info.Title" : "Nav." + page);
        /// <summary>Pages whose advice without a switch lives in the info page.</summary>
        public bool LinksToInfo => IsGraphics || IsFeatured;
        public string Subtitle => loc.Text("Tool." + page);
        public string Message { get => message; private set => Set(ref message, value); }
        public bool IsPrivacy => page == Page.Privacy;
        public bool IsGraphics => page == Page.Graphics;
        public bool IsDisks => page == Page.Disks;
        public bool IsFeatured => page == Page.Featured;

        // ---- Copilot: Windows has no single switch, so one button goes over every place it lives in.
        public static readonly string[] Copilot = { "appx-copilot", "appx-m365-copilot", "copilot-cortana-off", "windows-ai-off", "notepad-paint-ai-off", "edge-copilot-off", "edge-extras-off", "edge-quiet" };
        readonly IReadOnlyList<TweakRowViewModel> copilot = new TweakRowViewModel[0];
        public ICommand RemoveCopilot { get; }
        public ICommand RestoreCopilot { get; }
        public bool IsDebloat => page == Page.Debloat;
        IEnumerable<TweakRowViewModel> CopilotUsable => copilot.Where(r => r.Status != RowStatus.NotCompatible && r.HasSwitch);
        public bool CopilotLeft => CopilotUsable.Any(r => r.Status != RowStatus.Applied);
        public bool CopilotUndo => CopilotUsable.Any(r => r.IsOn && !r.Gone);
        public string CopilotState => string.Format(loc.Text("Copilot.Count"), CopilotUsable.Count(r => r.Status == RowStatus.Applied), CopilotUsable.Count());
        public string CopilotParts => string.Join(" · ", CopilotUsable.Select(r => r.Name));
        void RaiseCopilot() { foreach (var n in new[] { nameof(CopilotLeft), nameof(CopilotUndo), nameof(CopilotState), nameof(CopilotParts) }) Raise(n); }

        public async Task CopilotAsync(bool remove)
        {
            if (runner.IsBusy) { Message = loc.Text("Tool.Busy"); return; }
            var todo = CopilotUsable.Where(r => remove ? r.Status != RowStatus.Applied : r.IsOn && !r.Gone).ToList();
            if (todo.Count == 0 || confirm == null || !confirm(string.Format(loc.Text(remove ? "Copilot.Confirm" : "Copilot.UndoConfirm"), string.Join("\n", todo.Select(r => "• " + r.Name))))) return;
            var failed = new List<string>(); var read = new Dictionary<TweakRowViewModel, TweakReading>();
            await runner.RunAsync(() =>
            {
                foreach (var r in todo)
                {
                    var ok = false;
                    try { if (remove) ok = ctx.Engine.Apply(r.Tweak); else { ctx.Engine.Revert(r.Tweak); ok = true; } } catch (Exception e) { ctx.Log?.Invoke("error | " + r.Tweak.Id + " | " + e.Message); }
                    if (!ok) failed.Add(r.Name);
                    ctx.Activity?.Append(remove ? ActivityKind.Apply : ActivityKind.Revert, r.Tweak.Id, ok);
                    read[r] = TweakRowViewModel.Read(ctx, r.Tweak);
                }
            });
            foreach (var r in read) r.Key.Show(r.Value);
            Message = failed.Count > 0 ? string.Format(loc.Text("Copilot.Failed"), string.Join(", ", failed)) : loc.Text(remove ? "Copilot.Done" : "Copilot.Undone");
        }

        // ---- Graphics: what this PC has, and only the settings that fit it.
        static readonly string[] Vendors = { "nvidia", "amd", "intel" };
        static readonly string[] CommonIds = { "hags-on", "mpo-off", "windowed-games-on", "fso-off" };
        IReadOnlyList<string> vendors = new string[0];
        IReadOnlyList<GpuCard> gpus = new GpuCard[0];
        bool detected;
        public Task Detecting { get; } = Task.FromResult(0);
        public ICommand Go { get; }

        static string VendorOf(TweakDefinition t) => t.Conditions?.FirstOrDefault(Vendors.Contains);
        static string GraphicsGroup(TweakDefinition t) => t.Type == "info" ? null
            : VendorOf(t) ?? (CommonIds.Contains(t.Id) ? "common" : t.Id.EndsWith("-gpu-off", StringComparison.Ordinal) ? "apps" : null);

        async Task DetectAsync()
        {
            if (ctx.Gpus == null) { detected = true; return; }
            try { gpus = await Task.Run(() => ctx.Gpus()); } catch (Exception e) { ctx.Log?.Invoke("error | graphics | " + e.Message); }
            detected = true;
            if (gpus.Count > 0) vendors = gpus.Select(g => g.Vendor).ToList();
            foreach (var n in new[] { nameof(Cards), nameof(CardsTitle), nameof(Groups), nameof(CanChoose) }) Raise(n);
        }

        public bool CanChoose => gpus.Count > 1;
        public string CardsTitle => IsDisks ? loc.Text(!disksRead ? "Disks.Detecting" : disks.Count == 0 ? "Disks.Unknown" : disks.Any(d => d.System && d.Kind == "hdd") ? "Disks.SystemHdd" : "Disks.Found")
            : !IsGraphics ? "" : loc.Text(!detected ? "Graphics.Detecting" : gpus.Count == 0 ? "Graphics.Unknown" : gpus.All(g => g.Integrated) ? "Graphics.OnlyIntegrated" : gpus.Any(g => g.Integrated) ? "Graphics.Both" : "Graphics.OnlyDedicated");
        public IReadOnlyList<GpuCardRow> Cards => gpus.Select(g => new GpuCardRow
        {
            Name = g.Name, Kind = loc.Text(g.Integrated ? "Graphics.Integrated" : "Graphics.Dedicated"),
            Note = (g.Integrated ? loc.Text("Graphics.Shared") : Math.Round(g.MemoryBytes / 1073741824.0).ToString("0") + " GB") + (DriverText(g) == null ? "" : " · " + string.Format(loc.Text("Graphics.Driver"), DriverText(g))),
        }).ToList();

        // NVIDIA's own number is the last five digits of the Windows one: 32.0.16.1714 is 617.14.
        static string DriverText(GpuCard g)
        {
            var d = g.Vendor != "nvidia" || g.Driver == null ? "" : g.Driver.Replace(".", "");
            return d.Length < 5 ? g.Driver : d.Substring(d.Length - 5, 3) + "." + d.Substring(d.Length - 2);
        }

        IReadOnlyList<SliceGroup> GraphicsGroups => Vendors.Where(vendors.Contains).Concat(new[] { "common", "apps" })
            .Select(g => new SliceGroup { Title = loc.Text("Graphics.Group." + g), Rows = Rows.Where(r => GraphicsGroup(r.Tweak) == g && (VendorOf(r.Tweak) == null || vendors.Contains(VendorOf(r.Tweak))) && (g != "guides" || !r.Tweak.Id.StartsWith("nvidia-", StringComparison.Ordinal) || vendors.Contains("nvidia"))).ToList() })
            .Where(g => g.Rows.Count > 0).ToArray();

        public bool HasTabs => Startup != null;
        public bool StartupTab { get => startupTab; private set { if (Set(ref startupTab, value)) Raise(nameof(AppsTab)); } }
        public bool AppsTab => !startupTab;
        public HomeToolsViewModel Startup { get; }
        public ICommand ApplyLow { get; }
        public ICommand ShowApps { get; }
        public ICommand ShowStartup { get; }

        // ---- Windows Featured: what Microsoft added to make Windows and games faster.
        static readonly Dictionary<string, string> FeaturedGroups = new Dictionary<string, string>
        {
            ["low-latency-shell-on"] = "speed", ["low-latency-apps-on"] = "speed", ["explorer-fast-start-on"] = "speed", ["explorer-preload-on"] = "speed",
            ["xbox-mode-on"] = "games", ["windowed-games-on"] = "games", ["windowed-vrr-on"] = "games", ["hags-on"] = "games", ["auto-hdr-on"] = "games",
            ["ultimate-performance-plan"] = "system", ["trim-on"] = "system",
        };
        IReadOnlyList<SliceGroup> FeaturedSliceGroups => new[] { "speed", "games", "system" }
            .Select(g => new SliceGroup { Title = loc.Text("Featured.Group." + g), Rows = FeaturedGroups.Where(f => f.Value == g).Select(f => Rows.FirstOrDefault(r => r.Tweak.Id == f.Key)).Where(r => r != null).ToList() }).Where(g => g.Rows.Count > 0).ToArray();

        // ---- Things to read: every entry without a switch, here and nowhere else. A new one shows under "avoid" until it gets its group.
        static readonly Dictionary<string, string> InfoGroups = new Dictionary<string, string>
        {
            ["mouse-stutter-fix-info"] = "updates", ["mouse-high-rate-info"] = "updates", ["le-audio-info"] = "updates",
            ["intel-apo-info"] = "processor", ["intel-bot-info"] = "processor", ["intel-ultra200-info"] = "processor", ["intel-hybrid-info"] = "processor", ["intel-vmin-info"] = "processor", ["ryzen-branch-info"] = "processor",
            ["nvidia-power-saving-info"] = "graphics", ["nvidia-thermal-limit-info"] = "graphics", ["amd-software-info"] = "graphics", ["intel-software-info"] = "graphics",
            ["hybrid-laptop-info"] = "graphics", ["frame-limit-info"] = "graphics", ["dynamic-refresh-info"] = "graphics",
            ["game-mode-info"] = "games", ["shader-delivery-info"] = "games", ["auto-sr-info"] = "games", ["directstorage-info"] = "games",
            ["lossless-scaling-info"] = "programs", ["specialk-info"] = "programs", ["dxvk-info"] = "programs", ["opera-gx-info"] = "programs",
        };
        static string InfoGroup(string id) => InfoGroups.TryGetValue(id, out var g) ? g : "avoid";
        // Another brand's advice only confuses; an old Windows is told what it needs.
        static readonly string[] Brands = { "nvidia", "amd", "intel", "cpu-intel", "cpu-amd" };
        bool OfThisPc(TweakRowViewModel r) => ctx.System == null || !Brands.Contains(Compatibility.Failing(r.Tweak, ctx.System));
        IReadOnlyList<SliceGroup> InfoSliceGroups => new[] { "updates", "processor", "graphics", "games", "programs", "avoid" }
            .Select(g => new SliceGroup { Title = loc.Text("Info.Group." + g), Rows = Rows.Where(r => InfoGroup(r.Tweak.Id) == g && OfThisPc(r)).ToList() }).Where(g => g.Rows.Count > 0).ToArray();

        // ---- Disks: what this PC has, its health, and the options that fit each kind of disk.
        static readonly Dictionary<string, string> DiskGroups = new Dictionary<string, string>
        {
            ["opticx-power-plan"] = "common", ["ntfs-last-access-off"] = "common", ["ntfs-8dot3-off"] = "common", ["defrag-schedule-on"] = "common",
            ["wsearch-off"] = "hdd", ["trim-on"] = "ssd", ["nvme-power-saving-off"] = "nvme",
        };
        IReadOnlyList<DiskInfo> disks = new DiskInfo[0];
        List<DiskCardRow> diskCards = new List<DiskCardRow>();
        bool disksRead;

        async Task ReadDisksAsync()
        {
            if (ctx.Disks != null)
                try { disks = await Task.Run(() => ctx.Disks()); } catch (Exception e) { ctx.Log?.Invoke("error | disks | " + e.Message); }
            disksRead = true;
            diskCards = disks.Select(DiskCard).ToList();
            foreach (var n in new[] { nameof(DiskCards), nameof(CardsTitle), nameof(Groups) }) Raise(n);
        }

        public IReadOnlyList<DiskCardRow> DiskCards => diskCards;

        DiskCardRow DiskCard(DiskInfo d)
        {
            string T(string k, params object[] a) => a.Length == 0 ? loc.Text(k) : string.Format(loc.Text(k), a);
            var gb = d.Bytes / 1e9;
            var note = new List<string> { gb >= 1000 ? (gb / 1000).ToString("0.#") + " TB" : gb.ToString("0") + " GB" };
            if (d.Letters.Count > 0) note.Add(string.Join(" ", d.Letters.Select(l => l + ":")));
            if (d.System) note.Add(T("Disks.System"));
            var health = new List<string> { T(d.Health == 0 ? "Disks.Health.Good" : d.Health == 1 ? "Disks.Health.Warn" : d.Health == 2 ? "Disks.Health.Bad" : "Disks.Health.Unknown") };
            if (d.Wear != null) health.Add(T("Disks.Wear", d.Wear));
            if (d.Temperature > 0) health.Add(d.Temperature + " °C");
            if (d.Hours != null) health.Add(T("Disks.Hours", d.Hours.Value.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)));
            var failing = d.Health == 1 || d.Health == 2 || d.Wear >= 90 || d.ReadErrors > 0;
            var letter = d.Letters.FirstOrDefault();
            var card = new DiskCardRow
            {
                Name = string.IsNullOrEmpty(d.Model) ? T("Disks.Disk", d.Number) : d.Model, Kind = T("Disks.Kind." + d.Kind), Note = string.Join(" · ", note),
                Health = string.Join(" · ", health), Warning = failing ? T("Disks.Failing") : "", CanUse = letter != null,
                OptimizeName = T("Disks.Optimize") + ": " + letter + ":", TestName = T("Disks.Test") + ": " + letter + ":",
            };
            card.Optimize = new RelayCommand(_ => { var __ = OptimizeAsync(d, letter); });
            card.Test = new RelayCommand(_ => { var __ = TestAsync(d, letter, card); });
            return card;
        }

        public async Task OptimizeAsync(DiskInfo d, string letter)
        {
            if (runner.IsBusy) { Message = loc.Text("Tool.Busy"); return; }
            if (ctx.OptimizeDisk == null || confirm == null || !confirm(string.Format(loc.Text(d.Kind == "hdd" ? "Disks.Optimize.ConfirmHdd" : "Disks.Optimize.ConfirmSsd"), letter))) return;
            Message = string.Format(loc.Text("Disks.Optimizing"), letter);
            var ok = false;
            await runner.RunAsync(() => { try { ok = ctx.OptimizeDisk(letter); } catch (Exception e) { ctx.Log?.Invoke("error | optimize " + letter + " | " + e.Message); } });
            ctx.Log?.Invoke((ok ? "disk | optimize " : "error | optimize ") + letter);
            Message = string.Format(loc.Text(ok ? "Disks.Optimized" : "Disks.OptimizeFailed"), letter);
        }

        public async Task TestAsync(DiskInfo d, string letter, DiskCardRow card)
        {
            if (runner.IsBusy) { Message = loc.Text("Tool.Busy"); return; }
            if (ctx.TestDisk == null) return;
            // Windows' own disk: the temp folder; another disk: its root (the app runs as administrator).
            var folder = d.System ? System.IO.Path.GetTempPath() : letter + ":\\";
            Message = string.Format(loc.Text("Disks.Testing"), letter);
            OpTicX.Engine.Tools.SpeedResult r = null; string err = null;
            await runner.RunAsync(() =>
            {
                try
                {
                    if (new System.IO.DriveInfo(letter).AvailableFreeSpace < (1L << 30)) { err = loc.Text("Disks.NoSpace"); return; }
                    r = ctx.TestDisk(folder);
                }
                catch (Exception e) { err = e.Message; ctx.Log?.Invoke("error | disk test " + letter + " | " + e.Message); }
            });
            if (r == null) { Message = string.Format(loc.Text("Disks.TestFailed"), letter, err); return; }
            card.Speed = string.Format(loc.Text("Disks.Speed"), r.ReadMBs.ToString("N0"), r.WriteMBs.ToString("N0"), r.RandomMBs.ToString("N1"));
            Message = "";
        }

        IReadOnlyList<SliceGroup> DiskSliceGroups
        {
            get
            {
                var kinds = disks.Where(d => d.Internal).Select(d => d.Kind).ToList();
                var show = new List<string> { "common" };
                if (kinds.Contains("hdd")) show.Add("hdd");
                if (kinds.Contains("ssd") || kinds.Contains("nvme")) show.Add("ssd");
                if (kinds.Contains("nvme")) show.Add("nvme");
                if (disks.Count == 0 && disksRead) show.AddRange(new[] { "hdd", "ssd", "nvme" }); // unknown: show everything
                return show.Select(g => new SliceGroup { Title = loc.Text("Disks.Group." + g), Rows = Rows.Where(r => DiskGroups[r.Tweak.Id] == g).ToList() }).Where(g => g.Rows.Count > 0).ToArray();
            }
        }

        public IReadOnlyList<SliceGroup> Groups => IsGraphics ? GraphicsGroups : IsFeatured ? FeaturedSliceGroups : page == Page.Info ? InfoSliceGroups : IsDisks ? (disksRead ? DiskSliceGroups : new SliceGroup[0]) : !IsPrivacy ? new[] { new SliceGroup { Title = loc.Text("Debloat.Apps"), Rows = Rows } }
            : PrivacyGroups.Select(g => new SliceGroup { Title = loc.Text("Privacy.Group." + g), Rows = Rows.Where(r => GroupOf(r.Tweak.Id) == g).ToList() }).Where(g => g.Rows.Count > 0).ToArray();

        static string GroupOf(string id)
        {
            switch (id)
            {
                case "cloud-search-off": return "search";
                case "online-speech-off": case "voice-activation-off": case "typing-data-off": return "voice";
                case "ads-suggestions-off": return "ads";
                case "windows-ai-off": case "copilot-cortana-off": return "ai";
                default: return "data";
            }
        }

        public async Task ApplyLowAsync()
        {
            if (runner.IsBusy) { Message = loc.Text("Tool.Busy"); return; }
            var todo = Rows.Where(r => r.Risk == "low" && r.HasSwitch && r.Status == RowStatus.NotApplied).ToList();
            if (todo.Count == 0) { Message = loc.Text("Privacy.AllOn"); return; }
            if (confirm == null || !confirm(string.Format(loc.Text("Privacy.Confirm"), string.Join("\n", todo.Select(r => "• " + r.Name))))) return;
            var failed = 0; var read = new Dictionary<TweakRowViewModel, TweakReading>();
            await runner.RunAsync(() =>
            {
                foreach (var r in todo)
                {
                    var ok = false;
                    try { ok = ctx.Engine.Apply(r.Tweak); } catch (Exception e) { ctx.Log?.Invoke("error | " + r.Tweak.Id + " | " + e.Message); }
                    if (!ok) failed++;
                    ctx.Activity?.Append(ActivityKind.Apply, r.Tweak.Id, ok);
                    read[r] = TweakRowViewModel.Read(ctx, r.Tweak);
                }
            });
            foreach (var r in read) r.Key.Show(r.Value);
            Message = string.Format(loc.Text(failed == 0 ? "Privacy.Done" : "Privacy.SomeFailed"), todo.Count - failed, failed);
        }
    }
}
