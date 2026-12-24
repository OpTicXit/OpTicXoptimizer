using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    public class ToolAction { public string Label { get; set; } public ICommand Command { get; set; } public bool Primary { get; set; } }
    public class ToolOption { public string Note { get; set; } = "";
        public string Id { get; set; } public string Label { get; set; } }

    public enum ToolState { None, Good, Warn, Bad }

    /// <summary>One line of a tool page. A header only has a title.</summary>
    public class ToolRow : ObservableObject
    {
        bool isChecked;
        ToolOption option;
        public string Id { get; set; }
        public bool IsHeader { get; set; }
        public string Title { get; set; }
        /// <summary>First letter of the title: the tile of a row whose page has no icon of its own.</summary>
        public string Initial => string.IsNullOrEmpty(Title) ? "" : System.Globalization.StringInfo.GetNextTextElement(Title).ToUpper(System.Globalization.CultureInfo.CurrentCulture);
        public string Detail { get; set; } = "";
        public string Note { get; set; } = "";
        public string Warning { get; set; } = "";
        public string State { get; set; } = "";
        public ToolState StateKind { get; set; }
        public bool Locked { get; set; }
        public bool HasCheck { get; set; }
        /// <summary>A row that takes typed text (e.g. a folder to exclude): shows a text box next to its buttons.</summary>
        public bool HasInput { get; set; }
        string inputText = "";
        public string InputText { get => inputText; set { Set(ref inputText, value ?? ""); } }
        public bool IsChecked { get => isChecked; set { if (Set(ref isChecked, value)) CheckedChanged?.Invoke(this); } }
        internal Action<ToolRow> CheckedChanged;
        public IReadOnlyList<ToolAction> Actions { get; set; } = new ToolAction[0];
        public IReadOnlyList<ToolOption> Options { get; set; }
        public bool HasOptions => Options != null;
        internal Action<string> Picked; // set after Option, so filling the row does not count as the user choosing
        public ToolOption Option { get => option; set { if (value == null || value == option) return; option = value; Raise(nameof(Option)); Picked?.Invoke(value.Id); } }
    }

    /// <summary>Services, Programs, Cleanup, Repairs, Diagnostics and Log share this shape: header, buttons, search, filters and a list.</summary>
    public abstract class ToolPageViewModel : ObservableObject
    {
        protected readonly Localizer Loc;
        protected readonly Func<string, bool> Confirm;
        readonly OperationRunner runner;
        readonly Page page;
        readonly string section;
        string search = "", message = "", filter;
        IReadOnlyList<ToolRow> rows = new ToolRow[0];
        bool loaded;

        protected ToolPageViewModel(Page page, string section, Localizer loc, OperationRunner runner, Func<string, bool> confirm, params string[] filters)
        {
            this.page = page; this.section = section; Loc = loc; this.runner = runner; Confirm = confirm;
            Filters = filters; filter = filters.FirstOrDefault();
            SetFilter = new RelayCommand(f => { filter = (string)f; Raise(nameof(Filter)); Render(); });
            runner.PropertyChanged += (s, e) => { if (e.PropertyName != nameof(OperationRunner.IsBusy)) return; Raise(nameof(IsIdle)); if (IsIdle && waiting != null) AfterThis(RunWaiting); };
            loc.LanguageChanged += (s, e) => { foreach (var n in new[] { nameof(Section), nameof(Title), nameof(Subtitle), nameof(Actions), nameof(FilterItems) }) Raise(n); Message = ""; Render(); };
        }

        protected string T(string key, params object[] args) => args.Length == 0 ? Loc.Text(key) : string.Format(Loc.Text(key), args);
        public string Section => T("Nav.Section." + section);
        public string Title => T("Nav." + page);
        /// <summary>The log's detail is a date and a registry path: technical font.</summary>
        public bool TechnicalDetail => page == Page.Log;
        /// <summary>Icon on every row's tile; null = the row's first letter (programs).</summary>
        public string RowIcon => page == Page.Cleanup ? "\uE74D" : page == Page.UsbRate ? "\uE88E" : page == Page.IntelApo || page == Page.Ryzen ? "\uE950" : page == Page.NvidiaProfiles || page == Page.RadeonProfiles ? "\uE7F4" : page == Page.Interrupts ? "\uE9F5" : page == Page.GameGpu ? "\uE7FC" : page == Page.GameLatency ? "\uEC4A" : page == Page.GpuTuning ? "\uE950" : page == Page.Defender ? "\uE730" : page == Page.Fps ? "\uE916" : page == Page.Latency ? "\uEC4A" : page == Page.Streaming ? "\uE714" : page == Page.Repairs ? "\uE90F" : page == Page.Diagnostics ? "\uE9D9" : page == Page.Log ? "\uE81C" : null;
        public string Subtitle => T("Tool." + page);
        public string Message { get => message; protected set => Set(ref message, value ?? ""); }
        public bool IsIdle => !runner.IsBusy;
        public virtual bool HasSearch => false;
        public string Search { get => search; set { if (Set(ref search, value ?? "")) Render(); } }
        public IReadOnlyList<string> Filters { get; }
        public string Filter => filter;
        public IReadOnlyList<ToolOption> FilterItems => Filters.Select(f => new ToolOption { Id = f, Label = T("Tool.Filter." + f), Note = TabsOnTop ? T("Tool.Tab." + f) : "" }).ToList();
        /// <summary>The views are two halves of the page: big, above everything, with a line on what each is for.</summary>
        public virtual bool TabsOnTop => false;
        public bool TabsInLine => !TabsOnTop;
        public ICommand SetFilter { get; }
        public virtual IReadOnlyList<ToolAction> Actions => new ToolAction[0];
        public IReadOnlyList<ToolRow> Rows { get => rows; private set => Set(ref rows, value); }
        /// <summary>The last piece of work, so tests can wait for it.</summary>
        public Task Current { get; private set; } = Task.FromResult(0);

        public void OnShown()
        {
            if (loaded) return;
            loaded = true; WhenIdle(Load);
        }

        /// <summary>A reading asked for while something else runs starts by itself when that ends. Only for readings: a change is never queued.</summary>
        protected void WhenIdle(Action read)
        {
            if (IsIdle) { waiting = null; read(); return; }
            waiting = read; Message = T("Tool.Waiting"); Render();
        }
        Action waiting;
        void RunWaiting() { var next = waiting; if (next == null || !IsIdle) return; waiting = null; next(); }
        // Once the operation that is ending has shown its own result.
        static void AfterThis(Action next) { var ui = SynchronizationContext.Current; if (ui != null) ui.Post(_ => next(), null); else next(); }
        protected virtual void Load() => Render();
        protected abstract IEnumerable<ToolRow> Build();
        protected void Render() => Rows = Build().ToList();

        protected bool Matches(params string[] texts) => search.Length == 0 || texts.Any(t => t != null && t.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
        protected ToolAction Act(string key, Action run, bool primary = false) => new ToolAction { Label = T(key), Primary = primary, Command = new RelayCommand(_ => run()) };
        protected bool Ask(string text) => Confirm != null && Confirm(text);

        // One operation at a time in the whole app; the page is drawn again when it ends, also when it fails.
        protected void Run(string busyText, Action work, Action done = null) => Current = RunCore(busyText, work, done);

        async Task RunCore(string busyText, Action work, Action done)
        {
            if (runner.IsBusy) { Message = T("Tool.Busy"); Render(); return; }
            Message = busyText;
            Exception error = null;
            await runner.RunAsync(() => { try { work(); } catch (Exception e) { error = e; } });
            Message = error == null ? "" : T("Tool.Failed", error.Message);
            if (error == null) done?.Invoke();
            Render();
        }
    }
}
