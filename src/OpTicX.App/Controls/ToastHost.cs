using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OpTicX.App.Controls
{
    public enum ToastKind { Info, Success, Warning, Error }

    // One per window; shows a message for 4 s. Place it in a corner of the window's root grid.
    public class ToastHost : ContentControl
    {
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };

        public ToastHost()
        {
            Visibility = Visibility.Collapsed;
            _timer.Tick += (s, e) => { _timer.Stop(); Visibility = Visibility.Collapsed; };
        }

        public void Show(string text, ToastKind kind)
        {
            Content = text;
            SetResourceReference(BorderBrushProperty, kind == ToastKind.Success ? "State.Success" : kind == ToastKind.Warning ? "State.Warning" : kind == ToastKind.Error ? "State.Error" : "Accent.Primary");
            Visibility = Visibility.Visible;
            _timer.Stop(); _timer.Start();
        }
    }
}
