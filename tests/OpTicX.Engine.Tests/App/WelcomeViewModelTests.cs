using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using Xunit;

public class WelcomeViewModelTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-welcome-" + Guid.NewGuid().ToString("N"));
    string File1 => Path.Combine(dir, "welcome.txt");
    readonly List<Page> went = new List<Page>();
    bool closed;

    public WelcomeViewModelTests() => Directory.CreateDirectory(dir);
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    WelcomeViewModel Load(params string[] lines)
    {
        File.WriteAllLines(File1, lines);
        var loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("es-ES"));
        return WelcomeViewModel.TryLoad(File1, loc, went.Add, () => { }, () => closed = true, null);
    }

    [Fact] public void NoMarker_NoPanel() => Assert.Null(WelcomeViewModel.TryLoad(File1, null, _ => { }, () => { }, () => { }, null));

    [Fact] public void AllGood_ReadOnce()
    {
        var w = Load("profile=seguro", "applied=9", "skipped=2", "errors=0", "boot=ok", "wallpaper=applied");
        Assert.False(File.Exists(File1));
        Assert.False(w.HadProblems);
        Assert.Equal("Welcome.AllGood", w.Headline); // no resources: keys come back
        Assert.Equal(9, w.Applied);
        Assert.Equal("Welcome.Wallpaper.applied", w.WallpaperText);
    }

    [Theory, InlineData("errors=2", "boot=ok"), InlineData("errors=0", "boot=failed")]
    public void Problems_NeverSayOptimized(string errors, string boot)
    {
        var w = Load("profile=seguro", "applied=9", errors, boot);
        Assert.True(w.HadProblems);
        Assert.Equal("Welcome.Problems", w.Headline);
    }

    [Fact] public void NotApplied_IsNotCalledAllGood()
    {
        var w = Load("profile=seguro", "applied=9", "notapplied=2", "errors=0", "boot=ok");
        Assert.Equal("Welcome.Partial", w.Headline);
    }

    [Fact] public void Explore_ClosesAndOpensCatalog()
    {
        var w = Load("profile=seguro");
        w.Explore.Execute(null);
        Assert.True(closed);
        Assert.Equal(new[] { Page.Catalog }, went);
    }
}
