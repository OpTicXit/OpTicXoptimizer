using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    /// <summary>
    /// First-run tour: each step opens the real page and explains it in a small card. It never applies anything,
    /// can be skipped at any step, and Settings can start it again. Finishing or skipping leaves a marker file.
    /// </summary>
    public class GuideViewModel : ObservableObject
    {
        // Page null = stay where the user is (the opening step).
        static readonly (Page? Page, string Key)[] Steps =
        {
            (null, "Welcome"), (Page.Home, "Home"), (Page.Profiles, "Profiles"), (Page.Catalog, "Catalog"), (Page.Power, "Power"),
            (Page.Drivers, "Drivers"), (Page.Overclock, "Overclock"), (Page.Mouse, "Mouse"), (Page.Settings, "Undo"), (Page.Settings, "Settings"),
        };

        readonly string marker;
        readonly Localizer loc;
        readonly Action<Page> go;
        readonly Action<string> log;
        int index;
        bool open;

        public GuideViewModel(string markerFile, Localizer loc, Action<Page> go, Action<string> log = null)
        {
            marker = markerFile; this.loc = loc; this.go = go; this.log = log;
            Next = new RelayCommand(_ => { if (IsLast) Finish(); else Show(index + 1); });
            Back = new RelayCommand(_ => { if (index > 0) Show(index - 1); });
            Skip = new RelayCommand(_ => Finish());
            loc.LanguageChanged += (s, e) => RaiseText();
        }

        public static int Count => Steps.Length;

        /// <summary>True when the tour should open by itself: there is a place for the marker and no marker yet.</summary>
        public static bool ShouldShow(string markerFile)
        {
            try { return !string.IsNullOrEmpty(markerFile) && !File.Exists(markerFile); } catch { return false; }
        }

        public ICommand Next { get; }
        public ICommand Back { get; }
        public ICommand Skip { get; }
        public bool IsOpen { get => open; private set => Set(ref open, value); }
        public int Index => index;
        /// <summary>One entry per step, true up to the current one: the progress bar.</summary>
        public IReadOnlyList<bool> Segments => Enumerable.Range(0, Steps.Length).Select(i => i <= index).ToList();
        public bool IsLast => index == Steps.Length - 1;
        public bool CanGoBack => index > 0;
        public Page? StepPage => Steps[index].Page;
        public string Title => loc.Text("Guide." + Steps[index].Key + ".Title");
        public string Body => loc.Text("Guide." + Steps[index].Key + ".Body");
        public string Counter => string.Format(loc.Text("Guide.Counter"), index + 1, Steps.Length);
        public string NextText => loc.Text(IsLast ? "Guide.Finish" : "Guide.Next");

        public void Open() { IsOpen = true; Show(0); }

        void Show(int i)
        {
            index = Math.Max(0, Math.Min(Steps.Length - 1, i));
            var p = Steps[index].Page;
            if (p.HasValue) go?.Invoke(p.Value);
            RaiseText();
        }

        void RaiseText()
        {
            foreach (var n in new[] { nameof(Index), nameof(Segments), nameof(IsLast), nameof(CanGoBack), nameof(StepPage), nameof(Title), nameof(Body), nameof(Counter), nameof(NextText) }) Raise(n);
        }

        void Finish()
        {
            IsOpen = false;
            if (string.IsNullOrEmpty(marker)) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(marker)); File.WriteAllText(marker, DateTime.UtcNow.ToString("o")); }
            catch (Exception e) { log?.Invoke("guide | " + e.Message); } // a missing marker only means the tour shows again
        }
    }
}
