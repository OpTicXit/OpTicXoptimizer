using System;
using System.IO;
using Microsoft.Win32;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class ServiceChangeTests
    {
        const string P = @"HKLM\SYSTEM\CurrentControlSet\Services\Spooler";
        readonly FakeRegistry _reg = new FakeRegistry();
        readonly FakeCommandRunner _run = new FakeCommandRunner();

        ServiceChange Svc(string applied = "manual") => new ServiceChange(
            new ServiceSpec { Name = "Spooler", Applied = applied, Default = "auto" }, _reg, _run);
        void Start(int v) { _reg.SetValue(P, "Start", v, RegistryValueKind.DWord); }

        [Fact] public void Key_And_Scope()
        { Assert.Equal("service:Spooler", Svc().Key); Assert.Equal(Scope.Machine, Svc().Scope); }

        [Theory]
        [InlineData(0, "boot")] [InlineData(1, "system")] [InlineData(2, "auto")]
        [InlineData(3, "manual")] [InlineData(4, "disabled")]
        public void Read_Start_Maps(int start, string expected) { Start(start); Assert.Equal(expected, Svc().ReadCurrent()); }

        [Fact] public void Read_Start4_IsDisabled() { Start(4); Assert.Equal("disabled", Svc().ReadCurrent()); }
        [Fact] public void Read_Start3_IsManual() { Start(3); Assert.Equal("manual", Svc().ReadCurrent()); }
        [Fact] public void Read_Start2_Delayed_IsDelayedAuto()
        {
            Start(2); _reg.SetValue(P, "DelayedAutostart", 1, RegistryValueKind.DWord);
            Assert.Equal("delayed-auto", Svc().ReadCurrent());
        }
        [Fact] public void Read_UnknownStart_Throws() { Start(7); Assert.Throws<InvalidOperationException>(() => Svc().ReadCurrent()); }

        [Fact] public void Write_Manual_UsesDemand()
        {
            Svc().Write("manual");
            var c = Assert.Single(_run.Calls);
            Assert.Equal("sc.exe", c.Key);
            Assert.Equal("config \"Spooler\" start= demand", c.Value);
        }
        [Theory]
        [InlineData("disabled", "disabled")] [InlineData("auto", "auto")] [InlineData("delayed-auto", "delayed-auto")]
        [InlineData("boot", "boot")] [InlineData("system", "system")]
        public void Write_Others_PassThrough(string v, string x)
        { Svc().Write(v); Assert.Equal("config \"Spooler\" start= " + x, _run.Calls[0].Value); }

        [Fact] public void Write_Unknown_ThrowsWithoutRunning()
        {
            Assert.Throws<ArgumentException>(() => Svc().Write("bogus"));
            Assert.Empty(_run.Calls);
        }
        [Fact] public void Write_Failure_Throws()
        {
            _run.Default = new CommandResult { ExitCode = 5, Output = "Access denied" };
            var ex = Assert.Throws<InvalidOperationException>(() => Svc().Write("disabled"));
            Assert.Contains("Access denied", ex.Message);
        }

        [Fact] public void TargetExists_MissingService_False() => Assert.False(Svc().TargetExists());
        [Fact] public void TargetExists_Present_True() { Start(3); Assert.True(Svc().TargetExists()); }

        [Fact] public void Engine_MissingService_NotCompatible_ApplyDoesNotRun()
        {
            var dir = Path.Combine(Path.GetTempPath(), "opticx-sc-" + Guid.NewGuid().ToString("N"));
            try
            {
                var svc = Svc();
                var engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m.json"), Path.Combine(dir, "u.json")),
                    t => new IChange[] { svc }, t => true, s => { });
                var def = new TweakDefinition { Id = "t" };
                Assert.Equal(TweakState.NotCompatible, engine.Detect(def));
                engine.Apply(def);
                Assert.Empty(_run.Calls);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }
    }
}
