using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class ProcessRunnerTests
    {
        [DllImport("kernel32.dll")] static extern uint GetOEMCP();

        [Fact] public void OutputEncoding_IsOemCodePage() => Assert.Equal((int)GetOEMCP(), ProcessRunner.OutputEncoding.CodePage);

        // Regression: System32\powershell.exe does not exist, so every appx and Defender read failed with "file not found".
        [Fact] public void ResolveExe_PowerShell_ExistsInItsOwnFolder()
        {
            var p = ProcessRunner.ResolveExe("powershell.exe");
            Assert.Equal(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), p);
            Assert.True(File.Exists(p));
        }

        [Fact] public void ResolveExe_BareName_UsesSystemDirectory() =>
            Assert.Equal(Path.Combine(Environment.SystemDirectory, "bcdedit.exe"), ProcessRunner.ResolveExe("bcdedit.exe"));

        [Theory] [InlineData(@"C:\Tools\x.exe")] [InlineData(@"sub\x.exe")]
        public void ResolveExe_WithDirectory_Unchanged(string exe) => Assert.Equal(exe, ProcessRunner.ResolveExe(exe));

        [Fact] public void DefaultTimeout_Is120s() => Assert.Equal(120000, ProcessRunner.DefaultTimeoutMs);

        [Fact] public void Run_Timeout_KillsAndThrows()
        {
            var sw = Stopwatch.StartNew();
            var ex = Assert.Throws<TimeoutException>(() => new ProcessRunner(300).Run("ping.exe", "-n 30 127.0.0.1"));
            Assert.Contains("ping.exe -n 30 127.0.0.1", ex.Message);
            Assert.True(sw.ElapsedMilliseconds < 10000, "Run did not return promptly after the timeout");
        }

        [Fact] public void Run_KeepsTheOutput_WhenTheThreadPoolIsBusy()
        {
            using (var free = new System.Threading.ManualResetEventSlim())
            {
                for (var i = 0; i < 100; i++) System.Threading.ThreadPool.QueueUserWorkItem(_ => free.Wait(20000));
                try { Assert.Equal("ok", new ProcessRunner().Run("cmd.exe", "/c echo ok").Output); } finally { free.Set(); }
            }
        }

        [Fact] public void Run_Echo_ReturnsOutput()
        {
            var r = new ProcessRunner().Run("cmd.exe", "/c echo ok");
            Assert.Equal(0, r.ExitCode);
            Assert.Equal("ok", r.Output);
        }
    }
}
