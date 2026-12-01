using System.Diagnostics;
using OpTicX.App.Mouse;
using Xunit;

public class PollingStatsTests
{
    static long Tick(double seconds) => (long)(seconds * Stopwatch.Frequency);

    static PollingStats Feed(int events, double intervalSeconds, double start = 0)
    {
        var s = new PollingStats();
        for (var i = 0; i < events; i++) s.Add(Tick(start + i * intervalSeconds));
        return s;
    }

    [Fact] public void Hz_8000EventsInOneSecond_About8000() => Assert.InRange(Feed(8000, 1.0 / 8000).Hz, 7920, 8080);
    [Fact] public void Hz_1000Events_About1000() => Assert.InRange(Feed(1000, 0.001).Hz, 990, 1010);

    [Fact] public void Jitter_EvenSpacing_NearZero() => Assert.True(Feed(1000, 0.001).JitterMicroseconds < 1);

    [Fact]
    public void Jitter_AlternatingSpacing_Positive()
    {
        var s = new PollingStats();
        double t = 0;
        for (var i = 0; i < 500; i++) { s.Add(Tick(t)); t += i % 2 == 0 ? 0.0005 : 0.0015; }
        Assert.InRange(s.JitterMicroseconds, 400, 600);
    }

    [Fact]
    public void PauseOver100ms_StartsNewWindow()
    {
        var s = Feed(1000, 0.001);
        s.Add(Tick(1.5)); s.Add(Tick(1.501));
        Assert.InRange(s.Hz, 900, 1100);
        Assert.True(s.JitterMicroseconds < 1);
        Assert.Equal(1002, s.Samples);
    }

    [Fact]
    public void Peak_KeepsMax()
    {
        var s = Feed(1000, 0.001);
        var peak = s.PeakHz;
        for (var i = 0; i < 200; i++) s.Add(Tick(1.0 + i * 0.01));
        Assert.True(s.Hz < peak);
        Assert.Equal(peak, s.PeakHz);
    }

    [Fact]
    public void Reset_Clears()
    {
        var s = Feed(1000, 0.001);
        s.Reset();
        Assert.Equal(0, s.Hz); Assert.Equal(0, s.PeakHz); Assert.Equal(0, s.JitterMicroseconds); Assert.Equal(0, s.Samples);
    }
}
