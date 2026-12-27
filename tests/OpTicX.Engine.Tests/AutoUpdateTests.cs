using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using OpTicX.Engine.Install;
using OpTicX.Engine.Update;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class AutoUpdateTests
    {
        readonly List<string> done = new List<string>(), log = new List<string>();

        int Run(AvailableUpdate u, bool open = false, bool adds = false, Exception stageFails = null) => AutoUpdate.Run(
            () => { done.Add("check"); return u; }, () => open,
            x => { done.Add("stage"); if (stageFails != null) throw stageFails; return "staging"; },
            s => adds, s => done.Add("handoff " + s), log.Add);

        static AvailableUpdate New(RestartNeed r = RestartNeed.No) => new AvailableUpdate { Version = new Version(9, 9, 9), Restart = r };

        [Fact] public void ANewVersion_IsStagedAndHandedOff()
        {
            Assert.Equal(0, Run(New()));
            Assert.Equal(new[] { "check", "stage", "handoff staging" }, done);
        }

        [Fact] public void UpToDate_DoesNothing() { Assert.Equal(0, Run(null)); Assert.Equal(new[] { "check" }, done); }

        [Fact] public void AnOpenApp_IsLeftAlone_BeforeAnyDownload() { Assert.Equal(0, Run(New(), open: true)); Assert.Empty(done); }

        [Theory, InlineData(RestartNeed.Yes), InlineData(RestartNeed.Unknown)]
        public void AVersionThatMayRestartThePc_IsNeverInstalledUnseen(RestartNeed r) { Assert.Equal(0, Run(New(r))); Assert.Equal(new[] { "check" }, done); }

        [Fact] public void AVersionThatAddsSettingsToTheProfile_IsLeftForTheApp() { Assert.Equal(0, Run(New(), adds: true)); Assert.Equal(new[] { "check", "stage" }, done); }

        [Fact] public void ABadSignature_ChangesNothing()
        {
            Assert.Equal(1, Run(New(), stageFails: new UpdateRejectedException("signature")));
            Assert.DoesNotContain("handoff staging", done);
            Assert.Contains("auto-update | rejected | signature", log);
        }

        [Fact] public void NoNetwork_IsLogged_NotThrown() => Assert.Equal(1, AutoUpdate.Run(() => throw new System.Net.WebException("offline"), () => false, null, null, null, log.Add));

        [Fact] public void TheTask_RunsDailyAsSystem_AndOnlyTheInstalledCli()
        {
            XNamespace n = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            var x = XDocument.Parse(StartupTask.AutoUpdateXml(@"C:\A & B\OpTicX.Cli.exe")).Root;
            Assert.Equal("1", x.Element(n + "Triggers").Element(n + "CalendarTrigger").Element(n + "ScheduleByDay").Element(n + "DaysInterval").Value);
            Assert.Equal("S-1-5-18", x.Element(n + "Principals").Element(n + "Principal").Element(n + "UserId").Value);
            var exec = x.Element(n + "Actions").Element(n + "Exec");
            Assert.Equal(@"C:\A & B\OpTicX.Cli.exe", exec.Element(n + "Command").Value);
            Assert.Equal("--auto-update", exec.Element(n + "Arguments").Value);
            Assert.Throws<InvalidOperationException>(() => StartupTask.SetAutoUpdate(@"C:\Temp\OpTicX.Cli.exe", true)); // refused before reaching Windows
            StartupTask.EnsureAutoUpdate(@"C:\Temp\OpTicX.Cli.exe"); // a copy from the ZIP: nothing registered, no error
        }
    }
}
