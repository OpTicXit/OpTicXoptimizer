using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OpTicX.App.Controls
{
    // Ring that fills clockwise to Value (0..1). Shown follows Value, animated only when Value changes.
    public class RingGauge : Control
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(RingGauge),
            new PropertyMetadata(0.0, OnValueChanged, (d, v) => Math.Max(0.0, Math.Min(1.0, (double)v))));
        public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(RingGauge),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(nameof(Caption), typeof(string), typeof(RingGauge),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
        // Open: a 240° arc from From to To with a glow and a lit tip, instead of the full ring.
        public static readonly DependencyProperty OpenProperty = DependencyProperty.Register(nameof(Open), typeof(bool), typeof(RingGauge),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FromProperty = DependencyProperty.Register(nameof(From), typeof(Color), typeof(RingGauge),
            new FrameworkPropertyMetadata(Color.FromRgb(0x06, 0xB6, 0xD4), FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty ToProperty = DependencyProperty.Register(nameof(To), typeof(Color), typeof(RingGauge),
            new FrameworkPropertyMetadata(Color.FromRgb(0x8B, 0x5C, 0xF6), FrameworkPropertyMetadataOptions.AffectsRender));
        public bool Open { get => (bool)GetValue(OpenProperty); set => SetValue(OpenProperty, value); }
        public Color From { get => (Color)GetValue(FromProperty); set => SetValue(FromProperty, value); }
        public Color To { get => (Color)GetValue(ToProperty); set => SetValue(ToProperty, value); }
        static readonly DependencyProperty ShownProperty = DependencyProperty.Register("Shown", typeof(double), typeof(RingGauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
        public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }

        static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var g = (RingGauge)d;
            var to = (double)e.NewValue;
            if (Motion.Enabled) g.BeginAnimation(ShownProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(400)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            else { g.BeginAnimation(ShownProperty, null); g.SetValue(ShownProperty, to); }
        }

        Brush Find(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new TextPeer(this, () => (Label + " " + Caption).Trim());

        FormattedText Text(string s, double size, Brush b, FontWeight w) =>
            new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(TryFindResource("Font.Title") as FontFamily ?? new FontFamily("Segoe UI"), FontStyles.Normal, w, FontStretches.Normal),
                size, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        // Never wider than the hole of the ring: the size drops until it fits.
        FormattedText Fit(string s, double size, Brush b, FontWeight w, double max)
        {
            var t = Text(s, size, b, w);
            return t.Width <= max ? t : Text(s, Math.Max(8, size * max / t.Width), b, w);
        }

        static Color Lerp(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        static Geometry Arc(Point c, double r, double from, double to)
        {
            Point At(double t) { double a = (-120 + 240 * t) * Math.PI / 180; return new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)); }
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(At(from), false, false);
                ctx.ArcTo(At(to), new Size(r, r), 0, (to - from) * 240 > 180, SweepDirection.Clockwise, true, false);
            }
            geo.Freeze();
            return geo;
        }

        static Pen Round(Color c, double alpha, double thick) =>
            new Pen(new SolidColorBrush(Color.FromArgb((byte)(255 * alpha), c.R, c.G, c.B)), thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        void RenderArc(DrawingContext dc, Point c, double size)
        {
            double thick = size * 0.085, r = size / 2 - thick - 2, shown = (double)GetValue(ShownProperty);
            dc.DrawGeometry(null, Round(Colors.White, 0.07, thick), Arc(c, r, 0, 1));
            if (shown > 0.001)
            {
                // Glow: wider, fainter strokes under the arc; cheaper than a blur effect on every live reading.
                for (int g = 3; g >= 1; g--) dc.DrawGeometry(null, Round(Lerp(From, To, shown / 2), 0.07, thick + g * size * 0.03), Arc(c, r, 0, shown));
                // The gradient follows the arc: short flat pieces, rounded only at both ends.
                int n = Math.Max(1, (int)Math.Ceiling(shown * 60));
                dc.DrawGeometry(null, Round(From, 1, thick), Arc(c, r, 0, Math.Min(shown, 0.002)));
                for (int i = 0; i < n; i++)
                {
                    double t0 = shown * i / n, t1 = Math.Min(shown, shown * (i + 1) / n + 0.003);
                    dc.DrawGeometry(null, new Pen(new SolidColorBrush(Lerp(From, To, t0)), thick), Arc(c, r, t0, t1));
                }
                double a = (-120 + 240 * shown) * Math.PI / 180;
                var tip = new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a));
                var end = Lerp(From, To, shown);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x38, end.R, end.G, end.B)), null, tip, thick * 1.1, thick * 1.1);
                dc.DrawEllipse(new SolidColorBrush(end), null, tip, thick / 2, thick / 2);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0xE6, 255, 255, 255)), null, tip, thick * 0.22, thick * 0.22);
            }
            var label = Fit(Label, size / 4.8, Find("Text.Primary", Brushes.White), FontWeights.Bold, 1.55 * r);
            var caption = Fit(Caption, 13, Find("Text.Secondary", Brushes.Gray), FontWeights.Normal, 1.4 * r);
            dc.DrawText(label, new Point(c.X - label.Width / 2, c.Y - label.Height / 2 - 2));
            if (!string.IsNullOrEmpty(Caption)) dc.DrawText(caption, new Point(c.X - caption.Width / 2, c.Y + label.Height / 2 + 2));
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 8) return;
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            if (Open) { RenderArc(dc, c, size); return; }
            const double thick = 10;
            double r = size / 2 - thick / 2;
            var track = new Pen(Find("Border.Subtle", Brushes.DimGray), thick);
            dc.DrawEllipse(null, track, c, r, r);
            double shown = (double)GetValue(ShownProperty);
            if (shown > 0.001)
            {
                var pen = new Pen(Find("Accent.Cool", Brushes.DeepSkyBlue), thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                if (shown >= 0.999) dc.DrawEllipse(null, pen, c, r, r);
                else
                {
                    double a = shown * 2 * Math.PI;
                    var start = new Point(c.X, c.Y - r);
                    var end = new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a));
                    var geo = new StreamGeometry();
                    using (var ctx = geo.Open())
                    {
                        ctx.BeginFigure(start, false, false);
                        ctx.ArcTo(end, new Size(r, r), 0, shown > 0.5, SweepDirection.Clockwise, true, false);
                    }
                    geo.Freeze();
                    dc.DrawGeometry(null, pen, geo);
                }
            }
            var primary = Find("Text.Primary", Brushes.White);
            var secondary = Find("Text.Secondary", Brushes.Gray);
            var label = Fit(Label, size / 5, primary, FontWeights.SemiBold, 1.6 * r);
            var caption = Fit(Caption, 13, secondary, FontWeights.Normal, 1.4 * r);
            bool hasCap = !string.IsNullOrEmpty(Caption);
            double total = label.Height + (hasCap ? caption.Height : 0);
            dc.DrawText(label, new Point(c.X - label.Width / 2, c.Y - total / 2));
            if (hasCap) dc.DrawText(caption, new Point(c.X - caption.Width / 2, c.Y - total / 2 + label.Height));
        }
    }
}
