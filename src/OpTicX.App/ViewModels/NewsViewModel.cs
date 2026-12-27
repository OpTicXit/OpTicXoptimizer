using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    public class NewsItem { public string Icon { get; set; } public string Tag { get; set; } public string Title { get; set; } public string Text { get; set; } }

    /// <summary>What changed, shown once after an update. The marker holds the last version shown, or "never".</summary>
    public class NewsViewModel : ObservableObject
    {
        const string Never = "never";
        readonly string marker, version;
        readonly Localizer loc;
        readonly Action<string> log;
        bool open;

        public NewsViewModel(string marker, string version, bool firstRun, Localizer loc, Action<string> openUrl, Action<string> log)
        {
            this.marker = marker; this.version = version; this.loc = loc; this.log = log;
            Close = new RelayCommand(_ => Finish(DontShowAgain ? Never : version));
            OpenRelease = new RelayCommand(_ => openUrl("https://github.com/OpTicXit/OpTicXoptimizer/releases/tag/v" + version));
            string seen = null;
            try { if (marker != null && File.Exists(marker)) seen = File.ReadAllText(marker).Trim(); } catch (Exception) { }
            if (marker == null || seen == Never || seen == version) return;
            if (firstRun) Finish(version); // a new install has nothing to compare with
            else open = true;
            loc.LanguageChanged += (s, e) => { Raise(nameof(Title)); Raise(nameof(Items)); };
        }

        public bool IsOpen { get => open; private set => Set(ref open, value); }
        public bool DontShowAgain { get; set; }
        public string Title => string.Format(loc.Text("News.Title"), version);
        public string Version => version;
        public IReadOnlyList<NewsItem> Items => loc.Text("News.Lines").Split('\n').Select(l => l.Trim().Split('|')).Where(p => p.Length == 3)
            .Select(p => new NewsItem { Icon = Icons[p[0]], Tag = loc.Text("News.Tag." + p[0]), Title = p[1], Text = p[2] }).ToList();
        static readonly Dictionary<string, string> Icons = new Dictionary<string, string> { ["new"] = "\uE710", ["improved"] = "\uE74A", ["hardware"] = "\uE9D9", ["bios"] = "\uE950" };
        public ICommand Close { get; }
        public ICommand OpenRelease { get; }

        void Finish(string text)
        {
            IsOpen = false;
            try { Directory.CreateDirectory(Path.GetDirectoryName(marker)); SafeFile.WriteText(marker, text); }
            catch (Exception e) { log?.Invoke("news | " + e.Message); } // a missing marker only means it shows again
        }
    }
}
