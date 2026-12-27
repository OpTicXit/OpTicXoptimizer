using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using OpTicX.App.Controls;

namespace OpTicX.App
{
    public partial class MainWindow : Window
    {
        public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(nameof(IsCompact), typeof(bool), typeof(MainWindow));
        // Sidebar shows icons only below 1200 px of window width, unless the user chose with the collapse button.
        bool? userCompact;
        public bool IsCompact { get => (bool)GetValue(IsCompactProperty); set => SetValue(IsCompactProperty, value); }

        public MainWindow()
        {
            InitializeComponent();
            // One section open at a time, so the whole menu stays in sight.
            foreach (var g in NavList.Children.OfType<NavGroup>())
                g.Toggled += (s, e) => { if (g.IsOpen) foreach (var o in NavList.Children.OfType<NavGroup>()) if (o != g) o.IsOpen = false; };
            SizeChanged += (s, e) => IsCompact = userCompact ?? ActualWidth < 1200;
            // A maximized chrome window overhangs the screen by its resize border.
            StateChanged += (s, e) => Frame.Margin = WindowState == WindowState.Maximized ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 1) : new Thickness(0);
            // Live readings run only while Home is visible and the window is not minimised.
            Loaded += (s, e) => Model?.ResumeLive();
            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Minimized) { Model?.PauseLive(); Infrastructure.Memory.GiveBack(); }
                else Model?.ResumeLive();
            };
            IsVisibleChanged += (s, e) => { if (IsVisible) Model?.ResumeLive(); else Model?.PauseLive(); };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Escape && DataContext is ViewModels.MainViewModel g && g.Guide.IsOpen) { g.Guide.Skip.Execute(null); e.Handled = true; }
                else if (e.Key == Key.Escape && Model?.Details != null) { Model.CloseDetails.Execute(null); e.Handled = true; }
                else if (e.Key == Key.Escape && Model?.ShowUpdateBanner == true && !Model.News.IsOpen) { Model.HideUpdateBanner.Execute(null); e.Handled = true; }
                if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            };
            // The state dot breathes only while the window is in front: nothing to draw behind a game.
            Activated += (s, e) => { if (Motion.Enabled && !Motion.Light) StateHalo.BeginAnimation(OpacityProperty, Breath); };
            Deactivated += (s, e) => StateHalo.BeginAnimation(OpacityProperty, null);
            Activated += (s, e) => WakeUp();
            Deactivated += (s, e) => RestSoon();
            Frame.SizeChanged += (s, e) => SpotGuide();
            PreviewMouseWheel += WheelPastInnerLists;
            MouseWheel += WheelOutsideTheList;
            DataContextChanged += (s, e) =>
            {
                Listen(e.OldValue as ViewModels.MainViewModel, false);
                Listen(e.NewValue as ViewModels.MainViewModel, true);
                ShowSection();
            };
        }

        bool retired;
        ViewModels.MainViewModel Model => retired ? null : DataContext as ViewModels.MainViewModel;

        void Listen(ViewModels.MainViewModel m, bool on)
        {
            if (m == null) return;
            m.Toast -= OnToast; m.Guide.PropertyChanged -= OnGuide; m.PropertyChanged -= OnModel;
            if (!on) return;
            m.Toast += OnToast; m.Guide.PropertyChanged += OnGuide; m.PropertyChanged += OnModel;
        }

        void OnToast(string t) => Toasts.Show(t, ToastKind.Info);

        // Guide keyboard path: focus «Siguiente» when it opens; Esc skips it.
        void OnGuide(object s, PropertyChangedEventArgs a)
        {
            if (a.PropertyName == nameof(ViewModels.GuideViewModel.Index)) SpotGuide();
            if (a.PropertyName == nameof(ViewModels.GuideViewModel.IsOpen) && Model?.Guide.IsOpen == true)
                Dispatcher.BeginInvoke(new System.Action(() => GuideNext.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        void OnModel(object s, PropertyChangedEventArgs a)
        {
            if (a.PropertyName == "CurrentContent") { PlayPageTransition(); TidySoon(); }
            if (a.PropertyName == "CurrentPage") ShowSection();
            if (a.PropertyName == "Details") ShowDetails();
        }

        // The panel slides in and takes the keyboard; closed, the keyboard goes back to the row it came from.
        IInputElement cameFrom;
        void ShowDetails()
        {
            if (Model?.Details == null)
            {
                var back = cameFrom as UIElement; cameFrom = null;
                if (back != null && back.IsVisible) back.Focus();
                return;
            }
            cameFrom = Keyboard.FocusedElement;
            Dispatcher.BeginInvoke(new System.Action(() => DetailsClose.Focus()), System.Windows.Threading.DispatcherPriority.Input);
            if (!Motion.Enabled) return;
            var d = new Duration(System.TimeSpan.FromMilliseconds(200));
            DetailsLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d));
            DetailsSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(32, 0, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        /// <summary>Takes the place of a window made with another look: where it was, how it was, and how far down its page.</summary>
        public void Follow(MainWindow old)
        {
            var r = old.RestoreBounds;
            if (!r.IsEmpty) { WindowStartupLocation = WindowStartupLocation.Manual; Left = r.Left; Top = r.Top; Width = r.Width; Height = r.Height; }
            WindowState = old.WindowState;
            userCompact = old.userCompact;
            var at = old.MainList()?.VerticalOffset ?? 0;
            Loaded += (s, e) => Dispatcher.BeginInvoke(new System.Action(() => MainList()?.ScrollToVerticalOffset(at)), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>Closes it without touching what the new window now runs.</summary>
        public void Retire() { Listen(Model, false); retired = true; Close(); }

        // The menu follows the open page, wherever the jump came from.
        void ShowSection()
        {
            if (!(DataContext is ViewModels.MainViewModel m)) return;
            foreach (var g in NavList.Children.OfType<NavGroup>()) if (g.HasCurrent = g.Holds(m.CurrentPage)) g.IsOpen = true;
        }

        static readonly DoubleAnimation Breath = MakeBreath();
        static DoubleAnimation MakeBreath()
        {
            var a = new DoubleAnimation(0.08, 0.45, new Duration(System.TimeSpan.FromMilliseconds(1100))) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            Timeline.SetDesiredFrameRate(a, 20);
            a.Freeze();
            return a;
        }

        // Guide: dims the window except the page being explained and its menu entry (the opening step has neither).
        void SpotGuide()
        {
            if (!(DataContext is ViewModels.MainViewModel m) || !m.Guide.IsOpen) return;
            var page = m.Guide.StepPage;
            var row = page == null ? null : Buttons(Frame).FirstOrDefault(b => b.IsVisible && Equals(b.CommandParameter, page));
            row?.BringIntoView();
            Dispatcher.BeginInvoke(new System.Action(() =>
            {
                var holes = new GeometryGroup { FillRule = FillRule.Nonzero };
                if (page != null)
                {
                    holes.Children.Add(Hole(PageArea, 12));
                    if (row != null) holes.Children.Add(Hole(row, 2));
                }
                GuideSpot.Data = holes;
                GuideDim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, Frame.ActualWidth, Frame.ActualHeight)), holes);
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        Geometry Hole(FrameworkElement e, double grow)
        {
            var r = e.TransformToAncestor(Frame).TransformBounds(new Rect(e.RenderSize));
            r.Inflate(grow, grow);
            return new RectangleGeometry(r, 10, 10);
        }

        static IEnumerable<Button> Buttons(DependencyObject d)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is Button b) yield return b;
                else foreach (var x in Buttons(c)) yield return x;
            }
        }

        static bool CanScroll(ScrollViewer v, int delta) => delta > 0 ? v.VerticalOffset > 0 : v.VerticalOffset < v.ScrollableHeight;
        static void Scroll(ScrollViewer v, int delta)
        {
            var lines = SystemParameters.WheelScrollLines;
            v.ScrollToVerticalOffset(v.VerticalOffset - delta / 120.0 * (lines < 0 ? v.ViewportHeight : lines * 16));
        }

        // An inner list at its end, or a closed drop-down (the wheel would change its value), passes the wheel to the page.
        void WheelPastInnerLists(object s, MouseWheelEventArgs e)
        {
            bool inner = false, combo = false;
            for (var d = e.OriginalSource as DependencyObject; d != null && d != this; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            {
                if (d is ComboBox c) { if (c.IsDropDownOpen) return; combo = true; }
                if (!(d is ScrollViewer v)) continue;
                if (CanScroll(v, e.Delta)) { if (inner || combo) { Scroll(v, e.Delta); e.Handled = true; } return; }
                inner = true;
            }
            // A list with nothing to scroll (the catalog's categories) would swallow the wheel: the page's main list takes it.
            if (combo || inner && e.OriginalSource is Visual o && Page.IsAncestorOf(o)) { ScrollMain(e.Delta); e.Handled = true; }
        }

        // Titles and buttons sit outside the list: the wheel there moves the page's main list. Overlays are not part of Page.
        void WheelOutsideTheList(object s, MouseWheelEventArgs e)
        {
            if (!(e.OriginalSource is DependencyObject d)) return;
            while (d != null && !(d is Visual)) d = LogicalTreeHelper.GetParent(d); // text runs
            if (d == null || d != PageArea && !Page.IsAncestorOf(d)) return;
            if (ScrollMain(e.Delta)) e.Handled = true;
        }

        ScrollViewer MainList() => Lists(Page).Where(x => x.IsVisible && x.ScrollableHeight > 0).OrderByDescending(x => x.ActualWidth * x.ActualHeight).FirstOrDefault();

        bool ScrollMain(int delta)
        {
            var main = MainList();
            if (main != null) Scroll(main, delta);
            return main != null;
        }

        static IEnumerable<ScrollViewer> Lists(DependencyObject d)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is ScrollViewer v) yield return v;
                foreach (var x in Lists(c)) yield return x;
            }
        }

        // Behind another program the window lets go of the graphics card: its surfaces and the driver's own data are most of the app's
        // memory. The processor draws the little that changes meanwhile; the card is back as soon as the window is in front.
        System.Windows.Threading.DispatcherTimer rest;
        void RestSoon()
        {
            if (rest == null)
            {
                rest = new System.Windows.Threading.DispatcherTimer { Interval = System.TimeSpan.FromSeconds(5) };
                rest.Tick += (s, e) => { rest.Stop(); if (!IsActive) Rest(); };
            }
            rest.Stop(); rest.Start();
        }
        public void Rest() { DrawWith(System.Windows.Interop.RenderMode.SoftwareOnly); System.GC.Collect(); } // Windows frees it some 5 s later
        public void WakeUp() { rest?.Stop(); DrawWith(System.Windows.Interop.RenderMode.Default); }
        void DrawWith(System.Windows.Interop.RenderMode mode)
        {
            if (PresentationSource.FromVisual(this) is System.Windows.Interop.HwndSource source && source.CompositionTarget.RenderMode != mode) source.CompositionTarget.RenderMode = mode;
        }
        public System.Windows.Interop.RenderMode DrawnWith => ((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this)).CompositionTarget.RenderMode;

        // Once the user stays on a page, what the previous ones left behind goes back to Windows.
        System.Windows.Threading.DispatcherTimer tidy;
        void TidySoon()
        {
            if (tidy == null)
            {
                tidy = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.SystemIdle) { Interval = System.TimeSpan.FromSeconds(5) };
                tidy.Tick += (s, e) => { tidy.Stop(); System.GC.Collect(); };
            }
            tidy.Stop(); tidy.Start();
        }

        // 180 ms fade plus a small slide on page change; nothing when Windows animations are off.
        void PlayPageTransition()
        {
            if (!Motion.Enabled) return;
            var d = new Duration(System.TimeSpan.FromMilliseconds(180));
            Page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d));
            PageSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        void OnToggleCompact(object s, RoutedEventArgs e) { userCompact = !IsCompact; IsCompact = userCompact.Value; }

        void OnMinimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        void OnMaximize(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        void OnClose(object s, RoutedEventArgs e) => Close();
        void OnDetailsBackdrop(object s, MouseButtonEventArgs e) => Model?.CloseDetails.Execute(null);
        void OnHelpBackdrop(object s, System.Windows.Input.MouseButtonEventArgs e) { if (DataContext is ViewModels.MainViewModel vm) vm.ShowHelp = false; }
    }
}
