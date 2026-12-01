using System.Windows.Controls;

namespace OpTicX.App.Views
{
    public partial class PowerView : UserControl
    {
        public PowerView() { InitializeComponent(); }

        // Enter commits the range value (the binding otherwise updates on focus loss, to avoid a write per keystroke).
        void NumberBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
                ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }
    }
}
