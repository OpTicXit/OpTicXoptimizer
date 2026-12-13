using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Engine;

namespace OpTicX.App.ViewModels
{
    public class SliceGroup { public string Title { get; set; } public IReadOnlyList<TweakRowViewModel> Rows { get; set; } }

    /// <summary>Privacy and Debloat: the catalog rows of that page, the same objects the Catalog shows.</summary>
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

        public CatalogSliceViewModel(Page page, IEnumerable<TweakRowViewModel> rows, CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, HomeToolsViewModel startup = null)
        {
            this.page = page; this.ctx = ctx; this.loc = loc; this.runner = runner; this.confirm = confirm; Startup = startup;
            Rows = rows.Where(r => Belongs(page, r)).ToList();
            ApplyLow = new RelayCommand(_ => { var __ = ApplyLowAsync(); });
            ShowApps = new RelayCommand(_ => StartupTab = false);
            ShowStartup = new RelayCommand(_ => { StartupTab = true; Startup?.ShowStartup.Execute(null); });
            loc.LanguageChanged += (s, e) => { foreach (var n in new[] { nameof(Title), nameof(Subtitle), nameof(Groups) }) Raise(n); Message = ""; };
        }

        public static bool Belongs(Page page, TweakRowViewModel r) => page == Page.Privacy ? r.Category == "privacy" : r.Tweak.Id.StartsWith("appx-", StringComparison.Ordinal);

        public IReadOnlyList<TweakRowViewModel> Rows { get; }
        public string Title => loc.Text("Nav." + page);
        public string Subtitle => loc.Text("Tool." + page);
        public string Message { get => message; private set => Set(ref message, value); }
        public bool IsPrivacy => page == Page.Privacy;
        public bool HasTabs => Startup != null;
        public bool StartupTab { get => startupTab; private set { if (Set(ref startupTab, value)) Raise(nameof(AppsTab)); } }
        public bool AppsTab => !startupTab;
        public HomeToolsViewModel Startup { get; }
        public ICommand ApplyLow { get; }
        public ICommand ShowApps { get; }
        public ICommand ShowStartup { get; }

        public IReadOnlyList<SliceGroup> Groups => !IsPrivacy ? new[] { new SliceGroup { Title = loc.Text("Debloat.Apps"), Rows = Rows } }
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
