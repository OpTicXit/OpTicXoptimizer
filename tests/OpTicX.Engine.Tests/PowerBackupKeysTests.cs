using OpTicX.Engine.Power;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class PowerBackupKeysTests
    {
        [Theory]
        [InlineData("power-setting:x:y:ac")]
        [InlineData("power-attr:1:2")]
        [InlineData("other:54533251-82be-4824-96c1-47b60b740d00:893dee8e-2bef-41e0-89c6-b55d0929964c:ac")]
        public void ChangeFor_RejectsMalformedKeys(string key)
        {
            Assert.Null(PowerBackupKeys.ChangeFor(key, new FakeCommandRunner(), new FakeRegistry()));
        }

        [Fact] public void PowerBackupKeys_NamedPlansGoBackFirst()
        {
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                var store = new OpTicX.Engine.Backup.BackupStore(System.IO.Path.Combine(dir, "m.json"), System.IO.Path.Combine(dir, "u.json"));
                const string G = "54533251-82be-4824-96c1-47b60b740d00:893dee8e-2bef-41e0-89c6-b55d0929964c:ac";
                store.SaveIfAbsent(OpTicX.Engine.Changes.Scope.Machine, "power-setting:opticx:" + G, "5");
                store.SaveIfAbsent(OpTicX.Engine.Changes.Scope.Machine, "power-setting:" + G, "5");
                var e = new OpTicX.Engine.Engine.TweakEngine(store, t => new OpTicX.Engine.Changes.IChange[0], t => true, x => { }, () => false);
                Assert.Equal(new[] { "power-setting:opticx:" + G, "power-setting:" + G }, PowerBackupKeys.Saved(e));
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }
    }
}
