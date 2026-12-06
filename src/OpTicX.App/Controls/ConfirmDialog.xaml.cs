using System.Windows;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.Controls
{
    // Themed replacement for MessageBox prompts. Escape / closing counts as No (Ask) or Cancel (AskUninstall).
    public partial class ConfirmDialog : Window
    {
        UninstallChoice _choice = UninstallChoice.Cancel;

        ConfirmDialog(Window owner, string message)
        {
            InitializeComponent();
            if (owner != null && owner.IsLoaded) Owner = owner; else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Message.Text = message;
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove(); };
        }

        string T(string key) => TryFindResource(key) as string ?? key;

        void OnYes(object s, RoutedEventArgs e) { _choice = UninstallChoice.RevertAndUninstall; DialogResult = true; }
        void OnNo(object s, RoutedEventArgs e) { _choice = UninstallChoice.UninstallOnly; DialogResult = false; }
        void OnCancel(object s, RoutedEventArgs e) { _choice = UninstallChoice.Cancel; DialogResult = false; }

        public static bool Ask(Window owner, string message, string yesText, string noText)
        {
            var d = new ConfirmDialog(owner, message);
            d.Yes.Content = yesText; d.No.Content = noText; d.No.IsCancel = true; d.Cancel.IsCancel = false; d.Cancel.Visibility = Visibility.Collapsed;
            return d.ShowDialog() == true;
        }

        public static UninstallChoice AskUninstall(Window owner, string message)
        {
            var d = new ConfirmDialog(owner, message);
            d.Yes.Content = d.T("Dialog.Yes"); d.No.Content = d.T("Dialog.No"); d.Cancel.Content = d.T("Dialog.Cancel");
            d.ShowDialog();
            return d._choice;
        }
    }
}
