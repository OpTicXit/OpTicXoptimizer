using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using OpTicX.App.Mouse;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    public partial class MouseTestView : UserControl
    {
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) }; // 4 refreshes per second
        RawMouseHook hook;
        MouseTestViewModel running; // the VM we started: DataContext may already be another page's by the time Unloaded fires
        Window owner;

        public MouseTestView()
        {
            InitializeComponent();
            timer.Tick += (s, e) => (DataContext as MouseTestViewModel)?.Refresh();
            Unloaded += (s, e) => StopMeasuring();
        }

        MouseTestViewModel Vm => DataContext as MouseTestViewModel;

        void Start_Click(object sender, RoutedEventArgs e)
        {
            var vm = Vm; var window = Window.GetWindow(this);
            if (vm == null || hook != null) return;
            try
            {
                if (window == null) throw new InvalidOperationException("no window");
                hook = new RawMouseHook(window, vm.OnEvent);
            }
            catch (InvalidOperationException ex)
            {
                vm.ReportError(TryFindResource("Mouse.Error") as string ?? "", ex.Message);
                return;
            }
            running = vm; owner = window;
            owner.Closed += OnOwnerClosed;
            vm.Start.Execute(null);
            timer.Start();
        }

        void Stop_Click(object sender, RoutedEventArgs e) => StopMeasuring();

        void StopMeasuring()
        {
            timer.Stop();
            hook?.Dispose(); hook = null;
            if (owner != null) owner.Closed -= OnOwnerClosed;
            owner = null;
            var vm = running; running = null;
            if (vm != null) { vm.Stop.Execute(null); vm.Refresh(); }
        }

        void OnOwnerClosed(object sender, EventArgs e) => StopMeasuring();

        // Maintenance check: buttons and wheel inside the area (no hook needed; WPF already reports them).
        void CheckArea_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e) { CheckArea.Focus(); Vm?.ButtonDown(e.ChangedButton.ToString(), e.Timestamp); e.Handled = true; }
        void CheckArea_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e) { Vm?.ButtonUp(e.ChangedButton.ToString(), e.Timestamp); e.Handled = true; }
        void CheckArea_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            Vm?.WheelMoved(e.Delta); e.Handled = true;
            if (Controls.Motion.Enabled) WheelFlash.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(450)));
        }
        void CheckArea_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) { if (Vm != null) Vm.Held = null; }
        void CheckArea_ContextMenuOpening(object sender, ContextMenuEventArgs e) => e.Handled = true;
    }
}
