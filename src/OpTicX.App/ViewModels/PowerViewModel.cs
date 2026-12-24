using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Power;

namespace OpTicX.App.ViewModels
{
    public class PowerGroup
    {
        public string TitleKey { get; set; }
        public string Title { get; set; }
        public IReadOnlyList<PowerSettingRowViewModel> Rows { get; set; }
    }

    public class PowerTab { public string Id { get; set; } public string Title { get; set; } public string Glyph { get; set; } public string Count { get; set; } }

    // One plan the page offers.
    public class PowerOptionCard { public string Id { get; set; } public string Title { get; set; } public string Body { get; set; } public bool Active { get; set; } public bool Main { get; set; } }

    // One line of the comparison: now, Windows, OpTicXit and why.
    public class PowerCompareRow
    {
        public string Name { get; set; }
        public string Now { get; set; }
        public string Windows { get; set; }
        public string Opticx { get; set; }
        public string Why { get; set; }
        public bool Differs { get; set; }
    }

    public class PowerViewModel : ObservableObject
    {
        readonly IPowerSettingsReader reader;
        readonly PowerNotes notes;
        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly Func<bool> onBattery;
        static readonly string[][] KnownGroups =
        {
            new[] { "sleep", "238c9fa8-0aad-41ed-83f4-97be242c8f20" },
            new[] { "processor", "54533251-82be-4824-96c1-47b60b740d00" },
            new[] { "display", "7516b95f-f776-4464-8c53-06167f40cc99" },
            new[] { "saving", "de830923-a562-41af-a086-e3a2c6bad2da" },
        };
        readonly ObservableCollection<PowerSettingRowViewModel> items = new ObservableCollection<PowerSettingRowViewModel>();
        readonly ListCollectionView view;
        readonly RelayCommand confirmRestore, confirmRecommended;
        PowerRecommendationPlan recommendPlan;
        HardwareInfo analyzedHardware;
        bool analyzedLaptop, showRecommendConfirm, nothingToRecommend;
        string option = "opticx"; // which plan the open preview is for
        IReadOnlyList<PowerCompareRow> compare = new PowerCompareRow[0];
        string recommendAnalysis = "";
        IReadOnlyList<string> recommendChanges = new string[0], recommendSkipped = new string[0];
        string search = "";
        int pendingRestoreCount;
        bool nothingToRestore;
        bool showHidden = true, onlyOpTicX;
        IReadOnlyList<string> errors = new string[0];

        public PowerViewModel(IPowerSettingsReader reader, PowerNotes notes, CliContext ctx, OperationRunner runner, Localizer loc, Func<bool> onBattery = null, AnalysisViewModel analysis = null, Func<string, bool> confirm = null)
        {
            Analysis = analysis;
            SetTab = new RelayCommand(id => { tab = (string)id; foreach (var n in new[] { nameof(Tab), nameof(IsSummary), nameof(IsList), nameof(CurrentRows) }) Raise(n); });
            if (analysis != null) analysis.Changed += () => { ShowRecommendConfirm = false; BuildCompare(); };
            this.onBattery = onBattery ?? PowerStatus.OnBattery;
            this.reader = reader; this.notes = notes; this.ctx = ctx; this.runner = runner; this.loc = loc;
            Tuner = new TunerViewModel(ctx, reader, runner, loc, confirm, this.onBattery, () => { var __ = ReloadAsync(null); });
            view = new ListCollectionView(items) { Filter = Matches };
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PowerSettingRowViewModel.Subgroup)));
            view.SortDescriptions.Add(new SortDescription(nameof(PowerSettingRowViewModel.Subgroup), ListSortDirection.Ascending));
            view.SortDescriptions.Add(new SortDescription(nameof(PowerSettingRowViewModel.Name), ListSortDirection.Ascending));
            var reload = new RelayCommand(_ => { var __ = ReloadAsync(null); }, _ => !runner.IsBusy);
            var restore = new RelayCommand(_ => { var __ = AskRestoreAllAsync(); }, _ => !runner.IsBusy);
            confirmRestore = new RelayCommand(_ => { PendingRestoreCount = 0; var __ = RestoreAllAsync(); }, _ => pendingRestoreCount > 0 && !runner.IsBusy);
            var recommend = new RelayCommand(p => { option = OptionIds.Contains(p as string) ? (string)p : "opticx"; var __ = AnalyzeRecommendedAsync(); }, _ => !runner.IsBusy);
            confirmRecommended = new RelayCommand(_ => { ShowRecommendConfirm = false; var __ = ApplyRecommendedAsync(); },
                _ => showRecommendConfirm && recommendPlan != null && (recommendPlan.Changes.Count > 0 || !OptionActive) && !runner.IsBusy);
            Reload = reload; RestoreAll = restore; ApplyRecommended = recommend;
            CancelRestore = new RelayCommand(_ => PendingRestoreCount = 0);
            CancelRecommended = new RelayCommand(_ => ShowRecommendConfirm = false);
            // Only the current rows hear about these, so rows dropped by a reload can be collected.
            runner.PropertyChanged += (s, e) =>
            {
                reload.RaiseCanExecuteChanged(); restore.RaiseCanExecuteChanged(); confirmRestore.RaiseCanExecuteChanged();
                recommend.RaiseCanExecuteChanged(); confirmRecommended.RaiseCanExecuteChanged();
                foreach (var r in items) r.OnRunnerBusyChanged();
            };
            loc.LanguageChanged += (s, e) => { foreach (var r in items) r.OnLanguageChanged(); RaiseGroups(); Raise(nameof(PowerSourceText)); BuildRecommendTexts(); BuildCompare(); Raise(nameof(RecommendTitle)); Raise(nameof(RecommendSafety)); };
            if (!runner.IsBusy) { var started = ReloadAsync(null); }
            else
            {
                // The page was opened while another operation ran: load once, as soon as the runner is free.
                PropertyChangedEventHandler loadWhenIdle = null;
                loadWhenIdle = (s, e) => { if (runner.IsBusy) return; runner.PropertyChanged -= loadWhenIdle; var __ = ReloadAsync(null); };
                runner.PropertyChanged += loadWhenIdle;
            }
        }

        public ICollectionView Rows => view;

        // ---- tabs: the summary, then one view per group of settings.
        static readonly Dictionary<string, string> Glyphs = new Dictionary<string, string> { ["summary"] = "\uE9D9", ["processor"] = "\uE950", ["sleep"] = "\uE708", ["display"] = "\uE7F4", ["saving"] = "\uE945", ["other"] = "\uE712" };
        string tab = "summary";
        public TunerViewModel Tuner { get; }
        public string Tab => tab;
        public ICommand SetTab { get; }
        public bool IsSummary => tab == "summary";
        public bool IsList => !IsSummary;
        public IReadOnlyList<PowerTab> Tabs => new[] { "summary", "processor", "sleep", "display", "saving", "other" }
            .Select(k => new { Id = k, Count = items.Count(i => GroupOf(i) == k) }).Where(k => k.Id == "summary" || k.Count > 0)
            .Select(k => new PowerTab { Id = k.Id, Glyph = Glyphs[k.Id], Title = loc.Text("Power.Group." + k.Id), Count = k.Id == "summary" ? "" : k.Count.ToString() }).ToList();

        /// <summary>The open tab's settings, those to improve first. A search looks in every tab.</summary>
        public IReadOnlyList<PowerSettingRowViewModel> CurrentRows => IsSummary ? new PowerSettingRowViewModel[0]
            : items.Where(r => Matches(r) && (search.Length > 0 || GroupOf(r) == tab)).OrderBy(r => r.State == "improve" ? 0 : r.State == "good" ? 1 : 2).ThenBy(r => r.Name).ToList();
        void RaiseGroups() { Raise(nameof(Groups)); Raise(nameof(Tabs)); Raise(nameof(CurrentRows)); }

        // Visible rows by power subgroup (sleep, processor, display, saving); any other subgroup goes to "other", never dropped.
        public IReadOnlyList<PowerGroup> Groups =>
            new[] { "sleep", "processor", "display", "saving", "other" }
                .Select(k => new PowerGroup { TitleKey = "Power.Group." + k, Title = loc.Text("Power.Group." + k), Rows = items.Where(r => Matches(r) && GroupOf(r) == k).OrderBy(r => r.Name).ToList() })
                .Where(g => g.Rows.Count > 0).ToList();

        static string GroupOf(PowerSettingRowViewModel r)
        {
            var g = KnownGroups.FirstOrDefault(k => string.Equals(k[1], r.Info.SubgroupGuid, StringComparison.OrdinalIgnoreCase));
            return g == null ? "other" : g[0];
        }

        public string PowerSourceText => loc.Text(onBattery() ? "Power.Source.Battery" : "Power.Source.Ac");
        public IReadOnlyList<string> Errors { get => errors; private set { if (Set(ref errors, value)) Raise(nameof(HasErrors)); } }
        public bool HasErrors => errors.Count > 0;
        public ICommand Reload { get; }
        public ICommand RestoreAll { get; }
        public ICommand ConfirmRestore => confirmRestore;
        public ICommand CancelRestore { get; }
        // Saved power originals "Restaurar todo" would revert; > 0 shows the confirmation.
        public int PendingRestoreCount
        {
            get => pendingRestoreCount;
            private set { if (Set(ref pendingRestoreCount, value)) { Raise(nameof(ShowRestoreConfirm)); confirmRestore.RaiseCanExecuteChanged(); } }
        }
        public bool ShowRestoreConfirm => pendingRestoreCount > 0;
        public bool NothingToRestore { get => nothingToRestore; private set => Set(ref nothingToRestore, value); }

        // "Aplicar valores recomendados": analyze this PC, show what would change, then apply on confirm.
        public ICommand ApplyRecommended { get; }
        public ICommand ConfirmRecommended => confirmRecommended;
        public ICommand CancelRecommended { get; }
        public bool ShowRecommendConfirm
        {
            get => showRecommendConfirm;
            private set { if (Set(ref showRecommendConfirm, value)) confirmRecommended.RaiseCanExecuteChanged(); }
        }
        public bool NothingToRecommend { get => nothingToRecommend; private set => Set(ref nothingToRecommend, value); }
        public AnalysisViewModel Analysis { get; }
        public IReadOnlyList<PowerCompareRow> Compare { get => compare; private set => Set(ref compare, value); }
        static readonly string[] OptionIds = { "windows", PowerPlans.Balance, "opticx", PowerPlans.Ultra };
        static string SchemeOf(string id) => id == "windows" ? "balanced" : id;
        bool IsActive(string id) => items.Any(r => PowerBackupKeys.SchemeName(r.Info.Scheme) == SchemeOf(id));
        public bool WindowsActive => IsActive("windows");
        public bool OpticxActive => IsActive("opticx");
        /// <summary>The four plans, from the coolest to the fastest.</summary>
        public IReadOnlyList<PowerOptionCard> Options => OptionIds.Select(id => new PowerOptionCard
        { Id = id, Title = loc.Text("Power.Option." + id), Body = loc.Text("Power.Option." + id + ".Body"), Active = IsActive(id), Main = id != "windows" }).ToList();
        // ---- a laptop that gets too hot: say it and offer the plan that lets the processor rest.
        /// <summary>Null = nothing to say.</summary>
        public string HeatText { get; private set; }
        public bool HasHeat => HeatText != null;
        /// <summary>Not when a cooler plan is on already: then only the advice is left.</summary>
        public bool HeatOffersPlan { get; private set; }

        void BuildHeat()
        {
            var braked = OpTicX.Engine.SystemAccess.BrakeFile.Read(ctx.BrakeFile);
            if (braked != null && DateTime.Now - braked.At > TimeSpan.FromDays(30)) braked = null;
            var laptop = (ctx.System?.IsLaptop ?? false) || (analyzedHardware?.IsLaptop ?? false);
            var cool = IsActive(PowerPlans.Balance) || WindowsActive;
            HeatOffersPlan = laptop && !cool && items.Count > 0 && (braked != null || ctx.Analysis?.Cpu == OpTicX.Engine.Analysis.ThermalState.Hot);
            HeatText = !laptop ? null
                : braked != null ? string.Format(loc.Text(HeatOffersPlan ? "Power.Heat.Brake" : "Power.Heat.BrakeCool"), MainViewModel.Describe(braked))
                : HeatOffersPlan ? loc.Text("Power.Heat.Hot") : null;
            Raise(nameof(HeatText)); Raise(nameof(HasHeat)); Raise(nameof(HeatOffersPlan));
        }

        public string RecommendTitle => loc.Text("Power.Option." + option);
        public string RecommendSafety => loc.Text("Power.Safety." + option) + (option == PowerPlans.Ultra && analyzedLaptop ? " " + loc.Text("Power.Safety.ultraLaptop") : "");

        void BuildCompare()
        {
            var settings = items.Select(r => r.Info).ToList();
            var laptop = (ctx.System?.IsLaptop ?? false) || (analyzedHardware?.IsLaptop ?? false);
            var windows = PowerRecommendations.BuildWindows(settings).Targets.ToDictionary(t => t.Setting, t => t.Value);
            Compare = PowerRecommendations.Build(settings, notes, laptop).Targets.Select(t => new PowerCompareRow
            {
                Name = t.Setting.Name,
                Now = PowerSettingRowViewModel.ValueText(t.Setting, t.Setting.Ac),
                Windows = windows.TryGetValue(t.Setting, out var w) ? PowerSettingRowViewModel.ValueText(t.Setting, w) : "—",
                Opticx = PowerSettingRowViewModel.ValueText(t.Setting, t.Value),
                Why = loc.Text("Power.Why." + t.Reason),
                Differs = t.Setting.Ac != t.Value,
            }).ToList();
            Raise(nameof(WindowsActive)); Raise(nameof(OpticxActive)); Raise(nameof(Options)); BuildHeat();
        }

        public int RecommendCount => recommendPlan?.Changes.Count ?? 0;
        public string RecommendAnalysis { get => recommendAnalysis; private set => Set(ref recommendAnalysis, value); }
        public IReadOnlyList<string> RecommendChanges { get => recommendChanges; private set => Set(ref recommendChanges, value); }
        public IReadOnlyList<string> RecommendSkipped { get => recommendSkipped; private set => Set(ref recommendSkipped, value); }

        public string Search { get => search; set { if (Set(ref search, value ?? "")) { view.Refresh(); RaiseGroups(); } } }
        public bool ShowHidden { get => showHidden; set { if (Set(ref showHidden, value)) { view.Refresh(); RaiseGroups(); } } }
        public bool OnlyOpTicX { get => onlyOpTicX; set { if (Set(ref onlyOpTicX, value)) { view.Refresh(); RaiseGroups(); } } }

        bool Matches(object o)
        {
            var r = (PowerSettingRowViewModel)o;
            if (!showHidden && r.Hidden) return false;
            if (onlyOpTicX && !r.HasRecommendation) return false;
            return search.Length == 0
                || r.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || r.Description.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || (r.HasNote && r.NoteText.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        // Reads off the UI thread (through the runner), then rebuilds the rows here.
        async Task ReloadAsync(IEnumerable<string> extraErrors)
        {
            if (runner.IsBusy) return;
            ShowRecommendConfirm = false; // its plan was built from the values being replaced
            IReadOnlyList<PowerSettingInfo> list = null;
            IReadOnlyList<string> errs = null;
            try { await runner.RunAsync(() => { list = reader.ReadAll(out errs); }); }
            catch (Exception e) { ctx.Log?.Invoke("error | power read | " + e.Message); errs = new[] { e.Message }; }
            var all = new List<string>(errs ?? new string[0]);
            if (extraErrors != null) all.AddRange(extraErrors);
            items.Clear();
            var tuned = TunerViewModel.Tuned(ctx);
            foreach (var i in list ?? new PowerSettingInfo[0])
            {
                PowerNote n = null;
                if (notes != null) notes.TryGet(i.SettingGuid, out n);
                items.Add(new PowerSettingRowViewModel(i, n, ctx, runner, loc, () => { if (!showHidden) { view.Refresh(); RaiseGroups(); } }, tuned.TryGetValue(i.SettingGuid, out var best) ? best : (uint?)null));
            }
            Errors = all;
            BuildCompare();
            RaiseGroups(); Raise(nameof(PowerSourceText));
        }

        // First step of "Restaurar todo": count what would be reverted (it includes changes a profile made) and ask.
        async Task AskRestoreAllAsync()
        {
            if (runner.IsBusy) return;
            ShowRecommendConfirm = false;
            var count = 0;
            try { await runner.RunAsync(() => { count = SavedPowerKeys().Count(k => ChangeFor(k) != null); }); }
            catch (Exception e)
            {
                ctx.Log?.Invoke("error | power restore | " + e.Message);
                Errors = Errors.Concat(new[] { e.Message }).ToList();
                return;
            }
            NothingToRestore = count == 0;
            PendingRestoreCount = count;
        }

        IEnumerable<string> SavedPowerKeys() => PowerBackupKeys.Saved(ctx.Engine);

        IChange ChangeFor(string key) => PowerBackupKeys.ChangeFor(key, ctx.Commands, ctx.Registry);

        async Task RestoreAllAsync()
        {
            if (runner.IsBusy) return;
            var failures = new List<string>();
            try
            {
                await runner.RunAsync(() =>
                {
                    foreach (var key in SavedPowerKeys())
                    {
                        var change = ChangeFor(key);
                        if (change == null) continue;
                        try { ctx.Engine.RevertValue(change, "power-screen"); }
                        catch (Exception e) { failures.Add(key + ": " + e.Message); }
                    }
                });
            }
            catch (Exception e) { failures.Add(e.Message); }
            foreach (var f in failures) ctx.Log?.Invoke("error | power restore | " + f);
            await ReloadAsync(failures);
        }

        // Reads the current values again and the hardware (WMI), off the UI thread, then shows the plan without writing.
        async Task AnalyzeRecommendedAsync()
        {
            if (runner.IsBusy) return;
            PowerRecommendationPlan plan = null;
            HardwareInfo hw = null;
            var laptop = false;
            try
            {
                await runner.RunAsync(() =>
                {
                    try { hw = ctx.Hardware?.Read(); }
                    catch (Exception e) { ctx.Log?.Invoke("error | power hardware | " + e.Message); }
                    // Either source saying laptop is enough: the laptop values are the gentler ones.
                    laptop = (ctx.System?.IsLaptop ?? false) || (hw?.IsLaptop ?? false);
                    plan = BuildPlan(laptop);
                });
            }
            catch (Exception e)
            {
                ctx.Log?.Invoke("error | power recommended | " + e.Message);
                Errors = Errors.Concat(new[] { e.Message }).ToList();
                return;
            }
            if (plan == null) return; // the runner was busy and did not run
            recommendPlan = plan; analyzedHardware = hw; analyzedLaptop = laptop;
            BuildRecommendTexts();
            NothingToRecommend = plan.Changes.Count == 0 && OptionActive;
            Raise(nameof(RecommendTitle)); Raise(nameof(RecommendSafety));
            ShowRecommendConfirm = true;
            Raise(nameof(RecommendCount));
        }

        bool OptionActive => IsActive(option);

        PowerRecommendationPlan BuildPlan(bool laptop)
        {
            var settings = reader.ReadAll(out _);
            switch (option)
            {
                case "windows": return PowerRecommendations.BuildWindows(settings);
                case PowerPlans.Balance: return PowerPlans.BuildBalance(settings);
                case PowerPlans.Ultra: return PowerPlans.BuildUltra(settings, notes, laptop, PowerLimits.CpuHot(ctx.Analysis, laptop));
                default: return PowerRecommendations.Build(settings, notes, laptop);
            }
        }

        void BuildRecommendTexts()
        {
            if (recommendPlan == null) return;
            var parts = new List<string> { loc.Text(analyzedLaptop ? "Power.Laptop" : "Power.Desktop") };
            var hw = analyzedHardware;
            if (hw?.Cpu != null && !string.IsNullOrWhiteSpace(hw.Cpu.Name))
                parts.Add(hw.Cpu.Name.Trim() + (hw.Cpu.Cores > 0 ? " (" + hw.Cpu.Cores + " " + loc.Text("Power.Cores") + ", " + hw.Cpu.Threads + " " + loc.Text("Power.Threads") + ")" : ""));
            if (hw != null && hw.TotalRamBytes > 0) parts.Add(Math.Round(hw.TotalRamBytes / 1073741824.0) + " " + loc.Text("Power.RamGb"));
            if (hw != null) parts.AddRange(hw.Gpus.Where(g => !string.IsNullOrWhiteSpace(g.Name)).Select(g => g.Name.Trim()));
            parts.Add(PowerSourceText);
            RecommendAnalysis = string.Join(" · ", parts);
            RecommendChanges = recommendPlan.Changes
                .Select(c => c.Setting.Name + (c.Battery ? " (" + loc.Text("Power.OnBattery") + ")" : "") + ": " + PowerSettingRowViewModel.ValueText(c.Setting, c.Battery ? c.Setting.Dc : c.Setting.Ac) + " → " + PowerSettingRowViewModel.ValueText(c.Setting, c.Value))
                .ToList();
            RecommendSkipped = recommendPlan.Skipped
                .Select(k => k.Setting.Name + ": " + loc.Text(k.Reason == "laptop" ? "Power.SkipLaptop" : k.Reason == "hot" ? "Power.SkipHot" : "Power.SkipInvalid"))
                .Distinct().ToList();
        }

        // Writes plugged-in values (and battery ones where the plan has them), through the engine, so each original is saved and «Restaurar todo» reverts it.
        async Task ApplyRecommendedAsync()
        {
            var plan = recommendPlan;
            if (plan == null || runner.IsBusy) return;
            var failures = new List<string>();
            var scheme = SchemeOf(option);
            try
            {
                await runner.RunAsync(() =>
                {
                    // The plan first, then its values: the preview compared with the plan that was active, so read again.
                    ctx.Engine.SetValue(new PowerSchemeChange(new PowerSchemeSpec { Applied = scheme, Default = "balanced" }, ctx.Commands),
                        PowerSchemeChange.Own(scheme)?.Guid ?? PowerSchemeChange.BalancedGuid, "power-screen");
                    plan = BuildPlan(analyzedLaptop);
                    foreach (var c in plan.Changes)
                    {
                        var change = new PowerSettingChange(new PowerSettingSpec { Scheme = scheme, Subgroup = c.Setting.SubgroupGuid, Setting = c.Setting.SettingGuid, Mode = c.Battery ? "dc" : "ac" }, ctx.Commands);
                        try { ctx.Engine.SetValue(change, c.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), "power-screen"); }
                        catch (Exception e) { failures.Add(c.Setting.Name + ": " + e.Message); }
                    }
                });
            }
            catch (Exception e) { failures.Add(e.Message); }
            ctx.Log?.Invoke("power | " + scheme + " | " + (plan.Changes.Count - failures.Count) + " applied, " + failures.Count + " failed");
            foreach (var f in failures) ctx.Log?.Invoke("error | power recommended | " + f);
            recommendPlan = null;
            Raise(nameof(RecommendCount));
            await ReloadAsync(failures);
        }
    }
}
