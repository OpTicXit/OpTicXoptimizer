using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    /// <summary>A sidebar section that has no features yet: header and one paragraph, nothing to press, reads nothing.</summary>
    public class SoonViewModel : ObservableObject
    {
        readonly Localizer loc;

        public SoonViewModel(Page page, Localizer loc)
        {
            Page = page; this.loc = loc;
            loc.LanguageChanged += (s, e) => { Raise(nameof(Section)); Raise(nameof(Title)); Raise(nameof(Subtitle)); Raise(nameof(Body)); };
        }

        public static bool IsSoon(Page p) => SectionOf(p) != null;

        // null = a real page.
        static string SectionOf(Page p)
        {
            switch (p)
            {
                case Page.Network: case Page.Privacy: case Page.Services: case Page.Debloat: return "Optimize";
                case Page.Monitor: case Page.Bios: return "Hardware";
                case Page.Cleanup: case Page.Diagnostics: case Page.Log: return "System";
                default: return null;
            }
        }

        public Page Page { get; }
        public string Section => loc.Text("Nav.Section." + SectionOf(Page));
        public string Title => loc.Text("Nav." + Page);
        public string Subtitle => loc.Text("Soon." + Page + ".Subtitle");
        public string Body => loc.Text("Soon." + Page + ".Body");
    }
}
