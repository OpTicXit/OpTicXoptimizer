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
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; // 4 refreshes per second
        RawMouseHook hook;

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
            if (vm == null || window == null || hook != null) return;
            try { hook = new RawMouseHook(window, vm.OnEvent); }
            catch (InvalidOperationException) { return; }
            vm.Start.Execute(null);
            timer.Start();
        }

        void Stop_Click(object sender, RoutedEventArgs e) => StopMeasuring();

        void StopMeasuring()
        {
            timer.Stop();
            hook?.Dispose(); hook = null;
            var vm = Vm;
            if (vm != null) { vm.Stop.Execute(null); vm.Refresh(); }
        }
    }
}
