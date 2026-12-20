using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OpTicX.App.Controls
{
    public enum ToastKind { Info, Success, Warning, Error }

    // One per window; shows a message for 4 s. Place it in a corner of the window's root grid.
    public class ToastHost : ContentControl
    {
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };

        /// <summary>Settings → notices off: only errors still show.</summary>
        public static bool Muted { get; set; }

        public ToastHost()
        {
            Visibility = Visibility.Collapsed;
            AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite); // screen readers read each notice
            _timer.Tick += (s, e) => { _timer.Stop(); Visibility = Visibility.Collapsed; };
        }

        public void Show(string text, ToastKind kind)
        {
            if (Muted && kind != ToastKind.Error) return;
            Content = text;
            AutomationProperties.SetName(this, text);
            SetResourceReference(BorderBrushProperty, kind == ToastKind.Success ? "State.Success" : kind == ToastKind.Warning ? "State.Warning" : kind == ToastKind.Error ? "State.Error" : "Accent.Primary");
            Visibility = Visibility.Visible;
            (UIElementAutomationPeer.FromElement(this) ?? UIElementAutomationPeer.CreatePeerForElement(this))?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            _timer.Stop(); _timer.Start();
        }
    }
}
