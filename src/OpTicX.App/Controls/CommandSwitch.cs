using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;

namespace OpTicX.App.Controls
{
    /// <summary>A switch that runs a command. A screen reader or a voice command toggles a plain CheckBox without clicking it: it would look on with nothing applied.</summary>
    public class CommandSwitch : CheckBox
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        class Peer : CheckBoxAutomationPeer, IToggleProvider
        {
            public Peer(CommandSwitch owner) : base(owner) { }
            void IToggleProvider.Toggle()
            {
                if (!IsEnabled()) throw new ElementNotEnabledException();
                Owner.Dispatcher.BeginInvoke(new Action(((CommandSwitch)Owner).OnClick)); // not while it waits: the command may ask the user something
            }
        }
    }
}
