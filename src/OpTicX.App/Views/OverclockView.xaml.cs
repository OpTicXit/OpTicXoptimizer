using System.Windows.Controls;

namespace OpTicX.App.Views
{
    public partial class OverclockView : UserControl
    {
        public OverclockView() { InitializeComponent(); }

        // The whole curve fits on screen with its buttons, and grows with the window.
        void Scroll_SizeChanged(object sender, System.Windows.SizeChangedEventArgs e) => CurveBox.Height = System.Math.Max(240, System.Math.Min(620, e.NewSize.Height - 150));
    }
}
