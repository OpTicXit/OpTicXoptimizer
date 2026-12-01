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
    }
}
