using System;
using System.Collections.Generic;
using OpTicX.Engine.Update;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class FakeUpdateSource : IUpdateSource
    {
        public ReleaseInfo Release;
        public Exception Error;
        public Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        public ReleaseInfo Latest() { if (Error != null) throw Error; return Release; }
        public byte[] Download(string url) { if (Error != null) throw Error; return Files[url]; }

        public static ReleaseInfo Full(string tag, string version) => new ReleaseInfo
        {
            Tag = tag,
            Assets = new Dictionary<string, string>
            {
                ["OpTicX-" + version + ".zip"] = "https://x/zip",
                ["update.json"] = "https://x/json",
                ["update.json.sig2"] = "https://x/sig2",
                ["update.json.sig"] = "https://x/sig",
            },
        };
    }

    public class UpdateCheckerTests
    {
        static AvailableUpdate Check(ReleaseInfo r, string current = "0.2.0") =>
            new UpdateChecker(new FakeUpdateSource { Release = r }, new Version(current)).Check();

        [Fact] public void Newer_WithAllAssets_IsUpdate()
        {
            var u = Check(FakeUpdateSource.Full("v0.3.0", "0.3.0"));
            Assert.Equal(new Version(0, 3, 0), u.Version);
            Assert.Equal("https://x/zip", u.ZipUrl);
            Assert.Equal("OpTicX-0.3.0.zip", u.ZipName);
        }
        [Fact] public void CurrentWithFourParts_StillCompares() => Assert.Null(Check(FakeUpdateSource.Full("v0.2.0", "0.2.0"), "0.2.0.0"));
        [Fact] public void Equal_IsNull() => Assert.Null(Check(FakeUpdateSource.Full("v0.2.0", "0.2.0")));
        [Fact] public void Older_IsNull() => Assert.Null(Check(FakeUpdateSource.Full("v0.1.0", "0.1.0")));
        [Theory, InlineData("beta"), InlineData(""), InlineData(null), InlineData("v0.3"), InlineData("v0.3.0-rc1")]
        public void BadTag_IsNull(string tag) => Assert.Null(Check(FakeUpdateSource.Full(tag, "0.3.0")));
        [Fact] public void MissingSig_IsNull()
        {
            var r = FakeUpdateSource.Full("v0.3.0", "0.3.0"); r.Assets.Remove("update.json.sig2"); // the old key's signature alone is not enough
            Assert.Null(Check(r));
        }
        [Fact] public void GitHubJson_Parses_AndDropsNonHttps()
        {
            var json = "{\"tag_name\":\"v0.3.0\",\"draft\":false,\"assets\":[{\"name\":\"update.json\",\"browser_download_url\":\"https://github.com/a/update.json\",\"size\":3},"
                + "{\"name\":\"evil.zip\",\"browser_download_url\":\"http://x/evil.zip\"}]}";
            var r = GitHubUpdateSource.ParseRelease(System.Text.Encoding.UTF8.GetBytes(json));
            Assert.Equal("v0.3.0", r.Tag);
            Assert.Equal("https://github.com/a/update.json", r.Assets["update.json"]);
            Assert.False(r.Assets.ContainsKey("evil.zip"));
        }

        [Fact] public void NullRelease_IsNull() => Assert.Null(Check(null));
        [Fact] public void SourceError_Propagates() =>
            Assert.Throws<System.Net.WebException>(() => new UpdateChecker(new FakeUpdateSource { Error = new System.Net.WebException() }, new Version(0, 2, 0)).Check());
    }
}
