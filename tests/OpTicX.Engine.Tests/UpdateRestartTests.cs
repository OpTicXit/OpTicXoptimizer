using System;
using System.IO;
using System.Text;
using OpTicX.Engine.Install;
using OpTicX.Engine.Update;
using Xunit;

namespace OpTicX.Engine.Tests
{
    // The update notice must say "this restarts the PC" exactly when ProfileReapply will do it after installing.
    public class UpdateRestartTests : IDisposable
    {
        static readonly (string PrivateXml, string PublicXml) Key = UpdateSignature.NewKey();
        static readonly (string PrivateXml, string PublicXml) Other = UpdateSignature.NewKey();
        readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-restart-" + Guid.NewGuid().ToString("N"));
        string ProfileFile => Path.Combine(dir, "profile.txt");
        string Marker => Path.Combine(dir, "reapplied.txt");

        public UpdateRestartTests() { Directory.CreateDirectory(dir); }
        public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        RestartNeed Check(string since, string signWith = null, bool breakDownload = false)
        {
            var src = new FakeUpdateSource { Release = FakeUpdateSource.Full("v0.7.5", "0.7.5") };
            var m = new UpdateManifest { Version = "0.7.5", Zip = "OpTicX-0.7.5.zip", Sha256 = "x", ReapplySince = since }.ToJson();
            if (!breakDownload)
            {
                src.Files[src.Release.Assets[UpdateChecker.ManifestName]] = m;
                src.Files[src.Release.Assets[UpdateChecker.SigName]] = Encoding.ASCII.GetBytes(UpdateSignature.Sign(m, signWith ?? Key.PrivateXml));
            }
            return new UpdateChecker(src, new Version(0, 7, 0), new[] { Key.PublicXml }, v => ProfileReapply.IsDue(ProfileFile, Marker, v)).Check().Restart;
        }

        void Saved(string profile, string marker) { if (profile != null) File.WriteAllText(ProfileFile, profile); if (marker != null) File.WriteAllText(Marker, marker); }

        [Theory]
        [InlineData("competitivo", "0.7.0", "0.7.5", RestartNeed.Yes)]
        [InlineData("competitivo", "0.7.0", "0.7.3", RestartNeed.Yes)] // the required version was skipped
        [InlineData("competitivo", "0.7.0", "0.7.0", RestartNeed.No)]
        [InlineData("competitivo", null, "0.6.4", RestartNeed.Yes)]
        [InlineData("competitivo", "0.7.0", null, RestartNeed.No)]
        [InlineData(null, null, "0.7.5", RestartNeed.No)] // no profile: nothing to re-apply
        public void Warns_OnlyWhenTheProfileWillBeReapplied(string profile, string marker, string since, RestartNeed expected)
        {
            Saved(profile, marker);
            Assert.Equal(expected, Check(since));
        }

        [Fact] public void BadSignature_IsNotBelieved() { Saved("competitivo", "0.7.0"); Assert.Equal(RestartNeed.Unknown, Check(null, Other.PrivateXml)); }
        [Fact] public void UnreadableManifest_IsUnknown() { Saved("competitivo", "0.7.0"); Assert.Equal(RestartNeed.Unknown, Check("0.7.5", breakDownload: true)); }
    }
}
