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
            SizeChanged += (s, e) => IsCompact = userCompact ?? ActualWidth < 1200;
            // A maximized chrome window overhangs the screen by its resize border.
            StateChanged += (s, e) => Frame.Margin = WindowState == WindowState.Maximized ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 1) : new Thickness(0);
            // Live readings run only while Home is visible and the window is not minimised.
            Loaded += (s, e) => (DataContext as ViewModels.MainViewModel)?.ResumeLive();
            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Minimized) (DataContext as ViewModels.MainViewModel)?.PauseLive();
                else (DataContext as ViewModels.MainViewModel)?.ResumeLive();
            };
            IsVisibleChanged += (s, e) => { var m = DataContext as ViewModels.MainViewModel; if (IsVisible) m?.ResumeLive(); else m?.PauseLive(); };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Escape && DataContext is ViewModels.MainViewModel g && g.Guide.IsOpen) { g.Guide.Skip.Execute(null); e.Handled = true; }
                if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            };
            // The state dot breathes only while the window is in front: nothing to draw behind a game.
            Activated += (s, e) => { if (Motion.Enabled) StateHalo.BeginAnimation(OpacityProperty, Breath); };
            Deactivated += (s, e) => StateHalo.BeginAnimation(OpacityProperty, null);
            Frame.SizeChanged += (s, e) => SpotGuide();
            PreviewMouseWheel += WheelPastInnerLists;
            MouseWheel += WheelOutsideTheList;
            DataContextChanged += (s, e) =>
            {
                if (e.NewValue is ViewModels.MainViewModel m)
                {
                    m.Toast += t => Toasts.Show(t, ToastKind.Info);
                    // Guide keyboard path: focus «Siguiente» when it opens; Esc skips it.
                    m.Guide.PropertyChanged += (_, a) =>
                    {
                        if (a.PropertyName == nameof(ViewModels.GuideViewModel.Index)) SpotGuide();
                        if (a.PropertyName == nameof(ViewModels.GuideViewModel.IsOpen) && m.Guide.IsOpen)
                            Dispatcher.BeginInvoke(new System.Action(() => GuideNext.Focus()), System.Windows.Threading.DispatcherPriority.Input);
                    };
                }
                if (e.NewValue is INotifyPropertyChanged n)
                    n.PropertyChanged += (_, a) => { if (a.PropertyName == "CurrentContent") { PlayPageTransition(); FoldNav(); } };
                FoldNav();
            };
            // One group open at a time, so the whole menu fits without scrolling.
            SecGeneral.Checked += OnlyThisGroup; SecOptimize.Checked += OnlyThisGroup; SecGame.Checked += OnlyThisGroup; SecHardware.Checked += OnlyThisGroup; SecSystem.Checked += OnlyThisGroup;
        }

        System.Collections.Generic.IEnumerable<KeyValuePair<System.Windows.Controls.Primitives.ToggleButton, System.Windows.Controls.Panel>> NavGroups()
        {
            var all = ((System.Windows.Controls.Panel)SecGeneral.Parent).Children;
            for (var i = 0; i + 1 < all.Count; i++)
                if (all[i] is System.Windows.Controls.Primitives.ToggleButton t && all[i + 1] is System.Windows.Controls.Panel p) yield return new KeyValuePair<System.Windows.Controls.Primitives.ToggleButton, System.Windows.Controls.Panel>(t, p);
        }

        void OnlyThisGroup(object sender, RoutedEventArgs e)
        {
            foreach (var g in NavGroups()) if (g.Key != sender) g.Key.IsChecked = false;
        }

        /// <summary>Opens the group of the page on screen; pages outside the groups (Settings) leave the menu as it is.</summary>
        void FoldNav()
        {
            if (!(DataContext is ViewModels.MainViewModel m)) return;
            var mine = NavGroups().FirstOrDefault(g => g.Value.Children.OfType<System.Windows.Controls.Button>().Any(b => Equals(b.CommandParameter, m.CurrentPage)));
            if (mine.Key != null) foreach (var g in NavGroups()) g.Key.IsChecked = g.Key == mine.Key;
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
            if (combo) { ScrollMain(e.Delta); e.Handled = true; }
        }

        // Titles and buttons sit outside the list: the wheel there moves the page's main list. Overlays are not part of Page.
        void WheelOutsideTheList(object s, MouseWheelEventArgs e)
        {
            if (!(e.OriginalSource is DependencyObject d)) return;
            while (d != null && !(d is Visual)) d = LogicalTreeHelper.GetParent(d); // text runs
            if (d == null || d != PageArea && !Page.IsAncestorOf(d)) return;
            if (ScrollMain(e.Delta)) e.Handled = true;
        }

        bool ScrollMain(int delta)
        {
            var main = Lists(Page).Where(x => x.IsVisible && x.ScrollableHeight > 0).OrderByDescending(x => x.ActualWidth * x.ActualHeight).FirstOrDefault();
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
        void OnHelpBackdrop(object s, System.Windows.Input.MouseButtonEventArgs e) { if (DataContext is ViewModels.MainViewModel vm) vm.ShowHelp = false; }
    }
}
