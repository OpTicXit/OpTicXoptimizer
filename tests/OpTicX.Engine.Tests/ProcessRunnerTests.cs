using System.Runtime.InteropServices;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class ProcessRunnerTests
    {
        [DllImport("kernel32.dll")] static extern uint GetOEMCP();

        [Fact] public void OutputEncoding_IsOemCodePage() => Assert.Equal((int)GetOEMCP(), ProcessRunner.OutputEncoding.CodePage);

        [Fact] public void Run_Echo_ReturnsOutput()
        {
            var r = new ProcessRunner().Run("cmd.exe", "/c echo ok");
            Assert.Equal(0, r.ExitCode);
            Assert.Equal("ok", r.Output);
        }
    }
}
