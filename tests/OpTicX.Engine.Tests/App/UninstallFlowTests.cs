using System;
using System.Collections.Generic;
using OpTicX.App.Infrastructure;
using Xunit;

public class UninstallFlowTests
{
    static bool Run(UninstallChoice c, List<string> log, int revert = 0, bool throws = false) =>
        UninstallFlow.Run(() => c,
            () => { log.Add("revert"); return revert; },
            () => { log.Add("uninstall"); if (throws) throw new InvalidOperationException(); },
            k => log.Add(k));

    [Fact] public void Cancel_DoesNothing()
    {
        var l = new List<string>();
        Assert.False(Run(UninstallChoice.Cancel, l));
        Assert.Empty(l);
    }

    [Fact] public void Revert_RunsBeforeUninstall()
    {
        var l = new List<string>();
        Assert.True(Run(UninstallChoice.RevertAndUninstall, l));
        Assert.Equal(new[] { "revert", "uninstall", "Uninstall.Done" }, l);
    }

    [Fact] public void RevertFailure_StillUninstallsAndTells()
    {
        var l = new List<string>();
        Assert.True(Run(UninstallChoice.RevertAndUninstall, l, revert: 1));
        Assert.Equal(new[] { "revert", "Uninstall.RevertFailed", "uninstall", "Uninstall.Done" }, l);
    }

    [Fact] public void UninstallOnly_SkipsRevert()
    {
        var l = new List<string>();
        Assert.True(Run(UninstallChoice.UninstallOnly, l));
        Assert.Equal(new[] { "uninstall", "Uninstall.Done" }, l);
    }

    [Fact] public void UninstallThrows_TellsErrorReturnsFalse()
    {
        var l = new List<string>();
        Assert.False(Run(UninstallChoice.UninstallOnly, l, throws: true));
        Assert.Equal(new[] { "uninstall", "Uninstall.Error" }, l);
    }
}
