using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace OpTicX.App.Controls
{
    // Polyline of Points (each 0..1, 1 = top). Draws nothing when empty.
    public class Sparkline : FrameworkElement
    {
        public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(nameof(Points), typeof(IReadOnlyList<double>), typeof(Sparkline),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Sparkline),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public IReadOnlyList<double> Points { get => (IReadOnlyList<double>)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            var p = Points;
            if (p == null || p.Count == 0 || ActualWidth <= 2 || ActualHeight <= 2) return;
            var brush = Stroke ?? TryFindResource("Accent.Light") as Brush ?? Brushes.Cyan;
            double h = ActualHeight - 2;
            Point At(int i, int n) => new Point(n == 1 ? (i == 0 ? 0 : ActualWidth) : ActualWidth * i / (n - 1), 1 + h * (1 - Math.Max(0, Math.Min(1, p[Math.Min(i, p.Count - 1)]))));
            int count = p.Count == 1 ? 2 : p.Count; // a single reading draws as a flat line
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(At(0, count), false, false);
                for (int i = 1; i < count; i++) ctx.LineTo(At(i, count), true, true);
            }
            geo.Freeze();
            dc.DrawGeometry(null, new Pen(brush, 1.5) { LineJoin = PenLineJoin.Round }, geo);
        }
    }
}
