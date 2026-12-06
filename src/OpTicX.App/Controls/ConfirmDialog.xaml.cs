using System.Windows;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.Controls
{
    // Themed replacement for MessageBox prompts. Escape / closing counts as No (Ask) or Cancel (AskUninstall).
    public partial class ConfirmDialog : Window
    {
        // Closing the window any other way (Alt+F4) leaves these at "no / cancel".
        public bool Accepted { get; private set; }
        public UninstallChoice Choice { get; private set; } = UninstallChoice.Cancel;

        ConfirmDialog(Window owner, string message)
        {
            InitializeComponent();
            if (owner != null && owner.IsLoaded) Owner = owner; else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Message.Text = message;
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove(); };
        }

        string T(string key) => TryFindResource(key) as string ?? key;

        void OnYes(object s, RoutedEventArgs e) { Accepted = true; Choice = UninstallChoice.RevertAndUninstall; Close(); }
        void OnNo(object s, RoutedEventArgs e) { Choice = UninstallChoice.UninstallOnly; Close(); }
        void OnCancel(object s, RoutedEventArgs e) { Choice = UninstallChoice.Cancel; Close(); }

        public static ConfirmDialog CreateAsk(Window owner, string message, string yesText, string noText)
        {
            var d = new ConfirmDialog(owner, message);
            d.Yes.Content = yesText; d.No.Content = noText; d.No.IsCancel = true; d.Cancel.IsCancel = false; d.Cancel.Visibility = Visibility.Collapsed;
            return d;
        }

        public static ConfirmDialog CreateUninstall(Window owner, string message)
        {
            var d = new ConfirmDialog(owner, message);
            d.Yes.Content = d.T("Dialog.Yes"); d.No.Content = d.T("Dialog.No"); d.Cancel.Content = d.T("Dialog.Cancel");
            return d;
        }

        public static bool Ask(Window owner, string message, string yesText, string noText)
        {
            var d = CreateAsk(owner, message, yesText, noText);
            d.ShowDialog();
            return d.Accepted;
        }

        public static UninstallChoice AskUninstall(Window owner, string message)
        {
            var d = CreateUninstall(owner, message);
            d.ShowDialog();
            return d.Choice;
        }
    }
}
