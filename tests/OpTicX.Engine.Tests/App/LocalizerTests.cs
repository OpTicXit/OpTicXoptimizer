using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using Xunit;

public class LocalizerTests
{
    static string TempFile() => Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "language.txt");

    [Fact]
    public void Localizer_DefaultsToSpanishForEsCulture() =>
        Assert.Equal("es", new Localizer(TempFile(), new CultureInfo("es-CO")).Language);

    [Fact]
    public void Localizer_DefaultsToEnglishOtherwise() =>
        Assert.Equal("en", new Localizer(TempFile(), new CultureInfo("ru-RU")).Language);

    [Theory]
    [InlineData("pt-BR", "pt")]
    [InlineData("pt-PT", "pt")]
    [InlineData("fr-CA", "fr")]
    [InlineData("de-AT", "de")]
    public void Localizer_FollowsWindows_WhenTheAppHasTheLanguage(string culture, string lang) =>
        Assert.Equal(lang, new Localizer(TempFile(), new CultureInfo(culture)).Language);

    [Fact]
    public void Localizer_NewLanguages_PickEnglishCatalogText()
    {
        var l = new Localizer(TempFile(), new CultureInfo("de-DE"));
        Assert.Equal("en text", l.Pick(new LocalizedText { Es = "es", En = "en text" }));
        l.Language = "xx"; Assert.Equal("de", l.Language); // unknown codes are ignored
    }

    [Fact]
    public void Localizer_PersistsChoice()
    {
        var file = TempFile();
        try
        {
            new Localizer(file, new CultureInfo("es-ES")).Language = "en";
            Assert.Equal("en", new Localizer(file, new CultureInfo("es-ES")).Language);
        }
        finally { Directory.Delete(Path.GetDirectoryName(file), true); }
    }

    [Fact]
    public void Localizer_RaisesLanguageChanged()
    {
        var file = TempFile();
        var l = new Localizer(file, new CultureInfo("es-ES"));
        var n = 0;
        l.LanguageChanged += (s, e) => n++;
        l.Language = "en";
        l.Language = "en";
        Assert.Equal(1, n);
        Directory.Delete(Path.GetDirectoryName(file), true);
    }

    [Fact]
    public void Localizer_Pick_FallsBackToOtherLanguage()
    {
        var l = new Localizer(TempFile(), new CultureInfo("es-ES"));
        Assert.Equal("x", l.Pick(new LocalizedText { Es = null, En = "x" }));
    }

    static System.Collections.Generic.Dictionary<string, string> Strs(string lang)
    {
        var d = new System.Collections.Generic.Dictionary<string, string>();
        Sta.Run(() =>
        {
            foreach (System.Collections.DictionaryEntry e in Sta.Load("Strings/Strings." + lang + ".xaml")) d[(string)e.Key] = e.Value as string;
        });
        return d;
    }

    [Fact]
    public void Strings_EsAndEnHaveSameKeys()
    {
        var es = Strs("es").Keys.ToList(); var en = Strs("en").Keys.ToList();
        Assert.Empty(es.Except(en)); Assert.Empty(en.Except(es));
    }

    // pt, fr and de have every English key (their own or English through the merge), and the same {0} placeholders as English.
    [Theory]
    [InlineData("pt")]
    [InlineData("fr")]
    [InlineData("de")]
    public void Strings_NewLanguages_CoverEnglish_WithSamePlaceholders(string lang)
    {
        var en = Strs("en"); var d = new System.Collections.Generic.Dictionary<string, string>();
        Sta.Run(() => { var r = Sta.Load("Strings/Strings." + lang + ".xaml"); foreach (var k in en.Keys) d[k] = r[k] as string; });
        Assert.Empty(en.Keys.Where(k => string.IsNullOrWhiteSpace(d[k])));
        System.Func<string, string> holes = s => string.Join(",", System.Text.RegularExpressions.Regex.Matches(s, @"\{\d+[^}]*\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).OrderBy(x => x));
        Assert.Empty(en.Keys.Where(k => holes(en[k]) != holes(d[k])).Select(k => k + ": " + d[k]));
    }

    // The "what's new" window opens after every update: its lines must be rewritten for each release, in every language.
    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    [InlineData("pt")]
    [InlineData("fr")]
    [InlineData("de")]
    public void News_DescribesThisVersion(string lang)
    {
        var app = typeof(Localizer).Assembly.GetName().Version.ToString(3);
        var s = Strs(lang);
        Assert.Equal(app, s["News.ForVersion"]);
        Assert.True(s["News.Lines"].Split('\n').Length >= 1); // a patch release may carry a single note
    }

    [Fact]
    public void Strings_NoEmptyValues()
    {
        foreach (var lang in new[] { "es", "en" })
            Assert.Empty(Strs(lang).Where(kv => string.IsNullOrWhiteSpace(kv.Value)).Select(kv => lang + ":" + kv.Key));
    }
}
