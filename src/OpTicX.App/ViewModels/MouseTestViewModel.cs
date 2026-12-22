using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpTicX.Engine.SystemAccess;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.App.Mouse;

namespace OpTicX.App.ViewModels
{
    // Polling-rate tester. Events come from RawMouseHook; the view refreshes the numbers on a timer, not per event.
    /// <summary>A numbered callout on the drawn mouse: badge centre (X1,Y1), line to the button at (X2,Y2).</summary>
    public class MouseSpot
    {
        public int Number { get; set; } public string Label { get; set; } public bool Seen { get; set; }
        public double X1 { get; set; } public double Y1 { get; set; } public double X2 { get; set; } public double Y2 { get; set; }
        public double BadgeLeft => X1 - 11; public double BadgeTop => Y1 - 11;
    }

    /// <summary>One bar of the Windows pointer-speed scale (1-20); bars up to the current speed are lit.</summary>
    public class SpeedBar { public double Height { get; set; } public bool Lit { get; set; } }

    public class MouseTestViewModel : ObservableObject
    {
        readonly Localizer loc;
        readonly Action<string> log;
        bool running;

        readonly IPointerSettings pointer;
        readonly Func<IReadOnlyList<PointingDeviceInfo>> devices;
        PointerState before; // what «Deshacer» puts back

        public MouseTestViewModel(Localizer loc, Action<string> log = null, IPointerSettings pointer = null, Func<IReadOnlyList<PointingDeviceInfo>> devices = null)
        {
            this.loc = loc; this.log = log;
            this.pointer = pointer ?? new WindowsPointerSettings();
            this.devices = devices ?? PointingDevices.List;
            ApplyGaming = new RelayCommand(_ => WritePointer(10, false, true), _ => PointerReadable);
            UndoGaming = new RelayCommand(_ => { var b = before; if (b != null) WritePointer(b.Speed, b.Acceleration, false); }, _ => before != null);
            ResetCheck = new RelayCommand(_ => { Check.Reset(); RefreshCheck(); });
            RefreshDevices = new RelayCommand(_ => LoadDevices());
            ReadPointer();
            loc.LanguageChanged += (s, e) => RefreshCheck();
            LoadDevices();
            ShowGamingTab = new RelayCommand(_ => ShowCheck = false);
            ShowCheckTab = new RelayCommand(_ => ShowCheck = true);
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
                if (hz > 6000) return loc.Text("Mouse.Verdict.8000", "Tu ratón llega a ~8000 Hz", "Your mouse reaches ~8000 Hz");
                var x = (Math.Round(hz / 10) * 10).ToString("0", CultureInfo.InvariantCulture);
                if (hz >= 1500)
                    return string.Format(loc.Text("Mouse.Verdict.Between", "Llega a ~{0} Hz: comprueba el software del fabricante y el puerto", "Reaches ~{0} Hz: check the maker's software and the port"), x);
                return loc.Text("Mouse.Verdict.1000", "~1000 Hz o menos", "~1000 Hz or less");
            }
        }

        public void OnEvent(long ticks) { if (running) Stats.Add(ticks); }

        // 125 Hz = 1/4 of the ring, 250 = 1/2, 500 = 3/4, 1000 Hz or more = full.
        public double HzValue => Stats.Samples < 2 || Stats.Hz <= 62.5 ? 0 : Math.Min(1, Math.Log(Stats.Hz / 62.5, 2) / 4);

        public void Refresh()
        {
            Raise(nameof(HzValue)); Raise(nameof(HzText)); Raise(nameof(PeakText)); Raise(nameof(JitterText)); Raise(nameof(Verdict));
        }
    
        // Two parts: Gaming (polling rate, pointer settings) and Chequeo (buttons, chatter, devices).
        bool showCheck;
        public bool ShowCheck { get => showCheck; set { if (Set(ref showCheck, value)) Raise(nameof(ShowGaming)); } }
        public bool ShowGaming => !showCheck;
        public ICommand ShowGamingTab { get; }
        public ICommand ShowCheckTab { get; }

        // ---- Gaming: Windows pointer settings ----
        public ICommand ApplyGaming { get; }
        public ICommand UndoGaming { get; }
        public bool PointerReadable { get; private set; }
        string pointerText = "", pointerVerdict = "";
        public string PointerText { get => pointerText; private set => Set(ref pointerText, value); }
        public string PointerVerdict { get => pointerVerdict; private set => Set(ref pointerVerdict, value); }

        public IReadOnlyList<SpeedBar> SpeedBars { get => speedBars; private set => Set(ref speedBars, value); }
        IReadOnlyList<SpeedBar> speedBars = Bars(0);
        static IReadOnlyList<SpeedBar> Bars(int speed) => Enumerable.Range(1, 20).Select(i => new SpeedBar { Height = 6 + i * 2, Lit = i <= speed }).ToList();

        void ReadPointer()
        {
            try
            {
                var p = pointer.Read();
                PointerReadable = true;
                PointerText = string.Format(loc.Text("Mouse.PointerNow"), p.Speed, loc.Text(p.Acceleration ? "Mouse.On" : "Mouse.Off"), p.ScrollLines);
                PointerVerdict = loc.Text(p.Speed == 10 && !p.Acceleration ? "Mouse.PointerGood" : "Mouse.PointerAdvice");
                SpeedBars = Bars(p.Speed);
            }
            catch (Exception e) { PointerReadable = false; SpeedBars = Bars(0); PointerText = loc.Text("Mouse.PointerUnreadable"); log?.Invoke("error | mouse pointer | " + e.Message); }
            Raise(nameof(PointerReadable));
        }

        void WritePointer(int speed, bool accel, bool remember)
        {
            try
            {
                var now = pointer.Read();
                pointer.Write(speed, accel);
                before = remember ? (before ?? now) : null; // a second Apply keeps the user's original values
                log?.Invoke("mouse | pointer | speed " + now.Speed + " -> " + speed + ", accel " + now.Acceleration + " -> " + accel);
            }
            catch (Exception e) { Error = loc.Text("Mouse.PointerFailed"); log?.Invoke("error | mouse pointer | " + e.Message); }
            ((RelayCommand)UndoGaming).RaiseCanExecuteChanged();
            ReadPointer();
        }

        // ---- Check and maintenance ----
        public MouseCheck Check { get; } = new MouseCheck();
        public ICommand ResetCheck { get; }
        public ICommand RefreshDevices { get; }
        IReadOnlyList<string> buttonLines = new string[0], deviceLines = new string[0];
        string chatterText = "";
        public IReadOnlyList<string> ButtonLines { get => buttonLines; private set => Set(ref buttonLines, value); }
        public string ChatterText { get => chatterText; private set => Set(ref chatterText, value); }
        public IReadOnlyList<string> DeviceLines { get => deviceLines; private set => Set(ref deviceLines, value); }

        public void ButtonDown(string button, long ms) { Check.Down(button, ms); Held = button; RefreshCheck(); }
        public void ButtonUp(string button, long ms) { Check.Up(button, ms); Held = null; }
        string held;
        /// <summary>The button down right now: its zone on the drawing turns cyan.</summary>
        public string Held { get => held; set => Set(ref held, value); }
        public void WheelMoved(int delta) { Check.Wheel(delta); RefreshCheck(); }

        public IReadOnlyList<MouseSpot> Spots { get => spots; private set => Set(ref spots, value); }
        IReadOnlyList<MouseSpot> spots = new MouseSpot[0];

        IReadOnlyList<MouseSpot> BuildSpots()
        {
            MouseSpot S(int n, string key, bool seen, double x1, double y1, double x2, double y2) => new MouseSpot { Number = n, Label = loc.Text("Mouse.Btn." + key), Seen = seen, X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 };
            return new List<MouseSpot>
            {
                S(1, "Left", Check.Seen("Left"), 40, 50, 118, 60),
                S(2, "Right", Check.Seen("Right"), 260, 50, 182, 60),
                S(3, "Middle", Check.Seen("Middle"), 260, 95, 152, 50),
                S(4, "XButton2", Check.Seen("XButton2"), 40, 120, 89, 131),
                S(5, "XButton1", Check.Seen("XButton1"), 40, 170, 89, 159),
                S(6, "Wheel", Check.Seen("WheelUp") || Check.Seen("WheelDown"), 260, 140, 157, 70),
            };
        }

        public void RefreshCheck()
        {
            Spots = BuildSpots();
            ButtonLines = MouseCheck.All.Select(b => (Check.Seen(b) ? "✓ " : "○ ") + loc.Text("Mouse.Btn." + b)
                + (Check.Presses(b) > 0 ? " · " + Check.Presses(b) : "")).ToList();
            var bad = Check.Chattering.ToList();
            ChatterText = bad.Count == 0 ? loc.Text("Mouse.ChatterNone")
                : string.Format(loc.Text("Mouse.ChatterFound"), string.Join(", ", bad.Select(b => loc.Text("Mouse.Btn." + b) + " (" + Check.Chatter(b) + ")")));
        }

        void LoadDevices()
        {
            try
            {
                var list = devices();
                DeviceLines = list.Count == 0 ? new[] { loc.Text("Mouse.NoDevices") }
                    : list.Select(d => (d.Ok ? "✓ " : "⚠ ") + d.Name + (string.IsNullOrWhiteSpace(d.Manufacturer) ? "" : " · " + d.Manufacturer)
                        + (d.Ok ? "" : " · " + loc.Text("Mouse.DeviceProblem") + " (" + d.Status + ")")).ToList();
            }
            catch (Exception e) { DeviceLines = new[] { loc.Text("Mouse.NoDevices") }; log?.Invoke("error | mouse devices | " + e.Message); }
            RefreshCheck();
        }
}
}
