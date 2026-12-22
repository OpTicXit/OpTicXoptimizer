using System;
using System.IO;
using Xunit;

public class IntroWindowTests
{
    static void Pump(int ms)
    {
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < end)
        {
            var f = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => f.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(f);
            System.Threading.Thread.Sleep(20);
        }
    }

    // The intro plays and raises Finished exactly once, then closes itself; opt-in (OPTICX_SCREENSHOTS=1) it also
    // saves a strip of frames to %TEMP%\opticx-intro for a visual check.
    [Fact]
    public void Intro_FinishesOnce_AndCloses() => Played.Value?.Throw();

    // On its own thread it ends by itself, and closing it before it was ever shown does not hang.
    [Fact]
    public void IntroThread_Ends_AndClosesEarly()
    {
        _ = Played.Value;
        Exception failed = null;
        var early = new OpTicX.App.Infrastructure.IntroThread(e => failed = e);
        early.FadeOutAndClose();
        Assert.True(early.Finished.Wait(8000));
        Assert.Null(failed);
    }

    // The app waits for the bar to go before it draws its window; a closed or broken intro must not hold it.
    [Fact]
    public void IntroThread_Settles_AndNeverHoldsTheStart()
    {
        _ = Played.Value;
        Exception failed = null;
        var intro = new OpTicX.App.Infrastructure.IntroThread(e => failed = e);
        Assert.True(intro.Finished.Wait(8000));
        Assert.True(intro.SettleAsync().Wait(3000));
        intro.FadeOutAndClose();
        Assert.True(intro.SettleAsync().IsCompleted);
        Assert.Null(failed);
    }

    // At 30 frames the loading bar looked like a stutter next to the rest.
    [Fact]
    public void Intro_HasNoFrameLimit()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        Assert.DoesNotContain("DesiredFrameRate", File.ReadAllText(Path.Combine(root.FullName, "src", "OpTicX.App", "Views", "IntroWindow.xaml")));
    }

    // WPF animates nothing once an Application has been shut down, so the tests that create one play this first
    // (whoever comes first runs it; the rest wait for it). The outcome is only judged in the test above.
    internal static readonly Lazy<System.Runtime.ExceptionServices.ExceptionDispatchInfo> Played = new Lazy<System.Runtime.ExceptionServices.ExceptionDispatchInfo>(() =>
    {
        try { Sta.Run(Play); return null; } catch (Exception e) { return System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e); }
    });

    static void Play()
    {
        _ = System.Windows.Application.ResourceAssembly; // registers pack:// (no Application instance: only one may exist per test run)
        try
        {
            var w = new OpTicX.App.Views.IntroWindow { ShowActivated = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0 };
            int finished = 0; bool closed = false;
            w.Finished += (s, e) => { finished++; w.FadeOutAndClose(); };
            w.Closed += (s, e) => closed = true;
            w.Show();
            if (Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS") == "1")
            {
                var dir = Path.Combine(Path.GetTempPath(), "opticx-intro"); Directory.CreateDirectory(dir);
                foreach (var ms in new[] { 100, 300, 500, 700, 900, 1050, 1250, 1500, 1700, 1950 })
                {
                    w.ShowFrame(TimeSpan.FromMilliseconds(ms)); Pump(60);
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rtb.Render(w);
                    var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using (var fs = File.Create(Path.Combine(dir, "intro-" + ms.ToString("0000") + ".png"))) enc.Save(fs);
                }
                w.ShowFrame(TimeSpan.Zero);
            }
            var end = DateTime.UtcNow.AddSeconds(5);
            while (!closed && DateTime.UtcNow < end) Pump(50);
            Assert.Equal(1, finished);
            Assert.True(closed);
        }
        finally
        {
            System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    }
}
