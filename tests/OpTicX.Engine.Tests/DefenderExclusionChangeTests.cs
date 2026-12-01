using System;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DefenderExclusionChangeTests
    {
        readonly FakeCommandRunner _run = new FakeCommandRunner();
        DefenderExclusionChange Make(string path = @"C:\Games\Valorant") =>
            new DefenderExclusionChange(new DefenderExclusionSpec { Path = path, Applied = "present", Default = "absent" }, _run);
        string Script() => _run.Calls.Last().Value;

        const string Listing = "-NoProfile -NonInteractive -Command \"if ((Get-Service WinDefend -ErrorAction SilentlyContinue).Status -ne 'Running') { exit 4 }; (Get-MpPreference -ErrorAction Stop).ExclusionPath\"";

        [Fact] public void DefenderExclusion_ReadsAndWrites()
        {
            var c = Make();
            Assert.Equal("defender-exclusion:c:\\games\\valorant", c.Key);
            Assert.Equal(Scope.Machine, c.Scope);
            _run.Default = new CommandResult { ExitCode = 0, Output = "D:\\Other\r\nc:\\games\\valorant\r\n" };
            Assert.True(c.TargetExists());
            Assert.Equal("present", c.ReadCurrent());
            Assert.Equal(Listing, Script());
            c.Write("absent");
            _run.Default = new CommandResult { ExitCode = 0, Output = "D:\\Other\r\n" };
            Assert.Equal("absent", c.ReadCurrent()); // the Write dropped the cached listing
            c.Write("present");
            Assert.Contains("Add-MpPreference -ExclusionPath 'C:\\Games\\Valorant'", Script());
            c.Write("absent");
            Assert.Contains("Remove-MpPreference -ExclusionPath 'C:\\Games\\Valorant'", Script());
            Assert.All(_run.Calls, x => Assert.Equal("powershell.exe", x.Key));
        }

        // Third-party antivirus (WinDefend stopped) or Get-MpPreference failing: not compatible, Revert skips it.
        [Theory] [InlineData(4)] [InlineData(1)]
        public void DefenderExclusion_TargetMissing_WhenDefenderUnavailable(int exit)
        {
            _run.Default = new CommandResult { ExitCode = exit, Output = "0x800106ba" };
            Assert.False(Make().TargetExists());
        }

        [Fact] public void DefenderExclusion_ManyReads_OnePowerShell()
        {
            foreach (var p in new[] { @"C:\XboxGames", @"C:\Program Files\EA Games", @"C:\Games\Valorant" })
            { var c = Make(p); c.TargetExists(); c.ReadCurrent(); }
            Assert.Single(_run.Calls);
        }

        [Fact] public void DefenderExclusion_NonZeroExitThrowsWithOutput()
        {
            _run.Default = new CommandResult { ExitCode = 1, Output = "denied" };
            Assert.Contains("denied", Assert.Throws<InvalidOperationException>(() => Make().Write("present")).Message);
        }

        [Theory]
        [InlineData("C:\\a'b")] [InlineData("C:\\a;b")] [InlineData("C:\\a`b")] [InlineData("C:\\a$b")]
        [InlineData("C:\\a\"b")] [InlineData("C:\\a\nb")] [InlineData("relative\\path")]
        [InlineData("C:\\a\u2019b")] [InlineData("C:\\a\u2018b")] [InlineData("C:\\a\u201Ab")] [InlineData("C:\\a\u201Bb")]
        [InlineData("C:\\a\u2019; Remove-Item x; \u2018")] [InlineData("C:\\Games\n")]
        public void DefenderExclusion_RejectsQuote(string p) => Assert.Throws<ArgumentException>(() => Make(p));

        [Theory]
        [InlineData(@"C:\Program Files (x86)\Steam")] [InlineData(@"C:\Program Files\Epic Games")] [InlineData(@"C:\Program Files\EA Games")]
        [InlineData(@"C:\Program Files (x86)\Ubisoft")] [InlineData(@"C:\Program Files (x86)\Battle.net")] [InlineData(@"C:\XboxGames")]
        public void DefenderExclusion_AcceptsCatalogPaths(string p) => Assert.NotNull(Make(p));
    }
}
