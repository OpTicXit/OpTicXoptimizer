using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    // Read-only: SetEnabled is never called here (needs admin).
    public class ComTaskSchedulerTests
    {
        [Fact] public void ReadsKnownTask()
        { Assert.NotNull(new ComTaskScheduler().IsEnabled(@"\Microsoft\Windows\Defrag\ScheduledDefrag")); }

        [Fact] public void MissingTask_ReturnsNull()
        { Assert.Null(new ComTaskScheduler().IsEnabled(@"\OpTicX\DoesNotExist")); }

        [Fact] public void MissingNestedFolder_ReturnsNull()
        { Assert.Null(new ComTaskScheduler().IsEnabled(@"\OpTicX\Missing\Deeper\Task")); }
    }
}
