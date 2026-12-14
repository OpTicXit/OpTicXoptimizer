using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;

namespace OpTicX.App.ViewModels
{
    public class SliceGroup { public string Title { get; set; } public IReadOnlyList<TweakRowViewModel> Rows { get; set; } }

    public class GpuCardRow { public string Name { get; set; } public string Kind { get; set; } public string Note { get; set; } }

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
            Rows = rows.Where(r => Belongs(page, r)).ToList();
            if (IsGraphics) { vendors = ctx.System?.GpuVendors ?? new List<string>(); Detecting = DetectAsync(); }
            ApplyLow = new RelayCommand(_ => { var __ = ApplyLowAsync(); });
            ShowApps = new RelayCommand(_ => StartupTab = false);
            ShowStartup = new RelayCommand(_ => { StartupTab = true; Startup?.ShowStartup.Execute(null); });
            loc.LanguageChanged += (s, e) => { foreach (var n in new[] { nameof(Title), nameof(Subtitle), nameof(Groups), nameof(Cards), nameof(CardsTitle) }) Raise(n); Message = ""; };
        }

        public static bool Belongs(Page page, TweakRowViewModel r) => page == Page.Privacy ? r.Category == "privacy" : page == Page.Graphics ? GraphicsGroup(r.Tweak) != null : r.Tweak.Id.StartsWith("appx-", StringComparison.Ordinal);

        public IReadOnlyList<TweakRowViewModel> Rows { get; }
        public string Title => loc.Text("Nav." + page);
        public string Subtitle => loc.Text("Tool." + page);
        public string Message { get => message; private set => Set(ref message, value); }
        public bool IsPrivacy => page == Page.Privacy;
        public bool IsGraphics => page == Page.Graphics;

        // ---- Graphics: what this PC has, and only the settings that fit it.
        static readonly string[] Vendors = { "nvidia", "amd", "intel" };
        static readonly string[] CommonIds = { "hags-on", "mpo-off", "windowed-games-on", "fso-off" }, GuideIds = { "frame-limit-info", "lossless-scaling-info", "specialk-info", "dxvk-info" };
        IReadOnlyList<string> vendors = new string[0];
        IReadOnlyList<GpuCard> gpus = new GpuCard[0];
        bool detected;
        public Task Detecting { get; } = Task.FromResult(0);
        public ICommand Go { get; }

        static string VendorOf(TweakDefinition t) => t.Conditions?.FirstOrDefault(Vendors.Contains);
        static string GraphicsGroup(TweakDefinition t) => t.Type == "info" ? (VendorOf(t) != null || GuideIds.Contains(t.Id) || t.Id.StartsWith("nvidia-", StringComparison.Ordinal) ? "guides" : null)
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
        public string CardsTitle => !IsGraphics ? "" : loc.Text(!detected ? "Graphics.Detecting" : gpus.Count == 0 ? "Graphics.Unknown" : gpus.All(g => g.Integrated) ? "Graphics.OnlyIntegrated" : gpus.Any(g => g.Integrated) ? "Graphics.Both" : "Graphics.OnlyDedicated");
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

        IReadOnlyList<SliceGroup> GraphicsGroups => Vendors.Where(vendors.Contains).Concat(new[] { "common", "apps", "guides" })
            .Select(g => new SliceGroup { Title = loc.Text("Graphics.Group." + g), Rows = Rows.Where(r => GraphicsGroup(r.Tweak) == g && (VendorOf(r.Tweak) == null || vendors.Contains(VendorOf(r.Tweak))) && (g != "guides" || !r.Tweak.Id.StartsWith("nvidia-", StringComparison.Ordinal) || vendors.Contains("nvidia"))).ToList() })
            .Where(g => g.Rows.Count > 0).ToArray();

        public bool HasTabs => Startup != null;
        public bool StartupTab { get => startupTab; private set { if (Set(ref startupTab, value)) Raise(nameof(AppsTab)); } }
        public bool AppsTab => !startupTab;
        public HomeToolsViewModel Startup { get; }
        public ICommand ApplyLow { get; }
        public ICommand ShowApps { get; }
        public ICommand ShowStartup { get; }

        public IReadOnlyList<SliceGroup> Groups => IsGraphics ? GraphicsGroups : !IsPrivacy ? new[] { new SliceGroup { Title = loc.Text("Debloat.Apps"), Rows = Rows } }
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
            var failed = 0;
            await runner.RunAsync(() =>
            {
                foreach (var r in todo)
                {
                    var ok = false;
                    try { ok = ctx.Engine.Apply(r.Tweak); } catch (Exception e) { ctx.Log?.Invoke("error | " + r.Tweak.Id + " | " + e.Message); }
                    if (!ok) failed++;
                    ctx.Activity?.Append(ActivityKind.Apply, r.Tweak.Id, ok);
                }
            });
            foreach (var r in todo) r.Refresh();
            Message = string.Format(loc.Text(failed == 0 ? "Privacy.Done" : "Privacy.SomeFailed"), todo.Count - failed, failed);
        }
    }
}
