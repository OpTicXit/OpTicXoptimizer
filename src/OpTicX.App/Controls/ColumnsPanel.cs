using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace OpTicX.App.Controls
{
    /// <summary>Equal columns, as many as fit (1 to MaxColumns). A child with Wide set takes a full row.</summary>
    public class ColumnsPanel : Panel
    {
        public static readonly DependencyProperty WideProperty = DependencyProperty.RegisterAttached("Wide", typeof(bool), typeof(ColumnsPanel),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));
        public static bool GetWide(DependencyObject d) => (bool)d.GetValue(WideProperty);
        public static void SetWide(DependencyObject d, bool v) => d.SetValue(WideProperty, v);

        public double MinColumnWidth { get; set; } = 320;
        public int MaxColumns { get; set; } = 3;
        public double Gap { get; set; } = 12;

        readonly List<Tuple<UIElement, Rect>> slots = new List<Tuple<UIElement, Rect>>();

        protected override Size MeasureOverride(Size available)
        {
            var width = double.IsInfinity(available.Width) ? MinColumnWidth : available.Width;
            var cols = Math.Max(1, Math.Min(MaxColumns, (int)((width + Gap) / (MinColumnWidth + Gap))));
            var cell = Math.Max(0, (width - Gap * (cols - 1)) / cols);
            slots.Clear();
            double y = 0, rowHeight = 0;
            var col = 0;
            var row = new List<Tuple<UIElement, double>>();
            void Flush()
            {
                foreach (var r in row) slots.Add(Tuple.Create(r.Item1, new Rect(r.Item2, y, cell, rowHeight)));
                if (row.Count > 0) y += rowHeight + Gap;
                row.Clear(); rowHeight = 0; col = 0;
            }
            foreach (UIElement c in InternalChildren)
            {
                if (c.Visibility == Visibility.Collapsed) { c.Measure(new Size()); continue; }
                if (GetWide(c))
                {
                    Flush();
                    c.Measure(new Size(width, double.PositiveInfinity));
                    slots.Add(Tuple.Create(c, new Rect(0, y, width, c.DesiredSize.Height)));
                    y += c.DesiredSize.Height + Gap;
                    continue;
                }
                c.Measure(new Size(cell, double.PositiveInfinity));
                row.Add(Tuple.Create(c, col * (cell + Gap)));
                rowHeight = Math.Max(rowHeight, c.DesiredSize.Height);
                if (++col == cols) Flush();
            }
            Flush();
            return new Size(width, Math.Max(0, y - Gap));
        }

        protected override Size ArrangeOverride(Size final)
        {
            foreach (var s in slots) s.Item1.Arrange(s.Item2);
            return final;
        }
    }
}
