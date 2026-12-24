using System;
using System.Windows.Forms;

namespace OpTicX.App.Infrastructure
{
    /// <summary>The icon next to the clock, only while the window is hidden.</summary>
    sealed class TrayIcon : IDisposable
    {
        readonly NotifyIcon icon;
        bool told;
        Action clicked;

        public TrayIcon(Func<string, string> text, Action open, Action quit)
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("", null, (s, e) => open());
            menu.Items.Add("", null, (s, e) => quit());
            menu.Opening += (s, e) => { menu.Items[0].Text = text("Tray.Open"); menu.Items[1].Text = text("Tray.Quit"); }; // the language may have changed
            icon = new NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(TrayIcon).Assembly.Location), Text = "OpTicX", ContextMenuStrip = menu };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) open(); };
            icon.BalloonTipClicked += (s, e) => { open(); clicked?.Invoke(); };
            Tell = () => { if (told) return; told = true; clicked = null; icon.ShowBalloonTip(4000, "OpTicX", text("Tray.StillHere"), ToolTipIcon.None); };
        }

        public Action Tell { get; }
        /// <summary>Windows keeps it for later while a game fills the screen.</summary>
        public void Say(string title, string text, Action click) { clicked = click; icon.ShowBalloonTip(8000, title, text, ToolTipIcon.Warning); }
        public bool Visible { get => icon.Visible; set => icon.Visible = value; }
        public void Dispose() { icon.Visible = false; icon.ContextMenuStrip.Dispose(); icon.Dispose(); }
    }
}
