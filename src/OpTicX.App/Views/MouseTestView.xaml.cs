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
                System.Diagnostics.Trace.WriteLine("RawMouseHook: " + ex.Message); // technical detail is English-only: trace, not UI
                vm.Error = TryFindResource("Mouse.Error") as string ?? "";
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
    }
}
