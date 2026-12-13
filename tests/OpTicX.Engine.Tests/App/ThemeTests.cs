using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Xunit;

public static class Sta
{
    public static void Run(Action a)
    {
        Exception err = null;
        var t = new Thread(() => { try { a(); } catch (Exception e) { err = e; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start(); t.Join();
        if (err != null) throw new Exception("STA thread failed: " + err, err);
    }

    public static ResourceDictionary Load(string path)
    {
        // Application's static constructor registers the pack:// web request prefix; no instance needed.
        _ = Application.ResourceAssembly;
        return new ResourceDictionary { Source = new Uri("pack://application:,,,/OpTicXoptimizer;component/" + path) };
    }
}

public class ThemeTests
{
    [Theory]
    [InlineData("Font.Body", "Normal", "Inter-Regular.ttf")]
    [InlineData("Font.Body", "SemiBold", "Inter-SemiBold.ttf")]
    [InlineData("Font.Body", "Bold", "Inter-Bold.ttf")]
    [InlineData("Font.Title", "SemiBold", "PlusJakartaSans-SemiBold.ttf")]
    [InlineData("Font.Title", "Bold", "PlusJakartaSans-Bold.ttf")]
    [InlineData("Font.Mono", "Normal", "JetBrainsMono-Regular.ttf")]
    [InlineData("Font.Mono", "SemiBold", "JetBrainsMono-Bold.ttf")]
    public void Fonts_ComeFromTheApp(string key, string weight, string file) => Sta.Run(() =>
    {
        var family = (FontFamily)Sta.Load("Theme/Colors.xaml")[key];
        var face = new Typeface(family, FontStyles.Normal, (FontWeight)new FontWeightConverter().ConvertFromString(weight), FontStretches.Normal);
        Assert.True(face.TryGetGlyphTypeface(out var glyphs));
        Assert.EndsWith(file, glyphs.FontUri.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(StyleSimulations.None, glyphs.StyleSimulations);
    });

    [Theory]
    [InlineData("Bg.Main", "#FF08090E")]
    [InlineData("Bg.Secondary", "#FF0B0C14")]
    [InlineData("Bg.Card", "#FF11131E")]
    [InlineData("Bg.Elevated", "#FF1A1D2C")]
    [InlineData("Accent.Primary", "#FF8B5CF6")]
    [InlineData("Accent.Light", "#FFA78BFA")]
    [InlineData("Accent.Pink", "#FFD46BFF")]
    [InlineData("State.Success", "#FF10B981")]
    [InlineData("State.Warning", "#FFF59E0B")]
    [InlineData("State.Error", "#FFEF4444")]
    [InlineData("Text.Primary", "#FFF4F5FB")]
    [InlineData("Text.Secondary", "#FF9AA0B8")]
    public void Palette_ExactColors(string key, string color) => Sta.Run(() =>
        Assert.Equal(color, ((SolidColorBrush)Sta.Load("Theme/Theme.xaml")[key]).Color.ToString()));

    // Regression: the language switch replaced MergedDictionaries[1], which became Brand.xaml, and the app failed to open.
    [Fact]
    public void LanguageSwitch_KeepsBrandAndTheme() => Sta.Run(() =>
    {
        var root = new ResourceDictionary();
        root.MergedDictionaries.Add(Sta.Load("Theme/Theme.xaml"));
        root.MergedDictionaries.Add(Sta.Load("Theme/Brand.xaml"));
        root.MergedDictionaries.Add(Sta.Load("Strings/Strings.es.xaml"));
        OpTicX.App.App.ReplaceStrings(root, Sta.Load("Strings/Strings.en.xaml"));
        Assert.Equal(3, root.MergedDictionaries.Count);
        Assert.NotNull(root["Brand.Isotype"]);
        Assert.NotNull(root["Bg.Main"]);
        Assert.Equal("Home", root["Nav.Home"]);
    });

    [Fact]
    public void BrandGradient_IsCyanBlueViolet() => Sta.Run(() =>
    {
        var g = (LinearGradientBrush)Sta.Load("Theme/Theme.xaml")["Brand.Gradient"];
        Assert.Equal(new[] { "#FF08C9F5", "#FF168BFF", "#FF7655F7" }, new[] { g.GradientStops[0].Color.ToString(), g.GradientStops[1].Color.ToString(), g.GradientStops[2].Color.ToString() });
    });

    [Fact]
    public void Theme_KeepsOldKeys() => Sta.Run(() =>
    {
        var d = Sta.Load("Theme/Theme.xaml");
        foreach (var k in new[] { "BackgroundBrush", "CardBrush", "AccentBrush", "TextBrush", "TextSecondaryBrush", "WarnBrush", "AccentButton", "MenuRow", "Pill", "WarnPill",
                     "SecondaryButton", "LangButton", "ToggleSwitch", "Card", "IconFont", "AccentBackgroundBrush", "WarnBackgroundBrush", "SwitchOffBrush", "OnAccentBrush", "SidebarBrush" })
            Assert.True(d.Contains(k), "missing " + k);
        Assert.IsType<Style>(d["AccentButton"]);
    });

    [Fact]
    public void Theme_HasNewStylesAndImplicitControlStyles() => Sta.Run(() =>
    {
        var d = Sta.Load("Theme/Theme.xaml");
        foreach (var k in new[] { "Card", "PrimaryButton", "SecondaryButton", "DangerButton", "PageTitle", "PageSubtitle", "CardTitle" }) Assert.IsType<Style>(d[k]);
        foreach (var t in new[] { typeof(System.Windows.Controls.Button), typeof(System.Windows.Controls.Primitives.ToggleButton), typeof(System.Windows.Controls.Slider),
                     typeof(System.Windows.Controls.CheckBox), typeof(System.Windows.Controls.RadioButton), typeof(System.Windows.Controls.ComboBox),
                     typeof(System.Windows.Controls.TextBox), typeof(System.Windows.Controls.Primitives.ScrollBar), typeof(System.Windows.Controls.ToolTip) })
            Assert.IsType<Style>(d[t]);
    });

    [Fact]
    public void EveryTemplate_Applies() => Sta.Run(() =>
    {
        var theme = Sta.Load("Theme/Theme.xaml");
        var strings = Sta.Load("Strings/Strings.es.xaml");
        var controls = new System.Windows.Controls.Control[] { new System.Windows.Controls.Button(), new System.Windows.Controls.Primitives.ToggleButton(),
            new System.Windows.Controls.Slider(), new System.Windows.Controls.CheckBox(), new System.Windows.Controls.RadioButton(), new System.Windows.Controls.ComboBox(),
            new System.Windows.Controls.TextBox(), new System.Windows.Controls.Primitives.ScrollBar(),
            new System.Windows.Controls.Primitives.ScrollBar { Orientation = System.Windows.Controls.Orientation.Horizontal },
            new OpTicX.App.Controls.StatusTag(), new OpTicX.App.Controls.RiskBadge(), new OpTicX.App.Controls.PendingCard(), new OpTicX.App.Controls.ToastHost() };
        foreach (var c in controls)
        {
            c.Resources.MergedDictionaries.Add(theme); c.Resources.MergedDictionaries.Add(strings);
            try { Assert.True(c.ApplyTemplate(), "template did not apply"); } catch (Exception e) { throw new Exception(c.GetType().Name + ": " + e.Message, e); }
        }
    });

    [Theory]
    [InlineData("BackgroundBrush", "Bg.Main")]
    [InlineData("SidebarBrush", "Bg.Secondary")]
    [InlineData("CardBrush", "Bg.Card")]
    [InlineData("TextBrush", "Text.Primary")]
    [InlineData("TextSecondaryBrush", "Text.Secondary")]
    [InlineData("AccentBrush", "Accent.Light")]
    [InlineData("WarnBrush", "State.Warning")]
    [InlineData("SwitchOffBrush", "Bg.Elevated")]
    [InlineData("OnAccentBrush", "Text.Primary")]
    public void OldAliasBrush_EqualsNewKey(string old, string key) => Sta.Run(() =>
    {
        var d = Sta.Load("Theme/Theme.xaml");
        Assert.Equal(((SolidColorBrush)d[key]).Color, ((SolidColorBrush)d[old]).Color);
    });
}
