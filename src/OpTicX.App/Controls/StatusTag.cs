using System.Windows;
using OpTicX.App.ViewModels;

namespace OpTicX.App.Controls
{
    public class StatusTag : TagBase
    {
        public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(nameof(Status), typeof(RowStatus), typeof(StatusTag),
            new PropertyMetadata(RowStatus.NotApplied, (d, e) => ((StatusTag)d).Refresh()));
        public RowStatus Status { get => (RowStatus)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }

        public StatusTag() => Refresh();

        void Refresh()
        {
            string color; double opacity = 1;
            switch (Status)
            {
                case RowStatus.Applied: color = "State.Success"; break;
                case RowStatus.Partial:
                case RowStatus.RevertedByWindows: color = "State.Warning"; break;
                case RowStatus.Error: color = "State.Error"; break;
                case RowStatus.NotCompatible: color = "Text.Secondary"; opacity = 0.6; break;
                default: color = "Text.Secondary"; break;
            }
            Apply("Status." + Status, color, opacity);
        }
    }
}
