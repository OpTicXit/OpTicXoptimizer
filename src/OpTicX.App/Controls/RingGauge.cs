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
        // Ticks > 0: an open 240° arc of radial ticks (lit up to Value) instead of the full ring.
        public static readonly DependencyProperty TicksProperty = DependencyProperty.Register(nameof(Ticks), typeof(int), typeof(RingGauge),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender), v => (int)v >= 0 && (int)v <= 200);
        public int Ticks { get => (int)GetValue(TicksProperty); set => SetValue(TicksProperty, value); }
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

        FormattedText Text(string s, double size, Brush b, FontWeight w) =>
            new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, w, FontStretches.Normal),
                size, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        static Color Lerp(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        void RenderTicks(DrawingContext dc, Point c, double size)
        {
            int n = Math.Max(2, Ticks);
            double r = size / 2 - 2, len = Math.Max(6, size * 0.11), shown = (double)GetValue(ShownProperty);
            var off = new Pen(new SolidColorBrush(Color.FromRgb(0x3A, 0x35, 0x55)), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            Color lo = Color.FromRgb(0x6A, 0x4B, 0xF5), hi = Color.FromRgb(0xD4, 0x6B, 0xFF);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / (n - 1), a = (-120 + 240 * t) * Math.PI / 180;
                var p1 = new Point(c.X + (r - len) * Math.Sin(a), c.Y - (r - len) * Math.Cos(a));
                var p2 = new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a));
                var pen = shown > 0.001 && t <= shown ? new Pen(new SolidColorBrush(Lerp(lo, hi, t)), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round } : off;
                dc.DrawLine(pen, p1, p2);
            }
            var label = Text(Label, size / 5.5, Find("Text.Primary", Brushes.White), FontWeights.SemiBold);
            var caption = Text(Caption, 12, Find("Text.Secondary", Brushes.Gray), FontWeights.Normal);
            dc.DrawText(label, new Point(c.X - label.Width / 2, c.Y - label.Height / 2));
            if (!string.IsNullOrEmpty(Caption)) dc.DrawText(caption, new Point(c.X - caption.Width / 2, c.Y + label.Height / 2));
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 8) return;
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            if (Ticks > 0) { RenderTicks(dc, c, size); return; }
            const double thick = 10;
            double r = size / 2 - thick / 2;
            var track = new Pen(Find("Bg.Elevated", Brushes.DimGray), thick);
            dc.DrawEllipse(null, track, c, r, r);
            double shown = (double)GetValue(ShownProperty);
            if (shown > 0.001)
            {
                var pen = new Pen(Find("Accent.Gradient", Brushes.DeepSkyBlue), thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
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
            var label = Text(Label, size / 5, primary, FontWeights.SemiBold);
            var caption = Text(Caption, 12, secondary, FontWeights.Normal);
            bool hasCap = !string.IsNullOrEmpty(Caption);
            double total = label.Height + (hasCap ? caption.Height : 0);
            dc.DrawText(label, new Point(c.X - label.Width / 2, c.Y - total / 2));
            if (hasCap) dc.DrawText(caption, new Point(c.X - caption.Width / 2, c.Y - total / 2 + label.Height));
        }
    }
}
