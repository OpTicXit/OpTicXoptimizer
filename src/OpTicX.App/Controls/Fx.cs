using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
            EventHandler h = (s, a) => Update(b);
            DependencyPropertyDescriptor.FromProperty(UIElement.IsMouseOverProperty, typeof(UIElement)).AddValueChanged(b, h);
            DependencyPropertyDescriptor.FromProperty(ButtonBase.IsPressedProperty, typeof(ButtonBase)).AddValueChanged(b, h);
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
