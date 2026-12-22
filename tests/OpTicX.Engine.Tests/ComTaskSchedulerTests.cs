using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    // Read-only: SetEnabled is never called here (needs admin).
    public class ComTaskSchedulerTests
    {
        [Fact] public void ReadsKnownTask()
        { Assert.NotNull(new ComTaskScheduler().IsEnabled(@"\Microsoft\Windows\Defrag\ScheduledDefrag")); }

        // The direct readings say what the scripts they replace say, on this very PC.
        [Fact] public void DirectReadings_MatchPowerShell()
        {
            var ps = new ProcessRunner();
            string Text(string o) => string.Join("|", OpTicX.Engine.Changes.PowerShellCache.Lines(o));
            var direct = OpTicX.Engine.Changes.TcpGlobalChange.Direct();
            Assert.Equal(Text(OpTicX.Engine.Changes.PowerShellCache.Run(ps, OpTicX.Engine.Changes.TcpGlobalChange.ReadScript).Output), Text(direct));
            var def = OpTicX.Engine.Changes.DefenderExclusionChange.Direct();
            var said = OpTicX.Engine.Changes.PowerShellCache.Run(ps, OpTicX.Engine.Changes.DefenderExclusionChange.ListingScript);
            if (def == null) Assert.NotEqual(0, said.ExitCode); else { Assert.Equal(0, said.ExitCode); Assert.Equal(Text(said.Output), Text(def)); }
        }

        [Fact] public void MissingTask_ReturnsNull()
        { Assert.Null(new ComTaskScheduler().IsEnabled(@"\OpTicX\DoesNotExist")); }

        [Fact] public void MissingNestedFolder_ReturnsNull()
        { Assert.Null(new ComTaskScheduler().IsEnabled(@"\OpTicX\Missing\Deeper\Task")); }
    }
}
