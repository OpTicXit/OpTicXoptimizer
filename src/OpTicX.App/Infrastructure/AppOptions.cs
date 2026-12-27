using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.Infrastructure
{
    /// <summary>How the app itself behaves: key=value lines in the user's folder. What cannot be read counts as not set.</summary>
    public class AppOptions
    {
        readonly string file;
        readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public AppOptions(string file)
        {
            this.file = file;
            try { if (file != null && File.Exists(file)) foreach (var p in File.ReadAllLines(file).Select(l => l.Split(new[] { '=' }, 2)).Where(p => p.Length == 2)) values[p[0].Trim()] = p[1].Trim(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        public static string DefaultFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "app.txt");

        public bool CloseToTray { get => Is("close-to-tray"); set => Put("close-to-tray", value); }
        /// <summary>On unless turned off.</summary>
        public bool RememberWindow { get => !Is("remember-window-off"); set { Put("remember-window-off", !value); if (!value) Put("window", null); } }
        /// <summary>Puts back what Windows undoes; on unless turned off.</summary>
        public bool KeepOptions { get => !Is("keep-off"); set => Put("keep-off", !value); }
        public bool SoftwareDrawing { get => Is("software-drawing"); set => Put("software-drawing", value); }
        /// <summary>"dark", "light", "neon" or "system" (follows Windows).</summary>
        public string Theme { get => values.TryGetValue("theme", out var v) && (v == "light" || v == "neon" || v == "system") ? v : "dark"; set => Put("theme", value == "dark" ? null : value); }
        /// <summary>One of <see cref="Palettes.Ids"/>, over whichever theme is on.</summary>
        public string Palette { get => values.TryGetValue("palette", out var v) && Palettes.Ids.Contains(v) ? v : Palettes.Original; set => Put("palette", value == Palettes.Original ? null : value); }
        /// <summary>The Christmas look: by itself from 1 December to 6 January, until someone decides otherwise.</summary>
        public bool Christmas
        {
            get => values.TryGetValue("christmas", out var v) && (v == "1" || v == "0") ? v == "1" : InSeason(Today);
            set => Put("christmas", value == InSeason(Today) ? null : value ? "1" : "0");
        }
        public static bool InSeason(DateTime day) => day.Month == 12 || day.Month == 1 && day.Day <= 6;
        /// <summary>For tests.</summary>
        public DateTime Today { get; set; } = DateTime.Today;
        public bool Rainbow { get => !Is("rainbow-off"); set => Put("rainbow-off", !value); }
        /// <summary>The short first-steps guide on Home was dismissed.</summary>
        public bool GuideSeen { get => Is("guide-seen"); set => Put("guide-seen", value); }
        public bool Animations { get => !Is("animations-off"); set => Put("animations-off", !value); }
        /// <summary>Pop-up notices in the corner; errors still show.</summary>
        public bool Toasts { get => !Is("toasts-off"); set => Put("toasts-off", !value); }

        bool Is(string key) => values.TryGetValue(key, out var v) && v == "1";
        void Put(string key, bool value) => Put(key, value ? "1" : null);
        void Put(string key, string value)
        {
            if (value == null) values.Remove(key); else values[key] = value;
            if (file == null) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(file)); SafeFile.WriteLines(file, values.Select(p => p.Key + "=" + p.Value)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // it still holds until the app closes
        }

        public void SaveWindow(Rect r, bool maximized)
        {
            if (!RememberWindow || r.IsEmpty) return;
            Put("window", string.Join(" ", new[] { r.Left, r.Top, r.Width, r.Height }.Select(d => Math.Round(d).ToString(CultureInfo.InvariantCulture))) + (maximized ? " max" : ""));
        }

        /// <summary>Null when nothing was saved or it would land off the screens there are now.</summary>
        public Rect? Window(Rect screens, out bool maximized)
        {
            maximized = false;
            if (!RememberWindow || !values.TryGetValue("window", out var text)) return null;
            var p = text.Split(' ');
            if (p.Length < 4) return null;
            var n = new double[4];
            for (var i = 0; i < 4; i++) if (!double.TryParse(p[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return null;
            if (n[2] < 100 || n[3] < 100) return null;
            var r = new Rect(n[0], n[1], Math.Min(n[2], screens.Width), Math.Min(n[3], screens.Height));
            maximized = p.Length > 4 && p[4] == "max";
            // Enough of the title bar has to be reachable.
            var bar = Rect.Intersect(new Rect(r.Left, r.Top, r.Width, 40), screens);
            return bar.IsEmpty || bar.Width < 200 || bar.Height < 30 ? (Rect?)null : r;
        }
    }
}
