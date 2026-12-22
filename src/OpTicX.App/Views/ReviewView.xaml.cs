using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    public partial class ReviewView : UserControl
    {
        public ReviewView()
        {
            InitializeComponent();
            DataContextChanged += (s, e) => { if (e.NewValue is ReviewViewModel vm) PropertyChangedEventManager.AddHandler(vm, Top, nameof(vm.IsDone)); };
        }

        // The result replaces the list: without this it stayed out of sight above.
        void Top(object sender, PropertyChangedEventArgs e)
        {
            DependencyObject d = this;
            while (d != null && !(d is ProfilesView)) d = VisualTreeHelper.GetParent(d);
            (d as ProfilesView)?.ScrollToTop();
        }
    }
}
