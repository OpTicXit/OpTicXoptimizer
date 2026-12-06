using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace OpTicX.App.Controls
{
    // Placeholder for a tool that is not built: shows the pending tag, offers no command.
    public class PendingCard : Control
    {
        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(PendingCard),
            new PropertyMetadata("", (d, e) => ((PendingCard)d).UpdateName()));
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string), typeof(PendingCard), new PropertyMetadata(""));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }

        public PendingCard() => Loaded += (s, e) => UpdateName();

        void UpdateName() =>
            AutomationProperties.SetName(this, Title + " \u2014 " + (TryFindResource("Common.Pending") as string ?? "Common.Pending"));
    }
}
