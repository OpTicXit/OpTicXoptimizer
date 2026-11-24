using Microsoft.Win32;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class RegistryChangeTests
    {
        const string P = @"HKCU\System\GameConfigStore";
        static RegistrySpec Spec(string kind = "dword", string path = P, string name = "GameDVR_Enabled") =>
            new RegistrySpec { Path = path, Name = name, Kind = kind, Applied = "0", Default = "1" };

        [Fact] public void ReadCurrent_Dword_ReturnsDecimalString()
        {
            var f = new FakeRegistry(); f.SetValue(P, "GameDVR_Enabled", 0, RegistryValueKind.DWord);
            Assert.Equal("0", new RegistryChange(Spec(), f).ReadCurrent());
        }
        [Fact] public void ReadCurrent_DwordMax_ReturnsUnsigned()
        {
            var f = new FakeRegistry(); f.SetValue(P, "GameDVR_Enabled", -1, RegistryValueKind.DWord);
            Assert.Equal("4294967295", new RegistryChange(Spec(), f).ReadCurrent());
        }
        [Fact] public void ReadCurrent_Qword_ReturnsUnsigned()
        {
            var f = new FakeRegistry(); f.SetValue(P, "GameDVR_Enabled", -1L, RegistryValueKind.QWord);
            Assert.Equal("18446744073709551615", new RegistryChange(Spec("qword"), f).ReadCurrent());
        }
        [Fact] public void ReadCurrent_String_AsIs()
        {
            var f = new FakeRegistry(); f.SetValue(P, "GameDVR_Enabled", "abc", RegistryValueKind.String);
            Assert.Equal("abc", new RegistryChange(Spec("string"), f).ReadCurrent());
        }
        [Fact] public void ReadCurrent_Missing_ReturnsAbsent() =>
            Assert.Equal("<absent>", new RegistryChange(Spec(), new FakeRegistry()).ReadCurrent());

        [Fact] public void Write_Dword_StoresInt()
        {
            var f = new FakeRegistry(); new RegistryChange(Spec(), f).Write("10");
            Assert.Equal(10, f.Values[FakeRegistry.K(P, "GameDVR_Enabled")]);
            Assert.Equal(RegistryValueKind.DWord, f.Kinds[FakeRegistry.K(P, "GameDVR_Enabled")]);
        }
        [Fact] public void Write_DwordMax_StoresMinusOne()
        {
            var f = new FakeRegistry(); new RegistryChange(Spec(), f).Write("4294967295");
            Assert.Equal(-1, f.Values[FakeRegistry.K(P, "GameDVR_Enabled")]);
            Assert.Equal(RegistryValueKind.DWord, f.Kinds[FakeRegistry.K(P, "GameDVR_Enabled")]);
        }
        [Fact] public void Write_Qword_StoresLong()
        {
            var f = new FakeRegistry(); new RegistryChange(Spec("qword"), f).Write("18446744073709551615");
            Assert.Equal(-1L, f.Values[FakeRegistry.K(P, "GameDVR_Enabled")]);
            Assert.Equal(RegistryValueKind.QWord, f.Kinds[FakeRegistry.K(P, "GameDVR_Enabled")]);
        }
        [Fact] public void Write_String_StoresString()
        {
            var f = new FakeRegistry(); new RegistryChange(Spec("string"), f).Write("hi");
            Assert.Equal("hi", f.Values[FakeRegistry.K(P, "GameDVR_Enabled")]);
            Assert.Equal(RegistryValueKind.String, f.Kinds[FakeRegistry.K(P, "GameDVR_Enabled")]);
        }
        [Fact] public void Write_Absent_DeletesValue()
        {
            var f = new FakeRegistry(); f.SetValue(P, "GameDVR_Enabled", 1, RegistryValueKind.DWord);
            new RegistryChange(Spec(), f).Write(Values.Absent);
            Assert.Null(f.GetValue(P, "GameDVR_Enabled"));
        }
        [Theory]
        [InlineData("dword", RegistryValueKind.String)]
        [InlineData("dword", RegistryValueKind.QWord)]
        [InlineData("qword", RegistryValueKind.DWord)]
        [InlineData("string", RegistryValueKind.ExpandString)]
        [InlineData("string", RegistryValueKind.DWord)]
        public void ReadCurrent_KindMismatch_Throws(string specKind, RegistryValueKind actual)
        {
            var f = new FakeRegistry(); f.SetValue(P, "GameDVR_Enabled", actual == RegistryValueKind.DWord ? (object)1 : "1", actual);
            var ex = Assert.Throws<System.InvalidOperationException>(() => new RegistryChange(Spec(specKind), f).ReadCurrent());
            Assert.Contains("unexpected registry type", ex.Message);
        }

        [Fact] public void Apply_KindMismatch_FailsBeforeBackupAndWrite()
        {
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-rk-" + System.Guid.NewGuid().ToString("N"));
            var backup = new OpTicX.Engine.Backup.BackupStore(System.IO.Path.Combine(dir, "m.json"), System.IO.Path.Combine(dir, "u.json"));
            var f = new FakeRegistry(); f.SetValue(P, "GameDVR_Enabled", "1", RegistryValueKind.String);
            var change = new RegistryChange(Spec(), f);
            var log = new System.Collections.Generic.List<string>();
            var engine = new OpTicX.Engine.Engine.TweakEngine(backup, t => new IChange[] { change }, t => true, log.Add, () => false);
            var tweak = new TweakDefinition { Id = "t" };
            Assert.Throws<System.InvalidOperationException>(() => engine.Apply(tweak));
            Assert.False(backup.TryGet(Scope.User, change.Key, out _));
            Assert.False(System.IO.File.Exists(backup.UserFile));
            Assert.Equal("1", f.GetValue(P, "GameDVR_Enabled"));
            Assert.Empty(log);
        }

        [Fact] public void Scope_HKCU_IsUser() => Assert.Equal(Scope.User, new RegistryChange(Spec(), new FakeRegistry()).Scope);
        [Fact] public void Scope_HKLM_IsMachine() =>
            Assert.Equal(Scope.Machine, new RegistryChange(Spec(path: @"HKLM\SOFTWARE\X"), new FakeRegistry()).Scope);
        [Fact] public void Key_Format() =>
            Assert.Equal(@"registry:HKCU\System\GameConfigStore\GameDVR_Enabled", new RegistryChange(Spec(), new FakeRegistry()).Key);
        [Fact] public void AppliedDefaultAndExists()
        {
            var c = new RegistryChange(Spec(), new FakeRegistry());
            Assert.Equal("0", c.AppliedValue); Assert.Equal("1", c.DefaultValue); Assert.True(c.TargetExists());
        }
    }
}
