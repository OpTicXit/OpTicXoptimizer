using System;
using System.Globalization;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.App.Mouse;

namespace OpTicX.App.ViewModels
{
    // Polling-rate tester. Events come from RawMouseHook; the view refreshes the numbers on a timer, not per event.
    public class MouseTestViewModel : ObservableObject
    {
        readonly Localizer loc;
        readonly Action<string> log;
        bool running;

        public MouseTestViewModel(Localizer loc, Action<string> log = null)
        {
            this.loc = loc; this.log = log;
            Start = new RelayCommand(_ => { Error = null; Stats.Reset(); IsRunning = true; Refresh(); }, _ => !IsRunning);
            Stop = new RelayCommand(_ => IsRunning = false, _ => IsRunning);
        }

        public PollingStats Stats { get; } = new PollingStats();
        public ICommand Start { get; }
        public ICommand Stop { get; }

        string error;
        // Set by the view when the Raw Input hook cannot be created; cleared on the next Start.
        public string Error { get => error; set { if (Set(ref error, value)) Raise(nameof(HasError)); } }
        // Localized text for the UI; the technical (English) detail only goes to the app log.
        public void ReportError(string localizedMessage, string detail) { Error = localizedMessage; log?.Invoke("error | mouse-test | " + detail); }
        public bool HasError => !string.IsNullOrEmpty(error);

        public bool IsRunning
        {
            get => running;
            private set { if (Set(ref running, value)) { ((RelayCommand)Start).RaiseCanExecuteChanged(); ((RelayCommand)Stop).RaiseCanExecuteChanged(); } }
        }

        // "—" until something was measured: never show 0 Hz / 0 µs for a mouse nobody moved.
        public string HzText => Stats.Samples < 2 ? "—" : Math.Round(Stats.Hz).ToString("0", CultureInfo.InvariantCulture) + " Hz";
        public string PeakText => Stats.Samples < 2 || Stats.PeakHz <= 0 ? "—" : Math.Round(Stats.PeakHz).ToString("0", CultureInfo.InvariantCulture) + " Hz";
        public string JitterText => Stats.Samples < 2 ? "—" : Stats.JitterMicroseconds.ToString("0", CultureInfo.InvariantCulture) + " µs";

        public string Verdict
        {
            get
            {
                if (Stats.Samples < 2) return "";
                var hz = Stats.Hz;
                var es = loc.Language == "es";
                if (hz > 6000) return es ? "Tu ratón llega a ~8000 Hz" : "Your mouse reaches ~8000 Hz";
                var x = (Math.Round(hz / 10) * 10).ToString("0", CultureInfo.InvariantCulture);
                if (hz >= 1500)
                    return es ? $"Llega a ~{x} Hz: comprueba el software del fabricante y el puerto" : $"Reaches ~{x} Hz: check the maker's software and the port";
                return es ? "~1000 Hz o menos" : "~1000 Hz or less";
            }
        }

        public void OnEvent(long ticks) { if (running) Stats.Add(ticks); }

        public void Refresh()
        {
            Raise(nameof(HzText)); Raise(nameof(PeakText)); Raise(nameof(JitterText)); Raise(nameof(Verdict));
        }
    }
}
