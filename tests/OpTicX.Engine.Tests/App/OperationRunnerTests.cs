using System;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using Xunit;

public class OperationRunnerTests
{
    [Fact]
    public async Task Runner_SecondCallWhileBusy_IsIgnored()
    {
        var never = new TaskCompletionSource<bool>();
        var runner = new OperationRunner(a => never.Task);
        var first = runner.RunAsync(() => { });
        Assert.True(runner.IsBusy);
        var ran = false;
        await runner.RunAsync(() => ran = true);
        Assert.False(ran);
        Assert.False(first.IsCompleted);
    }

    [Fact]
    public async Task Runner_ExceptionPropagates_AndNotBusyAfter()
    {
        var runner = new OperationRunner(a => { a(); return Task.CompletedTask; });
        await Assert.ThrowsAsync<InvalidOperationException>(() => runner.RunAsync(() => throw new InvalidOperationException("x")));
        Assert.False(runner.IsBusy);
    }
}
