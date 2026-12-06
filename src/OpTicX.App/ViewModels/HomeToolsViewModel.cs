using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Tools;

namespace OpTicX.App.ViewModels
{
    public class ProcessRow { public string Text { get; set; } public ICommand End { get; set; } }

    public class StartupRow : ObservableObject
    {
        readonly Action<StartupRow, bool> toggle;
        bool enabled;
        public StartupRow(StartupItem item, Action<StartupRow, bool> toggle) { Item = item; enabled = item.Enabled; this.toggle = toggle; }
        public StartupItem Item { get; }
        public string Name => Item.Name;
        public string Where => Item.Where;
        public bool Enabled { get => enabled; set { if (value != enabled) toggle(this, value); } }
        internal void Show(bool v) { enabled = v; Raise(nameof(Enabled)); }
    }

    /// <summary>The Home page tools: temp file cleanup, top processes and startup programs. Nothing is read until asked.</summary>
    public class HomeToolsViewModel : ObservableObject
    {
        readonly Localizer loc;
        readonly Func<string, bool> confirm;
        readonly Action<string> log;
        readonly ITempCleaner cleaner;
        readonly IProcessList processes;
        readonly IStartupItems startup;
        CleanResult found;
        string cleanText = "", procText = "", startupText = "";
        bool busy;
        IReadOnlyList<ProcessRow> processRows = new ProcessRow[0];
        IReadOnlyList<StartupRow> startupRows = new StartupRow[0];

        public HomeToolsViewModel(Localizer loc, Func<string, bool> confirm, Action<string> log, ITempCleaner cleaner, IProcessList processes, IStartupItems startup)
        {
            this.loc = loc; this.confirm = confirm; this.log = log; this.cleaner = cleaner; this.processes = processes; this.startup = startup;
            ScanClean = new RelayCommand(_ => { var __ = ScanAsync(); }, _ => !busy);
            RunClean = new RelayCommand(_ => { var __ = CleanAsync(); }, _ => !busy && found?.Files > 0);
            ShowProcesses = new RelayCommand(_ => { var __ = LoadProcessesAsync(); }, _ => !busy);
            ShowStartup = new RelayCommand(_ => { var __ = LoadStartupAsync(); }, _ => !busy);
        }

        public ICommand ScanClean { get; }
        public ICommand RunClean { get; }
        public ICommand ShowProcesses { get; }
        public ICommand ShowStartup { get; }
        public string CleanText { get => cleanText; private set => Set(ref cleanText, value); }
        public string ProcessText { get => procText; private set => Set(ref procText, value); }
        public string StartupText { get => startupText; private set => Set(ref startupText, value); }
        public IReadOnlyList<ProcessRow> ProcessRows { get => processRows; private set => Set(ref processRows, value); }
        public IReadOnlyList<StartupRow> StartupRows { get => startupRows; private set => Set(ref startupRows, value); }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string Size(long b) => b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0", Inv) + " GB" : (b / 1048576.0).ToString("0", Inv) + " MB";

        async Task<T> Work<T>(Func<T> f)
        {
            busy = true; Requery();
            try { return await Task.Run(f); }
            finally { busy = false; Requery(); }
        }

        void Requery() { foreach (var c in new[] { ScanClean, RunClean, ShowProcesses, ShowStartup }) (c as RelayCommand)?.RaiseCanExecuteChanged(); }

        // ---- temp files ----
        public async Task ScanAsync()
        {
            if (busy) return;
            try
            {
                found = await Work(() => cleaner.Scan());
                CleanText = found.Files == 0 ? loc.Text("Home.Clean.Nothing") : string.Format(loc.Text("Home.Clean.Found"), found.Files, Size(found.Bytes));
            }
            catch (Exception e) { CleanText = e.Message; }
            Requery();
        }

        public async Task CleanAsync()
        {
            if (busy || found == null || found.Files == 0) return;
            if (confirm == null || !confirm(string.Format(loc.Text("Home.Clean.Confirm"), found.Files, Size(found.Bytes)))) return;
            try
            {
                var r = await Work(() => cleaner.Clean());
                log?.Invoke("clean | temp | " + r.Files + " files, " + r.Bytes + " bytes, " + r.Skipped + " in use");
                CleanText = string.Format(loc.Text("Home.Clean.Done"), Size(r.Bytes), r.Skipped);
            }
            catch (Exception e) { CleanText = e.Message; }
            found = null;
            Requery();
        }

        // ---- processes ----
        public async Task LoadProcessesAsync()
        {
            if (busy) return;
            try
            {
                var top = await Work(() => processes.Top(8));
                ProcessRows = top.Select(g => new ProcessRow
                {
                    Text = g.Name + (g.Count > 1 ? " (" + g.Count + ")" : "") + " · " + Size(g.MemoryBytes),
                    End = new RelayCommand(_ => { var __ = EndAsync(g.Name); }),
                }).ToList();
                ProcessText = loc.Text("Home.Proc.Info");
            }
            catch (Exception e) { ProcessText = e.Message; }
        }

        public async Task EndAsync(string name)
        {
            if (busy || confirm == null || !confirm(string.Format(loc.Text("Home.Proc.Confirm"), name))) return;
            string err;
            try { err = await Work(() => processes.End(name)); } catch (Exception e) { err = e.Message; }
            log?.Invoke("process | end | " + name + " | " + (err ?? "ok"));
            await LoadProcessesAsync();
            ProcessText = err == null ? string.Format(loc.Text("Home.Proc.Ended"), name) : string.Format(loc.Text("Home.Proc.Failed"), name, err);
        }

        // ---- startup ----
        public async Task LoadStartupAsync()
        {
            if (busy) return;
            try
            {
                var items = await Work(() => startup.List());
                StartupRows = items.Select(i => new StartupRow(i, Toggle)).ToList();
                StartupText = items.Count == 0 ? loc.Text("Home.Startup.None") : loc.Text("Home.Startup.Info");
            }
            catch (Exception e) { StartupText = e.Message; }
        }

        void Toggle(StartupRow row, bool on)
        {
            try
            {
                startup.SetEnabled(row.Item, on);
                log?.Invoke("startup | " + row.Where + " | " + row.Name + " | " + (on ? "on" : "off"));
                row.Show(on);
                StartupText = loc.Text("Home.Startup.Info");
            }
            catch (Exception e)
            {
                row.Show(!on);
                StartupText = string.Format(loc.Text("Home.Startup.Failed"), row.Name, e.Message);
            }
        }
    }
}
