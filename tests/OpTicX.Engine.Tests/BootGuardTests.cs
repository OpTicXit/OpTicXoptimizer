using System.IO;
using System.Linq;
using OpTicX.Engine.Install;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class BootGuardTests
    {
        const string Enum = "bcdedit.exe /enum {current}";

        static FakeCommandRunner Fake(string enumOut, int enumExit = 0, int reagentcExit = 0)
        {
            var f = new FakeCommandRunner();
            f.Results[Enum] = new CommandResult { ExitCode = enumExit, Output = enumOut };
            f.Results["reagentc.exe /enable"] = new CommandResult { ExitCode = reagentcExit, Output = "" };
            return f;
        }
        static bool Sets(FakeCommandRunner f) => f.Calls.Any(c => c.Value.StartsWith("/set"));

        [Fact] public void NoBootMenuPolicyLine_IsOk_AndNeverWrites()
        {
            var f = Fake("identifier   {current}\r\ndescription  Windows");
            Assert.Equal(BootOutcome.Ok, BootGuard.Run(f, null).Menu);
            Assert.False(Sets(f));
        }

        [Fact] public void LegacyCapitalised_IsFixed()
        {
            var f = Fake("bootmenupolicy          Legacy");
            Assert.Equal(BootOutcome.Fixed, BootGuard.Run(f, null).Menu);
            Assert.Single(f.Calls, c => c.Value.StartsWith("/set"));
            Assert.Contains(f.Calls, c => c.Key == "bcdedit.exe" && c.Value == "/set {current} bootmenupolicy standard");
        }

        [Fact] public void Standard_IsOk()
        {
            var f = Fake("bootmenupolicy Standard");
            Assert.Equal(BootOutcome.Ok, BootGuard.Run(f, null).Menu);
            Assert.False(Sets(f));
        }

        [Fact] public void BcdeditFails_IsFailed_AndRecoveryStillRuns()
        {
            var f = Fake("boom", enumExit: 1);
            var r = BootGuard.Run(f, null);
            Assert.Equal(BootOutcome.Failed, r.Menu);
            Assert.NotEmpty(r.Detail);
            Assert.Contains(f.Calls, c => c.Key == "reagentc.exe" && c.Value == "/enable");
        }

        [Fact] public void ThrowingLog_DoesNotStopRecovery()
        {
            var f = Fake("bootmenupolicy Standard");
            var r = BootGuard.Run(f, m => throw new IOException("disk"));
            Assert.Equal(BootOutcome.Ok, r.Menu);
            Assert.Equal(BootOutcome.Ok, r.Recovery);
            Assert.Contains(f.Calls, c => c.Key == "reagentc.exe" && c.Value == "/enable");
        }

        [Fact] public void ReagentcExit0_IsOk() => Assert.Equal(BootOutcome.Ok, BootGuard.Run(Fake(""), null).Recovery);

        [Fact] public void ReagentcExit2_IsFailed()
        {
            var r = BootGuard.Run(Fake("", reagentcExit: 2), null);
            Assert.Equal(BootOutcome.Failed, r.Recovery);
            Assert.Contains("2", r.Detail);
        }

        [Fact] public void SaveLoad_RoundTrips_AndMissingIsNull()
        {
            var file = Path.Combine(Path.GetTempPath(), "bg-" + System.Guid.NewGuid() + ".txt");
            try
            {
                new BootGuardResult { Menu = BootOutcome.Fixed, Recovery = BootOutcome.Failed, Detail = "x" }.Save(file);
                var r = BootGuardResult.Load(file);
                Assert.Equal(BootOutcome.Fixed, r.Menu);
                Assert.Equal(BootOutcome.Failed, r.Recovery);
                Assert.Equal("x", r.Detail);
            }
            finally { File.Delete(file); }
            Assert.Null(BootGuardResult.Load(file));
        }
    }
}
