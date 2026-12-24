using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace OpTicX.App.Controls
{
    /// <summary>The Christmas look. The app sets it before it makes a window; the ornaments ask here whether they show.</summary>
    public static class Festive
    {
        public static volatile bool On; // the intro asks from its own thread
        public static Visibility Shown => On ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>The bulbs, their wire and the snow, in the colours of the look in use.</summary>
        internal static Color[] Lights = { Color.FromRgb(0xFF, 0x4B, 0x55), Color.FromRgb(0xFF, 0xCB, 0x47), Color.FromRgb(0x3E, 0xDC, 0x8B), Color.FromRgb(0x5A, 0xB8, 0xFF), Color.FromRgb(0xFF, 0x9A, 0x3D) };
        internal static Color Wire = Color.FromRgb(0x2F, 0x6B, 0x4C), Snow = Colors.White;
        /// <summary>The hat for the intro, which lives on its own thread; null = as drawn.</summary>
        internal static ImageSource Hat;

        static uint Rgb(Color c) => (uint)(c.R << 16 | c.G << 8 | c.B);

        /// <summary>
        /// The drawings of Theme/Festive.xaml in the colours the app wears: hat, scarf and one present take the lead, the other present and the
        /// far pines its companion, the baubles the bulbs' own. Call it once the theme is in <paramref name="app"/> and before making a window.
        /// </summary>
        public static void Wear(ResourceDictionary app, string look)
        {
            Color C(string key) => ((SolidColorBrush)app[key]).Color;
            Color lead = Infrastructure.Palettes.OnWhite(C("Accent.Primary")), mate = C("Accent.Indigo");
            Lights = (Color[])app["Rainbow.Colors"];
            Wire = Infrastructure.Palettes.Darker(mate, 0.4); Snow = Infrastructure.Palettes.Snow(look, C("Accent.Primary"));
            var to = new Dictionary<uint, Color> { { 0xD9303C, lead }, { 0x2C78C9, Infrastructure.Palettes.OnWhite(mate) }, { 0x2FA866, mate } };
            var bulbs = new uint[] { 0xFF4B55, 0xFFCB47, 0x5AB8FF, 0x3EDC8B, 0xFF9A3D };
            for (var i = 0; i < bulbs.Length; i++) to[bulbs[i]] = Lights[i % Lights.Length];

            var drawn = new ResourceDictionary { Source = new Uri("pack://application:,,,/OpTicXoptimizer;component/Theme/Festive.xaml") };
            foreach (var key in new[] { "Festive.Hat", "Festive.Scene", "Festive.Land" })
            {
                if (!On && key != "Festive.Hat") { app.Remove(key); continue; } // Settings always shows the hat
                var image = ((DrawingImage)drawn[key]).Clone();
                Repaint(image.Drawing, to);
                image.Freeze(); app[key] = image;
            }
            Hat = (ImageSource)app["Festive.Hat"];
        }

        static void Repaint(Drawing d, Dictionary<uint, Color> to)
        {
            if (d is DrawingGroup g) { foreach (var x in g.Children) Repaint(x, to); return; }
            if (d is GeometryDrawing s && s.Brush is SolidColorBrush b && to.TryGetValue(Rgb(b.Color), out var c)) s.Brush = new SolidColorBrush(Color.FromArgb(b.Color.A, c.R, c.G, c.B));
        }
    }

    /// <summary>Endless motion for an ornament: only while its window is in front, never on a modest PC or with animations off.</summary>
    sealed class EndlessMotion
    {
        readonly FrameworkElement owner;
        readonly List<AnimationClock> clocks = new List<AnimationClock>();
        Window window;

        public EndlessMotion(FrameworkElement e) { owner = e; e.Unloaded += (s, a) => Stop(); }

        public static bool Allowed => Motion.Enabled && !Motion.Light;

        public void Add(Animatable target, DependencyProperty p, DoubleAnimation a, int fps) => target.ApplyAnimationClock(p, Clock(a, fps));
        public void Add(UIElement target, DependencyProperty p, DoubleAnimation a, int fps) => target.ApplyAnimationClock(p, Clock(a, fps));
        AnimationClock Clock(DoubleAnimation a, int fps)
        {
            a.RepeatBehavior = RepeatBehavior.Forever;
            Timeline.SetDesiredFrameRate(a, fps);
            var c = a.CreateClock(); clocks.Add(c);
            return c;
        }

        /// <summary>After the last Add.</summary>
        public void Follow()
        {
            window = Window.GetWindow(owner);
            if (window == null) return;
            window.Activated += Go; window.Deactivated += Wait;
            if (!window.IsActive) Wait(null, null);
        }

        void Go(object s, EventArgs e) { foreach (var c in clocks) c.Controller.Resume(); }
        void Wait(object s, EventArgs e) { foreach (var c in clocks) c.Controller.Pause(); }
        public void Stop()
        {
            foreach (var c in clocks) c.Controller.Remove();
            clocks.Clear();
            if (window == null) return;
            window.Activated -= Go; window.Deactivated -= Wait; window = null;
        }
    }

    /// <summary>
    /// Snow behind the page, in three depths. Each depth is one small picture repeated and slid down by exactly its own height,
    /// so the loop has no seam and the graphics card moves three rectangles, not a hundred flakes.
    /// </summary>
    public sealed class Snowfall : Canvas
    {
        sealed class Depth { public int Seed, Flakes, Width, Height; public double Small, Big, Opacity, Seconds, Sway; public bool Crystals; }
        static readonly Depth[] Depths =
        {
            new Depth { Seed = 11, Flakes = 34, Width = 420, Height = 380, Small = 0.7, Big = 1.3, Opacity = 0.45, Seconds = 34, Sway = 8 },
            new Depth { Seed = 23, Flakes = 16, Width = 520, Height = 460, Small = 1.5, Big = 2.4, Opacity = 0.45, Seconds = 24, Sway = 16 },
            new Depth { Seed = 47, Flakes = 7, Width = 640, Height = 560, Small = 4.5, Big = 7, Opacity = 0.34, Seconds = 17, Sway = 24, Crystals = true },
        };

        readonly EndlessMotion motion;

        public Snowfall()
        {
            IsHitTestVisible = false; ClipToBounds = true;
            Visibility = Festive.Shown;
            motion = new EndlessMotion(this);
            Loaded += (s, e) => Start();
            SizeChanged += (s, e) => Fit();
        }

        void Start()
        {
            motion.Stop(); Children.Clear();
            if (Visibility != Visibility.Visible) return;
            if (Motion.Software) { Children.Add(new Settled()); Fit(); return; }
            foreach (var d in Depths)
            {
                var move = new TranslateTransform();
                var r = new Rectangle { Fill = Tile(d, Festive.Snow), Opacity = d.Opacity, RenderTransform = move, Tag = d };
                SetLeft(r, -d.Sway); SetTop(r, -d.Height);
                Children.Add(r);
                if (!EndlessMotion.Allowed) continue;
                motion.Add(move, TranslateTransform.YProperty, new DoubleAnimation(0, d.Height, TimeSpan.FromSeconds(d.Seconds)), 30);
                motion.Add(move, TranslateTransform.XProperty, new DoubleAnimation(-d.Sway, d.Sway, TimeSpan.FromSeconds(d.Seconds / 5)) { AutoReverse = true, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }, 30);
            }
            Fit();
            motion.Follow();
        }

        void Fit()
        {
            foreach (FrameworkElement r in Children) { if (r is Settled) { r.Width = ActualWidth; r.Height = ActualHeight; continue; } var d = (Depth)r.Tag; r.Width = ActualWidth + 2 * d.Sway; r.Height = ActualHeight + d.Height; }
        }

        static Brush Tile(Depth d, Color ink)
        {
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) Flakes(dc, d, ink, 1, d.Width, d.Height);
            var picture = new RenderTargetBitmap(d.Width, d.Height, 96, 96, PixelFormats.Pbgra32);
            picture.Render(v); picture.Freeze();
            var tile = new ImageBrush(picture) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, d.Width, d.Height), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
            tile.Freeze();
            return tile;
        }

        // The same flakes over and over until width x height is covered. Those near an edge show on the other side too: no cut flakes where it repeats.
        static void Flakes(DrawingContext dc, Depth d, Color ink, double opacity, double width, double height)
        {
            var random = new Random(d.Seed);
            var fill = new SolidColorBrush(ink) { Opacity = opacity }; fill.Freeze();
            var pen = new Pen(fill, 1.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; pen.Freeze();
            for (var i = 0; i < d.Flakes; i++)
            {
                double x = random.NextDouble() * d.Width, y = random.NextDouble() * d.Height, size = d.Small + random.NextDouble() * (d.Big - d.Small), turn = random.NextDouble() * 60;
                for (var cx = x - d.Width; cx < width + size; cx += d.Width) for (var cy = y - d.Height; cy < height + size; cy += d.Height)
                {
                    if (cx < -size || cy < -size) continue;
                    if (d.Crystals) Crystal(dc, pen, new Point(cx, cy), size, turn); else dc.DrawEllipse(fill, null, new Point(cx, cy), size, size);
                }
            }
        }

        /// <summary>
        /// Still snow for a window the processor draws. A repeated picture is cheap for the graphics card and very dear without it
        /// (89 ms a frame against 33): flake by flake, only those where something changes are drawn.
        /// </summary>
        sealed class Settled : FrameworkElement
        {
            protected override void OnRender(DrawingContext dc)
            {
                foreach (var d in Depths) Flakes(dc, d, Festive.Snow, d.Opacity, ActualWidth, ActualHeight);
            }
        }

        // Six arms with a small fork on each.
        static void Crystal(DrawingContext dc, Pen pen, Point c, double size, double turn)
        {
            Point At(double degrees, double r) { var a = degrees * Math.PI / 180; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
            for (var arm = 0; arm < 6; arm++)
            {
                var a = turn + arm * 60;
                dc.DrawLine(pen, c, At(a, size));
                var fork = At(a, size * 0.55);
                foreach (var side in new[] { -50, 50 }) { var r = (a + side) * Math.PI / 180; dc.DrawLine(pen, fork, new Point(fork.X + size * 0.36 * Math.Cos(r), fork.Y + size * 0.36 * Math.Sin(r))); }
            }
        }
    }

    /// <summary>A string of coloured bulbs hanging from its top edge; half of them dim while the other half shine.</summary>
    public sealed class LightString : Grid
    {
        readonly EndlessMotion motion;

        public LightString()
        {
            IsHitTestVisible = false; ClipToBounds = true; Height = 26; VerticalAlignment = VerticalAlignment.Top;
            Visibility = Festive.Shown;
            motion = new EndlessMotion(this);
            var even = new Strand(0); var odd = new Strand(1);
            Children.Add(new Strand(-1)); Children.Add(even); Children.Add(odd);
            Loaded += (s, e) =>
            {
                motion.Stop();
                if (Visibility != Visibility.Visible || !EndlessMotion.Allowed) return;
                DoubleAnimation Blink(double from, double to) => new DoubleAnimation(from, to, TimeSpan.FromSeconds(1.5)) { AutoReverse = true, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                motion.Add(even, OpacityProperty, Blink(1, 0.2), 15);
                motion.Add(odd, OpacityProperty, Blink(0.2, 1), 15);
                motion.Follow();
            };
        }

        /// <summary>-1: the wire and the bulbs. 0 and 1: the light of every other bulb.</summary>
        sealed class Strand : FrameworkElement
        {
            const double Swag = 150, Drop = 9; const int Bulbs = 4;
            readonly int part;
            public Strand(int part) { this.part = part; }

            static double Hang(double x) { var t = x % Swag / Swag; return 1 + Drop * 4 * t * (1 - t); }

            protected override void OnRender(DrawingContext dc)
            {
                if (ActualWidth < 1) return;
                if (part < 0)
                {
                    var wire = new StreamGeometry();
                    using (var g = wire.Open())
                    {
                        g.BeginFigure(new Point(0, Hang(0)), false, false);
                        for (var x = 6.0; x < ActualWidth + 6; x += 6) g.LineTo(new Point(x, Hang(x)), true, true);
                    }
                    wire.Freeze();
                    dc.DrawGeometry(null, new Pen(new SolidColorBrush(Festive.Wire), 1.4), wire);
                }
                var n = 0;
                for (var x = Swag / Bulbs / 2; x < ActualWidth; x += Swag / Bulbs, n++)
                {
                    var c = Festive.Lights[n % Festive.Lights.Length]; var y = Hang(x);
                    if (part < 0)
                    {
                        dc.DrawRoundedRectangle(new SolidColorBrush(Infrastructure.Palettes.Darker(Festive.Wire, 0.2)), null, new Rect(x - 1.8, y - 0.5, 3.6, 3.6), 1, 1);
                        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb((byte)(c.R * 0.72), (byte)(c.G * 0.72), (byte)(c.B * 0.72))), null, new Point(x, y + 6.6), 2.9, 4.2);
                    }
                    else if (n % 2 == part)
                    {
                        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x70, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)), null, new Point(x, y + 6.6), 12, 12);
                        dc.DrawEllipse(new SolidColorBrush(c), null, new Point(x, y + 6.6), 2.9, 4.2);
                        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0xB0, 255, 255, 255)), null, new Point(x - 0.8, y + 5.2), 0.8, 1.4);
                    }
                }
            }
        }
    }
}
