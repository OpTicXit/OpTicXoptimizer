using System.Windows.Controls;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Views
{
    public partial class CatalogView : UserControl
    {
        public CatalogView() { InitializeComponent(); }

        void OnProfileChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is CatalogViewModel vm && ((ComboBox)sender).SelectedItem is ComboBoxItem item)
                vm.ProfileFilter = item.Tag as string;
        }
    }
}
