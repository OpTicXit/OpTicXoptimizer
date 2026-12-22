using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Input;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    // First open after the playbook: what really happened (from welcome.txt, written by --finish). Read once, then deleted.
    public class WelcomeViewModel : ObservableObject
    {
        readonly Localizer loc;
        readonly Dictionary<string, string> v;

        WelcomeViewModel(Dictionary<string, string> values, Localizer loc, Action<Page> go, Action openNotes, Action close)
        {
            v = values; this.loc = loc;
            Explore = new RelayCommand(_ => { close(); go(Page.Catalog); });
            Personalize = new RelayCommand(_ => { close(); go(Page.Settings); });
            Status = new RelayCommand(_ => { close(); go(Page.Home); });
            OpenNotes = new RelayCommand(_ => openNotes());
            Close = new RelayCommand(_ => close());
        }

        // Null when there is no marker. The marker is deleted as soon as it is read, so the panel shows once.
        public static WelcomeViewModel TryLoad(string file, Localizer loc, Action<Page> go, Action openNotes, Action close, Action<string> log)
        {
            if (file == null || !File.Exists(file)) return null;
            var d = new Dictionary<string, string>();
            try
            {
                foreach (var line in File.ReadAllLines(file))
                {
                    var i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i)] = line.Substring(i + 1);
                }
            }
            catch (Exception e) { log?.Invoke("welcome | " + e.Message); }
            try { File.Delete(file); } catch (Exception e) { log?.Invoke("welcome | " + e.Message); }
            return new WelcomeViewModel(d, loc, go, openNotes, close);
        }

        string Get(string k) => v.TryGetValue(k, out var s) ? s : "";
        int Num(string k) => int.TryParse(Get(k), out var n) ? n : 0;
        string T(string k) => loc?.Text(k) ?? k;

        public int Applied => Num("applied");
        public int Skipped => Num("skipped");
        public int NotApplied => Num("notapplied");
        public int Errors => Num("errors");
        public bool BootFailed => Get("boot") == "failed";
        public bool HadProblems => Errors > 0 || BootFailed;
        public string ProfileText => string.IsNullOrEmpty(Get("profile")) ? "—" : loc == null ? ProfileNames.Label(Get("profile"), "es") : ProfileNames.Label(Get("profile"), loc);

        // Never "optimized" when something failed: it says what happened and where to look.
        public string Headline => T(HadProblems ? "Welcome.Problems" : NotApplied > 0 ? "Welcome.Partial" : "Welcome.AllGood");
        public string CountsText => string.Format(T("Welcome.Counts"), Applied, NotApplied, Skipped, Errors);
        public string BootText => T(Get("boot") == "failed" ? "Welcome.BootFailed" : Get("boot") == "ok" ? "Welcome.BootOk" : "Welcome.BootNone");
        public string WallpaperText => T("Welcome.Wallpaper." + (Get("wallpaper") == "" ? "declined" : Get("wallpaper")));

        public ICommand Explore { get; }
        public ICommand Personalize { get; }
        public ICommand Status { get; }
        public ICommand OpenNotes { get; }
        public ICommand Close { get; }
    }
}
