using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace OpTicX.App.Controls
{
    // Smooth area chart of Points (each 0..1, 1 = top) with a fading fill and a dot on the last reading. Draws no curve when empty.
    public class Sparkline : FrameworkElement
    {
        public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(nameof(Points), typeof(IReadOnlyList<double>), typeof(Sparkline),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Sparkline),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        // Dashed vertical lines and faint horizontal ones behind the curve.
        public static readonly DependencyProperty GridProperty = DependencyProperty.Register(nameof(Grid), typeof(bool), typeof(Sparkline),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public IReadOnlyList<double> Points { get => (IReadOnlyList<double>)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
        public bool Grid { get => (bool)GetValue(GridProperty); set => SetValue(GridProperty, value); }

        // Spoken summary: how many points, the last one and the range. The caller's AutomationProperties.Name says what and in which unit.
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new TextPeer(this, () =>
        {
            var p = Points;
            if (p == null || p.Count == 0) return "";
            string N(double v) => v.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture);
            var f = TryFindResource("A11y.Sparkline") as string ?? "{0}: {1} ({2}–{3})";
            return string.Format(f, p.Count, N(p[p.Count - 1]), N(System.Linq.Enumerable.Min(p)), N(System.Linq.Enumerable.Max(p)));
        });

        // Faint lines in the text colour: light on the dark theme, dark on the light one. Made again when the theme changes.
        static Pen gridDash, gridLine;
        public static void ThemeChanged() => gridDash = gridLine = null;
        static Color Ink => (Application.Current?.TryFindResource("Text.Primary") as SolidColorBrush)?.Color ?? Colors.White;
        static Pen GridDash => gridDash ?? (gridDash = Frozen(new Pen(new SolidColorBrush(Color.FromArgb(0x1F, Ink.R, Ink.G, Ink.B)), 1) { DashStyle = new DashStyle(new double[] { 3, 5 }, 0) }));
        static Pen GridLine => gridLine ?? (gridLine = Frozen(new Pen(new SolidColorBrush(Color.FromArgb(0x0D, Ink.R, Ink.G, Ink.B)), 1)));
        static Pen Frozen(Pen p) { p.Freeze(); return p; }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, height = ActualHeight;
            if (w <= 2 || height <= 2) return;
            if (Grid)
            {
                for (int i = 0; i <= 10; i++) { double x = Math.Round(w * i / 10) + 0.5; dc.DrawLine(GridDash, new Point(x, 0), new Point(x, height)); }
                for (int i = 0; i <= 4; i++) { double y = Math.Round((height - 1) * i / 4) + 0.5; dc.DrawLine(GridLine, new Point(0, y), new Point(w, y)); }
            }
            var p = Points;
            if (p == null || p.Count == 0) return;
            var brush = Stroke ?? TryFindResource("Accent.Light") as Brush ?? Brushes.Cyan;
            double right = w - 4, h = height - 6; // room for the dot and the line's thickness
            int count = p.Count == 1 ? 2 : p.Count; // a single reading draws as a flat line
            var at = new Point[count];
            for (int i = 0; i < count; i++) at[i] = new Point(right * i / (count - 1), 3 + h * (1 - Math.Max(0, Math.Min(1, p[Math.Min(i, p.Count - 1)]))));

            if (brush is SolidColorBrush solid)
            {
                var c = solid.Color;
                var fill = new LinearGradientBrush(Color.FromArgb(0x55, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B), 90);
                dc.DrawGeometry(fill, null, Curve(at, height));
            }
            dc.DrawGeometry(null, new Pen(brush, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Curve(at, null));
            var last = at[count - 1];
            dc.PushOpacity(0.3); dc.DrawEllipse(brush, null, last, 4, 4); dc.Pop();
            dc.DrawEllipse(brush, null, last, 2.5, 2.5);
        }

        // Horizontal control points: the curve is smooth and never overshoots a reading. With a floor, it closes down to it (the fill).
        static Geometry Curve(Point[] at, double? floor)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(floor.HasValue ? new Point(at[0].X, floor.Value) : at[0], floor.HasValue, floor.HasValue);
                if (floor.HasValue) ctx.LineTo(at[0], false, false);
                for (int i = 1; i < at.Length; i++)
                {
                    double mid = (at[i - 1].X + at[i].X) / 2;
                    ctx.BezierTo(new Point(mid, at[i - 1].Y), new Point(mid, at[i].Y), at[i], true, true);
                }
                if (floor.HasValue) ctx.LineTo(new Point(at[at.Length - 1].X, floor.Value), false, false);
            }
            geo.Freeze();
            return geo;
        }
    }
}
