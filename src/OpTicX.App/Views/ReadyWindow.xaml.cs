using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace OpTicX.App.Views
{
    public partial class ReadyWindow : Window
    {
        public const string Site = "https://opticxoptimizer-site.vercel.app/", Code = "https://github.com/OpTicXit/OpTicXoptimizer";
        readonly Action open;
        readonly Action<string> browse;

        public ReadyWindow(Func<string, string> text, Action open, Action<string> browse)
        {
            InitializeComponent();
            this.open = open; this.browse = browse;
            Heading.Text = text("Ready.Title"); Message.Text = text("Ready.Text");
            void Name(Button b, string key) { b.Content = text(key); AutomationProperties.SetName(b, text(key) ?? ""); }
            Name(OpenButton, "Ready.Open"); Name(SiteButton, "Ready.Site"); Name(CodeButton, "Ready.Code"); Name(CloseButton, "Ready.Close");
            MouseLeftButtonDown += (s, e) => DragMove();
        }

        /// <summary>The PC's parts, one per line, once they are read.</summary>
        public void ShowPc(string parts) => Pc.Text = parts;

        void OnOpen(object s, RoutedEventArgs e) { OpenButton.IsEnabled = CloseButton.IsEnabled = false; open(); } // the app closes this window when its own is there
        void OnSite(object s, RoutedEventArgs e) => browse(Site);
        void OnCode(object s, RoutedEventArgs e) => browse(Code);
        void OnClose(object s, RoutedEventArgs e) => Close();
    }
}
