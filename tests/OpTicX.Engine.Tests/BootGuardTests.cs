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
            Assert.Equal(BootOutcome.Ok, BootGuard.Run(f, new FakeRegistry(), null).Menu);
            Assert.False(Sets(f));
        }

        [Fact] public void LegacyCapitalised_IsFixed()
        {
            var f = Fake("bootmenupolicy          Legacy");
            Assert.Equal(BootOutcome.Fixed, BootGuard.Run(f, new FakeRegistry(), null).Menu);
            Assert.Single(f.Calls, c => c.Value.StartsWith("/set"));
            Assert.Contains(f.Calls, c => c.Key == "bcdedit.exe" && c.Value == "/set {current} bootmenupolicy standard");
        }

        [Fact] public void Standard_IsOk()
        {
            var f = Fake("bootmenupolicy Standard");
            Assert.Equal(BootOutcome.Ok, BootGuard.Run(f, new FakeRegistry(), null).Menu);
            Assert.False(Sets(f));
        }

        [Fact] public void BcdeditFails_IsFailed_AndRecoveryStillRuns()
        {
            var f = Fake("boom", enumExit: 1);
            var r = BootGuard.Run(f, new FakeRegistry(), null);
            Assert.Equal(BootOutcome.Failed, r.Menu);
            Assert.NotEmpty(r.Detail);
            Assert.Contains(f.Calls, c => c.Key == "reagentc.exe" && c.Value == "/enable");
        }

        [Fact] public void ThrowingLog_DoesNotStopRecovery()
        {
            var f = Fake("bootmenupolicy Standard");
            var r = BootGuard.Run(f, new FakeRegistry(), m => throw new IOException("disk"));
            Assert.Equal(BootOutcome.Ok, r.Menu);
            Assert.Equal(BootOutcome.Ok, r.Recovery);
            Assert.Contains(f.Calls, c => c.Key == "reagentc.exe" && c.Value == "/enable");
        }

        [Fact] public void ReagentcExit0_IsOk() => Assert.Equal(BootOutcome.Ok, BootGuard.Run(Fake(""), new FakeRegistry(), null).Recovery);

        [Fact] public void ReagentcExit2_IsFailed()
        {
            var r = BootGuard.Run(Fake("", reagentcExit: 2), new FakeRegistry(), null);
            Assert.Equal(BootOutcome.Failed, r.Recovery);
            Assert.Contains("2", r.Detail);
        }

        const string Lm = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        const string Cu = @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        const string Spv = "SettingsPageVisibility";

        [Theory]
        [InlineData("hide:windowsdefender;recovery", "hide:windowsdefender")]
        [InlineData("hide:recovery", null)]
        [InlineData("hide: Recovery ;windowsdefender", "hide:windowsdefender")]
        [InlineData("showonly:display;sound", "showonly:display;sound;recovery")]
        [InlineData("showonly:recovery", "showonly:recovery")]
        [InlineData("other:x", "other:x")]
        [InlineData("hide:windowsdefender", "hide:windowsdefender")]
        public void WithRecoveryVisible(string value, string expected) => Assert.Equal(expected, BootGuard.WithRecoveryVisible(value));

        [Fact] public void Run_UnhidesRecovery_InHklmAndHkcu()
        {
            var reg = new FakeRegistry();
            reg.SetValue(Lm, Spv, "hide:windowsdefender;recovery", Microsoft.Win32.RegistryValueKind.String);
            reg.SetValue(Cu, Spv, "hide:recovery", Microsoft.Win32.RegistryValueKind.String);
            var r = BootGuard.Run(Fake(""), reg, null);
            Assert.Equal("hide:windowsdefender", reg.GetValue(Lm, Spv));
            Assert.Null(reg.GetValue(Cu, Spv));
            Assert.Equal(BootOutcome.Ok, r.Recovery);
        }

        [Fact] public void Run_LeavesExpandStringUntouched()
        {
            var reg = new FakeRegistry();
            reg.SetValue(Lm, Spv, "hide:recovery", Microsoft.Win32.RegistryValueKind.ExpandString);
            BootGuard.Run(Fake(""), reg, null);
            Assert.Equal("hide:recovery", reg.GetValue(Lm, Spv));
        }

        [Fact] public void Run_RegistryThrows_RecoveryFailed_ReagentcStillRuns()
        {
            var reg = new FakeRegistry();
            reg.SetValue(Lm, Spv, "hide:recovery", Microsoft.Win32.RegistryValueKind.String);
            reg.Denied.Add(Lm); // the fake checks access on reads, not on GetValueKind
            var f = Fake("");
            var r = BootGuard.Run(f, reg, null);
            Assert.Equal(BootOutcome.Failed, r.Recovery);
            Assert.NotEqual("", r.Detail);
            Assert.Contains(f.Calls, c => c.Key == "reagentc.exe" && c.Value == "/enable");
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

        // The playbook runs --boot-guard for every profile: without a registry the page would stay hidden.
        [Fact] public void ForBootGuard_HasRegistry() => Assert.NotNull(OpTicX.Engine.Engine.CliContext.ForBootGuard().Registry);

        [Theory]
        [InlineData("seguro")]
        [InlineData("competitivo")]
        [InlineData("extremo")]
        [InlineData("torneo")]
        [InlineData("hardcore")]
        public void ImportantUpdate_IsDue_ForEveryProfile(string profile)
        {
            var file = Path.GetTempFileName();
            try { File.WriteAllText(file, profile); Assert.True(ProfileReapply.IsDue(file, file + ".none", ProfileReapply.RequiredSince)); }
            finally { File.Delete(file); }
        }
    }
}
