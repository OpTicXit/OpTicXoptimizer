using System;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using OpTicX.App.Controls;

namespace OpTicX.App.Views
{
    // Startup intro. Finished fires once: when the animation ends, or at once on a click or a key.
    public partial class IntroWindow : Window
    {
        public event EventHandler Finished;
        readonly Storyboard play;
        bool done;

        public IntroWindow()
        {
            InitializeComponent();
            play = (Storyboard)Resources["Play"];
            play.Completed += (s, e) => Finish();
            if (Festive.Hat != null) Hat.Source = Festive.Hat;
            Loaded += (s, e) => Start();
            MouseDown += (s, e) => Finish();
            KeyDown += (s, e) => Finish();
        }

        void Start()
        {
            // Moves even with Windows animations off: it is the "still loading" signal. Without hardware acceleration it stands still, like everything else.
            if (Motion.Software) Run.X = 130; else ((Storyboard)Resources["Spin"]).Begin(this, true);
            play.Begin(this, true);
            if (Motion.Enabled) return;
            // Animations off in Windows: show the finished logo briefly instead.
            play.SkipToFill(this);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) => { t.Stop(); Finish(); };
            t.Start();
        }

        // For screenshots: freezes the animation at a given moment.
        public void ShowFrame(TimeSpan at) { play.Begin(this, true); play.Pause(this); play.Seek(this, at, TimeSeekOrigin.BeginTime); }

        void Finish()
        {
            if (done) return;
            done = true;
            play.SkipToFill(this);
            Finished?.Invoke(this, EventArgs.Empty);
        }

        // The bar fades away and the logo stays still: the app's first drawing stops every window for a moment, and with nothing moving it cannot be seen.
        public void Settle(Action then)
        {
            if (!Motion.Enabled) { then(); return; }
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
            fade.Completed += (s, e) => { ((Storyboard)Resources["Spin"]).Stop(this); then(); };
            Track.BeginAnimation(OpacityProperty, fade);
        }

        // Fades out over whatever opened beneath, then closes.
        public void FadeOutAndClose()
        {
            if (!Motion.Enabled) { Close(); return; }
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(250));
            fade.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, fade);
        }
    }
}
