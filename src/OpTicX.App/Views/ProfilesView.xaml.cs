using System.ComponentModel;
using System.Windows.Controls;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    public partial class ProfilesView : UserControl
    {
        public ProfilesView()
        {
            InitializeComponent();
            // Another step starts at its top, not where the one before was left. Weak: the page is made again on each visit.
            DataContextChanged += (s, e) =>
            {
                if (e.NewValue is ProfilesViewModel vm)
                    foreach (var p in new[] { nameof(vm.ShowCards), nameof(vm.HasConfirmation) }) PropertyChangedEventManager.AddHandler(vm, Top, p);
            };
        }

        void Top(object sender, PropertyChangedEventArgs e) => Scroller.ScrollToTop();
        internal void ScrollToTop() => Scroller.ScrollToTop();
    }
}
