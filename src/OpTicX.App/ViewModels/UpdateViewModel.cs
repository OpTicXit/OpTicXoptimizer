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
        bool working;

        public UpdateViewModel(Func<UpdateChecker> checker, Func<AvailableUpdate, string> stage, Action<string> startSelfUpdate,
            OperationRunner runner, Localizer loc, Action<string> toast, Action<string> log)
        {
            this.checker = checker; this.stage = stage; this.startSelfUpdate = startSelfUpdate;
            this.runner = runner; this.loc = loc; this.toast = toast ?? (_ => { }); this.log = log ?? (_ => { });
            check = new RelayCommand(async _ => await CheckAsync(false), _ => !working);
            install = new RelayCommand(async _ => await InstallAsync(), _ => available != null && !working && !runner.IsBusy);
            runner.PropertyChanged += (s, e) => install.RaiseCanExecuteChanged();
            if (loc != null) loc.LanguageChanged += (s, e) => { Raise(nameof(StatusText)); Raise(nameof(AvailableText)); };
        }

        public ICommand Check => check;
        public ICommand Install => install;
        public AvailableUpdate Available { get => available; private set { if (Set(ref available, value)) { Raise(nameof(HasUpdate)); Raise(nameof(AvailableText)); install.RaiseCanExecuteChanged(); } } }
        public bool HasUpdate => available != null;
        public string AvailableText => available == null ? "" : string.Format(T("Update.Available"), available.Version.ToString(3));
        public string StatusText => statusKey == null ? "" : string.Format(T(statusKey), statusArg);
        public bool IsWorking { get => working; private set { if (Set(ref working, value)) { check.RaiseCanExecuteChanged(); install.RaiseCanExecuteChanged(); } } }

        string T(string key) => loc?.Text(key) ?? key;
        void Status(string key, string arg = null) { statusKey = key; statusArg = arg; Raise(nameof(StatusText)); }

        // silent: no status text, every error swallowed (no network is normal).
        public async Task CheckAsync(bool silent)
        {
            if (working) return;
            IsWorking = true;
            if (!silent) Status("Update.Checking");
            try
            {
                var u = await Task.Run(() => checker().Check());
                Available = u;
                if (!silent) Status(u == null ? "Update.UpToDate" : "Update.Available", u?.Version.ToString(3));
            }
            catch (Exception e)
            {
                log("update | check failed | " + e.Message);
                if (!silent) Status("Update.CheckFailed");
            }
            finally { IsWorking = false; }
        }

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
