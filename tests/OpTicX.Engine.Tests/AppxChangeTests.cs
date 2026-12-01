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

        const string CurrentUser = "-NoProfile -NonInteractive -Command \"Get-AppxPackage | Select -Expand Name\"";
        const string AllUsers = "-NoProfile -NonInteractive -Command \"Get-AppxPackage -AllUsers | Select -Expand Name\"";
        void List(string args, string output) => _run.Results["powershell.exe " + args] = new CommandResult { ExitCode = 0, Output = output };

        [Fact] public void Appx_ReadAbsentWhenNotListed()
        {
            var c = Make();
            Assert.Equal("absent", c.ReadCurrent());
            Assert.Equal("powershell.exe", _run.Calls[0].Key);
            Assert.Equal(CurrentUser, Script());
            Assert.Equal("appx:Microsoft.XboxApp", c.Key);
            Assert.Equal(Scope.User, c.Scope);
        }

        [Fact] public void Appx_ReadPresentWhenListed()
        {
            List(CurrentUser, "Microsoft.Other\r\nmicrosoft.xboxapp\r\n");
            Assert.Equal("present", Make().ReadCurrent());
        }

        [Fact] public void Appx_TargetExists_CurrentUserCopy_NoAllUsersCall()
        {
            List(CurrentUser, "Microsoft.XboxApp\r\n");
            Assert.True(Make().TargetExists());
            Assert.DoesNotContain(_run.Calls, x => x.Value == AllUsers);
        }

        [Fact] public void Appx_TargetExists_OtherUserCopy()
        {
            List(AllUsers, "Microsoft.XboxApp\r\n");
            Assert.True(Make().TargetExists());
        }

        // No copy left for any user: the row is not compatible and Revert skips it.
        [Fact] public void Appx_TargetExists_FalseWithoutAnyCopy()
        {
            Assert.False(Make().TargetExists());
            Assert.Contains(_run.Calls, x => x.Value == AllUsers);
        }

        [Fact] public void Appx_ManyDetects_OnePowerShellListing()
        {
            List(CurrentUser, "A.One\r\nB.Two\r\n");
            var pkgs = new[] { "A.One", "B.Two", "C.Three", "D.Four" };
            foreach (var p in pkgs) Make(p).ReadCurrent();
            Assert.Single(_run.Calls);
            foreach (var p in pkgs.Take(2)) Assert.True(Make(p).TargetExists());
            Assert.Single(_run.Calls);
        }

        [Fact] public void Appx_WriteDropsCachedListing()
        {
            List(CurrentUser, "Microsoft.XboxApp\r\n");
            var c = Make();
            Assert.Equal("present", c.ReadCurrent());
            c.Write("absent");
            List(CurrentUser, "");
            Assert.Equal("absent", c.ReadCurrent());
            Assert.Equal(2, _run.Calls.Count(x => x.Value == CurrentUser));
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
