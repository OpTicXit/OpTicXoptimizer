using System.Collections.Generic;
using System.Globalization;
using System.IO;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using Xunit;

public class GuideViewModelTests
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-guide-" + Path.GetRandomFileName());
    readonly List<Page> visited = new List<Page>();

    GuideViewModel Make(string marker)
    {
        var loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("es-ES"));
        return new GuideViewModel(marker, loc, p => visited.Add(p));
    }

    string Marker => Path.Combine(dir, "guide-seen.txt");

    [Fact]
    public void ShowsOnlyWhileNoMarker()
    {
        Assert.True(GuideViewModel.ShouldShow(Marker));
        Assert.False(GuideViewModel.ShouldShow(null));
        Directory.CreateDirectory(dir); File.WriteAllText(Marker, "x");
        Assert.False(GuideViewModel.ShouldShow(Marker));
    }

    [Fact]
    public void Next_OpensEachStepPage_AndFinishWritesMarker()
    {
        var g = Make(Marker);
        g.Open();
        Assert.True(g.IsOpen); Assert.Equal(0, g.Index); Assert.False(g.CanGoBack);
        Assert.Equal("Guide.Counter", g.Counter); // the Localizer without resources returns the key
        Assert.Equal("Guide.Welcome.Title", g.Title);
        Assert.Empty(visited); // the opening step stays on the current page
        g.Next.Execute(null);
        Assert.Equal(new[] { Page.Home }, visited);
        while (!g.IsLast) g.Next.Execute(null);
        Assert.Equal(Page.Settings, visited[visited.Count - 1]);
        Assert.Equal("Guide.Finish", g.NextText);
        g.Next.Execute(null);
        Assert.False(g.IsOpen);
        Assert.True(File.Exists(Marker));
    }

    [Fact]
    public void Back_OnFirstStepDoesNothing_SkipClosesAndRemembers()
    {
        var g = Make(Marker);
        g.Open();
        g.Back.Execute(null);
        Assert.Equal(0, g.Index);
        g.Next.Execute(null); g.Next.Execute(null); g.Back.Execute(null);
        Assert.Equal(1, g.Index);
        g.Skip.Execute(null);
        Assert.False(g.IsOpen);
        Assert.False(GuideViewModel.ShouldShow(Marker));
        g.Open(); // Settings can start it again
        Assert.True(g.IsOpen); Assert.Equal(0, g.Index);
    }

    [Fact]
    public void UnwritableMarker_DoesNotThrow()
    {
        var g = Make("Z:\\no\\such\\drive\\" + new string('x', 300) + "\\guide.txt");
        g.Open();
        g.Skip.Execute(null);
        Assert.False(g.IsOpen);
    }
}

public class SoonPagesTests
{
    [Fact]
    public void EverySoonPage_HasHeaderAndBody_AndRealPagesAreNotSoon()
    {
        var loc = new OpTicX.App.Infrastructure.Localizer(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-soon", "language.txt"), new System.Globalization.CultureInfo("es-ES"));
        var soon = new[] { Page.Privacy, Page.Services, Page.Debloat, Page.Cleanup, Page.Diagnostics, Page.Log };
        foreach (var p in soon)
        {
            Assert.True(SoonViewModel.IsSoon(p));
            var v = new SoonViewModel(p, loc);
            Assert.Equal("Nav." + p, v.Title);            // the Localizer without resources returns the key
            Assert.Equal("Soon." + p + ".Body", v.Body);
            Assert.StartsWith("Nav.Section.", v.Section);
            Assert.DoesNotContain("Nav.Section.\0", v.Section + "\0"); // every soon page has a section
        }
        foreach (var p in new[] { Page.Network, Page.Monitor, Page.Bios, Page.Home, Page.Catalog, Page.Profiles, Page.Power, Page.Drivers, Page.Overclock, Page.Mouse, Page.Settings })
            Assert.False(SoonViewModel.IsSoon(p));
    }
}
