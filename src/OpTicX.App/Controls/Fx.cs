using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OpTicX.App.Controls
{
    // Hover/press feedback: fades the template's "Overlay" element in 100 ms (instant when Motion is off).
    public static class Fx
    {
        public static readonly DependencyProperty SmoothProperty = DependencyProperty.RegisterAttached("Smooth", typeof(bool), typeof(Fx), new PropertyMetadata(false, OnSmooth));
        public static bool GetSmooth(DependencyObject d) => (bool)d.GetValue(SmoothProperty);
        public static void SetSmooth(DependencyObject d, bool v) => d.SetValue(SmoothProperty, v);

        public static double Target(bool over, bool pressed) => pressed ? 0.16 : over ? 0.08 : 0;

        static void OnSmooth(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is ButtonBase b) || !(bool)e.NewValue) return;
            var h = new Hooks(b);
            if (b.IsLoaded) h.Attach();
            b.Loaded += (s2, a2) => h.Attach();
            b.Unloaded += (s2, a2) => h.Detach();
        }

        // Value-changed hooks live in a static table, so they exist only while the button is in the tree.
        sealed class Hooks
        {
            readonly ButtonBase b; readonly EventHandler h; bool on;
            static readonly DependencyPropertyDescriptor Over = DependencyPropertyDescriptor.FromProperty(UIElement.IsMouseOverProperty, typeof(UIElement));
            static readonly DependencyPropertyDescriptor Pressed = DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty, typeof(ButtonBase));
            public Hooks(ButtonBase b) { this.b = b; h = (s, a) => Update(b); }
            public void Attach() { if (on) return; on = true; Over.AddValueChanged(b, h); Pressed.AddValueChanged(b, h); }
            public void Detach() { if (!on) return; on = false; Over.RemoveValueChanged(b, h); Pressed.RemoveValueChanged(b, h); }
        }

        static readonly Duration Fast = new Duration(TimeSpan.FromMilliseconds(180));
        static readonly IEasingFunction Ease = new QuinticEase { EasingMode = EasingMode.EaseOut };

        // Switch: when the user flips it, the template's "Thumb" slides to its new side.
        public static readonly DependencyProperty SlideProperty = DependencyProperty.RegisterAttached("Slide", typeof(bool), typeof(Fx), new PropertyMetadata(false, OnSlide));
        public static bool GetSlide(DependencyObject d) => (bool)d.GetValue(SlideProperty);
        public static void SetSlide(DependencyObject d, bool v) => d.SetValue(SlideProperty, v);
        static void OnSlide(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is ToggleButton t) || !(bool)e.NewValue) return;
            t.Checked += (s, a) => SlideThumb(t, -18);
            t.Unchecked += (s, a) => SlideThumb(t, 18);
        }
        static void SlideThumb(ToggleButton t, double from)
        {
            // Only the user's own flip: rows loading or refreshing must not move.
            if (!Motion.Enabled || !(t.IsMouseOver || t.IsKeyboardFocused) || !(t.Template?.FindName("Thumb", t) is UIElement thumb)) return;
            var m = new TranslateTransform();
            thumb.RenderTransform = m;
            m.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, 0, Fast) { EasingFunction = Ease });
        }

        // Fades and settles into place when it appears: the inside of a card that has just been opened.
        public static readonly DependencyProperty RevealProperty = DependencyProperty.RegisterAttached("Reveal", typeof(bool), typeof(Fx), new PropertyMetadata(false, OnReveal));
        public static bool GetReveal(DependencyObject d) => (bool)d.GetValue(RevealProperty);
        public static void SetReveal(DependencyObject d, bool v) => d.SetValue(RevealProperty, v);
        static void OnReveal(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is FrameworkElement f) || !(bool)e.NewValue) return;
            f.Loaded += (s, a) =>
            {
                if (!Motion.Enabled) return;
                var m = new TranslateTransform(); f.RenderTransform = m;
                f.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Fast));
                m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 0, Fast) { EasingFunction = Ease });
            };
        }

        // Set on the container, not on the card: the container stays still, so the card never slips from under the mouse.
        public static readonly DependencyProperty LiftProperty = DependencyProperty.RegisterAttached("Lift", typeof(bool), typeof(Fx), new PropertyMetadata(false, OnLift));
        public static bool GetLift(DependencyObject d) => (bool)d.GetValue(LiftProperty);
        public static void SetLift(DependencyObject d, bool v) => d.SetValue(LiftProperty, v);
        static void OnLift(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is Panel p) || !(bool)e.NewValue) return;
            p.MouseEnter += (s, a) => Raise(p, -2);
            p.MouseLeave += (s, a) => Raise(p, 0);
        }
        static void Raise(Panel p, double y)
        {
            if (!Motion.Enabled) return;
            foreach (UIElement c in p.Children)
            {
                if (!(c.RenderTransform is TranslateTransform m) || m.IsFrozen) c.RenderTransform = m = new TranslateTransform();
                m.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, Fast) { EasingFunction = Ease });
            }
        }

        static void Update(ButtonBase b)
        {
            if (!(b.Template?.FindName("Overlay", b) is UIElement o)) return;
            double to = Target(b.IsMouseOver, b.IsPressed);
            if (Motion.Enabled) o.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(100)));
            else { o.BeginAnimation(UIElement.OpacityProperty, null); o.Opacity = to; }
        }
    }
}
