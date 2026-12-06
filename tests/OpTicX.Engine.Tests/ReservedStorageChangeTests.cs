using System;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class ReservedStorageChangeTests
    {
        readonly FakeCommandRunner _run = new FakeCommandRunner();

        ReservedStorageChange Rs() => new ReservedStorageChange(new ReservedStorageSpec { Applied = "disabled", Default = "enabled" }, _run);

        void Output(int code, string text) { _run.Default = new CommandResult { ExitCode = code, Output = text }; }

        [Fact] public void Key_And_Scope()
        { Assert.Equal("reserved-storage", Rs().Key); Assert.Equal(Scope.Machine, Rs().Scope); Assert.True(Rs().TargetExists()); }

        [Fact] public void Read_Enabled()
        {
            Output(0, "Reserved storage state: 1 (Enabled)\r\n");
            Assert.Equal("enabled", Rs().ReadCurrent());
            Assert.Equal("dism.exe", _run.Calls[0].Key);
            Assert.Equal("/Online /Get-ReservedStorageState", _run.Calls[0].Value);
        }
        [Fact] public void Read_Disabled()
        { Output(0, "Reserved storage state: 0 (Disabled)"); Assert.Equal("disabled", Rs().ReadCurrent()); }

        // Regression: DISM on build 26300 prints a sentence and version lines, no "state: N".
        [Theory]
        [InlineData("Reserved storage is enabled.", "enabled")]
        [InlineData("Reserved storage is disabled.", "disabled")]
        [InlineData("El almacenamiento reservado está deshabilitado.", "disabled")]
        public void Read_SentenceForm(string sentence, string expected)
        {
            Output(0, "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.9549\r\n\r\nImage Version: 10.0.26300.9974\r\n\r\n" + sentence + "\r\nThe operation completed successfully.");
            Assert.Equal(expected, Rs().ReadCurrent());
        }
        [Fact] public void Read_Unparseable_Throws()
        { Output(0, "garbage"); Assert.Throws<InvalidOperationException>(() => Rs().ReadCurrent()); }

        [Fact] public void Write_Disabled()
        { Rs().Write("disabled"); Assert.Equal("/Online /Set-ReservedStorageState /State:Disabled", Assert.Single(_run.Calls).Value); }
        [Fact] public void Write_Enabled()
        { Rs().Write("enabled"); Assert.Equal("/Online /Set-ReservedStorageState /State:Enabled", Assert.Single(_run.Calls).Value); }
        [Fact] public void Write_3010_Is_Success()
        { Output(3010, "reboot"); Rs().Write("disabled"); }
        [Fact] public void Write_Other_Exit_Throws()
        {
            Output(5, "Access denied");
            var ex = Assert.Throws<InvalidOperationException>(() => Rs().Write("disabled"));
            Assert.Contains("5", ex.Message); Assert.Contains("Access denied", ex.Message);
        }
        [Fact] public void Write_Unknown_Value_Throws()
        { Assert.Throws<ArgumentException>(() => Rs().Write("maybe")); }
    }
}
