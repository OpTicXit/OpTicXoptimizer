using System;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class AppxChangeTests
    {
        readonly FakeCommandRunner _run = new FakeCommandRunner();
        AppxChange Make(string pkg = "Microsoft.XboxApp") =>
            new AppxChange(new AppxSpec { Package = pkg, Applied = "absent", Default = "present" }, _run);
        string Script() => _run.Calls.Last().Value;

        [Fact] public void Appx_ReadAbsentWhenNoOutput()
        {
            var c = Make();
            Assert.Equal("absent", c.ReadCurrent());
            Assert.Equal("powershell.exe", _run.Calls[0].Key);
            Assert.StartsWith("-NoProfile -NonInteractive -Command ", Script());
            Assert.Contains("Get-AppxPackage -Name 'Microsoft.XboxApp'", Script());
            Assert.Equal("appx:Microsoft.XboxApp", c.Key);
            Assert.Equal(Scope.User, c.Scope);
            Assert.True(c.TargetExists());
        }

        [Fact] public void Appx_ReadPresentWhenOutput()
        {
            _run.Default = new CommandResult { ExitCode = 0, Output = "Microsoft.XboxApp_1.0_x64__abc\r\n" };
            Assert.Equal("present", Make().ReadCurrent());
        }

        [Fact] public void Appx_RemoveUsesCurrentUserOnly()
        {
            Make().Write("absent");
            Assert.Contains("Remove-AppxPackage", Script());
            Assert.DoesNotContain("-AllUsers", Script());
        }

        [Fact] public void Appx_RestoreRegistersStagedCopy()
        {
            Make().Write("present");
            Assert.Contains("Get-AppxPackage -AllUsers -Name 'Microsoft.XboxApp'", Script());
            Assert.Contains("Add-AppxPackage -DisableDevelopmentMode -Register", Script());
            Assert.Contains("AppxManifest.xml", Script());
        }

        [Fact] public void Appx_RestoreWithoutCopyThrowsStoreHint()
        {
            _run.Default = new CommandResult { ExitCode = 3, Output = "" };
            var e = Assert.Throws<InvalidOperationException>(() => Make().Write("present"));
            Assert.Contains("reinstala la app desde Microsoft Store", e.Message);
        }

        [Fact] public void Appx_FailureThrowsWithOutput()
        {
            _run.Default = new CommandResult { ExitCode = 1, Output = "boom" };
            Assert.Contains("boom", Assert.Throws<InvalidOperationException>(() => Make().Write("absent")).Message);
        }

        [Theory]
        [InlineData("a';rm x")] [InlineData("Microsoft.BingNews\n")]
        public void Appx_RejectsBadPackageName(string p) => Assert.Throws<ArgumentException>(() => Make(p));
    }
}
