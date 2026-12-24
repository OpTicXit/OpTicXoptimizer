using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tools;

namespace OpTicX.App.ViewModels
{
    /// <summary>One of the two cards above the list of services.</summary>
    public class ServicePresetCard
    {
        public string Glyph { get; set; }
        public string Title { get; set; }
        public string Text { get; set; }
        public string StateText { get; set; }
        public string CountText { get; set; }
        public string OffNames { get; set; }
        public string DotsName { get; set; }
        public string Usage { get; set; }
        public string ApplyText { get; set; }
        public string ApplyName { get; set; }
        public string UndoText { get; set; }
        public string UndoName { get; set; }
        public bool Active { get; set; }
        public bool CanApply { get; set; }
        public bool CanUndo { get; set; }
        public IReadOnlyList<bool> Dots { get; set; }
        public System.Windows.Input.ICommand Apply { get; set; }
        public System.Windows.Input.ICommand Undo { get; set; }
    }

    public class ServicesViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        IReadOnlyList<ServiceItem> items = new ServiceItem[0];
        HashSet<string> changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        readonly Action catalogChanged;
        ServicePlan basic = new ServicePlan(), advanced = new ServicePlan();
        bool undoBasic, undoAdvanced;

        public ServicesViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action catalogChanged = null)
            : base(Page.Services, "Optimize", loc, runner, confirm, "all", "running", "changed", "protected")
        {
            this.ctx = ctx; this.catalogChanged = catalogChanged;
            Refresh = new RelayCommand(_ => Load());
            Items.Add(this);
            PropertyChanged += (s, e) =>
            {
                if (e.PropertyName != nameof(Rows)) return;
                // The header stays in place, so the search box keeps the keyboard while typing.
                while (Items.Count > 1) Items.RemoveAt(Items.Count - 1);
                foreach (var r in Rows) Items.Add(r);
                Raise(nameof(Presets)); Raise(nameof(ProtectedText));
            };
        }

        /// <summary>What the page lists: this view model (cards and search), then the rows.</summary>
        public System.Collections.ObjectModel.ObservableCollection<object> Items { get; } = new System.Collections.ObjectModel.ObservableCollection<object>();
        public System.Windows.Input.ICommand Refresh { get; }
        public string ProtectedText => T("Services.Protected", items.Count(Protected));
        public IReadOnlyList<ServicePresetCard> Presets => new[] { Card("Basic", "\uEA18", false, basic, undoBasic, 4), Card("Advanced", "\uE945", true, advanced, undoAdvanced, 2) };

        ServicePresetCard Card(string id, string glyph, bool adv, ServicePlan plan, bool canUndo, int dots)
        {
            var title = T("Services.Preset." + id);
            // Advanced turns off everything Basic does: with both sets off, only one card is the one in use.
            var other = adv ? basic : advanced;
            var within = plan.Active && other.Active && (adv ? plan.Off.Count <= other.Off.Count : plan.Off.Count < other.Off.Count);
            return new ServicePresetCard
            {
                Glyph = glyph, Title = title, Text = T("Services.Preset." + id + ".Text"), Usage = T("Services.Preset." + id + ".Usage"),
                Active = plan.Active && !within, StateText = T(within ? "Services.Preset.Included" : plan.Active ? "Services.Preset.Active" : "Services.Preset.Inactive"),
                CountText = T(plan.Kept.Count > 0 ? "Services.Preset.CountKept" : "Services.Preset.Count", plan.Off.Count, plan.Kept.Count),
                OffNames = T("Services.Preset.Off") + "\n" + string.Join("\n", plan.Off.Select(s => s.DisplayName))
                    + (plan.Kept.Count == 0 ? "" : "\n\n" + T("Services.Preset.Kept") + "\n" + string.Join("\n", plan.Kept.Select(s => s.DisplayName))),
                Dots = Enumerable.Range(0, 5).Select(i => i < dots).ToList(), DotsName = T("Services.Functionality") + ": " + dots + "/5",
                CanApply = plan.Off.Count > 0 && !plan.Active, ApplyText = T("Services.Preset.Apply"), ApplyName = T("Services.Preset.Apply") + ": " + title,
                CanUndo = canUndo && !within, UndoText = T("Services.Undo"), UndoName = T("Services.Undo") + ": " + title,
                Apply = new RelayCommand(_ => ApplyPreset(title, plan)), Undo = new RelayCommand(_ => UndoPreset(title, adv)),
            };
        }

        void ApplyPreset(string title, ServicePlan plan)
        {
            var todo = plan.Off.Where(s => s.Start != "disabled").ToList();
            if (todo.Count == 0) return;
            var losses = todo.Select(s => ServiceRules.Note(s.Name, s.DisplayName)).Where(n => n != null).Select(n => "• " + Loc.Pick(n)).Distinct();
            if (!Ask(T("Services.Preset.Confirm", title, todo.Count) + "\n\n" + string.Join("\n", losses))) return;
            RunPreset(title, ActivityKind.Apply, () => ServicePresets.Apply(ctx, plan));
        }

        void UndoPreset(string title, bool adv) => RunPreset(title, ActivityKind.Revert, () => ServicePresets.Undo(ctx, adv));

        void RunPreset(string title, ActivityKind kind, Func<IReadOnlyList<string>> work)
        {
            IReadOnlyList<string> failed = null;
            Run(T("Tool.Working"), () =>
            {
                try { failed = work(); }
                finally { ctx.Activity?.Append(kind, title, failed?.Count == 0); Read(); }
            }, () =>
            {
                Message = failed.Count == 0 ? T("Services.Done") : T("Services.Preset.Failed", string.Join(", ", failed));
                catalogChanged?.Invoke();
            });
        }

        public override bool HasSearch => true;
        public override IReadOnlyList<ToolAction> Actions => new[] { Act("Tool.Refresh", Load) };

        protected override void Load() => Run(T("Tool.Loading"), Read);

        void Read()
        {
            items = ctx.Services?.List() ?? items;
            if (ctx.Registry != null)
            {
                var needs = ServiceNeeds.Detect(ctx.Registry, ctx.System?.IsLaptop ?? true);
                basic = ServicePresets.Plan(false, items, needs); advanced = ServicePresets.Plan(true, items, needs);
            }
            if (ctx.Engine != null) { undoBasic = ServicePresets.CanUndo(ctx, false); undoAdvanced = ServicePresets.CanUndo(ctx, true); }
            if (ctx.Engine != null) changed = new HashSet<string>(ctx.Engine.SavedKeys(Scope.Machine, "service:").Select(k => k.Substring(8)), StringComparer.OrdinalIgnoreCase);
        }

        static bool Protected(ServiceItem s) => s.Level == ServiceLevel.Vital || s.Level == ServiceLevel.Defender;

        protected override IEnumerable<ToolRow> Build()
        {
            foreach (var s in items)
            {
                if (Filter == "running" && !s.Running || Filter == "changed" && !changed.Contains(s.Name) || Filter == "protected" && !Protected(s) || !Matches(s.Name, s.DisplayName)) continue;
                var note = ServiceRules.Note(s.Name, s.DisplayName);
                var row = new ToolRow
                {
                    Id = s.Name, Title = s.DisplayName, Detail = string.IsNullOrEmpty(s.Description) ? s.Name : s.Description, Locked = Protected(s),
                    State = T(s.Running ? "Services.Running" : "Services.Stopped"), StateKind = s.Running ? ToolState.Good : ToolState.None,
                    Warning = s.Level == ServiceLevel.Delicate ? T("Services.IfOff", Loc.Pick(note)) : "",
                    Note = s.Level == ServiceLevel.Defender ? T("Services.Defender") : "",
                };
                if (!Protected(s))
                {
                    row.Options = ServiceSwitch.Starts.Select(x => new ToolOption { Id = x, Label = T("Services.Start." + x) }).ToList();
                    row.Option = row.Options.FirstOrDefault(o => o.Id == s.Start);
                    row.Picked = v => Change(s, v);
                    if (changed.Contains(s.Name)) row.Actions = new[] { Act("Services.Undo", () => Undo(s)) };
                }
                yield return row;
            }
        }

        void Change(ServiceItem s, string start)
        {
            var off = start == "disabled" || start == "manual" && s.Start != "disabled";
            var note = ServiceRules.Note(s.Name, s.DisplayName);
            // Turning something back up needs no warning.
            if (off && !Ask(T("Services.Confirm", s.DisplayName, T("Services.Start." + start)) + "\n\n" + (note == null ? T("Services.Unknown") : Loc.Pick(note)))) { Render(); return; }
            Run(T("Tool.Working"), () =>
            {
                var ok = false;
                try { ServiceSwitch.Set(ctx.Engine, ctx.Registry, ctx.Commands, s.Name, start); ok = true; }
                finally { ctx.Activity?.Append(ActivityKind.Apply, s.DisplayName, ok, start); Read(); }
            }, () => Message = T("Services.Done"));
        }

        void Undo(ServiceItem s) => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { ok = ServiceSwitch.Undo(ctx.Engine, ctx.Registry, ctx.Commands, s.Name); }
            finally { ctx.Activity?.Append(ActivityKind.Revert, s.DisplayName, ok); Read(); }
        }, () => Message = T("Services.Done"));
    }

    public class ProgramsViewModel : ToolPageViewModel
    {
        static readonly string[] Groups = { "boost", "browsers", "games", "chat", "tools", "hardware", "runtimes" };
        readonly CliContext ctx;
        readonly Action<string> openUrl;
        readonly HashSet<string> picked = new HashSet<string>();
        readonly Dictionary<string, string> results = new Dictionary<string, string>(); // "" = installed now
        HashSet<string> installed = new HashSet<string>();
        readonly Action<Page> go;
        readonly Action changed; // the catalog shows some of the same driver settings
        IReadOnlyList<DriverBoost> boosts = new DriverBoost[0];
        string mode = DriverBoost.Modes[0];

        // Installed tab: what Windows lists, the program being cleaned and the leftovers the user unticked.
        IReadOnlyList<InstalledApp> apps;
        readonly HashSet<string> noUninstaller = new HashSet<string>(), stillThere = new HashSet<string>();
        readonly HashSet<string> dropped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        InstalledApp cleaning;
        IReadOnlyList<Leftover> leftovers = new Leftover[0];

        public ProgramsViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action<string> openUrl, Action<Page> go = null, Action changed = null)
            : base(Page.Programs, "Optimize", loc, runner, confirm, ctx.Uninstaller != null ? new[] { "catalog", "installed" } : new string[0])
        {
            this.ctx = ctx; this.openUrl = openUrl; this.go = go; this.changed = changed;
            PropertyChanged += (s, e) =>
            {
                if (e.PropertyName != nameof(Filter)) return;
                Raise(nameof(Actions));
                if (Filter == "installed" && apps == null) WhenIdle(ReadApps);
            };
        }

        bool Available => ctx.Winget?.Available == true;
        bool OnInstalled => Filter == "installed";
        public override bool HasSearch => true;
        public override bool TabsOnTop => Filters.Count > 0;
        public override IReadOnlyList<ToolAction> Actions =>
            OnInstalled ? (cleaning != null ? new[] { Act("Programs.RemoveLeftovers", RemoveLeftovers, true), Act("Programs.Back", Back) } : new[] { Act("Tool.Refresh", ReadApps) })
            : Available ? new[] { Act("Programs.Install", Install, true), Act("Tool.Refresh", Load) } : new ToolAction[0];

        protected override void Load()
        {
            Run(T("Programs.Checking"), () =>
            {
                installed = Available ? ctx.Winget.Installed() : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in Items.Where(p => p.Link && IsThere(p.Id))) installed.Add(p.Id);
                boosts = DriverBoost.Ready(ctx);
            }, () => { if (!Available) Message = T("Programs.NoWinget"); });
        }

        IEnumerable<ProgramItem> Items => (ctx.Programs?.Items ?? new List<ProgramItem>()).Where(p => Fits(p.For));

        bool Fits(string what) => what == null || (what == "ryzen" ? RyzenState.Is(ctx.System?.CpuName) : what == "apo" ? IntelApoViewModel.Offers(ctx) : ctx.System?.GpuVendors?.Contains(what) == true);

        // What winget does not know is looked for where each one leaves its mark.
        bool IsThere(string id)
        {
            switch (id)
            {
                case "AMD.Software": return ctx.Radeon?.Available == true;
                case "AMD.RyzenMaster": return ctx.Registry != null && RyzenState.HasMaster(ctx.Registry);
                case "Intel.PerformancePackage": return Apo.DttReady;
                case "Intel.ApplicationOptimization": return Apo.AppId != null;
                default: return false;
            }
        }
        ApoState apo;
        ApoState Apo => apo ?? (apo = (ctx.Apo ?? new WindowsApoSource(ctx.Commands)).Read());

        static Page? SetupOf(string id)
        {
            switch (id)
            {
                case "Orbmu2k.nvidiaProfileInspector": return Page.NvidiaProfiles;
                case "AMD.Software": return Page.RadeonProfiles;
                case "AMD.RyzenMaster": return Page.Ryzen;
                case "Intel.PerformancePackage": case "Intel.ApplicationOptimization": return Page.IntelApo;
                case "Guru3D.Afterburner": return Page.Overclock;
                default: return null;
            }
        }

        // One row for every driver still as it came. The mode is the user's: the fastest one makes the picture worse.
        ToolRow BoostRow()
        {
            var row = new ToolRow
            {
                Id = "tune", Title = T("Programs.Tune"), Detail = string.Join(" · ", boosts.Select(b => b.Name)), Note = T("Programs.Tune." + mode),
                Options = DriverBoost.Modes.Select(m => new ToolOption { Id = m, Label = T("Nip.Mode." + m) }).ToList(), Actions = new[] { Act("Programs.Tune.Do", Tune, true) },
            };
            row.Option = row.Options.First(o => o.Id == mode);
            row.Picked = v => { mode = v; Render(); };
            return row;
        }

        void Tune()
        {
            var list = boosts;
            if (!Ask(TuneText(list))) return;
            var refused = 0;
            Run(T("Tool.Working"), () => refused = Boost(list), () => { Message = refused == 0 ? T("Programs.Tune.Done") : T("Programs.Tune.Some", refused); changed?.Invoke(); });
        }

        string TuneText(IEnumerable<DriverBoost> list) => T("Programs.Tune.Confirm", string.Join("\n", list.Select(b => "• " + b.Name + ": " + T("Nip.Mode." + mode)))) + "\n\n" + T("Programs.Tune." + mode);

        int Boost(IReadOnlyList<DriverBoost> list)
        {
            var refused = 0;
            try
            {
                foreach (var b in list)
                {
                    var ok = false;
                    try { refused += b.Apply(mode).Count; ok = true; }
                    finally { ctx.Activity?.Append(ActivityKind.Apply, b.Name, ok, mode); }
                }
            }
            finally { boosts = DriverBoost.Ready(ctx); }
            return refused;
        }

        protected override IEnumerable<ToolRow> Build()
        {
            if (OnInstalled) { foreach (var r in BuildInstalled()) yield return r; yield break; }
            foreach (var g in Groups)
            {
                var rows = Items.Where(p => p.Group == g && Matches(p.Name, p.Publisher, Loc.Pick(p.What))).ToList();
                if (rows.Count == 0) continue;
                yield return new ToolRow { IsHeader = true, Title = T("Programs.Group." + g) };
                if (g == "boost" && boosts.Count > 0) yield return BoostRow();
                foreach (var p in rows)
                {
                    var has = installed.Contains(p.Id);
                    results.TryGetValue(p.Id, out var r);
                    yield return new ToolRow
                    {
                        Id = p.Id, Title = p.Name, Detail = p.Link ? p.Publisher : p.Publisher + " · " + p.Id, Note = Loc.Pick(p.What), HasCheck = Available && !has && !p.Link, IsChecked = picked.Contains(p.Id) && !has,
                        State = has ? T("Programs.Installed") : string.IsNullOrEmpty(r) ? "" : T("Programs.Error"), StateKind = has ? ToolState.Good : ToolState.Bad,
                        Warning = string.IsNullOrEmpty(r) ? "" : r == "hash" ? T("Programs.Hash") : T("Programs.Code", r),
                        CheckedChanged = x => { if (x.IsChecked) picked.Add(p.Id); else picked.Remove(p.Id); },
                        Actions = has && go != null && SetupOf(p.Id) is Page setup ? new[] { Act("Programs.Setup", () => go(setup)), Act("Programs.Page", () => openUrl(p.Url)) }
                            : new[] { Act(p.Link && !has ? "Apo.OpenDownload" : "Programs.Page", () => openUrl(p.Url)) },
                    };
                }
            }
        }

        void Install()
        {
            var list = Items.Where(p => !p.Link && picked.Contains(p.Id) && !installed.Contains(p.Id)).ToList();
            if (list.Count == 0) { Message = T("Programs.None"); return; }
            // A driver tool comes with its improvements, in the same question.
            var after = boosts.Where(b => list.Any(p => p.For == b.Vendor)).ToList();
            if (!Ask(T("Programs.Confirm", string.Join("\n", list.Select(p => "• " + p.Name + " — " + p.Publisher))) + (after.Count > 0 ? "\n\n" + TuneText(after) : ""))) return;
            int failed = 0, refused = 0;
            Run(T("Programs.Installing", string.Join(", ", list.Select(p => p.Name))), () =>
            {
                foreach (var p in list)
                {
                    string err;
                    try { err = ctx.Winget.Install(p.Id); } catch (Exception e) { err = e.Message; }
                    results[p.Id] = err ?? "";
                    if (err == null) { installed.Add(p.Id); picked.Remove(p.Id); } else failed++;
                    ctx.Log?.Invoke((err == null ? "program | " : "error | ") + p.Id + " | " + (err ?? "ok"));
                    ctx.Activity?.Append(ActivityKind.Apply, p.Name, err == null, err);
                }
                if (after.Count > 0) refused = Boost(after.Where(b => list.Any(p => p.For == b.Vendor && installed.Contains(p.Id))).ToList());
            }, () =>
            {
                Message = failed > 0 ? T("Programs.SomeFailed", failed) : refused > 0 ? T("Programs.Tune.Some", refused) : after.Count > 0 ? T("Programs.Tune.Done") : T("Programs.Done");
                if (after.Count > 0) changed?.Invoke();
            });
        }
        void ReadApps() => Run(T("Programs.Reading"), () =>
        {
            apps = ctx.Uninstaller.List();
            noUninstaller.Clear();
            foreach (var a in apps) if (!a.Store && a.Guard == null && ctx.Uninstaller.Command(a) == null) noUninstaller.Add(a.Id);
        });

        IEnumerable<ToolRow> BuildInstalled()
        {
            if (cleaning != null)
            {
                yield return new ToolRow { IsHeader = true, Title = T("Programs.LeftoversOf", cleaning.Name) };
                if (leftovers.Count == 0) yield return new ToolRow { Id = "none", Title = T("Programs.NoLeftovers") };
                foreach (var l in leftovers)
                    yield return new ToolRow
                    {
                        Id = l.Path, Title = l.Shown, Detail = T("Programs.Kind." + l.Kind), HasCheck = true, IsChecked = !dropped.Contains(l.Path),
                        CheckedChanged = x => { if (x.IsChecked) dropped.Remove(l.Path); else dropped.Add(l.Path); },
                    };
                yield break;
            }
            if (apps == null) yield break;
            var shown = apps.Where(a => Matches(a.Name, a.Publisher)).ToList();
            yield return new ToolRow { IsHeader = true, Title = T("Programs.InstalledCount", shown.Count) };
            foreach (var a in shown)
            {
                var details = new[] { a.Publisher, a.Version, a.Bytes > 0 ? (a.Bytes / 1048576.0).ToString(a.Bytes < 10485760 ? "0.0" : "0", CultureInfo.CurrentCulture) + " MB" : null, a.Date?.ToString("d", CultureInfo.CurrentCulture) };
                var acts = new List<ToolAction>();
                if (a.Guard == null)
                {
                    if (!noUninstaller.Contains(a.Id)) acts.Add(Act("Programs.Uninstall", () => Uninstall(a)));
                    if (stillThere.Contains(a.Id)) acts.Add(Act("Programs.FindLeftovers", () => Find(a, false)));
                    if (!a.Store) acts.Add(Act("Programs.Force", () => Find(a, true)));
                }
                yield return new ToolRow
                {
                    Id = a.Id, Title = a.Name, Detail = string.Join(" · ", details.Where(d => !string.IsNullOrEmpty(d))), Locked = a.Guard != null,
                    Note = a.Store ? T("Programs.StoreApp") : "",
                    Warning = a.Guard != null ? T(a.Guard) : stillThere.Contains(a.Id) ? T("Programs.StillThere") : noUninstaller.Contains(a.Id) ? T("Programs.NoUninstaller") : "",
                    Actions = acts,
                };
            }
        }

        void Uninstall(InstalledApp a)
        {
            if (!Ask(T("Programs.UninstallConfirm", a.Name))) return;
            string err = null; var still = false;
            Run(T("Programs.Uninstalling", a.Name), () =>
            {
                try { err = ctx.Uninstaller.RunUninstaller(a); still = ctx.Uninstaller.StillListed(a); }
                finally { ctx.Log?.Invoke((err == null ? "uninstall | " : "error | ") + a.Name + " | " + (err ?? "ok")); ctx.Activity?.Append(ActivityKind.Revert, a.Name, err == null && !still, err); }
                if (!still) Scan(a);
            }, () =>
            {
                if (still) { stillThere.Add(a.Id); Message = T("Programs.StillThere"); return; }
                stillThere.Remove(a.Id); Shown(a);
            });
        }

        // Without the uninstaller (none, broken, or it did not finish): only the leftovers, which then include its entry in Windows' list.
        void Find(InstalledApp a, bool force)
        {
            if (force && !Ask(T("Programs.ForceConfirm", a.Name))) return;
            var still = false;
            Run(T("Programs.Searching"), () =>
            {
                still = ctx.Uninstaller.StillListed(a);
                if (!still || force) Scan(a);
            }, () =>
            {
                if (still && !force) { Message = T("Programs.StillThere"); return; }
                Shown(a);
            });
        }

        void Scan(InstalledApp a) { leftovers = ctx.Uninstaller.Leftovers(a); cleaning = a; dropped.Clear(); }

        void Shown(InstalledApp a)
        {
            Raise(nameof(Actions));
            Message = leftovers.Count == 0 ? T("Programs.Clean", a.Name) : T("Programs.Found", leftovers.Count);
        }

        void Back() { cleaning = null; leftovers = new Leftover[0]; Raise(nameof(Actions)); Message = ""; Render(); }

        void RemoveLeftovers()
        {
            var a = cleaning;
            var chosen = leftovers.Where(l => !dropped.Contains(l.Path)).ToList();
            if (chosen.Count == 0) { Back(); return; }
            var list = string.Join("\n", chosen.Take(12).Select(l => "• " + l.Shown)) + (chosen.Count > 12 ? "\n" + T("Programs.More", chosen.Count - 12) : "");
            if (!Ask(T("Programs.RemoveConfirm", a.Name, list))) return;
            RemoveResult res = null;
            Run(T("Programs.Removing"), () =>
            {
                try { res = ctx.Uninstaller.Remove(a, chosen, DateTime.Now); }
                finally
                {
                    ctx.Log?.Invoke((res?.Failed.Count == 0 ? "leftovers | " : "error | ") + a.Name + " | " + (res == null ? "failed" : res.Removed + " removed, " + res.AtRestart + " at restart, " + res.Failed.Count + " failed, copy " + res.Backup));
                    ctx.Activity?.Append(ActivityKind.Revert, a.Name, res?.Failed.Count == 0, res == null ? null : string.Join(", ", res.Failed));
                }
                apps = ctx.Uninstaller.List();
                stillThere.Remove(a.Id);
            }, () =>
            {
                cleaning = null; leftovers = new Leftover[0]; Raise(nameof(Actions));
                var copy = res.Backup == null ? "" : " " + T("Programs.Copy", res.Backup);
                Message = (res.Failed.Count == 0 ? T("Programs.Removed", res.Removed) : T("Programs.RemovedSome", res.Removed, res.Failed.Count, string.Join(", ", res.Failed.Take(3)))) + (res.AtRestart > 0 ? " " + T("Programs.AtRestart", res.AtRestart) : "") + copy;
            });
        }
    }

    public class CleanupViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly IReadOnlyList<CleanArea> areas;
        readonly HashSet<string> picked;
        readonly Dictionary<string, CleanResult> found = new Dictionary<string, CleanResult>();
        readonly Dictionary<string, string> blocked = new Dictionary<string, string>();

        public CleanupViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm) : base(Page.Cleanup, "System", loc, runner, confirm)
        {
            this.ctx = ctx; areas = ctx.CleanAreas ?? new CleanArea[0];
            picked = new HashSet<string>(areas.Where(a => a.OnByDefault).Select(a => a.Id));
        }

        public override IReadOnlyList<ToolAction> Actions => new[] { Act("Clean.Run", Clean, true), Act("Clean.Scan", Load) };
        protected override void Load() => Run(T("Clean.Scanning"), Scan, ShowTotal);
        void ShowTotal() => Message = T("Clean.Found", HomeToolsViewModel.Size(Chosen().Sum(a => found[a.Id].Bytes)));

        void Scan()
        {
            foreach (var a in areas)
            {
                blocked[a.Id] = a.Blocked();
                try { found[a.Id] = blocked[a.Id] == null ? a.Scan() : new CleanResult(); }
                catch (Exception e) { found[a.Id] = new CleanResult(); ctx.Log?.Invoke("error | clean | scan " + a.Id + " | " + e.Message); }
            }
            ReadSize();
        }

        // ---- Windows itself, smaller: its two own tools, each with its button
        bool? compacted; bool roomToUndo, restartPending;
        void ReadSize()
        {
            if (ctx.WindowsSize == null) return;
            compacted = ctx.WindowsSize.Compacted(); roomToUndo = ctx.WindowsSize.RoomForUndo();
            restartPending = ctx.Registry != null && PendingRestart.Any(ctx.Registry);
        }

        IEnumerable<ToolRow> SizeRows()
        {
            if (ctx.WindowsSize == null || found.Count == 0) yield break;
            yield return new ToolRow { IsHeader = true, Title = T("Size.Title") };
            var undo = compacted == true;
            yield return new ToolRow
            {
                Id = "compact", Title = T("Size.compact"), Note = T("Size.compact.Note"), State = compacted == null ? "" : T(undo ? "Size.On" : "Size.Off"), StateKind = undo ? ToolState.Good : ToolState.None,
                Warning = undo && !roomToUndo ? T("Size.NoRoom") : "",
                Actions = undo && !roomToUndo ? new ToolAction[0] : new[] { Act(undo ? "Size.Undo" : "Size.Compact", () => Resize(undo ? "Size.UndoAsk" : "Size.CompactAsk", undo ? "Size.Undo" : "Size.compact", s => s.Compact(!undo))) },
            };
            yield return new ToolRow
            {
                Id = "store", Title = T("Size.store"), Note = T("Size.store.Note"), Warning = restartPending ? T("Clean.Blocked.Restart") : "",
                Actions = restartPending ? new ToolAction[0] : new[] { Act("Size.Clean", () => Resize("Size.StoreAsk", "Size.store", s => s.CleanStore())) },
            };
            yield return new ToolRow { IsHeader = true, Title = T("Size.Files") };
        }

        void Resize(string ask, string name, Func<WindowsSize, SizeResult> work)
        {
            if (!Ask(T(ask))) return;
            SizeResult r = null;
            Run(T("Size.Working"), () =>
            {
                r = work(ctx.WindowsSize);
                ctx.Log?.Invoke((r.Error == null ? "size | " : "error | size | ") + name + " | " + (r.Error ?? r.Freed + " bytes"));
                ctx.Activity?.Append(ActivityKind.Apply, T(name), r.Error == null, r.Error);
                Scan();
            }, () => Message = r.Error != null ? T("Size.Failed", r.Error) : r.Freed > 0 ? T("Size.Freed", HomeToolsViewModel.Size(r.Freed)) : T("Size.Done"));
        }

        // Only what was scanned and shown can be deleted.
        List<CleanArea> Chosen() => areas.Where(a => picked.Contains(a.Id) && found.TryGetValue(a.Id, out var f) && f.Files > 0 && blocked[a.Id] == null).ToList();

        protected override IEnumerable<ToolRow> Build() => SizeRows().Concat(areas.Select(a =>
        {
            found.TryGetValue(a.Id, out var f); blocked.TryGetValue(a.Id, out var why);
            return new ToolRow
            {
                Id = a.Id, Title = T("Clean." + a.Id), Note = T("Clean." + a.Id + ".Note"), HasCheck = why == null, IsChecked = why == null && picked.Contains(a.Id),
                CheckedChanged = r => { if (r.IsChecked) picked.Add(a.Id); else picked.Remove(a.Id); if (found.Count > 0) ShowTotal(); },
                Warning = why == null ? "" : T(why), State = f == null || why != null ? "" : HomeToolsViewModel.Size(f.Bytes), Detail = f == null || why != null ? "" : T("Clean.Files", f.Files),
            };
        }));

        void Clean()
        {
            var list = Chosen();
            if (list.Count == 0) { Message = T("Clean.Nothing"); return; }
            if (!Ask(T("Clean.Confirm", HomeToolsViewModel.Size(list.Sum(a => found[a.Id].Bytes)), string.Join("\n", list.Select(a => "• " + T("Clean." + a.Id)))))) return;
            long bytes = 0; var skipped = 0; var failed = 0;
            Run(T("Clean.Cleaning"), () =>
            {
                foreach (var a in list)
                    try { var r = a.Clean(); bytes += r.Bytes; skipped += r.Skipped; ctx.Log?.Invoke("clean | " + a.Id + " | " + r.Files + " files, " + r.Bytes + " bytes, " + r.Skipped + " in use"); }
                    catch (Exception e) { failed++; ctx.Log?.Invoke("error | clean | " + a.Id + " | " + e.Message); }
                Scan();
            }, () => Message = T("Clean.Done", HomeToolsViewModel.Size(bytes), skipped) + (failed == 0 ? "" : " " + T("Clean.SomeFailed", failed)));
        }
    }

    /// <summary>Which graphics card each game opens on: the same list as Settings, Display, Graphics.</summary>
    public class GameGpuViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly Func<string> pick;
        IReadOnlyList<KeyValuePair<string, string>> games = new KeyValuePair<string, string>[0];

        public GameGpuViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string> pick)
            : base(Page.GameGpu, "Optimize", loc, runner, null) { this.ctx = ctx; this.pick = pick; }

        public override IReadOnlyList<ToolAction> Actions => new[] { Act("GameGpu.Add", Add, true), Act("Tool.Refresh", Load) };
        protected override void Load() => Run(T("Tool.Loading"), Read);
        void Read() => games = GameGpu.List(ctx.Registry);

        protected override IEnumerable<ToolRow> Build()
        {
            // Known by brand: two cards of the same brand look like one here, so this informs and blocks nothing.
            if (ctx.System?.GpuVendors != null && ctx.System.GpuVendors.Distinct().Count() < 2) yield return new ToolRow { Id = "one", Title = T("GameGpu.One"), Note = T("GameGpu.One.Note") };
            if (games.Count == 0) yield return new ToolRow { Id = "none", Title = T("GameGpu.None"), Note = T("GameGpu.None.Note") };
            foreach (var g in games)
            {
                var row = new ToolRow { Id = g.Key, Title = Path.GetFileNameWithoutExtension(g.Key), Detail = g.Key, Warning = File.Exists(g.Key) ? "" : T("GameGpu.Missing") };
                row.Options = GameGpu.Choices.Select(c => new ToolOption { Id = c, Label = T("GameGpu.Choice." + c) }).ToList();
                row.Option = row.Options.FirstOrDefault(o => o.Id == g.Value);
                row.Picked = v => Set(g.Key, v);
                row.Actions = new[] { Act("GameGpu.Remove", () => Set(g.Key, Values.Absent)) };
                yield return row;
            }
        }

        void Add()
        {
            var exe = pick?.Invoke();
            if (exe != null) Set(exe, "2");
        }

        // Absent takes the game off the list: Windows decides again.
        void Set(string exe, string value) => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { ctx.Engine.SetValue(GameGpu.Change(exe, ctx.Registry), value, "game-gpu"); ok = true; }
            finally { ctx.Activity?.Append(value == Values.Absent ? ActivityKind.Revert : ActivityKind.Apply, Path.GetFileName(exe), ok, value); Read(); }
        }, () => Message = T("GameGpu.Done"));
    }

    /// <summary>Extension: per-game Frame Latency. Sets Windows' per-exe presentation flags (flip-model windowed optimizations and variable refresh); it never enters the game, so it is undoable and anti-cheat safe. Off by default: only the games the user adds are touched.</summary>
    public class GameLatencyViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly Func<string> pick;
        IReadOnlyList<KeyValuePair<string, string>> games = new KeyValuePair<string, string>[0];

        public GameLatencyViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string> pick)
            : base(Page.GameLatency, "Extensions", loc, runner, null) { this.ctx = ctx; this.pick = pick; }

        public override IReadOnlyList<ToolAction> Actions => new[] { Act("GameLatency.Add", Add, true), Act("Tool.Refresh", Load) };
        protected override void Load() => Run(T("Tool.Loading"), Read);
        void Read() => games = GameLatency.List(ctx.Registry);

        protected override IEnumerable<ToolRow> Build()
        {
            yield return new ToolRow { Id = "about", Title = T("GameLatency.About"), Note = T("GameLatency.About.Note") };
            if (games.Count == 0) yield return new ToolRow { Id = "none", Title = T("GameLatency.None"), Note = T("GameLatency.None.Note") };
            foreach (var g in games)
            {
                var row = new ToolRow { Id = g.Key, Title = Path.GetFileNameWithoutExtension(g.Key), Detail = g.Key, Warning = File.Exists(g.Key) ? "" : T("GameLatency.Missing") };
                row.Options = GameLatency.Choices.Select(c => new ToolOption { Id = c, Label = T("GameLatency.Choice." + c) }).ToList();
                row.Option = row.Options.FirstOrDefault(o => o.Id == g.Value);
                row.Picked = v => Set(g.Key, v);
                row.Actions = new[] { Act("GameLatency.Remove", () => Set(g.Key, "off")) };
                yield return row;
            }
        }

        void Add()
        {
            var exe = pick?.Invoke();
            if (exe != null) Set(exe, "both");
        }

        // "off" removes both flags (the game leaves the list); "flip"/"both" set them. The VRR flag is what "both" adds.
        void Set(string exe, string value) => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try
            {
                ctx.Engine.SetValue(GameLatency.Change(exe, GameLatency.Flip, ctx.Registry), value == "off" ? Values.Absent : "1", "game-latency");
                ctx.Engine.SetValue(GameLatency.Change(exe, GameLatency.Vrr, ctx.Registry), value == "both" ? "1" : Values.Absent, "game-latency");
                ok = true;
            }
            finally { ctx.Activity?.Append(value == "off" ? ActivityKind.Revert : ActivityKind.Apply, Path.GetFileName(exe), ok, value); Read(); }
        }, () => Message = T("GameLatency.Done"));
    }

    /// <summary>Extension: the graphics card's power limit, through the NVIDIA or AMD driver. A percentage inside the range the card reports, reversible to the factory value. It never raises the temperature limit and never touches firmware.</summary>
    public class GpuTuningViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        OpTicX.Engine.SystemAccess.GpuPowerRange range;

        public GpuTuningViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm)
            : base(Page.GpuTuning, "Extensions", loc, runner, confirm) { this.ctx = ctx; }

        OpTicX.Engine.Hardware.GpuTuningStore Store => ctx.GpuPower;

        public override IReadOnlyList<ToolAction> Actions
        {
            get
            {
                var l = new List<ToolAction> { Act("Tool.Refresh", Load) };
                if (range != null && Store?.Applied != null) l.Insert(0, Act("GpuTuning.Reset", Reset));
                return l;
            }
        }

        protected override void Load() => Run(T("Tool.Loading"), () =>
        {
            range = null;
            if (Store?.Available == true) range = Store.Read();
        }, () => Raise(nameof(Actions)));

        protected override IEnumerable<ToolRow> Build()
        {
            yield return new ToolRow { Id = "about", Title = T("GpuTuning.About"), Note = T("GpuTuning.About.Note") };
            if (range == null) { yield return new ToolRow { Id = "none", Title = T("GpuTuning.None"), Note = T("GpuTuning.None.Note") }; yield break; }
            var applied = Store.Applied;
            var row = new ToolRow
            {
                Id = "card", Title = string.IsNullOrWhiteSpace(range.Name) ? "GPU" : range.Name,
                Note = T("GpuTuning.Range", range.Min, range.Max, range.Default),
                State = applied == null ? "" : T(Store.Changed ? "GpuTuning.Changed" : "GpuTuning.Now", range.Current),
                StateKind = applied == null ? ToolState.None : Store.Changed ? ToolState.Warn : ToolState.Good,
            };
            row.Options = OpTicX.Engine.SystemAccess.GpuPower.Choices(range, 5)
                .Select(v => new ToolOption { Id = v.ToString(System.Globalization.CultureInfo.InvariantCulture), Label = v == range.Default ? T("GpuTuning.Factory", v) : v + "%" }).ToList();
            row.Option = row.Options.FirstOrDefault(o => o.Id == range.Current.ToString(System.Globalization.CultureInfo.InvariantCulture));
            row.Picked = v => Set(int.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
            yield return row;
        }

        // Asked first: the write has not been tried on a real card yet.
        void Set(int percent) { if (!Confirm(T("GpuTuning.Confirm", percent))) Render(); else Write(percent); }

        void Write(int percent) => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { Store.Apply(percent); ok = true; }
            finally { ctx.Activity?.Append(ActivityKind.Apply, "gpu-power", ok, percent + "%"); range = Store.Available ? Store.Read() : null; }
        }, () => { Message = T("GpuTuning.Done"); Raise(nameof(Actions)); });

        void Reset() => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { Store.Undo(); ok = true; }
            finally { ctx.Activity?.Append(ActivityKind.Revert, "gpu-power", ok); range = Store.Available ? Store.Read() : null; }
        }, () => { Message = T("GpuTuning.Reset.Done"); Raise(nameof(Actions)); });
    }

    /// <summary>Measures a game before and after a change and says whether it helped. Reads the frames Windows already announces; nothing goes into the game.</summary>
    public class FpsViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        FrameTest test = new FrameTest();
        int hz; // refresh of the fastest screen, 0 = unknown

        public FpsViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm)
            : base(Page.Fps, "Optimize", loc, runner, confirm) { this.ctx = ctx; }

        public override IReadOnlyList<ToolAction> Actions
        {
            get
            {
                var list = new List<ToolAction>();
                if (ctx.Frames == null) return list;
                var before = test.Before.Count < FrameTest.WantedRuns && test.After.Count == 0;
                list.Add(Act("Fps.Before", () => Measure(false), before));
                if (test.Before.Count > 0) { list.Add(Act("Fps.After", () => Measure(true), !before)); list.Add(Act("Fps.Reset", Reset)); }
                return list;
            }
        }

        protected override void Load()
        {
            test = ctx.Frames?.Load() ?? test;
            try { hz = ctx.Displays?.List().Select(d => d.Hz).DefaultIfEmpty(0).Max() ?? 0; } catch (Exception) { hz = 0; }
            Raise(nameof(Actions)); Render();
        }

        void Measure(bool after)
        {
            var problem = FrameProblem.None;
            Run(T("Fps.GoToGame", FrameMeter.CountdownSeconds), () => problem = ctx.Frames.Measure(test, after, () => Message = T("Fps.Measuring", FrameMeter.RunSeconds)), () =>
            {
                Message = problem == FrameProblem.None ? T("Fps.Done") : T("Fps.Problem." + problem, test.Game);
                Raise(nameof(Actions));
            });
        }

        void Reset()
        {
            if (!Ask(T("Fps.Reset.Confirm", test.Game))) return;
            Change(new FrameTest());
        }

        void Change(FrameTest next) => Run(T("Tool.Working"), () => { ctx.Frames.Save(next); test = next; }, () => Raise(nameof(Actions)));

        void Remove(FrameRun run)
        {
            var next = new FrameTest { Game = test.Game };
            next.Before.AddRange(test.Before.Where(r => r != run));
            next.After.AddRange(test.After.Where(r => r != run));
            Change(next);
        }

        static string N(double v) => v.ToString("0.0", CultureInfo.CurrentCulture);

        protected override IEnumerable<ToolRow> Build()
        {
            if (test.Before.Count + test.After.Count == 0)
            {
                foreach (var i in new[] { 1, 2, 3 }) yield return new ToolRow { Id = "how" + i, Title = T("Fps.How." + i), Note = T("Fps.How." + i + ".Note") };
                yield break;
            }
            var v = test.Verdict;
            yield return new ToolRow
            {
                Id = "verdict", Title = test.Game, State = T("Fps.Verdict." + v), StateKind = v == FrameVerdict.Better ? ToolState.Good : v == FrameVerdict.Worse ? ToolState.Bad : v == FrameVerdict.Mixed ? ToolState.Warn : ToolState.None,
                Note = T("Fps.Verdict." + v + ".Note"), Warning = v == FrameVerdict.Pending || test.Enough ? "" : T("Fps.Few", FrameTest.WantedRuns),
            };
            if (v != FrameVerdict.Pending)
            {
                yield return Compare("Fps.Average", r => r.Fps, true);
                yield return Compare("Fps.Low", r => r.Low, true);
                yield return Compare("Fps.Jitter", r => r.Jitter, false);
                // Runs saved before 0.9.8 have no 0.1 % low or percentiles.
                if (test.Before.Concat(test.After).All(r => r.P99 > 0))
                {
                    yield return Compare("Fps.Low01", r => r.Low01, false);
                    yield return Compare("Fps.P99", r => r.P99, false);
                }
            }
            var last = test.After.LastOrDefault() ?? test.Before.LastOrDefault();
            if (last != null && hz > 0)
            {
                // What counts is holding the screen's refresh in the worst moments, not the average.
                var how = last.Low >= hz ? "Steady" : last.Fps >= hz ? "Dips" : "Below";
                yield return new ToolRow { Id = "hz", Title = T("Fps.Hz", hz), Note = T("Fps.Hz." + how, hz), State = T("Fps.Hz.State." + how), StateKind = how == "Steady" ? ToolState.Good : how == "Dips" ? ToolState.Warn : ToolState.None };
            }
            foreach (var side in new[] { new { Key = "Fps.Runs.Before", Runs = test.Before }, new { Key = "Fps.Runs.After", Runs = test.After } })
            {
                if (side.Runs.Count == 0) continue;
                yield return new ToolRow { IsHeader = true, Title = T(side.Key) };
                for (var i = 0; i < side.Runs.Count; i++)
                {
                    var run = side.Runs[i];
                    yield return new ToolRow { Id = side.Key + i, Title = T("Fps.Run", i + 1, N(run.Fps)), Note = T("Fps.Run.Note", N(run.Low), N(run.Jitter)) + (run.P99 > 0 ? " " + T("Fps.Run.More", N(run.Low01), N(run.FrameMs), N(run.P95), N(run.P99)) : ""), Detail = run.At.ToString("g", CultureInfo.CurrentCulture), Actions = new[] { Act("Fps.Remove", () => Remove(run)) } };
                }
            }
        }

        // The jitter only informs: the verdict comes from the other two.
        ToolRow Compare(string key, Func<FrameRun, double> what, bool judged)
        {
            double change = test.Change(what), margin = test.Margin(what);
            var known = !double.IsNaN(change) && !double.IsInfinity(change);
            return new ToolRow
            {
                Id = key, Title = T(key), Note = T(key + ".Note"), State = known ? change.ToString("+0.0;-0.0;0.0", CultureInfo.CurrentCulture) + " %" : "",
                StateKind = !judged || Math.Abs(change) < margin ? ToolState.None : change > 0 ? ToolState.Good : ToolState.Bad,
                Detail = T("Fps.FromTo", N(FrameTest.Median(test.Before.Select(what))), N(FrameTest.Median(test.After.Select(what)))) + (judged ? " " + T("Fps.Margin", N(margin)) : ""),
            };
        }
    }

    /// <summary>For people who record or stream while they play: where OBS lost frames, from its own logs, and which OpTicX options matter there.</summary>
    public class StreamingViewModel : ToolPageViewModel
    {
        // Options that leave less for the programs behind the game, and options that help them.
        static readonly string[] Against = { "win32-priority", "system-responsiveness", "discord-low-priority" }, For = { "audio-ducking-off", "gamedvr-off", "delivery-optimization-off" };

        readonly CliContext ctx;
        readonly Action catalogChanged;
        IReadOnlyList<ObsSession> sessions = new ObsSession[0];
        Dictionary<string, TweakState> states = new Dictionary<string, TweakState>();
        IReadOnlyList<KeyValuePair<string, bool>> liveChanges = new KeyValuePair<string, bool>[0];
        IReadOnlyList<ObsOption> obs = new ObsOption[0];
        bool admin, adminSaved, live, liveStream, obsSeen, obsAdvanced;
        string obsProfile;
        readonly Action<string> toast;
        readonly System.Windows.Threading.DispatcherTimer watch = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };

        public StreamingViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action catalogChanged, Action<string> toast = null)
            : base(Page.Streaming, "Optimize", loc, runner, confirm)
        {
            this.ctx = ctx; this.catalogChanged = catalogChanged; this.toast = toast;
            watch.Tick += (s, e) => Watch();
        }

        public override IReadOnlyList<ToolAction> Actions => ctx.Live == null ? new[] { Act("Tool.Refresh", Load) }
            : live ? new[] { Act("Live.End", () => EndLive(false), true), Act("Tool.Refresh", Load) }
            : new[] { Act("Live.Stream", () => StartLive(true), true), Act("Live.Record", () => StartLive(false)), Act("Tool.Refresh", Load) };

        void StartLive(bool stream)
        {
            IReadOnlyList<string> failed = null;
            Work(true, "live mode", () => failed = ctx.Live.Start(stream), () => failed.Count == 0 ? T("Live.Started") : T("Live.Failed", Names(failed)));
            obsSeen = false; watch.Start();
        }

        void EndLive(bool obsClosed)
        {
            IReadOnlyList<string> failed = null;
            Work(false, "live mode", () => failed = ctx.Live.End(), () =>
            {
                if (failed.Count > 0) return T("Live.Failed", Names(failed));
                if (obsClosed) toast?.Invoke("Live.Ended");
                return T("Live.Ended");
            });
        }

        /// <summary>Every 5 seconds during live mode: it ends when OBS closes, but not before OBS was opened once.</summary>
        public void Watch()
        {
            if (!IsIdle) return;
            if (!ctx.Live.Active) { watch.Stop(); Load(); return; } // "Revert all" ended it
            if (ctx.ObsRunning?.Invoke() == true) { obsSeen = true; return; }
            if (!obsSeen) return;
            watch.Stop(); EndLive(true);
        }

        string Names(IEnumerable<string> ids) => string.Join(", ", ids.Select(i => Tweak(i) is var t && t != null ? Loc.Pick(t.Name) : i));

        ToolRow LiveRow()
        {
            string on = Names(liveChanges.Where(c => c.Value).Select(c => c.Key)), off = Names(liveChanges.Where(c => !c.Value).Select(c => c.Key));
            return new ToolRow
            {
                Id = "live", Title = T(!live ? "Live.Title" : liveStream ? "Live.Title.Stream" : "Live.Title.Record"), State = live ? T("Live.On") : "", StateKind = live ? ToolState.Good : ToolState.None,
                Note = T(live ? "Live.Note.On" : "Live.Note.Off"),
                Detail = !live ? "" : liveChanges.Count == 0 ? T("Live.Nothing") : string.Join(" ", new[] { on == "" ? null : T("Live.TurnedOn", on), off == "" ? null : T("Live.TurnedOff", off) }.Where(x => x != null)),
            };
        }

        protected override void Load() => Run(T("Tool.Loading"), Read, () => Raise(nameof(Actions)));

        TweakDefinition Tweak(string id) => ctx.Catalog?.Tweaks.FirstOrDefault(t => t.Id == id);

        void Read()
        {
            sessions = ObsLogs.Read(ctx.ObsLogDir);
            states = Against.Concat(For).Select(Tweak).Where(t => t != null).ToDictionary(t => t.Id, t => ctx.Engine.Detect(t));
            admin = ctx.ObsExe != null && ObsAdmin.IsOn(ctx.ObsExe, ctx.Registry);
            adminSaved = admin && ctx.Engine.TryGetSaved(ObsAdmin.Change(ctx.ObsExe, ctx.Registry), out _);
            obsProfile = null; obsAdvanced = false; obs = new ObsOption[0];
            // An unreadable OBS file must not take the rest of the page down.
            try { obsProfile = ctx.ObsSettings?.Profile(); if (obsProfile != null) obs = ctx.ObsSettings.List(ctx.Engine, ObsLogs.Encoders(ctx.ObsLogDir), out obsAdvanced); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { ctx.Log?.Invoke("error | obs settings | " + e.Message); }
            live = ctx.Live?.Active == true; liveStream = live && ctx.Live.Streaming; liveChanges = live ? ctx.Live.Changed : new KeyValuePair<string, bool>[0];
        }

        static string Pct(double v) => v.ToString("0.0", CultureInfo.CurrentCulture) + " %";
        static ToolState Kind(double v) => v > ObsSession.Bad ? ToolState.Bad : v > ObsSession.Warn ? ToolState.Warn : ToolState.Good;

        string When(ObsSession s) => T("Stream.When", T(s.Streamed && s.Recorded ? "Stream.Both" : s.Streamed ? "Stream.Streamed" : "Stream.Recorded"), s.Start.ToString("g", CultureInfo.CurrentCulture), Math.Max(1, (int)Math.Round(s.Length.TotalMinutes)));

        string Advice(ObsSession s) => T("Stream.Fix." + (s.Problem == ObsProblem.Encoder && s.CpuEncoder ? "Cpu" : s.Problem.ToString()));

        protected override IEnumerable<ToolRow> Build()
        {
            if (ctx.Live != null) yield return LiveRow();
            if (sessions.Count == 0) yield return new ToolRow { Id = "none", Title = T(ctx.ObsExe == null ? "Stream.NoObs" : "Stream.None"), Note = T("Stream.None.Note") };
            else
            {
                var last = sessions[0];
                yield return new ToolRow { IsHeader = true, Title = T("Stream.Last") };
                yield return new ToolRow { Id = "verdict", Title = T("Stream.Problem." + last.Problem), Note = Advice(last), Detail = When(last), State = Pct(last.Worst), StateKind = Kind(last.Worst) };
                yield return new ToolRow { Id = "lagged", Title = T("Stream.Lagged"), Note = T("Stream.Lagged.Note"), State = Pct(last.Lagged), StateKind = Kind(last.Lagged) };
                yield return new ToolRow { Id = "skipped", Title = T("Stream.Skipped"), Note = T(last.CpuEncoder ? "Stream.Skipped.Cpu" : "Stream.Skipped.Gpu"), State = Pct(last.Skipped), StateKind = Kind(last.Skipped) };
                if (last.Streamed) yield return new ToolRow { Id = "dropped", Title = T("Stream.Dropped"), Note = T("Stream.Dropped.Note"), State = Pct(last.Dropped), StateKind = Kind(last.Dropped) };
            }

            yield return new ToolRow { IsHeader = true, Title = T("Stream.Options") };
            if (ctx.ObsExe != null)
                yield return new ToolRow
                {
                    Id = "admin", Title = T("Stream.Admin"), Note = T("Stream.Admin.Note"), State = T(admin ? "Stream.On" : "Stream.Off"), StateKind = admin ? ToolState.Good : ToolState.None,
                    Actions = !admin ? new[] { Act("Stream.TurnOn", () => SetAdmin(true)) } : adminSaved ? new[] { Act("Services.Undo", () => SetAdmin(false)) } : new ToolAction[0],
                };
            foreach (var id in For.Where(states.ContainsKey)) yield return Option(id, true);
            foreach (var id in Against.Where(i => states.TryGetValue(i, out var s) && s == TweakState.Applied)) yield return Option(id, false);

            if (obsProfile != null)
            {
                yield return new ToolRow { IsHeader = true, Title = T("Obs.Header", obsProfile) };
                if (obsAdvanced) yield return new ToolRow { Id = "obs-advanced", Title = T("Obs.Advanced"), Note = T("Obs.Advanced.Note") };
                foreach (var o in obs)
                    yield return new ToolRow
                    {
                        Id = "obs-" + o.Id, Title = T("Obs." + o.Id), Note = T("Obs." + o.Id + ".Note"), State = T(o.On ? "Stream.On" : "Stream.Off"), StateKind = o.On ? ToolState.Good : ToolState.None,
                        Actions = !o.On ? new[] { Act("Stream.TurnOn", () => SetObs(o, true)) } : o.CanUndo ? new[] { Act("Services.Undo", () => SetObs(o, false)) } : new ToolAction[0],
                    };
            }

            if (sessions.Count > 1) yield return new ToolRow { IsHeader = true, Title = T("Stream.Earlier") };
            foreach (var s in sessions.Skip(1)) yield return new ToolRow { Id = "s" + s.Start.Ticks, Title = When(s), Note = T("Stream.Problem." + s.Problem), State = Pct(s.Worst), StateKind = Kind(s.Worst) };
        }

        ToolRow Option(string id, bool helps)
        {
            var t = Tweak(id);
            var on = states[id] == TweakState.Applied;
            var row = new ToolRow { Id = id, Title = Loc.Pick(t.Name), Note = T("Stream.Why." + id), State = T(on ? "Stream.On" : "Stream.Off"), StateKind = on ? helps ? ToolState.Good : ToolState.Warn : ToolState.None };
            if (!on && states[id] != TweakState.NotCompatible) row.Actions = new[] { Act("Stream.TurnOn", () => Change(t, true)) };
            else if (on && ctx.Engine.HasOriginals(t)) row.Actions = new[] { Act("Services.Undo", () => Change(t, false)) };
            return row;
        }

        void Change(TweakDefinition t, bool apply) => Work(apply, t.Id, () => { if (apply) ctx.Engine.Apply(t); else ctx.Engine.Revert(t); }, () => T("Stream.Done"));

        void SetAdmin(bool on) => Work(on, "OBS Studio", () =>
        {
            var c = ObsAdmin.Change(ctx.ObsExe, ctx.Registry);
            if (on) ctx.Engine.SetValue(c, c.AppliedValue, "streaming"); else ctx.Engine.RevertValue(c, "streaming");
        }, () => T("Stream.Admin.Done"));

        void SetObs(ObsOption o, bool on)
        {
            if (ctx.ObsSettings.Open) { Message = T("Obs.Close"); return; }
            Work(on, "OBS " + o.Id, () =>
            {
                foreach (var c in o.Changes) if (on) ctx.Engine.SetValue(c, c.AppliedValue, "streaming"); else ctx.Engine.RevertValue(c, "streaming");
            }, () => T("Obs.Done"));
        }

        void Work(bool apply, string name, Action work, Func<string> done) => Run(T("Tool.Working"), () =>
        {
            var ok = false;
            try { work(); ok = true; }
            finally { ctx.Activity?.Append(apply ? ActivityKind.Apply : ActivityKind.Revert, name, ok); Read(); }
        }, () => { Message = done(); Raise(nameof(Actions)); catalogChanged?.Invoke(); });
    }

    /// <summary>Which driver holds the processor for too long: the cause of stutter and crackling sound that no setting fixes. Changes nothing.</summary>
    public class LatencyViewModel : ToolPageViewModel
    {
        const int Shown = 10;
        /// <summary>Low-risk power saving that wakes devices late: the usual cause of latency spikes no driver update fixes. The plan first: the USB/PCIe values live inside it.</summary>
        public static readonly string[] Fix = { "opticx-power-plan", "usb-pcie-power-off", "usb-device-power-off", "nic-power-off" };
        public const int GuideSteps = 6;
        readonly CliContext ctx;
        readonly Action catalogChanged;
        DriverReport report;
        Dictionary<string, TweakState> states = new Dictionary<string, TweakState>();

        public LatencyViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm = null, Action catalogChanged = null)
            : base(Page.Latency, "Hardware", loc, runner, confirm) { this.ctx = ctx; this.catalogChanged = catalogChanged; }

        IEnumerable<TweakDefinition> FixTweaks => Fix.Select(id => ctx.Catalog?.Tweaks.FirstOrDefault(t => t.Id == id)).Where(t => t != null);

        protected override void Load() => Run(T("Tool.Loading"), ReadStates);
        void ReadStates() => states = FixTweaks.ToDictionary(t => t.Id, t => ctx.Engine.Detect(t));

        void ApplyFix()
        {
            var todo = FixTweaks.Where(t => states.TryGetValue(t.Id, out var s) && s != TweakState.Applied && s != TweakState.NotCompatible).ToList();
            if (todo.Count == 0) { Message = T("Latency.FixDone"); return; }
            if (!Ask(T("Latency.FixConfirm", string.Join("\n", todo.Select(t => "• " + Loc.Pick(t.Name)))))) return;
            var failed = new List<string>();
            Run(T("Tool.Working"), () =>
            {
                foreach (var t in todo)
                {
                    var ok = false;
                    try { ok = ctx.Engine.Apply(t); } catch (Exception e) { ctx.Log?.Invoke("error | " + t.Id + " | " + e.Message); }
                    if (!ok) failed.Add(Loc.Pick(t.Name));
                    ctx.Activity?.Append(ActivityKind.Apply, t.Id, ok);
                }
                ReadStates();
            }, () => { Message = failed.Count == 0 ? T("Latency.FixApplied") : T("Latency.FixFailed", string.Join(", ", failed)); catalogChanged?.Invoke(); });
        }

        void UndoFix() => Run(T("Tool.Working"), () =>
        {
            foreach (var t in FixTweaks.Where(t => states.TryGetValue(t.Id, out var s) && s == TweakState.Applied && ctx.Engine.HasOriginals(t)))
            {
                var ok = false;
                try { ctx.Engine.Revert(t); ok = true; } catch (Exception e) { ctx.Log?.Invoke("error | " + t.Id + " | " + e.Message); }
                ctx.Activity?.Append(ActivityKind.Revert, t.Id, ok);
            }
            ReadStates();
        }, () => { Message = T("Latency.FixUndone"); catalogChanged?.Invoke(); });

        IEnumerable<ToolRow> FixRows()
        {
            yield return new ToolRow { IsHeader = true, Title = T("Latency.FixHeader") };
            var usable = FixTweaks.Where(t => states.TryGetValue(t.Id, out var s) && s != TweakState.NotCompatible).ToList();
            var on = usable.Count(t => states[t.Id] == TweakState.Applied);
            var all = on == usable.Count;
            if (usable.Count > 0) yield return new ToolRow
            {
                Id = "fix", Title = T("Latency.FixTitle"), Note = T("Latency.FixNote"),
                Detail = string.Join(" · ", usable.Select(t => Loc.Pick(t.Name))),
                State = T("Latency.FixCount", on, usable.Count), StateKind = all ? ToolState.Good : on > 0 ? ToolState.Warn : ToolState.None,
                Actions = !all ? new[] { Act("Latency.FixRun", ApplyFix, true) }
                    : usable.Any(t => ctx.Engine.HasOriginals(t)) ? new[] { Act("Services.Undo", UndoFix) } : new ToolAction[0],
            };
            yield return new ToolRow { IsHeader = true, Title = T("Latency.GuideHeader") };
            for (var i = 1; i <= GuideSteps; i++)
                yield return new ToolRow { Id = "guide" + i, Title = T("Latency.Guide" + i), Note = T("Latency.Guide" + i + ".Note") };
        }

        public override IReadOnlyList<ToolAction> Actions => ctx.Latency == null ? new ToolAction[0]
            : new[] { Act("Latency.Run", () => Run(T("Latency.Running", DriverLatency.RunSeconds), () => report = ctx.Latency.Measure(), () => Message = T("Latency.Done")), true) };

        static ToolState Kind(double ms) => ms > DriverLatency.BadMs ? ToolState.Bad : ms > DriverLatency.WarnMs ? ToolState.Warn : ToolState.Good;
        static string Ms(double v) => v.ToString("0.00", CultureInfo.CurrentCulture) + " ms";

        protected override IEnumerable<ToolRow> Build()
        {
            if (report == null) { yield return new ToolRow { Id = "how", Title = T("Latency.How"), Note = T("Latency.How.Note") }; foreach (var r in FixRows()) yield return r; yield break; }
            var worst = report.Culprit;
            if (worst == null) { yield return new ToolRow { Id = "verdict", Title = T("Latency.None") }; foreach (var r in FixRows()) yield return r; yield break; }
            var kind = Kind(worst.WorstMs);
            yield return new ToolRow
            {
                Id = "verdict", Title = kind == ToolState.Good ? T("Latency.Good") : T("Latency.Blame", Name(worst)), Note = kind == ToolState.Good ? T("Latency.Good.Note") : T("Latency.Fix." + worst.Kind),
                // Once may be chance.
                State = Ms(worst.WorstMs), StateKind = kind, Warning = report.Interrupted ? T("Latency.Slept") : report.Lost ? T("Latency.Lost") : kind != ToolState.Good && worst.Long < DriverLatency.Few ? T("Latency.Once") : "",
                Detail = report.At.ToString("g", CultureInfo.CurrentCulture) + (report.Discarded > 0 ? " · " + T("Latency.Discarded", report.Discarded.ToString("N0", CultureInfo.CurrentCulture)) : ""),
            };
            yield return new ToolRow { IsHeader = true, Title = T("Latency.Slowest") };
            foreach (var d in report.Drivers.Take(Shown))
                yield return new ToolRow
                {
                    Id = d.File, Title = Name(d), State = Ms(d.WorstMs), StateKind = Kind(d.WorstMs),
                    Note = d.Long == 0 ? "" : T("Latency.Long", d.Long, Ms(DriverLatency.WarnMs)),
                    Detail = string.Join(", ", new[] { d.File, d.Company }.Where(x => x != "").Concat(new[] { T("Latency.Use", d.Count.ToString("N0", CultureInfo.CurrentCulture), (d.TotalMs / (report.Seconds * 10)).ToString("0.00", CultureInfo.CurrentCulture)) })),
                };
            foreach (var r in FixRows()) yield return r;
        }

        string Name(DriverTime d) => d.Description != "" ? d.Description : d.File != "" ? d.File : T("Latency.Unknown");
    }

    /// <summary>How each device calls the processor (shared line or MSI) and which core answers. Every change asks first and needs a restore point.</summary>
    public class InterruptsViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly Action catalogChanged;
        IReadOnlyList<InterruptDevice> devices = new InterruptDevice[0];
        IReadOnlyList<CpuCore> cores = new CpuCore[0];
        HashSet<string> changed = new HashSet<string>();

        public InterruptsViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action catalogChanged)
            : base(Page.Interrupts, "Hardware", loc, runner, confirm) { this.ctx = ctx; this.catalogChanged = catalogChanged; }

        public override IReadOnlyList<ToolAction> Actions => new[] { Act("Tool.Refresh", Load), Act("Interrupts.UndoAll", () => Undo(null)) };
        protected override void Load() => Run(T("Tool.Loading"), Read);

        void Read()
        {
            cores = ctx.Cores?.Invoke() ?? new CpuCore[0];
            devices = ctx.InterruptUse == null ? new InterruptDevice[0] : Interrupts.List(ctx.Registry, ctx.InterruptUse);
            changed = new HashSet<string>(devices.Where(d => Interrupts.SavedKeys(ctx.Engine, d.Instance).Count > 0).Select(d => d.Instance));
        }

        protected override IEnumerable<ToolRow> Build()
        {
            if (devices.Count == 0) { yield return new ToolRow { Title = T("Interrupts.None") }; yield break; }
            foreach (var g in devices.GroupBy(d => d.Kind))
            {
                yield return new ToolRow { IsHeader = true, Title = T("Interrupts.Kind." + g.Key) };
                foreach (var d in g) yield return Row(d);
            }
        }

        ToolRow Row(InterruptDevice d)
        {
            var row = new ToolRow
            {
                Id = d.Instance, Title = d.Name, State = T(d.UsesMsi ? "Interrupts.Msi" : "Interrupts.Line"), StateKind = d.UsesMsi ? ToolState.Good : ToolState.None,
                Note = T(d.UsesMsi ? "Interrupts.Msi.Note" : d.WaitsForRestart ? "Interrupts.Waits" : d.CanTurnOn ? "Interrupts.Line.Note" : "Interrupts.NoMsi"),
                Detail = d.UsesMsi ? T("Interrupts.Count", d.Use.Irqs.Count) : "IRQ " + string.Join(", ", d.Use.Irqs),
            };
            var own = d.Policy == "4" ? CpuTopology.Processor(d.Mask) : null;
            if (d.CanMove && cores.Count > 1)
            {
                var best = CpuTopology.Best(cores);
                var slow = cores.Min(c => c.Efficiency) < cores.Max(c => c.Efficiency) ? cores.Min(c => c.Efficiency) : -1;
                // Core 0 is left out: Windows already sends most of its own work there.
                var options = cores.Skip(1).Select(c => new ToolOption { Id = c.First.ToString(CultureInfo.InvariantCulture),
                    Label = T(c == best ? "Interrupts.Core.Best" : c.Efficiency == slow ? "Interrupts.Core.Slow" : "Interrupts.Core", c.Index) }).ToList();
                options.Insert(0, new ToolOption { Id = "", Label = T("Interrupts.Core.Windows") });
                var now = d.Policy != "4" ? "" : own?.ToString(CultureInfo.InvariantCulture) ?? "other";
                if (options.All(o => o.Id != now)) options.Add(new ToolOption { Id = now, Label = T("Interrupts.Core.Other") });
                row.Options = options;
                row.Option = options.First(o => o.Id == now);
                row.Picked = v => { if (v == "other") Render(); else Change(d, v == "" ? "Interrupts.Core.Windows" : "Interrupts.Core.Move", () => Interrupts.Move(ctx.Engine, d.Instance, v == "" ? (int?)null : int.Parse(v, CultureInfo.InvariantCulture), ctx.Registry)); };
            }
            var actions = new List<ToolAction>();
            if (d.CanTurnOn) actions.Add(Act("Interrupts.TurnOn", () => Change(d, "Interrupts.TurnOn", () => Interrupts.TurnOnMsi(ctx.Engine, d.Instance, ctx.Registry))));
            if (changed.Contains(d.Instance)) actions.Add(Act("Services.Undo", () => Undo(d.Instance)));
            row.Actions = actions;
            return row;
        }

        void Change(InterruptDevice d, string what, Action work)
        {
            if (!Ask(T("Interrupts.Confirm", d.Name, T(what), T("Interrupts.Risk." + d.Kind)))) { Render(); return; }
            var point = false;
            Run(T("Interrupts.Working"), () =>
            {
                // No way back from a PC that does not start without it: nothing is written when it fails.
                point = ctx.CreateRestorePoint != null && ctx.CreateRestorePoint("OpTicXoptimizer", m => ctx.Log?.Invoke(m));
                if (!point) return;
                var ok = false;
                try { work(); ok = true; }
                finally { ctx.Activity?.Append(ActivityKind.Apply, d.Name, ok, "interrupts"); Read(); }
            }, () => { Message = T(point ? "Interrupts.Done" : "Interrupts.NoPoint"); if (point) catalogChanged?.Invoke(); });
        }

        // instance null = every device.
        void Undo(string instance)
        {
            var count = 0;
            Run(T("Tool.Working"), () =>
            {
                try { foreach (var k in Interrupts.SavedKeys(ctx.Engine, instance)) { Interrupts.Undo(ctx.Engine, k, ctx.Registry); count++; } }
                finally { if (count > 0) ctx.Activity?.Append(ActivityKind.Revert, "interrupts", true); Read(); }
            }, () => { Message = T(count == 0 ? "Interrupts.Nothing" : "Interrupts.Done"); if (count > 0) catalogChanged?.Invoke(); });
        }
    }

    public class RepairsViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly Action<string> open;
        readonly Dictionary<string, RepairResult> results = new Dictionary<string, RepairResult>();

        public RepairsViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action<string> open)
            : base(Page.Repairs, "System", loc, runner, confirm) { this.ctx = ctx; this.open = open; }

        protected override IEnumerable<ToolRow> Build()
        {
            foreach (var r in ctx.Repairs ?? new Repair[0])
            {
                results.TryGetValue(r.Id, out var res);
                yield return new ToolRow
                {
                    Id = r.Id, Title = T("Repair." + r.Id), Note = T("Repair." + r.Id + ".Note"),
                    Detail = string.Join(" · ", new[] { r.Slow ? T("Repair.Slow") : null, r.NeedsRestart ? T("Repair.Restart") : null }.Where(x => x != null)),
                    State = res == null ? "" : T(res.Ok ? "Repair.Ok" : "Repair.Failed"), StateKind = res?.Ok == true ? ToolState.Good : ToolState.Bad,
                    Warning = res == null || res.Ok ? "" : T(r.Id == "disk-check" ? "Repair.DiskErrors" : "Repair.Errors", string.Join("; ", res.Errors.Distinct())),
                    Actions = new[] { Act(r.Id == "disk-check" ? "Repair.Check" : "Repair.Run", () => Go(r)) },
                };
            }
            // Windows' own memory test asks by itself when to restart.
            yield return new ToolRow { Id = "ram", Title = T("Repair.ram"), Note = T("Repair.ram.Note"), Actions = new[] { Act("Repair.Check", () => open("mdsched.exe")) } };
        }

        void Go(Repair r)
        {
            if (!Ask(T("Repair.Confirm", T("Repair." + r.Id), T("Repair." + r.Id + ".Note")) + (r.NeedsRestart ? "\n\n" + T("Repair.RestartAfter") : ""))) return;
            Run(T(r.Slow ? "Repair.RunningSlow" : "Repair.Running", T("Repair." + r.Id)), () =>
            {
                var res = results[r.Id] = Repairs.Run(r, ctx.Log);
                ctx.Engine?.AcceptAll(); // what a repair put back stays that way
                ctx.Activity?.Append(ActivityKind.Apply, "repair: " + r.Id, res.Ok, string.Join("; ", res.Errors));
            }, () => Message = !results[r.Id].Ok ? "" : T(r.NeedsRestart ? "Repair.RestartAfter" : "Repair.Ok"));
        }
    }

    public class DiagnosticsViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly Func<string, string> savePath;
        IReadOnlyList<ErrorGroup> errors; IReadOnlyList<DiskHealth> disks; IReadOnlyList<DriverProblem> drivers; IReadOnlyList<TimerSample> timer; IReadOnlyList<OverlayApp> overlays;

        public DiagnosticsViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, string> savePath)
            : base(Page.Diagnostics, "System", loc, runner, null) { this.ctx = ctx; this.savePath = savePath; }

        public override IReadOnlyList<ToolAction> Actions => new[]
        { Act("Diag.Timer.Run", () => Run(T("Diag.Timer.Running"), () => timer = ctx.Diagnostics?.TimerTest()), true), Act("Tool.Refresh", Load), Act("Tool.Export", Export) };
        protected override void Load() => Run(T("Tool.Loading"), () => { errors = ctx.Diagnostics?.Errors(30); disks = ctx.Diagnostics?.Disks(); drivers = ctx.Diagnostics?.Drivers(); overlays = Overlays.Running(Overlays.ProcessNames()); });

        ToolRow Head(string key) => new ToolRow { IsHeader = true, Title = T(key) };
        ToolRow Good(string key) => new ToolRow { Title = T(key), State = T("Diag.Good"), StateKind = ToolState.Good };
        static string Ms(double v, string f) => v.ToString(f, CultureInfo.CurrentCulture);

        protected override IEnumerable<ToolRow> Build()
        {
            yield return Head("Diag.Errors");
            if (errors?.Count == 0) yield return Good("Diag.Errors.None");
            foreach (var e in errors ?? new ErrorGroup[0])
                yield return new ToolRow
                {
                    Title = T("Diag." + e.Kind), Note = T("Diag." + e.Kind + ".Note"), Detail = T("Diag.Last", e.Last.ToString("g", CultureInfo.CurrentCulture)),
                    State = T("Diag.Times", e.Count), StateKind = e.Kind == "app-crash" ? ToolState.None : ToolState.Warn,
                };

            yield return Head("Diag.Disks");
            if (disks?.Count == 0) yield return new ToolRow { Title = T("Diag.Disks.None") };
            foreach (var d in disks ?? new DiskHealth[0])
            {
                var bad = d.Status == "warning" || d.Status == "unhealthy";
                yield return new ToolRow { Title = d.Name ?? "—", State = T("Diag.Disk." + d.Status), StateKind = bad ? ToolState.Bad : d.Status == "healthy" ? ToolState.Good : ToolState.None, Warning = bad ? T("Diag.Disk.Backup") : "" };
            }

            yield return Head("Diag.Drivers");
            if (drivers?.Count == 0) yield return Good("Diag.Drivers.None");
            foreach (var d in drivers ?? new DriverProblem[0])
                yield return new ToolRow { Title = d.Name, Detail = T("Diag.Code", d.Code), Note = T(d.Code == 28 ? "Diag.Code.Missing" : "Diag.Code.Other"), State = T("Diag.Check"), StateKind = ToolState.Warn };

            yield return Head("Diag.Overlays");
            if (overlays?.Count == 0) yield return Good("Diag.Overlays.None");
            foreach (var o in overlays ?? new OverlayApp[0])
                yield return new ToolRow { Title = o.Name, Note = T("Diag.Overlay.Note", T("Diag.Overlay.Where." + o.Id)), State = T("Diag.Overlay.Open"), StateKind = ToolState.None };

            yield return Head("Diag.Timer");
            if (timer == null || timer.Count == 0) { yield return new ToolRow { Title = T("Diag.Timer.Not"), Note = T("Diag.Timer.Note") }; yield break; }
            var best = timer.OrderBy(t => t.SleepMs).First();
            foreach (var t in timer)
                yield return new ToolRow
                {
                    Title = T("Diag.Timer.Row", Ms(t.RequestedMs, "0.###")), Detail = T("Diag.Timer.Real", Ms(t.RealMs, "0.###")),
                    State = Ms(t.SleepMs, "0.000") + " ms" + (t == best ? " · " + T("Diag.Timer.Best") : ""), StateKind = t == best ? ToolState.Good : ToolState.None,
                };
        }

        void Export()
        {
            var path = savePath?.Invoke("OpTicX-diagnostico.txt");
            if (path == null) return;
            var s = new StringBuilder("OpTicX " + typeof(DiagnosticsViewModel).Assembly.GetName().Version.ToString(3) + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + Environment.NewLine);
            OpTicX.Engine.Overclock.HardwareInfo hw = null; try { hw = ctx.Hardware?.Read(); } catch (Exception) { }
            foreach (var l in HomeViewModel.HardwareLines(hw, null).Where(l => l.Value != "—")) s.AppendLine(Loc.Text(l.LabelKey) + ": " + l.Value);
            foreach (var r in Build()) s.AppendLine(r.IsHeader ? Environment.NewLine + "== " + r.Title : "- " + string.Join(" | ", new[] { r.Title, r.Detail, r.State, r.Warning }.Where(x => !string.IsNullOrEmpty(x))));
            Message = Reports.Save(path, s.ToString(), Loc);
        }
    }

    static class Reports
    {
        // Everything that leaves the app as a file goes through the personal-data filter. Returns the message to show.
        public static string Save(string path, string text, Localizer loc)
        {
            try { File.WriteAllText(path, OpTicX.Engine.Tools.Privacy.Clean(text), new UTF8Encoding(true)); return loc.Text("Tool.Exported"); }
            catch (Exception e) { return string.Format(loc.Text("Tool.Failed"), e.Message); }
        }
    }

    public class LogEntry { public DateTime At; public string Action, Source, Key, Change; }

    public class LogViewModel : ToolPageViewModel
    {
        const int Shown = 500; // shortcut: the newest 500 matches; add paging if someone needs older ones on screen (the export has them all)
        static readonly HashSet<string> Known = new HashSet<string> { "apply", "set", "revert", "restore-defaults", "error", "skip", "repair", "clean", "program", "startup" };
        readonly CliContext ctx;
        readonly Func<string, string> savePath;
        readonly Action changed;
        IReadOnlyList<LogEntry> entries = new LogEntry[0];
        HashSet<string> canUndo = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // tweak ids and "service:" keys

        readonly IStartupItems startup;
        IReadOnlyList<SnapshotDiff> diff; // null = the log is shown, not a comparison

        public LogViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Func<string, string> savePath, Action changed, IStartupItems startup = null)
            : base(Page.Log, "System", loc, runner, confirm, "all", "applied", "reverted", "errors") { this.ctx = ctx; this.savePath = savePath; this.changed = changed; this.startup = startup ?? ctx?.Startup; }

        public override bool HasSearch => true;
        public override IReadOnlyList<ToolAction> Actions
        {
            get
            {
                var list = new List<ToolAction> { Act("Tool.Refresh", Load), Act("Tool.Export", Export) };
                if (SnapshotDir == null) return list;
                list.Add(Act("Log.Snapshot.Take", TakeSnapshot));
                list.Add(diff != null ? Act("Log.Snapshot.Back", () => { diff = null; Raise(nameof(Actions)); Message = ""; Render(); })
                    : Act("Log.Snapshot.Compare", CompareSnapshot));
                return list;
            }
        }
        protected override void Load() => Run(T("Tool.Loading"), Read);

        // ---- Photo of the system: taken by hand, compared with the present.
        string SnapshotDir => Snapshots.DirFor(ctx.LogFile);
        SortedDictionary<string, string> Photo() => Snapshots.Take(ctx.Services, startup, ctx.Catalog?.Tweaks, t => ctx.Engine.Detect(t));

        void TakeSnapshot()
        {
            if (ctx.Engine == null) return;
            DateTime at = DateTime.Now;
            Run(T("Tool.Working"), () => Snapshots.Save(SnapshotDir, at, Photo()), () => Message = T("Log.Snapshot.Taken", at.ToString("g", CultureInfo.CurrentCulture)));
        }

        void CompareSnapshot()
        {
            var last = Snapshots.All(SnapshotDir).FirstOrDefault();
            if (last == null || ctx.Engine == null) { Message = T("Log.Snapshot.None"); return; }
            IReadOnlyList<SnapshotDiff> found = null;
            Run(T("Tool.Working"), () => found = Snapshots.Compare(Snapshots.Load(last), Photo()), () =>
            {
                diff = found; Raise(nameof(Actions));
                Message = T(found.Count == 0 ? "Log.Snapshot.Same" : "Log.Snapshot.Changes", (Snapshots.TakenAt(last) ?? File.GetLastWriteTime(last)).ToString("g", CultureInfo.CurrentCulture), found.Count);
                Render();
            });
        }

        string StateText(string kind, string value) => value == null ? T("Log.Snapshot.Missing")
            : kind == "service" ? Text("Services.Start." + value, value) : kind == "option" ? Text("Status." + value, value) : Text("Log.Snapshot." + value, value);
        string Text(string key, string fallback) { var s = Loc.Text(key); return s == key || string.IsNullOrEmpty(s) ? fallback : s; }

        IEnumerable<ToolRow> DiffRows()
        {
            foreach (var d in diff)
            {
                var t = d.Kind == "option" ? ctx.Catalog?.Tweaks.FirstOrDefault(x => x.Id == d.Name) : null;
                var name = t != null ? Loc.Pick(t.Name) : d.Name;
                var kind = T("Log.Snapshot.Kind." + d.Kind);
                if (!Matches(name, kind, d.Name)) continue;
                yield return new ToolRow { Title = name, Detail = kind, Note = StateText(d.Kind, d.Before) + " → " + StateText(d.Kind, d.After), State = T("Log.Snapshot.Changed"), StateKind = ToolState.Warn };
            }
        }

        void Read()
        {
            entries = ctx.LogFile == null || !File.Exists(ctx.LogFile) ? new LogEntry[0] : Parse(File.ReadLines(ctx.LogFile));
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ctx.Engine != null)
            {
                foreach (var t in ctx.Catalog?.Tweaks ?? new List<TweakDefinition>()) try { if (ctx.Engine.HasOriginals(t)) set.Add(t.Id); } catch (Exception) { }
                foreach (var k in ctx.Engine.SavedKeys(Scope.Machine, "service:")) set.Add(k);
            }
            canUndo = set;
        }

        // "yyyy-MM-dd HH:mm:ss | action | source | key | before -> after"; newest first. Other shapes keep their text.
        public static IReadOnlyList<LogEntry> Parse(IEnumerable<string> lines)
        {
            var list = new List<LogEntry>();
            foreach (var l in lines)
            {
                var p = l.Split(new[] { " | " }, StringSplitOptions.None);
                if (p.Length < 2 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)) continue;
                var full = p.Length > 4;
                list.Add(new LogEntry { At = at, Action = p[1], Source = p.ElementAtOrDefault(2) ?? "", Key = full ? p[3] : "", Change = string.Join(" | ", p.Skip(full ? 4 : 3)) });
            }
            list.Reverse();
            return list;
        }

        static bool IsApply(LogEntry e) => e.Action == "apply" || e.Action == "set";
        bool InFilter(LogEntry e) => Filter == "applied" ? IsApply(e) : Filter == "reverted" ? e.Action == "revert" || e.Action == "restore-defaults" : Filter != "errors" || e.Action == "error";
        IEnumerable<LogEntry> Visible() => entries.Where(e => InFilter(e) && Matches(Name(e), e.Source, e.Key, e.Change));

        TweakDefinition Tweak(LogEntry e) => ctx.Catalog?.Tweaks.FirstOrDefault(t => t.Id == e.Source);
        string Name(LogEntry e)
        {
            var t = Tweak(e);
            return t != null ? Loc.Pick(t.Name) : e.Source == "services-page" ? e.Key.Replace("service:", "") : string.IsNullOrEmpty(e.Source) ? e.Action : e.Source;
        }

        protected override IEnumerable<ToolRow> Build()
        {
            if (diff != null) { foreach (var r in DiffRows()) yield return r; yield break; }
            var undo = new HashSet<string>(); // only the newest entry of each option offers the undo
            foreach (var e in Visible().Take(Shown))
            {
                var t = Tweak(e);
                var id = !IsApply(e) ? null : t != null ? t.Id : e.Source == "services-page" ? e.Key : null;
                yield return new ToolRow
                {
                    Title = Name(e), Detail = e.At.ToString("g", CultureInfo.CurrentCulture) + (e.Key.Length > 0 ? " · " + e.Key : ""), Note = e.Change,
                    State = Known.Contains(e.Action) ? T("Log." + e.Action) : e.Action, StateKind = e.Action == "error" ? ToolState.Bad : IsApply(e) ? ToolState.Good : ToolState.None,
                    Actions = id != null && canUndo.Contains(id) && undo.Add(id) ? new[] { Act("Log.Undo", () => Undo(t, e, id)) } : new ToolAction[0],
                };
            }
        }

        void Undo(TweakDefinition t, LogEntry e, string id)
        {
            if (!Ask(T("Log.Undo.Confirm", Name(e)))) return;
            Run(T("Tool.Working"), () =>
            {
                var ok = false;
                try { if (t != null) ctx.Engine.Revert(t); else ServiceSwitch.Undo(ctx.Engine, ctx.Registry, ctx.Commands, id.Substring(8)); ok = true; }
                finally { ctx.Activity?.Append(ActivityKind.Revert, Name(e), ok); Read(); }
            }, () => { changed?.Invoke(); Message = T("Log.Undone"); });
        }

        void Export()
        {
            var path = savePath?.Invoke(diff != null ? "OpTicX-comparacion.txt" : "OpTicX-registro.txt");
            if (path == null) return;
            if (diff != null) { Message = Reports.Save(path, string.Join(Environment.NewLine, DiffRows().Select(r => r.Title + " | " + r.Detail + " | " + r.Note)), Loc); return; }
            Message = Reports.Save(path, string.Join(Environment.NewLine, Visible().Select(e =>
                string.Join(" | ", new[] { e.At.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), e.Action, e.Source, e.Key, e.Change }.Where(x => x.Length > 0)))), Loc);
        }
    }

    /// <summary>The "Defender" page: real status (active / passive / third-party AV / real-time off / disabled), the
    /// availability situation with Tamper Protection, and the reversible "Optimize consumption" feature. The full
    /// turn-off stays in the catalog (Security); this page links to it.</summary>
    public class DefenderViewModel : ToolPageViewModel
    {
        readonly CliContext ctx;
        readonly Action openDisableOptions;
        OpTicX.Engine.Hardware.DefenderAssessment status;
        OpTicX.Engine.Hardware.DefenderPrefs prefs;
        OpTicX.Engine.Hardware.DefenderActivity activity;
        bool available, optimized, stillApplied;
        string opError;
        string pendingExcl = ""; // text kept in the exclusion box across a redraw, so a rejected path is not lost

        public DefenderViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm, Action openDisableOptions)
            : base(Page.Defender, "System", loc, runner, confirm) { this.ctx = ctx; this.openDisableOptions = openDisableOptions; }

        OpTicX.Engine.Hardware.DefenderTuningStore Store => ctx?.Defender;

        public override IReadOnlyList<ToolAction> Actions => new[] { Act("Tool.Refresh", Load) };

        protected override void Load() => Run(T("Tool.Loading"), Reload);

        void Reload()
        {
            available = false; status = null; prefs = null; activity = null; optimized = false;
            if (Store == null) return;
            try
            {
                available = Store.Available;
                if (!available) return;
                status = Store.Status();
                prefs = Store.CurrentPrefs();
                activity = Store.Activity();
                optimized = Store.Optimized;
                stillApplied = Store.StillApplied(prefs);
            }
            catch { available = false; }
        }

        protected override IEnumerable<ToolRow> Build()
        {
            yield return new ToolRow { Id = "about", Title = T("Defender.About"), Note = T("Defender.About.Note") };
            if (!available)
            {
                yield return new ToolRow
                {
                    Id = "gone", Title = T("Defender.Gone"), Note = T("Defender.Gone.Note"),
                    State = T("Defender.State.Unknown"), StateKind = ToolState.Warn,
                    Actions = new[] { Act("Defender.OpenDisable", () => openDisableOptions?.Invoke()) },
                };
                yield break;
            }

            yield return new ToolRow { Id = "avail-h", IsHeader = true, Title = T("Defender.Avail.Header") };
            var st = StatusText();
            yield return new ToolRow
            {
                Id = "status", Title = T("Defender.Status.Title"), Note = ScenarioNote(), Detail = TamperLine(),
                State = st.Item1, StateKind = st.Item2,
                Actions = new[] { Act("Defender.OpenDisable", () => openDisableOptions?.Invoke()) },
            };

            yield return new ToolRow { Id = "opt-h", IsHeader = true, Title = T("Defender.Opt.Header") };
            var optRow = new ToolRow
            {
                Id = "opt", Title = T("Defender.Opt.Title"), Note = PrefsNote(), Detail = ActivityLine(),
                State = !optimized ? "" : T(stillApplied ? "Defender.State.Optimized" : "Defender.State.Changed"), StateKind = !optimized ? ToolState.None : stillApplied ? ToolState.Good : ToolState.Warn,
                Warning = activity != null && activity.HighActivity ? T("Defender.Opt.Busy") : "",
                Actions = optimized ? new[] { Act("Defender.Opt.Undo", Undo) } : new[] { Act("Defender.Opt.Apply", Optimize, true) },
            };
            yield return optRow;

            if (!string.IsNullOrEmpty(opError))
                yield return new ToolRow { Id = "err", Title = T("Defender.Error.Title"), Warning = opError, StateKind = ToolState.Bad };

            yield return new ToolRow { Id = "excl-h", IsHeader = true, Title = T("Defender.Excl.Header") };
            var inputRow = new ToolRow { Id = "excl-add", Title = T("Defender.Excl.Title"), Note = T("Defender.Excl.Hint"), Warning = T("Defender.Excl.Warn"), HasInput = true, InputText = pendingExcl };
            inputRow.Actions = new[] { Act("Defender.Excl.Add", () => AddExclusion(inputRow), true) };
            yield return inputRow;
            foreach (var p in Store.AddedExclusions())
            {
                var path = p;
                yield return new ToolRow { Id = "excl:" + path, Title = path, Note = T("Defender.Excl.AddedNote"), Detail = T("Defender.Excl.Note"),
                    Actions = new[] { Act("Defender.Excl.Remove", () => RemoveExclusion(path)) } };
            }

            yield return new ToolRow { Id = "gain", Title = T("Defender.Gain.Title"), Note = T("Defender.Gain.Note") };
            yield return new ToolRow { Id = "lose", Title = T("Defender.Lose.Title"), Note = T("Defender.Lose.Note") };
        }

        Tuple<string, ToolState> StatusText()
        {
            switch (status?.State ?? OpTicX.Engine.Hardware.DefenderState.Unknown)
            {
                case OpTicX.Engine.Hardware.DefenderState.Active: return Tuple.Create(T("Defender.State.Active"), ToolState.Good);
                case OpTicX.Engine.Hardware.DefenderState.RealtimeOff: return Tuple.Create(T("Defender.State.RealtimeOff"), ToolState.Warn);
                case OpTicX.Engine.Hardware.DefenderState.Passive: return Tuple.Create(T("Defender.State.Passive"), ToolState.Good);
                case OpTicX.Engine.Hardware.DefenderState.ThirdParty: return Tuple.Create(T("Defender.State.ThirdParty"), ToolState.Good);
                case OpTicX.Engine.Hardware.DefenderState.Disabled: return Tuple.Create(T("Defender.State.Disabled"), ToolState.Bad);
                default: return Tuple.Create(T("Defender.State.Unknown"), ToolState.None);
            }
        }

        string ScenarioNote()
        {
            if (status == null) return "";
            if (status.HasActiveOtherAntivirus || status.State == OpTicX.Engine.Hardware.DefenderState.Passive)
                return T("Defender.Scenario.A", status.OtherAntivirusName ?? T("Defender.OtherAv"));
            return T("Defender.Scenario.B");
        }

        string TamperLine() => status?.TamperProtection == null ? "" : T(status.TamperProtection == true ? "Defender.Tamper.On" : "Defender.Tamper.Off");

        string PrefsNote() => prefs == null ? "" : T("Defender.Prefs", prefs.ScanAvgCpuLoadFactor?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?", Yn(prefs.ScanOnlyIfIdleEnabled));
        string Yn(bool? b) => T(b == true ? "Defender.Yes" : "Defender.No");
        string ActivityLine() => activity == null || !activity.Running ? T("Defender.NotRunning") : T("Defender.Mem", activity.WorkingSetBytes / 1024 / 1024);

        void Optimize()
        {
            if (!Ask(T("Defender.Opt.Confirm"))) { Render(); return; }
            opError = null;
            Run(T("Tool.Working"), () =>
            {
                var ok = false;
                try { Store.Optimize(); ok = true; }
                catch (Exception e) { opError = e.Message; }
                finally { ctx.Activity?.Append(ActivityKind.Apply, "defender-optimize", ok); Reload(); }
            }, () => Message = opError == null ? T("Defender.Opt.Done") : "");
        }

        void Undo()
        {
            opError = null;
            Run(T("Tool.Working"), () =>
            {
                var ok = false;
                try { Store.UndoOptimize(); ok = true; }
                catch (Exception e) { opError = e.Message; }
                finally { ctx.Activity?.Append(ActivityKind.Revert, "defender-optimize", ok); Reload(); }
            }, () => Message = opError == null ? T("Defender.Opt.UndoDone") : "");
        }

        void AddExclusion(ToolRow row)
        {
            var path = (row.InputText ?? "").Trim();
            pendingExcl = path;
            if (path.Length == 0) { Render(); return; }
            if (!Ask(T("Defender.Excl.Confirm", path))) { Render(); return; }
            opError = null;
            Run(T("Tool.Working"), () =>
            {
                var ok = false;
                try { Store.AddExclusion(path); ok = true; pendingExcl = ""; }
                catch (Exception e) { opError = e.Message; }
                finally { ctx.Activity?.Append(ActivityKind.Apply, "defender-exclusion", ok); Reload(); }
            }, () => Message = opError == null ? T("Defender.Excl.Done") : "");
        }

        void RemoveExclusion(string path)
        {
            if (!Ask(T("Defender.Excl.RemoveConfirm", path))) { Render(); return; }
            opError = null;
            Run(T("Tool.Working"), () =>
            {
                var ok = false;
                try { Store.RemoveExclusion(path); ok = true; }
                catch (Exception e) { opError = e.Message; }
                finally { ctx.Activity?.Append(ActivityKind.Revert, "defender-exclusion", ok); Reload(); }
            }, () => Message = opError == null ? T("Defender.Excl.RemoveDone") : "");
        }
    }
}
