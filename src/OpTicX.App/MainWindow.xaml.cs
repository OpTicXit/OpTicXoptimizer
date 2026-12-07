using System.ComponentModel;
using System.Windows;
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
