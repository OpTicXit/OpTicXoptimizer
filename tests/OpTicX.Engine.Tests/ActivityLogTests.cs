using System;
using System.IO;
using OpTicX.Engine.Engine;
using Xunit;

public class ActivityLogTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-act-" + Guid.NewGuid().ToString("N"));
    string File1 => Path.Combine(dir, "activity.txt");
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    [Fact] public void Append_ThenReadLast_NewestFirst()
    {
        var log = new ActivityLog(File1);
        log.Append(ActivityKind.Apply, "t1", true);
        log.Append(ActivityKind.Revert, "t2", false, "x");
        log.Append(ActivityKind.ProfileChange, "torneo", true, "2 aplicadas, 0 revertidas");
        var r = log.ReadLast(2);
        Assert.Equal(2, r.Count);
        Assert.Equal(ActivityKind.ProfileChange, r[0].Kind);
        Assert.Equal("torneo", r[0].Target);
        Assert.True(r[0].Ok);
        Assert.Equal("2 aplicadas, 0 revertidas", r[0].Detail);
        Assert.Equal(ActivityKind.Revert, r[1].Kind);
        Assert.False(r[1].Ok);
        Assert.Equal("x", r[1].Detail);
    }

    [Fact] public void ReadLast_MissingFile_Empty() => Assert.Empty(new ActivityLog(File1).ReadLast(5));

    [Fact] public void ReadLast_SkipsMalformedLines()
    {
        var log = new ActivityLog(File1);
        log.Append(ActivityKind.Apply, "a", true);
        File.AppendAllText(File1, "garbage line\r\n");
        log.Append(ActivityKind.Apply, "b", true);
        Assert.Equal(2, log.ReadLast(10).Count);
    }

    [Fact] public void Append_SanitizesTabsAndNewlines()
    {
        var log = new ActivityLog(File1);
        log.Append(ActivityKind.Apply, "a\tb", true, "l1\r\nl2\tl3");
        var e = Assert.Single(log.ReadLast(5));
        Assert.Equal("a b", e.Target);
        Assert.Equal("l1  l2 l3", e.Detail);
    }

    [Fact] public void FileLog_ManyWritersAtOnce_KeepsEveryLine()
    {
        Directory.CreateDirectory(dir); var file = Path.Combine(dir, "log.txt");
        System.Threading.Tasks.Parallel.For(0, 200, i => new FileLog(file).Write("line " + i));
        Assert.Equal(200, File.ReadAllLines(file).Length);
    }

    // The change is made before it is logged: a busy file must not turn it into an error.
    [Fact] public void FileLog_FileHeldByAnotherProgram_DoesNotThrow()
    {
        Directory.CreateDirectory(dir); var file = Path.Combine(dir, "log.txt");
        using (new FileStream(file, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) new FileLog(file).Write("x");
        new FileLog(file).Write("y");
        Assert.Contains("| y", Assert.Single(File.ReadAllLines(file)));
    }

    [Fact] public void Append_UnwritablePath_DoesNotThrow()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "blocker"), "x");
        new ActivityLog(Path.Combine(dir, "blocker", "activity.txt")).Append(ActivityKind.Apply, "a", true);
    }
}
