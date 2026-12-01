using System;
using System.Globalization;
using System.IO;
using OpTicX.Engine.Catalog;

namespace OpTicX.App.Infrastructure
{
    // Language choice ("es" | "en"), persisted in a text file. Swapping the WPF dictionary is App's job.
    public class Localizer : ObservableObject
    {
        readonly string settingsFile;
        string language;

        public Localizer(string settingsFile, CultureInfo uiCulture)
        {
            this.settingsFile = settingsFile;
            language = Read() ?? (uiCulture.TwoLetterISOLanguageName == "es" ? "es" : "en");
        }

        public event EventHandler LanguageChanged;

        public string Language
        {
            get => language;
            set
            {
                if (value != "es" && value != "en") return;
                if (!Set(ref language, value)) return;
                Save();
                LanguageChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // String-resource lookup (key -> text); App wires it to the WPF dictionary, tests to a fake.
        public Func<string, string> Resource { get; set; }
        public string Text(string key) => Resource?.Invoke(key) ?? key;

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
                return v == "es" || v == "en" ? v : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                File.WriteAllText(settingsFile, language);
            }
            catch (IOException) { } // the choice still applies for this session
            catch (UnauthorizedAccessException) { }
        }
    }
}
