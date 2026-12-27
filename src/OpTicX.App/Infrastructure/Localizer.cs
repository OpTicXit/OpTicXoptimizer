using System;
using System.Globalization;
using System.IO;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.Infrastructure
{
    // Language choice (one of Supported), persisted in a text file. Swapping the WPF dictionary is App's job.
    public class Localizer : ObservableObject
    {
        readonly string settingsFile;
        string language;

        /// <summary>Every language the app ships. Texts a language lacks show in English; catalog and guide texts exist in Spanish and English only.</summary>
        public static readonly string[] Supported = { "es", "en", "pt", "fr", "de" };

        public Localizer(string settingsFile, CultureInfo uiCulture)
        {
            this.settingsFile = settingsFile;
            var windows = uiCulture.TwoLetterISOLanguageName;
            language = Read() ?? (Array.IndexOf(Supported, windows) >= 0 ? windows : "en");
        }

        public event EventHandler LanguageChanged;

        public string Language
        {
            get => language;
            set
            {
                if (Array.IndexOf(Supported, value) < 0) return;
                if (!Set(ref language, value)) return;
                Save();
                LanguageChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // String-resource lookup (key -> text); App wires it to the WPF dictionary, tests to a fake.
        public Func<string, string> Resource { get; set; }
        public string Text(string key) => Resource?.Invoke(key) ?? key;
        /// <summary>The text for a key, or the Spanish/English one given when no dictionary has it (a window with no WPF resources).</summary>
        public string Text(string key, string es, string en) => Resource?.Invoke(key) ?? (language == "es" ? es : en);

        public string Pick(LocalizedText t)
        {
            var wanted = language == "es" ? t.Es : t.En;
            return !string.IsNullOrEmpty(wanted) ? wanted : (language == "es" ? t.En : t.Es);
        }

        string Read()
        {
            try
            {
                var v = File.Exists(settingsFile) ? File.ReadAllText(settingsFile).Trim() : null;
                return Array.IndexOf(Supported, v) >= 0 ? v : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                SafeFile.WriteText(settingsFile, language);
            }
            catch (IOException) { } // the choice still applies for this session
            catch (UnauthorizedAccessException) { }
        }
    }
}
