using System.Windows;
using System.Windows.Controls;

namespace OpTicX.App.Controls
{
    // Text from a string key (live on language change) plus a colour key.
    public abstract class TagBase : Control
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(TagBase), new PropertyMetadata(""));
        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new TextPeer(this, () => Text);

        protected void Apply(string textKey, string colorKey, double opacity = 1)
        {
            SetResourceReference(TextProperty, textKey);
            SetResourceReference(ForegroundProperty, colorKey);
            Opacity = opacity;
        }
    }
}
