using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using OpTicX.App.Controls;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    // Welcome at the first sign-in after an OpTicX ISO install. Nothing is installed or applied until the user presses the button for it.
    public partial class FirstBootWindow : Window
    {
        readonly Func<string, string> text;
        readonly Action connect, restart;
        readonly Func<bool> online;
        readonly bool smooth = Motion.Enabled && !Motion.DrawnByCpu;
        readonly List<(UIElement Panel, string Title)> parts = new List<(UIElement, string)>();
        FirstBootViewModel vm;
        DispatcherTimer beat, count;
        int part;
        bool working, done;

        public bool Review { get; private set; } // the user wants to see the profile's settings one by one
        public bool Restarting { get; private set; }

        /// <summary>Shows at once, before OpTicX has read the PC; <see cref="Ready"/> unlocks the choices.</summary>
        public FirstBootWindow(Func<string, string> text, Action connect, Action restart, Func<bool> online = null)
        {
            InitializeComponent();
            this.text = text; this.connect = connect; this.restart = restart;
            this.online = online ?? NetworkInterface.GetIsNetworkAvailable;
            Heading.Text = text("FirstBoot.Title");
            Message.Text = text("FirstBoot.Intro");
            Name(MainButton, "FirstBoot.Loading"); MainButton.IsEnabled = false;
            Name(LaterButton, "FirstBoot.Later"); Name(SkipButton, "FirstBoot.Later"); Name(BackButton, "FirstBoot.Back");
            Name(ReviewButton, "FirstBoot.Review"); Name(ConnectButton, "FirstBoot.Connect");
            LaptopName.Text = text("FirstBoot.Laptop"); LaptopDesc.Text = text("FirstBoot.LaptopText");
            DesktopName.Text = text("FirstBoot.Desktop"); DesktopDesc.Text = text("FirstBoot.DesktopText");
            Describe(LaptopCard, LaptopName.Text, LaptopDesc.Text); Describe(DesktopCard, DesktopName.Text, DesktopDesc.Text);
            foreach (var c in Cards)
            {
                var lines = ((Panel)c.Content).Children.OfType<TextBlock>().ToList();
                lines[0].Text = text("FirstBoot.Disk." + c.Tag); lines[1].Text = text("FirstBoot.Disk." + c.Tag + ".Text");
                Describe(c, lines[0].Text, lines[1].Text);
            }
            DiskNote.Text = text("FirstBoot.DiskNote");
            WallTitle.Text = text("FirstBoot.Wall"); ColorsTitle.Text = text("FirstBoot.Colors"); StartTitle.Text = text("FirstBoot.StartMenu");
            foreach (var (card, key) in new[] { (ColorsDark, "Dark"), (ColorsLight, "Light"), (StartCenter, "Center"), (StartLeft, "Left") })
            {
                ((TextBlock)card.Content).Text = text("FirstBoot." + key); Describe(card, text("FirstBoot." + key), null);
                card.Checked += (s, e) => Preview();
            }
            ColorsDark.IsChecked = StartCenter.IsChecked = true;
            AutomationProperties.SetName(WorkBar, "OpTicX");
            Parts.Visibility = Visibility.Collapsed;
            NetworkChange.NetworkAvailabilityChanged += OnNetwork;
            Closed += (s, e) => { if (vm != null) vm.PropertyChanged -= OnStep; beat?.Stop(); count?.Stop(); NetworkChange.NetworkAvailabilityChanged -= OnNetwork; };
            // Half-applied settings: wait for the end. After it, the only way out is the restart.
            Closing += (s, e) => { e.Cancel = working || (done && !Restarting); if (done && !Restarting) Restart(); };
            ShowNetwork();
            Loaded += (s, e) => Enter();
        }

        IEnumerable<RadioButton> Cards => DiskCards.Children.OfType<RadioButton>();
        static void Describe(DependencyObject o, string name, string help) { AutomationProperties.SetName(o, name ?? ""); AutomationProperties.SetHelpText(o, help ?? ""); }

        public void Ready(FirstBootViewModel ready)
        {
            vm = ready;
            foreach (var id in OpTicX.Engine.Catalog.CatalogValidator.KnownProfiles.Concat(new[] { "" })) ProfileCards.Children.Add(ProfileCard(id));
            ProfileNote.Text = string.Format(text("FirstBoot.PickedNote"), vm.NameOf(vm.Picked));
            MenuList.ItemsSource = vm.Menus;
            Gallery.DataContext = vm.Walls;
            (vm.Laptop ? LaptopCard : DesktopCard).IsChecked = true;
            Cards.First(c => (string)c.Tag == vm.Disk).IsChecked = true;
            ProgramList.ItemsSource = vm.Programs;
            SettingList.ItemsSource = vm.Settings;
            parts.Add((UsePart, "FirstBoot.Use")); parts.Add((DiskPart, "FirstBoot.Disk")); parts.Add((ProfilePart, "FirstBoot.ProfileTitle"));
            if (vm.Programs.Count > 0) parts.Add((ProgramsPart, "FirstBoot.Programs"));
            if (vm.HasLook) parts.Add((LookPart, "FirstBoot.LookTitle"));
            if (vm.Settings.Count > 0) parts.Add((SettingsPart, "FirstBoot.Settings"));
            ShowNetwork();
            vm.PropertyChanged += OnStep;
            Name(MainButton, "FirstBoot.Start"); MainButton.IsEnabled = true; MainButton.Focus();
        }

        RadioButton ProfileCard(string id)
        {
            var name = id == "" ? text("FirstBoot.NoProfile") : vm.NameOf(id); var what = text(id == "" ? "FirstBoot.NoProfileText" : "Prof.Desc." + id);
            var note = new TextBlock { Text = what, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Text.Secondary");
            var c = new RadioButton { Tag = id, GroupName = "Profile", Style = (Style)Resources["UseCard"], Margin = new Thickness(0, 0, 10, 10), IsChecked = id == vm.Picked,
                Content = new StackPanel { Children = { new TextBlock { Text = name, FontSize = 17, FontWeight = FontWeights.SemiBold }, note } } };
            Describe(c, name, what);
            c.Checked += (s, e) => ReviewButton.IsEnabled = id != "";
            return c;
        }

        string PickedProfile => (string)ProfileCards.Children.OfType<RadioButton>().First(c => c.IsChecked == true).Tag;

        void Preview()
        {
            var light = ColorsLight.IsChecked == true;
            PreviewBar.Background = new SolidColorBrush(light ? Color.FromRgb(0xE9, 0xEE, 0xF6) : Color.FromRgb(0x14, 0x18, 0x24));
            PreviewSearch.Background = new SolidColorBrush(light ? Colors.White : Color.FromRgb(0x2C, 0x33, 0x45));
            PreviewStart.HorizontalAlignment = StartLeft.IsChecked == true ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        }

        void ShowPart(int n)
        {
            part = n;
            for (var i = 0; i < parts.Count; i++) parts[i].Panel.Visibility = i == n ? Visibility.Visible : Visibility.Collapsed;
            PartText.Text = string.Format(text("FirstBoot.Part"), n + 1, parts.Count);
            ChooseTitle.Text = text(parts[n].Title);
            Name(ApplyButton, n == parts.Count - 1 ? "FirstBoot.Apply" : "FirstBoot.Next");
            var battery = PowerStatus.OnBattery();
            Note.Text = (battery ? text("FirstBoot.PlugIn") + " " : "") + text("FirstBoot.Note");
            Note.Visibility = n == parts.Count - 1 ? Visibility.Visible : Visibility.Collapsed;
            Scroller.ScrollToTop();
            if (smooth) Fade(parts[n].Panel, 0, 250);
            ApplyButton.Focus();
        }

        void Name(Button b, string key) { b.Content = text(key); AutomationProperties.SetName(b, text(key) ?? ""); }
        void OnStep(object s, System.ComponentModel.PropertyChangedEventArgs e) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!working) return;
            Heading.Text = vm.Step;
            Message.Text = string.Format(text("FirstBoot.Part"), vm.At, vm.Total) + ". " + (vm.Detail == null ? "" : vm.Detail + "\n") + text("FirstBoot.Wait");
            WorkBar.Value = vm.Done;
        }));
        void OnNetwork(object s, NetworkAvailabilityEventArgs e) => Dispatcher.BeginInvoke(new Action(ShowNetwork));

        // The same live readings as Home, in the corner of every screen of the welcome.
        public void ShowParts(HomeViewModel home)
        {
            if (home == null) return;
            Parts.Visibility = Visibility.Visible;
            void Battery()
            {
                var b = PowerStatus.BatteryPercent();
                BatteryCell.Visibility = b.HasValue ? Visibility.Visible : Visibility.Collapsed;
                BatteryTitle.Text = text("FirstBoot.Battery"); BatteryText.Text = b + " %"; BatteryBar.Value = (b ?? 0) / 100.0;
                BatteryNote.Text = text(PowerStatus.OnBattery() ? "FirstBoot.OnBattery" : "FirstBoot.Plugged");
            }
            System.ComponentModel.PropertyChangedEventHandler changed = (s, e) => { if (e.PropertyName == nameof(HomeViewModel.Meters)) Battery(); };
            Parts.DataContext = home; Battery();
            home.PropertyChanged += changed; Closed += (s, e) => home.PropertyChanged -= changed;
        }

        void ShowNetwork()
        {
            var on = online();
            var remote = vm?.Programs.Where(p => p.NeedsInternet).ToList() ?? new List<FirstBootItem>();
            foreach (var p in remote) p.Enabled = on; // offline it could only fail, slowly
            var local = vm != null && remote.Count < vm.Programs.Count;
            ProgramsNote.Text = text(local ? "FirstBoot.ProgramsLocal" : on ? "FirstBoot.ProgramsNote" : "FirstBoot.Offline");
            ConnectButton.Visibility = on || (vm != null && remote.Count == 0) ? Visibility.Collapsed : Visibility.Visible;
        }

        // The four facets fly in and close the diamond. Without animations everything is just there.
        void Enter()
        {
            GlowA.Opacity = GlowB.Opacity = 1;
            if (!smooth) return;
            Fade(GlowA, 0, 1200); Fade(GlowB, 300, 1400);
            Fly(FacetTop, TopMove, TranslateTransform.YProperty, -60, 100); Fly(FacetRight, RightMove, TranslateTransform.XProperty, 60, 170);
            Fly(FacetBottom, BottomMove, TranslateTransform.YProperty, 60, 240); Fly(FacetLeft, LeftMove, TranslateTransform.XProperty, -60, 310);
            Fade(Heading, 650, 500); Fade(Message, 760, 500); Fade(StageActions, 870, 500);
        }

        // While it works: the diamond opens and closes, one facet after another.
        // Drawn by the processor, one facet dims every 700 ms instead: it shows life and costs almost nothing.
        void Pulse(bool on)
        {
            if (!smooth)
            {
                var facets = new UIElement[] { FacetTop, FacetRight, FacetBottom, FacetLeft }; var n = 0;
                beat?.Stop(); beat = null;
                foreach (var f in facets) f.Opacity = 1;
                if (!on || !Motion.Enabled) return;
                beat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                beat.Tick += (s, e) => { facets[n].Opacity = 1; n = (n + 1) % 4; facets[n].Opacity = 0.35; };
                beat.Start();
                return;
            }
            void Loop(TranslateTransform m, DependencyProperty p, double to, int at)
            {
                if (!on) { m.BeginAnimation(p, null); return; }
                var k = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromMilliseconds(2400) };
                var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
                k.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(at)), ease));
                k.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(at + 600)), ease));
                k.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(at + 1200)), ease));
                m.BeginAnimation(p, k);
            }
            Loop(TopMove, TranslateTransform.YProperty, -9, 0); Loop(RightMove, TranslateTransform.XProperty, 9, 200);
            Loop(BottomMove, TranslateTransform.YProperty, 9, 400); Loop(LeftMove, TranslateTransform.XProperty, -9, 600);
        }

        IEasingFunction Ease => (IEasingFunction)Resources["Out"];
        void Fly(UIElement e, TranslateTransform m, DependencyProperty p, double from, int at)
        {
            Fade(e, at, 250);
            // Stop: the working animation takes over the same transforms.
            m.BeginAnimation(p, new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(500)) { BeginTime = TimeSpan.FromMilliseconds(at), EasingFunction = Ease, FillBehavior = FillBehavior.Stop });
        }
        void Fade(UIElement e, int at, int ms)
        {
            e.Opacity = 0;
            e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(at), EasingFunction = Ease });
        }

        void Show(UIElement on, UIElement off)
        {
            off.Visibility = Visibility.Collapsed; on.Visibility = Visibility.Visible;
            if (smooth) Fade(on, 0, 350);
        }

        void OnMain(object s, RoutedEventArgs e)
        {
            if (done) { Restart(); return; }
            Show(Choose, Stage);
            ShowPart(0);
        }

        void OnConnect(object s, RoutedEventArgs e) { Topmost = false; connect(); } // Windows' network list opens over this window
        void OnReview(object s, RoutedEventArgs e) { vm.Profile = PickedProfile; Review = true; Close(); }
        void OnBack(object s, RoutedEventArgs e) { if (part > 0) ShowPart(part - 1); else Show(Stage, Choose); }
        void OnNext(object s, RoutedEventArgs e) { if (part < parts.Count - 1) ShowPart(part + 1); else Apply(); }
        void OnLater(object s, RoutedEventArgs e) => Close();

        async void Apply()
        {
            vm.ApplyProfile = PickedProfile != "";
            if (vm.ApplyProfile) vm.Profile = PickedProfile;
            vm.Light = ColorsLight.IsChecked == true; vm.StartLeft = StartLeft.IsChecked == true;
            vm.Laptop = LaptopCard.IsChecked == true;
            vm.Disk = (string)Cards.First(c => c.IsChecked == true).Tag;
            working = true; Topmost = true;
            StageActions.Visibility = Visibility.Collapsed;
            Heading.Text = "";
            Message.Text = text("FirstBoot.Wait");
            WorkBar.Value = 0; WorkBar.Visibility = Visibility.Visible;
            Show(Stage, Choose);
            Pulse(true);
            try { await vm.RunAsync(); }
            finally { working = false; Pulse(false); }
            done = true;
            Heading.Text = text("FirstBoot.Done");
            WorkBar.Visibility = LaterButton.Visibility = Visibility.Collapsed;
            Name(MainButton, "FirstBoot.Restart");
            StageActions.Visibility = Visibility.Visible;
            MainButton.Focus();
            CountDown(vm.Failed.Count == 0 ? 20 : 45); // longer when there is something to read
        }

        void CountDown(int left)
        {
            void Say() => Message.Text = (vm.Failed.Count == 0 ? "" : string.Format(text("FirstBoot.Failed"), string.Join(", ", vm.Failed)) + "\n") + string.Format(text("FirstBoot.Countdown"), left);
            AutomationProperties.SetLiveSetting(Message, AutomationLiveSetting.Off); // a screen reader must not read every second
            Say();
            count = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            count.Tick += (s, e) => { left--; if (left > 0) Say(); else Restart(); };
            count.Start();
        }

        // This screen stays until Windows closes it: nothing else opens before the restart.
        void Restart()
        {
            if (Restarting) return;
            Restarting = true;
            count?.Stop();
            Heading.Text = text("FirstBoot.Restarting"); Message.Text = "";
            StageActions.Visibility = Visibility.Collapsed;
            Pulse(true);
            restart();
        }
    }
}
