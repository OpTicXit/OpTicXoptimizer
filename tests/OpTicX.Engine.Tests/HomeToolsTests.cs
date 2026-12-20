using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Tools;
using Xunit;

public class HomeToolsTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-tools-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

    string FileAt(string rel, int ageDays)
    {
        var p = Path.Combine(dir, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p, new string('x', 100));
        File.SetLastWriteTimeUtc(p, DateTime.UtcNow.AddDays(-ageDays));
        return p;
    }

    [Fact]
    public void TempCleaner_DeletesOnlyOldFiles_AndEmptyFolders()
    {
        var old = FileAt("a.tmp", 3); var fresh = FileAt("b.tmp", 0); var nested = FileAt(@"sub\c.tmp", 5);
        var c = new TempCleaner(new[] { dir });
        var scan = c.Scan();
        Assert.Equal(2, scan.Files); Assert.Equal(200, scan.Bytes);
        Assert.True(File.Exists(old)); // scan deletes nothing
        var r = c.Clean();
        Assert.Equal(2, r.Files);
        Assert.False(File.Exists(old)); Assert.False(File.Exists(nested)); Assert.True(File.Exists(fresh));
        Assert.False(Directory.Exists(Path.Combine(dir, "sub")));
        Assert.True(Directory.Exists(dir)); // the temp folder itself stays
    }

    [Fact]
    public void TempCleaner_SkipsFilesInUse()
    {
        var p = FileAt("locked.tmp", 3);
        using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var r = new TempCleaner(new[] { dir }).Clean();
            Assert.Equal(1, r.Skipped); Assert.Equal(0, r.Files);
        }
        Assert.True(File.Exists(p));
    }

    [Fact]
    public void Startup_Flag_MatchesTaskManager()
    {
        Assert.True(WindowsStartupItems.IsEnabled(null));
        Assert.True(WindowsStartupItems.IsEnabled(new byte[] { 2, 0, 0 }));
        Assert.True(WindowsStartupItems.IsEnabled(new byte[] { 6, 0 }));
        Assert.False(WindowsStartupItems.IsEnabled(new byte[] { 3, 0 }));
        Assert.False(WindowsStartupItems.IsEnabled(new byte[] { 7, 0 }));
        var off = WindowsStartupItems.Flag(false, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(12, off.Length); Assert.Equal(3, off[0]);
        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToFileTimeUtc(), BitConverter.ToInt64(off, 4));
        Assert.Equal(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, WindowsStartupItems.Flag(true, DateTime.UtcNow));
    }

    [Fact]
    public void Processes_NeverOfferWindowsOrOpTicX()
    {
        foreach (var n in new[] { "csrss", "lsass", "svchost", "explorer", "dwm", "winlogon", "OpTicXoptimizer", "MsMpEng" })
            Assert.True(WindowsProcessList.IsProtected(n), n);
        Assert.False(WindowsProcessList.IsProtected("chrome"));
    }

    class FakeProcs : IProcessList { public List<string> Ended = new List<string>(); public IReadOnlyList<ProcessGroup> Top(int n) => new[] { new ProcessGroup { Name = "chrome", Count = 4, MemoryBytes = 2L << 30 } }; public string End(string name) { Ended.Add(name); return null; } }
    class FakeStartup : IStartupItems
    {
        public bool Fail; public List<string> Sets = new List<string>();
        public IReadOnlyList<StartupItem> List() => new[] { new StartupItem { Name = "Steam", Where = "HKCU Run", Enabled = true } };
        public void SetEnabled(StartupItem i, bool on) { if (Fail) throw new UnauthorizedAccessException("denied"); Sets.Add(i.Name + "=" + on); }
        public void ClearFlag(StartupItem i) => Sets.Add(i.Name + "=clear");
    }

    Localizer Loc() { Directory.CreateDirectory(dir); var l = new Localizer(Path.Combine(dir, "language.txt"), new System.Globalization.CultureInfo("en-US")); return l; }

    [Fact]
    public async Task Tools_Processes_EndOnlyAfterConfirm()
    {
        var answer = false; var pr = new FakeProcs();
        var vm = new HomeToolsViewModel(Loc(), _ => answer, null, pr, new FakeStartup());
        await vm.LoadProcessesAsync();
        Assert.Equal("chrome (4) · 2.0 GB", vm.ProcessRows.Single().Text);
        await vm.EndAsync("chrome"); Assert.Empty(pr.Ended); // said no
        answer = true;
        await vm.EndAsync("chrome");
        Assert.Equal(new[] { "chrome" }, pr.Ended);
    }

    [Fact]
    public async Task Tools_Startup_Toggle_WritesAndRollsBackOnError()
    {
        var st = new FakeStartup();
        var vm = new HomeToolsViewModel(Loc(), _ => true, null, new FakeProcs(), st);
        await vm.LoadStartupAsync();
        var row = vm.StartupRows.Single();
        row.Enabled = false;
        Assert.Equal(new[] { "Steam=False" }, st.Sets); Assert.False(row.Enabled);
        st.Fail = true;
        row.Enabled = true;
        Assert.False(row.Enabled); // stays as it really is
        Assert.Equal("Home.Startup.Failed", vm.StartupText);
    }
}
