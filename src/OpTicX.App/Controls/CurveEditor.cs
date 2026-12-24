using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace OpTicX.App.Controls
{
    public class CurveMove { public int Index; public double X, Y; }

    /// <summary>A curve whose points are moved with the mouse or the arrow keys. It only asks (Move): who owns the points decides where they end up.</summary>
    public class CurveEditor : FrameworkElement
    {
        static DependencyProperty Reg<T>(string name, T value, FrameworkPropertyMetadataOptions more = FrameworkPropertyMetadataOptions.None) =>
            DependencyProperty.Register(name, typeof(T), typeof(CurveEditor), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender | more));
        public static readonly DependencyProperty PointsProperty = Reg<IReadOnlyList<Point>>(nameof(Points), null), FactoryProperty = Reg<IReadOnlyList<Point>>(nameof(Factory), null),
            SelectedProperty = Reg(nameof(Selected), -1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault), RangeProperty = Reg(nameof(Range), Rect.Empty), LiveProperty = Reg<Point?>(nameof(Live), null),
            StepXProperty = Reg(nameof(StepX), 25.0), StepYProperty = Reg(nameof(StepY), 100.0), NudgeXProperty = Reg(nameof(NudgeX), 0.0), NudgeYProperty = Reg(nameof(NudgeY), 15.0),
            UnitXProperty = Reg(nameof(UnitX), ""), UnitYProperty = Reg(nameof(UnitY), ""), MoveProperty = Reg<ICommand>(nameof(Move), null);

        public IReadOnlyList<Point> Points { get => (IReadOnlyList<Point>)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
        /// <summary>The same curve as it comes from the factory, drawn behind.</summary>
        public IReadOnlyList<Point> Factory { get => (IReadOnlyList<Point>)GetValue(FactoryProperty); set => SetValue(FactoryProperty, value); }
        public int Selected { get => (int)GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }
        /// <summary>What the axes show: X, Y, width and height in the curve's own units.</summary>
        public Rect Range { get => (Rect)GetValue(RangeProperty); set => SetValue(RangeProperty, value); }
        public Point? Live { get => (Point?)GetValue(LiveProperty); set => SetValue(LiveProperty, value); }
        public double StepX { get => (double)GetValue(StepXProperty); set => SetValue(StepXProperty, value); }
        public double StepY { get => (double)GetValue(StepYProperty); set => SetValue(StepYProperty, value); }
        /// <summary>How far an arrow key moves a point with Ctrl; 0 = points do not move sideways.</summary>
        public double NudgeX { get => (double)GetValue(NudgeXProperty); set => SetValue(NudgeXProperty, value); }
        public double NudgeY { get => (double)GetValue(NudgeYProperty); set => SetValue(NudgeYProperty, value); }
        public string UnitX { get => (string)GetValue(UnitXProperty); set => SetValue(UnitXProperty, value); }
        public string UnitY { get => (string)GetValue(UnitYProperty); set => SetValue(UnitYProperty, value); }
        public ICommand Move { get => (ICommand)GetValue(MoveProperty); set => SetValue(MoveProperty, value); }

        const double Left = 50, Bottom = 26, Top = 10, Right = 14;
        bool dragging;

        public CurveEditor() { Focusable = true; Cursor = Cursors.Hand; FocusVisualStyle = null; IsEnabledChanged += (s, e) => InvalidateVisual(); }

        Rect Area => new Rect(Left, Top, Math.Max(1, ActualWidth - Left - Right), Math.Max(1, ActualHeight - Top - Bottom));
        Point ToScreen(Point p) { var a = Area; return new Point(a.X + (p.X - Range.X) / Range.Width * a.Width, a.Bottom - (p.Y - Range.Y) / Range.Height * a.Height); }
        Point FromScreen(Point p) { var a = Area; return new Point(Range.X + (p.X - a.X) / a.Width * Range.Width, Range.Y + (a.Bottom - p.Y) / a.Height * Range.Height); }
        bool Usable => Points != null && Points.Count > 0 && !Range.IsEmpty && Range.Width > 0 && Range.Height > 0;
        bool Shown(Point p) => p.X >= Range.Left - 0.01 && p.X <= Range.Right + 0.01;

        // The closest one sideways: a curve has over a hundred points and nobody hits a dot of five pixels.
        int Closest(Point at)
        {
            int best = -1; double far = double.MaxValue;
            for (var i = 0; i < Points.Count; i++) { if (!Shown(Points[i])) continue; var d = Math.Abs(ToScreen(Points[i]).X - at.X); if (d < far) { far = d; best = i; } }
            return best;
        }

        void Ask(int i, double x, double y)
        {
            var m = new CurveMove { Index = i, X = x, Y = Math.Max(Range.Top, Math.Min(Range.Bottom, y)) };
            if (Move?.CanExecute(m) == true) Move.Execute(m);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus(); e.Handled = true;
            if (!Usable) return;
            Selected = Closest(e.GetPosition(this));
            dragging = Selected >= 0 && CaptureMouse();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!dragging || !Usable || Selected < 0 || Selected >= Points.Count) return;
            var p = FromScreen(e.GetPosition(this)); Ask(Selected, p.X, p.Y);
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (dragging) ReleaseMouseCapture(); dragging = false; }
        protected override void OnLostMouseCapture(MouseEventArgs e) => dragging = false;
        protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) => InvalidateVisual();

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Usable) return;
            var i = Selected < 0 || Selected >= Points.Count ? Closest(new Point(Left, 0)) : Selected;
            var side = (Keyboard.Modifiers & ModifierKeys.Control) != 0 && NudgeX > 0;
            switch (e.Key)
            {
                case Key.Left: case Key.Right:
                    var d = e.Key == Key.Left ? -1 : 1;
                    if (side) Ask(i, Points[i].X + d * NudgeX, Points[i].Y);
                    else if (Selected < 0) Selected = i;
                    else if (i + d >= 0 && i + d < Points.Count && Shown(Points[i + d])) Selected = i + d;
                    break;
                case Key.Up: Selected = i; Ask(i, Points[i].X, Points[i].Y + NudgeY); break;
                case Key.Down: Selected = i; Ask(i, Points[i].X, Points[i].Y - NudgeY); break;
                default: return;
            }
            e.Handled = true;
        }

        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new TextPeer(this, () => Usable && Selected >= 0 && Selected < Points.Count
            ? Points[Selected].X.ToString("0.#", CultureInfo.CurrentCulture) + " " + UnitX + ", " + Points[Selected].Y.ToString("0", CultureInfo.CurrentCulture) + " " + UnitY : "");

        Brush Res(string key, Brush other) => TryFindResource(key) as Brush ?? other;

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); // the whole area takes the mouse
            if (!Usable || ActualWidth < 120 || ActualHeight < 80) return;
            var a = Area; var ink = Res("TextSecondaryBrush", Brushes.Gray); var accent = Res("Accent.Light", Brushes.Cyan);
            var line = new Pen(Res("Border.Subtle", Brushes.DimGray), 1); var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var face = new Typeface(System.Windows.Documents.TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            FormattedText Text(string s) => new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 11, ink, dpi);

            // Labels thin out on their own when there is no room for all of them.
            double every = StepX; while (every / Range.Width * a.Width < 46) every *= 2;
            for (var x = Math.Ceiling(Range.Left / every) * every; x <= Range.Right + 0.01; x += every)
            {
                var at = Math.Round(ToScreen(new Point(x, 0)).X) + 0.5; dc.DrawLine(line, new Point(at, a.Top), new Point(at, a.Bottom));
                var t = Text(x.ToString("0", CultureInfo.CurrentCulture)); dc.DrawText(t, new Point(Math.Min(at - t.Width / 2, ActualWidth - t.Width), a.Bottom + 7));
            }
            every = StepY; while (every / Range.Height * a.Height < 24) every *= 2;
            for (var y = Math.Ceiling(Range.Top / every) * every; y <= Range.Bottom + 0.01; y += every)
            {
                var at = Math.Round(ToScreen(new Point(0, y)).Y) + 0.5; dc.DrawLine(line, new Point(a.Left, at), new Point(a.Right, at));
                var t = Text(y.ToString("0", CultureInfo.CurrentCulture)); dc.DrawText(t, new Point(a.Left - t.Width - 8, at - t.Height / 2));
            }

            dc.PushClip(new RectangleGeometry(new Rect(a.X, a.Y - 7, a.Width + 7, a.Height + 7)));
            if (Factory != null && Factory.Count > 1) dc.DrawGeometry(null, new Pen(ink, 1.5) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) }, Shape(Factory, null));
            dc.PushOpacity(IsEnabled ? 1 : 0.5);
            if (accent is SolidColorBrush solid)
            {
                var c = solid.Color;
                dc.DrawGeometry(new LinearGradientBrush(Color.FromArgb(0x44, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B), 90), null, Shape(Points, a.Bottom));
            }
            dc.DrawGeometry(null, new Pen(accent, 2) { LineJoin = PenLineJoin.Round }, Shape(Points, null));
            var few = Points.Count <= 12;
            foreach (var p in Points) if (Shown(p)) dc.DrawEllipse(accent, null, ToScreen(p), few ? 6 : 2.5, few ? 6 : 2.5);
            dc.Pop(); dc.Pop();
            dc.PushClip(new RectangleGeometry(new Rect(a.X - 9, a.Y - 9, a.Width + 18, a.Height + 18)));
            if (Live is Point live && Shown(live))
            {
                var at = ToScreen(live); var b = Res("OkBrush", Brushes.LimeGreen);
                dc.DrawLine(new Pen(b, 1) { DashStyle = new DashStyle(new double[] { 2, 3 }, 0) }, new Point(at.X, a.Top), new Point(at.X, a.Bottom)); dc.DrawEllipse(b, null, at, 5, 5);
            }
            if (Selected >= 0 && Selected < Points.Count && Shown(Points[Selected]))
            {
                var at = ToScreen(Points[Selected]);
                dc.DrawLine(new Pen(accent, 1), new Point(at.X, at.Y), new Point(at.X, a.Bottom));
                dc.DrawEllipse(Res("Text.Primary", Brushes.White), new Pen(accent, IsKeyboardFocused ? 4 : 2.5), at, 7, 7);
            }
            dc.Pop();
        }

        Geometry Shape(IReadOnlyList<Point> p, double? floor)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                var first = ToScreen(p[0]);
                c.BeginFigure(floor.HasValue ? new Point(first.X, floor.Value) : first, floor.HasValue, floor.HasValue);
                if (floor.HasValue) c.LineTo(first, false, false);
                for (var i = 1; i < p.Count; i++) c.LineTo(ToScreen(p[i]), true, true);
                if (floor.HasValue) c.LineTo(new Point(ToScreen(p[p.Count - 1]).X, floor.Value), false, false);
            }
            g.Freeze(); return g;
        }
    }
}
