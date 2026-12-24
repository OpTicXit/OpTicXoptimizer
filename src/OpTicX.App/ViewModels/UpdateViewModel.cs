using System;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Update;

namespace OpTicX.App.ViewModels
{
    // App update: silent check on open, manual check, and install (stage + hand off to the CLI).
    public class UpdateViewModel : ObservableObject
    {
        readonly Func<UpdateChecker> checker;
        readonly Func<AvailableUpdate, string> stage;
        readonly Action<string> startSelfUpdate;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly Action<string> toast;
        readonly Action<string> log;
        readonly RelayCommand check, install;
        AvailableUpdate available;
        string statusKey, statusArg;
        bool working, checking, asked; // asked: someone pressed the button and waits for an answer
        DateTime last = DateTime.MinValue;

        public UpdateViewModel(Func<UpdateChecker> checker, Func<AvailableUpdate, string> stage, Action<string> startSelfUpdate,
            OperationRunner runner, Localizer loc, Action<string> toast, Action<string> log)
        {
            this.checker = checker; this.stage = stage; this.startSelfUpdate = startSelfUpdate;
            this.runner = runner; this.loc = loc; this.toast = toast ?? (_ => { }); this.log = log ?? (_ => { });
            check = new RelayCommand(async _ => { await CheckAsync(false); if (!HasUpdate && !asked) toast(StatusText); }, _ => !asked && (!working || checking));
            install = new RelayCommand(async _ => await InstallAsync(), _ => available != null && !working && !runner.IsBusy);
            runner.PropertyChanged += (s, e) => install.RaiseCanExecuteChanged();
            if (loc != null) loc.LanguageChanged += (s, e) => { Raise(nameof(StatusText)); Raise(nameof(CheckText)); Raise(nameof(AvailableText)); RaiseRestart(); };
        }

        public ICommand Check => check;
        public ICommand Install => install;
        public AvailableUpdate Available { get => available; private set { if (Set(ref available, value)) { Raise(nameof(HasUpdate)); Raise(nameof(AvailableText)); RaiseRestart(); install.RaiseCanExecuteChanged(); } } }
        // Name of the active profile, for the restart warning.
        public Func<string> ProfileText { get; set; } = () => "—";
        void RaiseRestart() { Raise(nameof(NeedsRestart)); Raise(nameof(RestartText)); Raise(nameof(InstallText)); }
        // True also when it is not known: better one warning too many than a surprise restart.
        public bool NeedsRestart => available != null && available.Restart != RestartNeed.No;
        public string RestartText => !NeedsRestart ? "" : available.Restart == RestartNeed.Yes ? string.Format(T("Update.RestartWarning"), ProfileText()) : T("Update.RestartMaybe");
        public string InstallText => T(available?.Restart == RestartNeed.Yes ? "Update.InstallAndRestart" : "Update.InstallNow");
        public bool HasUpdate => available != null;
        public string AvailableText => available == null ? "" : string.Format(T("Update.Available"), available.Version.ToString(3));
        public string StatusText => statusKey == null ? "" : string.Format(T(statusKey), statusArg);
        public bool IsWorking { get => working; private set { if (Set(ref working, value)) { check.RaiseCanExecuteChanged(); install.RaiseCanExecuteChanged(); } } }

        string T(string key) => loc?.Text(key) ?? key;
        void Status(string key, string arg = null) { statusKey = key; statusArg = arg; Raise(nameof(StatusText)); }

        /// <summary>What the menu's button says: that it is looking, while someone waits for it.</summary>
        public string CheckText => T(asked ? "Update.CheckingShort" : "Update.Check");
        bool Asked { set { asked = value; Raise(nameof(CheckText)); check.RaiseCanExecuteChanged(); } }

        // silent: no status text, every error swallowed (no network is normal).
        // Pressing the button while the app looks by itself joins that check and gets its answer.
        public async Task CheckAsync(bool silent)
        {
            if (!silent && (!working || checking)) { Asked = true; Status("Update.Checking"); }
            if (working) { if (asked && checking) await current; return; }
            await (current = RunCheckAsync());
        }
        Task current = Task.CompletedTask;

        async Task RunCheckAsync()
        {
            checking = true; IsWorking = true;
            try
            {
                var u = await Task.Run(() => checker().Check());
                last = DateTime.UtcNow;
                Available = u;
                if (asked) Status(u == null ? "Update.UpToDate" : "Update.Available", u?.Version.ToString(3));
            }
            catch (Exception e)
            {
                log("update | check failed | " + e.Message);
                if (asked) Status("Update.CheckFailed");
            }
            finally { checking = false; Asked = false; IsWorking = false; }
        }

        /// <summary>The window came back after a while in the tray: the version published meanwhile shows up too.</summary>
        public Task CheckAgainAsync(TimeSpan after) => working || HasUpdate || DateTime.UtcNow - last < after ? Task.CompletedTask : CheckAsync(true);

        async Task InstallAsync()
        {
            var u = available;
            if (u == null || runner.IsBusy) return;
            IsWorking = true;
            Status("Update.Installing");
            try
            {
                var staging = await Task.Run(() => stage(u));
                log("update | staged " + u.Version.ToString(3));
                await runner.IdleAsync(); // the hand-off closes the app: never in the middle of something started during the download
                try { startSelfUpdate(staging); }
                catch (Exception e)
                {
                    log("update | hand-off failed | " + e.Message);
                    Status("Update.HandOffFailed");
                    toast(T("Update.HandOffFailed"));
                }
            }
            catch (UpdateRejectedException e)
            {
                log("update | rejected | " + e.Reason);
                Status("Update.Rejected." + e.Reason);
                toast(T("Update.Rejected." + e.Reason));
            }
            catch (Exception e)
            {
                log("update | install failed | " + e.Message);
                Status("Update.DownloadFailed");
                toast(T("Update.DownloadFailed"));
            }
            finally { IsWorking = false; }
        }
    }
}
