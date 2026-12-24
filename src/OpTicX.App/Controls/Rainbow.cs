using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OpTicX.App.Controls
{
    /// <summary>
    /// One rainbow brush for the whole app: the colours slide slowly along it. It is animated before any style uses it,
    /// so styles cannot freeze it. 30 frames a second, and it stops whenever the app is not in front (a game is),
    /// so it costs nothing while you play.
    /// </summary>
    public static class Rainbow
    {
        public static LinearGradientBrush Create(Color[] colors, out AnimationClock clock)
        {
            var stops = new GradientStopCollection();
            // The first colour again at the end: the repeat has no seam.
            var all = colors.Concat(new[] { colors[0] }).ToArray();
            for (var i = 0; i < all.Length; i++) stops.Add(new GradientStop(all[i], (double)i / (all.Length - 1)));
            var move = new TranslateTransform();
            var brush = new LinearGradientBrush(stops, new Point(0, 0), new Point(1, 0)) { SpreadMethod = GradientSpreadMethod.Repeat, RelativeTransform = move };
            var slide = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(8)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(slide, 30);
            clock = slide.CreateClock();
            move.ApplyAnimationClock(TranslateTransform.XProperty, clock);
            return brush;
        }

        /// <summary>Slanted stripes like a stick of candy, the same width on a thin bar and on a long one.</summary>
        public static LinearGradientBrush Candy(Color[] two, out AnimationClock clock)
        {
            var stops = new GradientStopCollection { new GradientStop(two[0], 0), new GradientStop(two[0], 0.5), new GradientStop(two[1], 0.5), new GradientStop(two[1], 1) };
            var move = new TranslateTransform();
            var brush = new LinearGradientBrush(stops, new Point(0, 0), new Point(8, 8)) { MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat, Transform = move };
            var slide = new DoubleAnimation(0, 16, TimeSpan.FromSeconds(1.6)) { RepeatBehavior = RepeatBehavior.Forever }; // 16 along the bar is one whole stripe
            Timeline.SetDesiredFrameRate(slide, 30);
            clock = slide.CreateClock();
            return brush;
        }

        /// <summary>Sets the stripes moving; without it they stay still.</summary>
        public static void Slide(LinearGradientBrush candy, AnimationClock clock) => ((TranslateTransform)candy.Transform).ApplyAnimationClock(TranslateTransform.XProperty, clock);

        static AnimationClock current;
        static bool following;

        /// <summary>Runs only while one of the app's windows is in front. The clock before this one stops; null = no rainbow any more.</summary>
        public static void FollowFocus(Application app, AnimationClock clock)
        {
            current?.Controller?.Stop();
            current = clock;
            if (following) return;
            following = true;
            app.Activated += (s, e) => current?.Controller?.Resume();
            app.Deactivated += (s, e) => current?.Controller?.Pause();
        }
    }
}
