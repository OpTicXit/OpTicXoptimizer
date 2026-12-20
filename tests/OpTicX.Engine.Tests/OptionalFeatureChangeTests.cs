using System;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class OptionalFeatureChangeTests
    {
        readonly FakeCommandRunner _run = new FakeCommandRunner();
        OptionalFeatureChange F(string name = "WorkFolders-Client") => new OptionalFeatureChange(new OptionalFeatureSpec { Name = name, Applied = "disabled", Default = "enabled" }, _run);
        void Output(int code, string text) { _run.Default = new CommandResult { ExitCode = code, Output = text }; }

        [Theory]
        [InlineData("State : Enabled", "enabled")]
        [InlineData("State : Enable Pending", "enabled")]
        [InlineData("State : Disabled", "disabled")]
        [InlineData("State : Disable Pending", "disabled")]
        [InlineData("State : Disabled with Payload Removed", "disabled")]
        public void Read_AnyState_OneDismRunForExistsAndRead(string line, string expected)
        {
            Output(0, "Feature Name : WorkFolders-Client\r\nDisplay Name : Work Folders Client\r\n" + line + "\r\nRestart Required : Possible\r\n");
            var f = F();
            Assert.True(f.TargetExists());
            Assert.Equal(expected, f.ReadCurrent());
            Assert.Equal("optional-feature:WorkFolders-Client", f.Key);
            Assert.Equal("/English /Online /Get-FeatureInfo /FeatureName:WorkFolders-Client", Assert.Single(_run.Calls).Value);
        }

        [Fact]
        public void Missing_IsNotOffered()
        { Output(unchecked((int)0x800F080C), "Feature name Recall is unknown."); Assert.False(F("Recall").TargetExists()); }

        [Fact]
        public void Write_NeverRemovesFiles_AndAcceptsRestartNeeded()
        {
            Output(3010, "");
            F().Write("disabled");
            F().Write("enabled");
            Assert.Equal(new[] { "/English /Online /Disable-Feature /FeatureName:WorkFolders-Client /NoRestart", "/English /Online /Enable-Feature /FeatureName:WorkFolders-Client /NoRestart" }, _run.Calls.Select(c => c.Value));
            Assert.DoesNotContain(_run.Calls, c => c.Value.IndexOf("/Remove", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void Errors_Throw()
        {
            Output(5, "Access denied");
            Assert.Throws<InvalidOperationException>(() => F().Write("disabled"));
            Assert.Throws<InvalidOperationException>(() => F().ReadCurrent());
            Assert.Throws<ArgumentException>(() => F().Write("off"));
            Assert.Throws<ArgumentException>(() => F("bad name /Remove"));
        }

        [Fact]
        public void Validator_RefusesFeaturesGamesNeed()
        {
            foreach (var name in new[] { "NetFx3", "DirectPlay", "MediaPlayback", "Microsoft-Windows-Subsystem-Linux", "VirtualMachinePlatform" })
            {
                var t = new TweakDefinition
                {
                    Id = "x", Group = "x", Category = "system", Profiles = new System.Collections.Generic.List<string>(), Risk = "low", Type = "toggle",
                    Name = new LocalizedText { Es = "a", En = "a" }, Does = new LocalizedText { Es = "a", En = "a" }, Benefit = new LocalizedText { Es = "a", En = "a" }, Tradeoff = new LocalizedText { Es = "a", En = "a" },
                    Changes = new System.Collections.Generic.List<ChangeSpec> { new ChangeSpec { OptionalFeature = new OptionalFeatureSpec { Name = name, Applied = "disabled", Default = "enabled" } } },
                };
                Assert.Contains(CatalogValidator.Validate(new Catalog.Catalog { Tweaks = { t } }), e => e.Contains("kept on purpose"));
            }
        }
    }
}
