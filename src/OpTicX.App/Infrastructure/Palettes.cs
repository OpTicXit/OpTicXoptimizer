using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace OpTicX.App.Infrastructure
{
    /// <summary>Four colours and a ground tint. The rest of a look (text tones, buttons, glows) is worked out from them, always readable.</summary>
    public sealed class Palette
    {
        internal Palette(string id, uint lead, uint second, uint live, uint mate, double hue, double tint)
        { Id = id; Lead = Palettes.Rgb(lead); Second = Palettes.Rgb(second); Live = Palettes.Rgb(live); Mate = Palettes.Rgb(mate); Hue = hue; Tint = tint; }

        public string Id { get; }
        /// <summary>Leads; goes with it; marks live readings; the companion.</summary>
        internal Color Lead, Second, Live, Mate;
        /// <summary>Hue of the grounds (0-360) and how much of it: 1 = as much as the original.</summary>
        internal double Hue, Tint;
    }

    /// <summary>The colour palettes in Settings. Each one works over the dark, light and neon looks.</summary>
    public static class Palettes
    {
        public const string Original = "original", Christmas = "christmas";

        /// <summary>In the order Settings shows them. "original" is the look's own colours.</summary>
        public static readonly IReadOnlyList<string> Ids;
        static readonly Dictionary<string, Palette> all;

        static Palettes()
        {
            var list = new[]
            {
                new Palette("electric", 0x2F8BFF, 0x5B7BFF, 0x22D3EE, 0x7C6CFF, 218, 1.1),
                new Palette("ocean", 0x0EA5E9, 0x3B82F6, 0x2DD4BF, 0x67E8F9, 203, 1.2),
                new Palette("ice", 0x8AD8FF, 0x7FA8FF, 0xC4F1FF, 0xB8C7FF, 210, 0.8),
                new Palette("turquoise", 0x14C8B8, 0x0EA5C6, 0x5EEAD4, 0x4ADE80, 184, 1.1),
                new Palette("emerald", 0x10C987, 0x12A594, 0x6EE7B7, 0xA3E635, 164, 1.0),
                new Palette("forest", 0x6BBF59, 0x3F9A6B, 0xD9B45B, 0xA8C686, 130, 0.8),
                new Palette("lime", 0xA3E635, 0x4ADE80, 0xFDE047, 0x2DD4BF, 90, 0.7),
                new Palette("gold", 0xF5B83D, 0xE08E2B, 0xFFE08A, 0xFF8F5A, 40, 0.8),
                new Palette("orange", 0xFF7A1A, 0xFF5252, 0xFFC247, 0xFFA26B, 22, 0.8),
                new Palette("sunset", 0xFF6B4A, 0xE0489B, 0xFFB020, 0xFF4F87, 330, 0.9),
                new Palette("red", 0xFF3B4E, 0xE0245E, 0xFF9A62, 0xFF7D92, 350, 0.8),
                new Palette("wine", 0xC93A63, 0x8E3B8C, 0xE8A0B4, 0xD9775F, 335, 0.9),
                new Palette("pink", 0xFF6FC0, 0xD96BFF, 0xFFB3CF, 0xFF8FA0, 325, 0.9),
                new Palette("fuchsia", 0xE83CF0, 0x9B4DFF, 0x5CC8FF, 0xFF4FA0, 292, 1.0),
                new Palette("lavender", 0xA99BFF, 0x8FA8FF, 0xD9CCFF, 0xF0ABFC, 252, 0.9),
                new Palette("indigo", 0x5B63FF, 0x7C4DFF, 0x60A5FA, 0xA78BFA, 236, 1.3),
                new Palette("aurora", 0x34E0A1, 0x4F9DFF, 0xA56BFF, 0xFF6BD6, 222, 1.2),
                new Palette("copper", 0xD98A5B, 0xB8684A, 0xF0C49A, 0xC9A27A, 20, 0.6),
                new Palette("graphite", 0xA9B1C2, 0x7F8AA0, 0xD5DAE4, 0x94A3B8, 220, 0.25),
                new Palette(Christmas, 0xEF3F4A, 0x2FA866, 0xFFC94D, 0x4CC38A, 158, 1.0),
            };
            Ids = new[] { Original }.Concat(list.Select(p => p.Id)).ToArray();
            all = list.ToDictionary(p => p.Id);
        }

        /// <summary>"dark", "light" or "neon": what the chosen theme means right now.</summary>
        public static string Look(string theme)
        {
            if (theme != "system") return theme;
            try { return Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0), 1) ? "light" : "dark"; }
            catch (Exception) { return "dark"; }
        }

        /// <summary>The colours file of <paramref name="look"/>, repainted with <paramref name="id"/>. Festive: candy stripes and frost, in those same colours.</summary>
        public static ResourceDictionary Load(string look, string id, bool festive = false)
        {
            var file = look == "light" ? "ColorsLight" : look == "neon" ? "ColorsNeon" : "Colors";
            var d = new ResourceDictionary { Source = new Uri("pack://application:,,,/OpTicXoptimizer;component/Theme/" + file + ".xaml") };
            if (id != null && all.TryGetValue(id, out var p)) Paint(d, look, p);
            if (!festive) return d;
            d["Accent.Cool"] = Controls.Rainbow.Candy(CandyColors(look, d), out _);
            // A line of frost along the top of every card; neon keeps its lit edge and a light ground would not show it.
            if (look == "dark") d["Card.Border"] = Frozen(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0xB0, 0xEA, 0xF6, 0xFF), 0), new GradientStop(Color.FromArgb(0x38, 0xEA, 0xF6, 0xFF), 0.12), new GradientStop(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF), 1) }, new Point(0, 0), new Point(0, 1)));
            return d;
        }

        /// <summary>The four colours a palette really shows over a look, for its sample in Settings.</summary>
        public static Color[] Sample(string look, string id)
        {
            var light = look == "light"; var neon = look == "neon";
            if (id == null || !all.TryGetValue(id, out var p))
                return (light ? new uint[] { 0x7C3AED, 0x4F46E5, 0x0891B2, 0xC026D3 } : neon ? new uint[] { 0xFF2BD6, 0x4D7CFF, 0x00F0FF, 0xA96BFF } : new uint[] { 0x9D5CFF, 0x6C6CFF, 0x00E5FF, 0xFF4FD8 }).Select(Rgb).ToArray();
            var ground = Ground(Rgb(light ? 0xE5E7F3u : neon ? 0x15152Au : 0x191B2Bu), p, 1);
            return new[] { p.Lead, p.Second, p.Live, p.Mate }.Select(c => Fit(c, ground, 3.6, !light)).ToArray();
        }

        static void Paint(ResourceDictionary d, string look, Palette p)
        {
            var dark = look != "light";
            Color Now(string key) => ((SolidColorBrush)d[key]).Color;
            // Keeps how see-through each key is; only the colour changes.
            void Put(Color c, params string[] keys) { foreach (var k in keys) d[k] = Solid(c, Now(k).A); }
            void Stops(string key, params Color[] to)
            {
                var g = ((GradientBrush)d[key]).Clone();
                for (var i = 0; i < g.GradientStops.Count; i++) { var c = to[Math.Min(i, to.Length - 1)]; g.GradientStops[i].Color = Color.FromArgb(g.GradientStops[i].Color.A, c.R, c.G, c.B); }
                g.Freeze(); d[key] = g;
            }

            foreach (var k in new[] { "Bg.Main", "Bg.Secondary", "Bg.Card", "Bg.Elevated", "Border.Subtle", "Card.Fill", "BackgroundBrush", "SidebarBrush", "CardBrush", "SwitchOffBrush",
                                      "Scrim.66", "Scrim.8C", "Scrim.A6", "Scrim.B3", "Scrim.D9" }) Put(Ground(Now(k), p, 1), k);
            foreach (var k in new[] { "Text.Secondary", "TextSecondaryBrush", "Text.Soft" }) Put(Ground(Now(k), p, 0.7), k);
            Stops("Mouse.Body", ((GradientBrush)d["Mouse.Body"]).GradientStops.Select(s => Ground(s.Color, p, 1)).ToArray());

            // The hardest ground to read on decides: the lightest of a dark look, the darkest of a light one.
            var ground = Now("Bg.Elevated");
            Color lead = Fit(p.Lead, ground, 3.6, dark), second = Fit(p.Second, ground, 3.6, dark), live = Fit(p.Live, ground, 3.6, dark), mate = Fit(p.Mate, ground, 3.6, dark);
            Put(lead, "Accent.Primary", "Border.Hot", "Fill.Hover", "AccentBackgroundBrush", "Mouse.Seen", "Tile.Fill", "Tile.Hot", "Tile.Border", "Pill.Border");
            Put(dark ? Fit(Mix(p.Lead, Colors.White, 0.28), ground, 6.5, true) : Fit(p.Lead, ground, 5.2, false), "Accent.Light", "AccentBrush");
            Put(second, "Accent.Indigo"); Put(mate, "Accent.Pink"); Put(live, "Accent.Cyan", "Mouse.Held");
            Put(dark ? Fit(Mix(p.Live, Colors.White, 0.4), ground, 7, true) : Fit(p.Live, ground, 4.8, false), "Tone.Cyan");
            d["Ring.From"] = live; d["Ring.To"] = lead;

            // Under white text: never lighter than 4.9:1.
            Stops("Accent.Gradient", Fit(p.Second, Colors.White, 4.9, false), Fit(p.Lead, Colors.White, 4.9, false));
            Stops("Accent.Cool", live, second, lead);
            d["Rainbow.Colors"] = new[] { lead, mate, live, second };
            Stops("Hero.Fill", lead, second, live);
            Stops("News.Fill", live, second, lead);
            Stops("Ambient.Violet", lead, second);
            Stops("Ambient.Cyan", p.Id == Christmas ? second : live);
            if (look == "neon") Stops("Card.Border", live, second, lead);
            if (p.Id != Christmas) return;
            Stops("Accent.Gradient", Fit(Rgb(0xD62F3C), Colors.White, 4.9, false), Rgb(0x9E1B2A)); // green into red goes brown halfway
        }

        /// <summary>The palette's lead and white; on a light ground, the lead and a pale shade of it.</summary>
        public static Color[] CandyColors(string look, ResourceDictionary colors)
        {
            var lead = OnWhite(((SolidColorBrush)colors["Accent.Primary"]).Color);
            return new[] { lead, look == "light" ? Mix(lead, Colors.White, 0.68) : Rgb(0xFFF4F2) };
        }

        /// <summary>Deep enough to stand next to white: a pale palette's hat would melt into its own fur.</summary>
        internal static Color OnWhite(Color c) => Fit(c, Colors.White, 3, false);
        internal static Color Darker(Color c, double by) => Mix(c, Colors.Black, by);
        /// <summary>Snow: white on a dark ground; on a light one, the palette's hue, soft.</summary>
        internal static Color Snow(string look, Color lead)
        {
            if (look != "light") return Colors.White;
            Split(lead, out var h, out var s, out _);
            return Join(255, h, Math.Min(s, 0.42), 0.66);
        }

        internal static Color Rgb(uint c) => Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c);
        static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
        static SolidColorBrush Solid(Color c, byte alpha) => Frozen(new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)));
        static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));

        static double Luminance(Color c)
        {
            double L(byte v) { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
        }

        /// <summary>WCAG contrast, 1 to 21.</summary>
        public static double Contrast(Color a, Color b) { double x = Luminance(a), y = Luminance(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }

        // Lighter or darker, a little at a time, until it stands out enough. Darker keeps the colour vivid: a pastel mixed with black turns grey.
        static Color Fit(Color c, Color ground, double ratio, bool lighter)
        {
            if (!lighter && Contrast(c, ground) < ratio)
            {
                Split(c, out var h, out var s, out var l);
                for (; l > 0 && Contrast(c, ground) < ratio; l -= 0.01) c = Join(255, h, s * 0.9, l);
                return c;
            }
            for (var i = 0; i < 80 && Contrast(c, ground) < ratio; i++) c = Mix(c, Colors.White, 0.04);
            return c;
        }

        // Same lightness, the palette's hue. A pale ground with more colour would eat into the contrast.
        static Color Ground(Color c, Palette p, double share)
        {
            Split(c, out _, out var s, out var l);
            return Join(c.A, p.Hue / 360, Math.Min(1, s * (l > 0.5 ? Math.Min(1, p.Tint) : p.Tint) * share), l);
        }

        static void Split(Color c, out double h, out double s, out double l)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            l = (max + min) / 2; h = 0; s = 0;
            if (d == 0) return;
            s = d / (l > 0.5 ? 2 - max - min : max + min);
            h = (max == r ? (g - b) / d + 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4) % 6 / 6;
        }

        static Color Join(byte alpha, double h, double s, double l)
        {
            var q = l < 0.5 ? l * (1 + s) : l + s - l * s; var m = 2 * l - q;
            byte Part(double t) { t = t < 0 ? t + 1 : t > 1 ? t - 1 : t; return (byte)Math.Round(255 * (t < 1 / 6.0 ? m + (q - m) * 6 * t : t < 0.5 ? q : t < 2 / 3.0 ? m + (q - m) * (2 / 3.0 - t) * 6 : m)); }
            return Color.FromArgb(alpha, Part(h + 1 / 3.0), Part(h), Part(h - 1 / 3.0));
        }
    }
}
