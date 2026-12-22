using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace OpTicX.App.Controls
{
    /// <summary>One card of a long list. The first ones are drawn at once and the rest as they come near the part on screen,
    /// so a list of 200 opens straight away, a search never holds the keyboard and what nobody looks at takes no memory.</summary>
    public class DeferredCard : ContentControl
    {
        const int AtOnce = 10, PerTurn = 3;
        const double Reserved = 165; // about a card's height: the scroll bar hardly moves as they come in
        const double Ahead = 900;    // drawn this far above and below, so normal scrolling never shows a gap

        public static readonly DependencyProperty CardProperty = DependencyProperty.Register(nameof(Card), typeof(DataTemplate), typeof(DeferredCard));
        public DataTemplate Card { get => (DataTemplate)GetValue(CardProperty); set => SetValue(CardProperty, value); }

        static readonly DependencyProperty WatchedProperty = DependencyProperty.RegisterAttached("Watched", typeof(bool), typeof(DeferredCard));

        [ThreadStatic] static List<DeferredCard> waiting;
        [ThreadStatic] static int drawn;
        [ThreadStatic] static bool working;

        public DeferredCard()
        {
            Focusable = false; IsTabStop = false; MinHeight = Reserved;
            HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch;
            DataContextChanged += (s, e) => { if (ContentTemplate != null) Content = DataContext; else if (e.OldValue == null) Enter(); };
        }

        void Enter()
        {
            if (waiting == null) waiting = new List<DeferredCard>();
            if (!working) drawn = 0;
            if (drawn++ < AtOnce) Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(Draw)); // the template's own values are not set yet
            else waiting.Add(this);
            Work(Dispatcher);
        }

        static void Work(Dispatcher d)
        {
            if (working) return;
            working = true;
            d.BeginInvoke(DispatcherPriority.Background, new Action(() => Turn(d)));
        }

        void Draw()
        {
            if (Card == null || DataContext == null) return;
            ContentTemplate = Card; Content = DataContext; MinHeight = 0;
        }

        static void Turn(Dispatcher d)
        {
            working = false;
            waiting.RemoveAll(c => PresentationSource.FromVisual(c) == null); // their list was replaced meanwhile
            var next = waiting.Where(c => c.Near()).Take(PerTurn).ToList();
            foreach (var c in next) { waiting.Remove(c); c.Draw(); }
            if (next.Count > 0) Work(d);
        }

        bool Near()
        {
            if (!IsVisible) return false;
            DependencyObject p = this;
            while (p != null && !(p is ScrollViewer)) p = VisualTreeHelper.GetParent(p);
            if (!(p is ScrollViewer list)) return true; // not in a list that scrolls
            if (!(bool)list.GetValue(WatchedProperty))
            {
                list.SetValue(WatchedProperty, true);
                list.ScrollChanged += (s, e) => { if (waiting?.Count > 0) Work(list.Dispatcher); };
                list.IsVisibleChanged += (s, e) => { if (waiting?.Count > 0) Work(list.Dispatcher); };
            }
            var y = TransformToAncestor(list).Transform(new Point()).Y;
            return y < list.ActualHeight + Ahead && y + ActualHeight > -Ahead;
        }
    }
}
