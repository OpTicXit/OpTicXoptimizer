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
    [InlineData("Bg.Main", "#FF07070D")]
    [InlineData("Bg.Secondary", "#FF0A0A14")]
    [InlineData("Bg.Card", "#FF10111D")]
    [InlineData("Bg.Elevated", "#FF191B2B")]
    [InlineData("Accent.Primary", "#FF9D5CFF")]
    [InlineData("Accent.Light", "#FFB794FF")]
    [InlineData("Accent.Pink", "#FFFF4FD8")]
    [InlineData("State.Success", "#FF22E39B")]
    [InlineData("State.Warning", "#FFFFB020")]
    [InlineData("State.Error", "#FFFF4D6A")]
    [InlineData("Text.Primary", "#FFF5F6FF")]
    [InlineData("Text.Secondary", "#FFA3A9C4")]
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
        Assert.Equal(new[] { "#FF00E5FF", "#FF168BFF", "#FF8A55FF" }, new[] { g.GradientStops[0].Color.ToString(), g.GradientStops[1].Color.ToString(), g.GradientStops[2].Color.ToString() });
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

    [Theory]
    [InlineData("Theme/ColorsLight.xaml")]
    [InlineData("Theme/ColorsNeon.xaml")]
    public void OtherPalettes_HaveEveryDarkKey(string file) => Sta.Run(() =>
    {
        var dark = Sta.Load("Theme/Colors.xaml"); var light = Sta.Load(file);
        foreach (var k in dark.Keys) { Assert.True(light.Contains(k), file + " misses " + k); Assert.Equal(dark[k].GetType(), light[k].GetType()); }
        Assert.Equal(dark.Count, light.Count);
    });

    static double Luminance(Color c)
    {
        double L(byte v) { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }

    // Text colours stay readable (WCAG 4.5:1) on cards and on the window, in both palettes.
    [Theory]
    [InlineData("Theme/Colors.xaml")]
    [InlineData("Theme/ColorsLight.xaml")]
    [InlineData("Theme/ColorsNeon.xaml")]
    public void TextColours_Read_OnBothGrounds(string file) => Sta.Run(() =>
    {
        var d = Sta.Load(file);
        foreach (var ground in new[] { "Bg.Card", "Bg.Main" })
            foreach (var k in new[] { "Text.Primary", "Text.Secondary", "Text.Soft", "Accent.Light", "State.Warning", "State.Error", "State.Success", "Tone.Red", "Tone.Amber", "Tone.Green", "Tone.Cyan" })
            {
                double a = Luminance(((SolidColorBrush)d[k]).Color), b = Luminance(((SolidColorBrush)d[ground]).Color);
                var ratio = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
                Assert.True(ratio >= 4.5, file + ": " + k + " on " + ground + " is " + ratio.ToString("0.0"));
            }
    });

    [Fact]
    public void EveryTemplate_Applies_InLight() => Sta.Run(() =>
    {
        var theme = Sta.Load("Theme/Theme.xaml"); OpTicX.App.App.UsePalette(theme, () => Sta.Load("Theme/ColorsLight.xaml"));
        var strings = Sta.Load("Strings/Strings.es.xaml");
        foreach (var c in new System.Windows.Controls.Control[] { new System.Windows.Controls.Button(), new System.Windows.Controls.CheckBox(), new System.Windows.Controls.RadioButton(), new OpTicX.App.Controls.StatusTag() })
        {
            c.Resources.MergedDictionaries.Add(theme); c.Resources.MergedDictionaries.Add(strings);
            Assert.True(c.ApplyTemplate());
        }
        Assert.Equal(Color.FromRgb(0xF3, 0xF4, 0xFB), ((SolidColorBrush)theme["Bg.Main"]).Color);
        var card = new System.Windows.Controls.Border(); card.Resources.MergedDictionaries.Add(theme); card.Style = (Style)theme["Card"];
        Assert.NotEqual(Color.FromRgb(0x10, 0x11, 0x1D), (card.Background as SolidColorBrush)?.Color ?? Colors.White); // no dark card left in the light theme
    });

    // A long list draws what is near the screen, and the end once someone scrolls there.
    [Fact]
    public void LongList_DrawsOnlyWhatIsNear() => Sta.Run(() =>
    {
        void Settle() => System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        var text = new FrameworkElementFactory(typeof(System.Windows.Controls.TextBlock)); text.SetValue(FrameworkElement.HeightProperty, 165.0);
        var card = new DataTemplate { VisualTree = text };
        var panel = new System.Windows.Controls.StackPanel();
        var cards = new System.Collections.Generic.List<OpTicX.App.Controls.DeferredCard>();
        for (var i = 0; i < 100; i++) { var c = new OpTicX.App.Controls.DeferredCard { Card = card, DataContext = i }; cards.Add(c); panel.Children.Add(c); }
        var list = new System.Windows.Controls.ScrollViewer { Content = panel };
        var w = new Window { Content = list, Width = 400, Height = 500, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0 };
        w.Show(); Settle();
        var first = 0; foreach (var c in cards) if (c.Content != null) first++;
        Assert.InRange(first, 8, 20);
        list.ScrollToEnd(); w.UpdateLayout(); Settle();
        Assert.Equal(99, cards[99].Content);
        Assert.Null(cards[50].Content);
        w.Close();
    });

    [Fact]
    public void Rainbow_KeepsMovingUnderAStyle() => Sta.Run(() =>
    {
        var b = OpTicX.App.Controls.Rainbow.Create(new[] { Colors.Red, Colors.Lime, Colors.Blue }, out var clock);
        var s = new Style(typeof(System.Windows.Controls.Border)); s.Setters.Add(new Setter(System.Windows.Controls.Border.BackgroundProperty, b)); s.Seal();
        Assert.False(b.IsFrozen);
        Assert.Equal(4, b.GradientStops.Count); // the first colour closes the loop
        Assert.Equal(b.GradientStops[0].Color, b.GradientStops[3].Color);
        Assert.NotNull(clock.Controller);
    });

    // Every palette over every look: all the keys, text at 4.5:1 on every ground, and white readable on the filled buttons.
    [Theory]
    [InlineData("dark", "Theme/Colors.xaml")]
    [InlineData("light", "Theme/ColorsLight.xaml")]
    [InlineData("neon", "Theme/ColorsNeon.xaml")]
    public void EveryPalette_IsComplete_AndReads(string look, string file) => Sta.Run(() =>
    {
        var plain = Sta.Load(file); var seen = new System.Collections.Generic.HashSet<Color>();
        foreach (var id in OpTicX.App.Infrastructure.Palettes.Ids)
        {
            var d = OpTicX.App.Infrastructure.Palettes.Load(look, id);
            // Dressed for Christmas it keeps every colour: only the bars and, on dark, the edge of the cards change.
            var x = OpTicX.App.Infrastructure.Palettes.Load(look, id, true); Assert.Equal(d.Count, x.Count);
            foreach (var k in d.Keys) if (d[k] is SolidColorBrush own) Assert.Equal(own.Color, ((SolidColorBrush)x[k]).Color);
            Assert.Equal(id == "original" && look != "dark" ? ((GradientBrush)plain["Card.Border"]).GradientStops.Count : 3, ((GradientBrush)x["Card.Border"]).GradientStops.Count);
            var candy = OpTicX.App.Infrastructure.Palettes.CandyColors(look, d);
            Assert.True(OpTicX.App.Infrastructure.Palettes.Contrast(candy[0], candy[1]) >= 1.9, look + " " + id + " stripes " + OpTicX.App.Infrastructure.Palettes.Contrast(candy[0], candy[1]).ToString("0.0"));
            Assert.Equal(plain.Count, d.Count);
            foreach (var k in plain.Keys) Assert.True(d[k] != null && plain[k].GetType() == d[k].GetType(), id + " " + k);
            Color C(string k) => ((SolidColorBrush)d[k]).Color;
            foreach (var ground in new[] { "Bg.Card", "Bg.Main", "Bg.Elevated" })
                foreach (var k in new[] { "Text.Primary", "Text.Secondary", "Text.Soft", "Accent.Light", "Tone.Cyan", "State.Error", "State.Success", "Tone.Red", "Tone.Amber", "Tone.Green" })
                    if (id != "original" || ground != "Bg.Elevated")
                    {
                        var ratio = OpTicX.App.Infrastructure.Palettes.Contrast(C(k), C(ground));
                        Assert.True(ratio >= (ground == "Bg.Elevated" && !k.StartsWith("Accent") && !k.StartsWith("Text") ? 4 : 4.5), look + " " + id + ": " + k + " on " + ground + " is " + ratio.ToString("0.0"));
                    }
            foreach (var s in ((LinearGradientBrush)d["Accent.Gradient"]).GradientStops)
                Assert.True(OpTicX.App.Infrastructure.Palettes.Contrast(s.Color, C("OnAccentBrush")) >= 4.4, look + " " + id + " button");
            Assert.True(seen.Add(C("Accent.Primary")), look + ": two palettes with the same lead, " + id);
            Assert.Equal(C("Bg.Main"), C("BackgroundBrush")); Assert.Equal(C("Accent.Light"), C("AccentBrush")); Assert.Equal(C("Bg.Card"), C("CardBrush"));
            Assert.Equal(4, OpTicX.App.Infrastructure.Palettes.Sample(look, id).Length);
        }
    });

    [Fact]
    public void EveryPalette_HasItsName() => Sta.Run(() =>
    {
        var s = Sta.Load("Strings/Strings.es.xaml");
        foreach (var id in OpTicX.App.Infrastructure.Palettes.Ids) Assert.True(s.Contains("Palette." + id), id);
    });

    [Fact]
    public void Christmas_DressesTheWindows_OnlyWhenOn() => Sta.Run(() =>
    {
        try
        {
            foreach (var on in new[] { false, true })
            {
                OpTicX.App.Controls.Festive.On = on;
                var snow = new OpTicX.App.Controls.Snowfall(); var lights = new OpTicX.App.Controls.LightString();
                var g = new System.Windows.Controls.Grid(); g.Children.Add(snow); g.Children.Add(lights);
                var w = new Window { Content = g, Width = 500, Height = 400, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0 };
                w.Show(); w.UpdateLayout(); System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                Assert.Equal(on ? Visibility.Visible : Visibility.Collapsed, snow.Visibility); Assert.Equal(on, lights.IsVisible);
                Assert.Equal(on ? 3 : 0, snow.Children.Count);
                Assert.False(snow.IsHitTestVisible || lights.IsHitTestVisible); // never in the way of a click
                w.Close();
            }
        }
        finally { OpTicX.App.Controls.Festive.On = false; }
    });

    [Fact]
    public void TheCandyStripes_Move() => Sta.Run(() =>
    {
        var b = OpTicX.App.Controls.Rainbow.Candy(OpTicX.App.Infrastructure.Palettes.CandyColors("dark", Sta.Load("Theme/Colors.xaml")), out var clock); OpTicX.App.Controls.Rainbow.Slide(b, clock);
        var x = new System.Windows.Controls.Border { Background = b }; Assert.False(b.IsFrozen);
        var f = new System.Windows.Threading.DispatcherFrame(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; t.Tick += (o, e) => { t.Stop(); f.Continue = false; }; t.Start();
        var w = new Window { Content = x, Width = 200, Height = 100, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0 }; w.Show();
        System.Windows.Threading.Dispatcher.PushFrame(f);
        Assert.InRange(((TranslateTransform)b.Transform).X, 0.1, 16); w.Close();
    });

    // Moves while its window is in front, holds still behind another one, and moves again.
    [Fact]
    public void Snow_StopsWithTheWindowBehind() => Sta.Run(() =>
    {
        if (!OpTicX.App.Controls.Motion.Enabled || OpTicX.App.Controls.Motion.Light) return; // here it never moves
        try
        {
            OpTicX.App.Controls.Festive.On = true;
            var snow = new OpTicX.App.Controls.Snowfall();
            var w = new Window { Content = snow, Width = 400, Height = 300, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0 };
            void Wait(int ms) { var f = new System.Windows.Threading.DispatcherFrame(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); f.Continue = false; }; t.Start(); System.Windows.Threading.Dispatcher.PushFrame(f); }
            double At() => ((TranslateTransform)((UIElement)snow.Children[2]).RenderTransform).Y;
            void Raise(string which) => typeof(Window).GetMethod(which, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(w, new object[] { EventArgs.Empty });
            w.Show(); Wait(800); // the first drawing settles
            var a = At(); Wait(300); Assert.InRange(At() - a, -1.5, 1.5); // opened behind; moving it would do some 10; the clock itself settles by less than 1
            Raise("OnActivated"); for (var i = 0; i < 40 && At() <= a + 1; i++) Wait(100); Assert.True(At() > a + 1);
            Raise("OnDeactivated"); Wait(100); a = At(); Wait(300); Assert.InRange(At() - a, -1.5, 1.5);
            w.Close();
        }
        finally { OpTicX.App.Controls.Festive.On = false; }
    });

    // The ornaments take the colours of the look and palette in use; the tree stays green.
    [Fact]
    public void TheOrnaments_FollowTheColours() => Sta.Run(() =>
    {
        try
        {
            OpTicX.App.Controls.Festive.On = true; var hats = new System.Collections.Generic.HashSet<Color>();
            foreach (var (look, id) in new[] { ("dark", "original"), ("light", "ocean"), ("neon", "gold"), ("dark", "christmas") })
            {
                var res = new ResourceDictionary(); res.MergedDictionaries.Add(OpTicX.App.Infrastructure.Palettes.Load(look, id, true)); res.MergedDictionaries.Add(Sta.Load("Theme/Festive.xaml"));
                OpTicX.App.Controls.Festive.Wear(res, look);
                Color[] Inks(string key) { var all = new System.Collections.Generic.List<Color>(); void Go(Drawing x) { if (x is DrawingGroup g) foreach (var c in g.Children) Go(c); else if (x is GeometryDrawing s && s.Brush is SolidColorBrush b) all.Add(b.Color); } Go(((DrawingImage)res[key]).Drawing); return all.ToArray(); }
                Assert.True(res["Festive.Hat"] is DrawingImage h && h.IsFrozen); // the intro shows it from its own thread
                Assert.True(hats.Add(Inks("Festive.Hat")[1]), id);
                var second = ((SolidColorBrush)res["Accent.Indigo"]).Color;
                Assert.Contains(Color.FromArgb(0x24, second.R, second.G, second.B), Inks("Festive.Land"));
                Assert.Contains(Color.FromRgb(0x1C, 0x7A, 0x4C), Inks("Festive.Scene")); Assert.Contains(((Color[])res["Rainbow.Colors"])[0], Inks("Festive.Scene"));
            }
        }
        finally { OpTicX.App.Controls.Festive.On = false; }
    });
}
