using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace OpTicX.App.Controls
{
    // Gives a drawn control (ring, line, tag) a spoken name with its value, so a screen reader hears more than "custom".
    // An AutomationProperties.Name set in XAML comes first, as the context.
    public class TextPeer : FrameworkElementAutomationPeer
    {
        readonly Func<string> value;
        public TextPeer(FrameworkElement owner, Func<string> value) : base(owner) { this.value = value; }

        protected override string GetNameCore()
        {
            var set = AutomationProperties.GetName(Owner);
            var v = value() ?? "";
            return string.IsNullOrEmpty(set) ? v : v.Length == 0 || set == v ? set : set + ": " + v;
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
        protected override string GetClassNameCore() => Owner.GetType().Name;
        protected override bool IsContentElementCore() => true;
    }
}
