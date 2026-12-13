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
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Escape && DataContext is ViewModels.MainViewModel g && g.Guide.IsOpen) { g.Guide.Skip.Execute(null); e.Handled = true; }
            };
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
                        if (a.PropertyName == nameof(ViewModels.GuideViewModel.IsOpen) && m.Guide.IsOpen)
                            Dispatcher.BeginInvoke(new System.Action(() => GuideNext.Focus()), System.Windows.Threading.DispatcherPriority.Input);
                    };
                }
                if (e.NewValue is INotifyPropertyChanged n)
                    n.PropertyChanged += (_, a) => { if (a.PropertyName == "CurrentContent") PlayPageTransition(); };
            };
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

        // 150 ms fade plus a small slide on page change; nothing when Windows animations are off.
        void PlayPageTransition()
        {
            if (!Motion.Enabled) return;
            var d = new Duration(System.TimeSpan.FromMilliseconds(150));
            Page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d));
            PageSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        void OnToggleCompact(object s, RoutedEventArgs e) { userCompact = !IsCompact; IsCompact = userCompact.Value; }

        void OnMinimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        void OnMaximize(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        void OnClose(object s, RoutedEventArgs e) => Close();
    }
}
