using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace OpTicX.App.Controls
{
    /// <summary>A list with groups whose rows a screen reader can reach: in a plain ItemsControl, WPF says that every group is empty.</summary>
    public class GroupedList : ItemsControl
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        class Peer : FrameworkElementAutomationPeer
        {
            public Peer(GroupedList owner) : base(owner) { }
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;
            protected override string GetClassNameCore() => nameof(GroupedList);
            protected override List<AutomationPeer> GetChildrenCore() { var l = new List<AutomationPeer>(); Collect(Owner, l); return l; }

            static void Collect(DependencyObject d, List<AutomationPeer> into)
            {
                for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
                {
                    var c = VisualTreeHelper.GetChild(d, i);
                    var p = c is UIElement e && !(c is GroupItem) ? CreatePeerForElement(e) : null; // the group itself is skipped, what it holds is not
                    if (p != null) into.Add(p); else Collect(c, into);
                }
            }
        }
    }

    /// <summary>The title of a group: text inside a template is left out for screen readers unless it says otherwise.</summary>
    public class GroupTitle : TextBlock
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new TextPeer(this, () => new TextRange(ContentStart, ContentEnd).Text);
    }
}
