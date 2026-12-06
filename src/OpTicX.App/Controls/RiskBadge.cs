using System.Windows;

namespace OpTicX.App.Controls
{
    public class RiskBadge : TagBase
    {
        public static readonly DependencyProperty RiskProperty = DependencyProperty.Register(nameof(Risk), typeof(string), typeof(RiskBadge),
            new PropertyMetadata("low", (d, e) => ((RiskBadge)d).Refresh()));
        public string Risk { get => (string)GetValue(RiskProperty); set => SetValue(RiskProperty, value); }

        public RiskBadge() => Refresh();

        void Refresh() => Apply("Risk." + Risk, Risk == "high" ? "State.Error" : Risk == "medium" ? "State.Warning" : "State.Success");
    }
}
