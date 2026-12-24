using System;
using System.IO;
using System.Linq;
using System.Text;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class PowerChangeTests
    {
        const string High = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        const string Sub = "54533251-82be-4824-96c1-47b60b740d00", Min = "893dee8e-2bef-41e0-89c6-b55d0929964c";
        readonly FakeCommandRunner _run = new FakeCommandRunner();

        PowerSchemeChange Scheme(string applied = "high-performance", string def = "balanced") =>
            new PowerSchemeChange(new PowerSchemeSpec { Applied = applied, Default = def }, _run);

        PowerSettingChange Setting(string mode) => new PowerSettingChange(new PowerSettingSpec
            { Subgroup = Sub, Setting = Min, Mode = mode, Applied = "100", Default = "5" }, _run);

        static string Fixture(string name) =>
            File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Fixtures", name), Encoding.UTF8);

        void Set(string args, string output, int exit = 0) { _run.Results["powercfg.exe " + args] = new CommandResult { ExitCode = exit, Output = output }; }
        string[] Args() => _run.Calls.Select(c => c.Value).ToArray();

        [Fact] public void Scheme_Read_ParsesGuid_Spanish()
        {
            Set("/getactivescheme", Fixture("powercfg-getactive-spanish.txt"));
            Assert.Equal(High, Scheme().ReadCurrent());
        }

        [Fact] public void Scheme_Read_ParsesRealCapture()
        {
            Set("/getactivescheme", Fixture("powercfg-getactive-es.txt"));
            Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", Scheme().ReadCurrent());
        }

        [Fact] public void Scheme_Alias_ResolvesHighPerformance()
        {
            var s = Scheme();
            Assert.Equal(High, s.AppliedValue);
            Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", s.DefaultValue);
            Assert.Equal("a1841308-3541-4fab-bc81-f71556f20b4a", Scheme("power-saver").AppliedValue);
            Assert.Equal(High, Scheme("8C5E7FDA-E8BF-4A96-9A85-A6E23A8C635C").AppliedValue);
            Assert.Equal("power-scheme", s.Key);
            Assert.Equal(Scope.Machine, s.Scope);
            Assert.Throws<ArgumentException>(() => Scheme("turbo").AppliedValue);
        }

        [Fact] public void Scheme_Write_MissingScheme_DuplicatesFirst()
        {
            Set("/list", Fixture("powercfg-list-es.txt"));
            Scheme().Write(High.ToUpperInvariant());
            Assert.Equal(new[] { "/list", "/duplicatescheme " + High + " " + High, "/setactive " + High }, Args());
        }

        [Fact] public void Scheme_Write_ExistingScheme_OnlySetActive()
        {
            Set("/list", Fixture("powercfg-list-es.txt"));
            Scheme().Write("381b4222-f694-41f0-9685-ff5bb260df2e");
            Assert.Equal(new[] { "/list", "/setactive 381b4222-f694-41f0-9685-ff5bb260df2e" }, Args());
        }

        [Fact] public void Ultra_IsCopiedFromUltimate_ElseHighPerformance()
        {
            var own = PowerSchemeChange.Own("ultra");
            Set("/list", Fixture("powercfg-list-es.txt"));
            Set("/duplicatescheme " + PowerSchemeChange.UltimateSource + " " + own.Guid, "not here", 1);
            Scheme().Write(own.Guid);
            Assert.Equal(new[] { "/list", "/query " + own.Guid, "/duplicatescheme " + PowerSchemeChange.UltimateSource + " " + own.Guid, "/duplicatescheme " + PowerSchemeChange.HighGuid + " " + own.Guid,
                "/changename " + own.Guid + " \"OpTicX Ultra Max Performance\"", "/setactive " + own.Guid }, Args());
        }

        // Every value of the two plans belongs to a setting the app explains.
        [Fact] public void PlanValues_AllHaveANote()
        {
            var notes = OpTicX.Engine.Power.PowerNotes.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog-notes", "power-notes.yml"));
            Assert.Empty(OpTicX.Engine.Power.PowerPlans.Guids.Where(g => !notes.TryGet(g, out _)));
        }

        [Fact] public void Scheme_Failure_Throws()
        {
            Set("/getactivescheme", "boom", 1);
            var ex = Assert.Throws<InvalidOperationException>(() => Scheme().ReadCurrent());
            Assert.Contains("boom", ex.Message);
        }

        [Fact] public void Setting_Key_And_Scope()
        {
            Assert.Equal("power-setting:" + Sub + ":" + Min + ":ac", Setting("ac").Key);
            Assert.Equal(Scope.Machine, Setting("ac").Scope);
        }

        [Fact] public void Setting_Read_Ac_TakesSecondToLast()
        {
            Set("/query SCHEME_CURRENT " + Sub + " " + Min, Fixture("powercfg-query-range-es.txt"));
            Assert.Equal("5", Setting("ac").ReadCurrent());
            Assert.Equal("50", Setting("dc").ReadCurrent());
        }

        [Fact] public void Setting_Read_RealIndexCapture()
        {
            Set("/query SCHEME_CURRENT " + Sub + " " + Min, Fixture("powercfg-query-es.txt"));
            Assert.Equal("2", Setting("dc").ReadCurrent());
        }

        // Regression (build 26300): /query lists a hidden setting with no AC/DC lines; /qh has them.
        [Fact] public void Setting_Read_HiddenSetting_UsesQh()
        {
            Set("/query SCHEME_CURRENT " + Sub + " " + Min, "Power Scheme GUID: x (Balanced)");
            Set("/qh SCHEME_CURRENT " + Sub + " " + Min, Fixture("powercfg-query-range-es.txt"));
            Assert.Equal("5", Setting("ac").ReadCurrent());
        }

        [Fact] public void Setting_Write_Dc_UsesSetDcValueIndex_ThenSetActive()
        {
            Setting("dc").Write("50");
            Assert.Equal(new[] { "/setdcvalueindex SCHEME_CURRENT " + Sub + " " + Min + " 50", "/setactive SCHEME_CURRENT" }, Args());
        }

        [Fact] public void Setting_Write_Ac_UsesSetAcValueIndex()
        {
            Setting("ac").Write("100");
            Assert.Equal("/setacvalueindex SCHEME_CURRENT " + Sub + " " + Min + " 100", Args()[0]);
        }

        [Theory] [InlineData("AC")] [InlineData("both")] [InlineData(null)]
        public void Setting_BadMode_Throws(string mode)
        {
            Assert.Throws<ArgumentException>(() => Setting(mode).Write("1"));
            Assert.Throws<ArgumentException>(() => Setting(mode).ReadCurrent());
            Assert.Empty(_run.Calls);
        }

        [Fact] public void Setting_Failure_Throws()
        {
            Set("/setacvalueindex SCHEME_CURRENT " + Sub + " " + Min + " 1", "denied", 5);
            Assert.Throws<InvalidOperationException>(() => Setting("ac").Write("1"));
        }

        // The value is already written: throwing would make Apply's rollback delete a valid backup.
        [Fact] public void Setting_ReapplyFailure_DoesNotThrow()
        {
            Set("/setactive SCHEME_CURRENT", "denied", 5);
            Setting("ac").Write("1");
            Assert.Contains("/setacvalueindex SCHEME_CURRENT " + Sub + " " + Min + " 1", Args());
        }

        [Fact] public void PowerSetting_Opticx_ActiveSchemeOrReapplyFailure_DoesNotThrow()
        {
            Set("/getactivescheme", "denied", 5);
            OptSetting().Write("100");
            Set("/getactivescheme", "GUID: " + Opt);
            Set("/setactive " + Opt, "denied", 5);
            OptSetting().Write("100");
            Assert.Equal(2, Args().Count(a => a == "/setacvalueindex " + Opt + " " + Sub + " " + Min + " 100"));
        }
    
        const string Equi = "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b3", Opt = "5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1", Bal = "381b4222-f694-41f0-9685-ff5bb260df2e";

        PowerSettingChange OptSetting() => new PowerSettingChange(new PowerSettingSpec
            { Subgroup = Sub, Setting = Min, Mode = "ac", Scheme = "opticx", Applied = "100", Default = "5" }, _run);

        [Fact] public void PowerScheme_Opticx_DuplicatesWhenMissing()
        {
            Set("/list", Fixture("powercfg-list-es.txt"));
            Scheme("opticx", "balanced").Write(Scheme("opticx").AppliedValue);
            Assert.Equal(new[] { "/list", "/query " + Opt, "/duplicatescheme " + High + " " + Opt, "/changename " + Opt + " \"OpTicXit Power plan\"", "/setactive " + Opt }, Args());
        }

        [Fact] public void PowerScheme_Opticx_FallsBackToBalanced()
        {
            Set("/duplicatescheme " + High + " " + Opt, "no", 1);
            Scheme("opticx").Write(Opt);
            Assert.Contains("/duplicatescheme " + Bal + " " + Opt, Args());
            Assert.Equal("/setactive " + Opt, Args().Last());
        }

        [Fact] public void PowerScheme_Opticx_HiddenButExisting_IsUsed()
        {
            Set("/duplicatescheme " + High + " " + Opt, "no", 1);
            Set("/duplicatescheme " + Bal + " " + Opt, "already exists", 1);
            Scheme("opticx").Write(Opt);
            Assert.Contains("/query " + Opt, Args());
            Assert.Equal("/setactive " + Opt, Args().Last());
        }

        [Fact] public void PowerSetting_OpticxScheme_WritesByGuid()
        {
            Set("/getactivescheme", "GUID: " + Bal);
            var s = OptSetting();
            Assert.Equal("power-setting:opticx:" + Sub + ":" + Min + ":ac", s.Key);
            s.Write("100");
            Assert.Contains("/setacvalueindex " + Opt + " " + Sub + " " + Min + " 100", Args());
            Assert.DoesNotContain(Args(), a => a.Contains("SCHEME_CURRENT"));
        }

        // Laptops with modern standby list only Balanced and the active plan: the others are still there.
        [Fact] public void PowerSetting_PlanLeftOutOfTheList_IsReadAndNeverCopiedAgain()
        {
            Set("/list", "GUID: " + Bal + "\nGUID: " + Equi + " *"); Set("/query " + Opt, "GUID: " + Opt + "  (OpTicXit Power plan)");
            Set("/qh " + Opt + " " + Sub + " " + Min, "0x00000064 0x00000005"); Set("/qh " + High + " " + Sub + " " + Min, "0x00000004 0x00000004");
            Set("/getactivescheme", "GUID: " + Equi);
            Assert.Equal("100", OptSetting().ReadCurrent());
            OptSetting().Write("100");
            Assert.DoesNotContain(Args(), a => a.StartsWith("/duplicatescheme") || a.StartsWith("/setactive") || a.StartsWith("/changename"));
        }

        [Theory]
        [InlineData("opticx", Equi, true)]
        [InlineData("opticx", Bal, false)]
        [InlineData("opticx", Opt, false)]
        [InlineData("ultimate", Equi, false)]
        public void OnlyTheOpticxPlan_LeavesEquilibrio(string applied, string active, bool leaves)
        {
            var t = new TweakDefinition { Id = "p", Changes = new System.Collections.Generic.List<ChangeSpec> { new ChangeSpec { PowerScheme = new PowerSchemeSpec { Applied = applied, Default = "balanced" } } } };
            Set("/getactivescheme", "GUID: " + active);
            Assert.Equal(leaves, PowerSchemeChange.LeavesUsersPlan(t, _run));
            Assert.False(PowerSchemeChange.LeavesUsersPlan(t, null)); Assert.False(PowerSchemeChange.LeavesUsersPlan(new TweakDefinition { Id = "q" }, _run));
            Set("/getactivescheme", "no", 1); Assert.False(PowerSchemeChange.LeavesUsersPlan(t, _run));
        }

        // Missing plan: read from the plan it would be copied from (High performance, else Balanced), read-only.
        [Fact] public void PowerSetting_OpticxMissing_ReadsSourcePlanWithoutCreating()
        {
            Set("/query " + High + " " + Sub + " " + Min, "0x00000064 0x00000005");
            Assert.Equal("100", OptSetting().ReadCurrent());
            Assert.DoesNotContain(Args(), a => a.StartsWith("/duplicatescheme") || a.StartsWith("/set") || a.StartsWith("/changename"));
        }

        [Fact] public void PowerSetting_OpticxMissing_NoHighPerformance_ReadsBalanced()
        {
            Set("/query " + High + " " + Sub + " " + Min, "no such scheme", 1);
            Set("/query " + Bal + " " + Sub + " " + Min, "0x00000032 0x00000005");
            Assert.Equal("50", OptSetting().ReadCurrent());
            Assert.DoesNotContain(Args(), a => a.StartsWith("/duplicatescheme") || a.StartsWith("/set") || a.StartsWith("/changename"));
        }

        [Fact] public void PowerSetting_Opticx_ReappliesWhenActive()
        {
            Set("/getactivescheme", "GUID: " + Opt + " (OpTicX)");
            OptSetting().Write("100");
            var a = Args();
            Assert.True(Array.IndexOf(a, "/setactive " + Opt) > Array.IndexOf(a, "/setacvalueindex " + Opt + " " + Sub + " " + Min + " 100"));
        }

        [Fact] public void PowerSetting_Opticx_NeverActivatesOtherPlan()
        {
            Set("/getactivescheme", "GUID: " + Bal + " (Balanced)");
            OptSetting().Write("100");
            Assert.DoesNotContain(Args(), a => a.StartsWith("/setactive"));
        }
    }
}
