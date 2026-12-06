using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using OpTicX.Engine.Update;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class UpdateSignatureTests : IDisposable
    {
        static readonly (string PrivateXml, string PublicXml) Primary = UpdateSignature.NewKey();
        static readonly (string PrivateXml, string PublicXml) Spare = UpdateSignature.NewKey();
        static readonly (string PrivateXml, string PublicXml) Other = UpdateSignature.NewKey();
        static readonly string[] Keys = { Primary.PublicXml, Spare.PublicXml };
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-upd-" + Guid.NewGuid().ToString("N"));
        public UpdateSignatureTests() => Directory.CreateDirectory(_dir);
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static readonly byte[] Data = Encoding.UTF8.GetBytes("{\"version\":\"0.2.0\"}");

        [Fact] public void Valid_Verifies() => Assert.True(UpdateSignature.Verify(Data, UpdateSignature.Sign(Data, Primary.PrivateXml), Keys));
        [Fact] public void SpareKey_Verifies() => Assert.True(UpdateSignature.Verify(Data, UpdateSignature.Sign(Data, Spare.PrivateXml), Keys));
        [Fact] public void OtherKey_Fails() => Assert.False(UpdateSignature.Verify(Data, UpdateSignature.Sign(Data, Other.PrivateXml), Keys));
        [Fact] public void ChangedData_Fails()
        {
            var sig = UpdateSignature.Sign(Data, Primary.PrivateXml);
            var d = (byte[])Data.Clone(); d[3] ^= 1;
            Assert.False(UpdateSignature.Verify(d, sig, Keys));
        }
        [Fact] public void ChangedSignature_Fails()
        {
            var raw = Convert.FromBase64String(UpdateSignature.Sign(Data, Primary.PrivateXml)); raw[10] ^= 1;
            Assert.False(UpdateSignature.Verify(Data, Convert.ToBase64String(raw), Keys));
        }
        [Fact] public void Garbage_Fails() => Assert.False(UpdateSignature.Verify(Data, "not base64!", Keys));
        [Fact] public void NoKeys_Fails() => Assert.False(UpdateSignature.Verify(Data, UpdateSignature.Sign(Data, Primary.PrivateXml), new string[0]));

        [Fact] public void KeysXml_RoundTrips()
        {
            var parsed = UpdateSignature.ParseKeys(UpdateSignature.KeysXml(Keys));
            Assert.Equal(2, parsed.Count);
            Assert.True(UpdateSignature.Verify(Data, UpdateSignature.Sign(Data, Spare.PrivateXml), parsed));
        }

        [Fact] public void Manifest_RoundTrips()
        {
            var m = new UpdateManifest { Version = "0.2.0", Zip = "OpTicX-0.2.0.zip", Sha256 = "ab", Notes = new Dictionary<string, string> { ["es"] = "hola", ["en"] = "hi" } };
            var back = UpdateManifest.Parse(m.ToJson());
            Assert.Equal("0.2.0", back.Version); Assert.Equal("OpTicX-0.2.0.zip", back.Zip); Assert.Equal("hi", back.Notes["en"]);
            Assert.StartsWith("{\"version\":", Encoding.UTF8.GetString(m.ToJson()));
        }
        [Fact] public void Manifest_Garbage_Throws() => Assert.Throws<InvalidDataException>(() => UpdateManifest.Parse(Encoding.UTF8.GetBytes("nope")));

        string Zip(params string[] names)
        {
            var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".zip");
            using (var z = ZipFile.Open(path, ZipArchiveMode.Create))
                foreach (var n in names) using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write("x");
            return path;
        }

        [Fact] public void Extract_Good()
        {
            var dest = Path.Combine(_dir, "out");
            SafeZip.Extract(Zip("OpTicXoptimizer.exe", "catalog/a.yml"), dest);
            Assert.True(File.Exists(Path.Combine(dest, "catalog", "a.yml")));
        }

        [Theory, InlineData("../evil.txt"), InlineData("a/../../evil.txt"), InlineData(@"C:\evil.txt"), InlineData(@"\evil.txt")]
        public void Extract_RejectsUnsafe(string bad)
        {
            var dest = Path.Combine(_dir, "out");
            Assert.Throws<InvalidDataException>(() => SafeZip.Extract(Zip("ok.txt", bad), dest));
            Assert.False(File.Exists(Path.Combine(dest, "ok.txt")));
            Assert.False(File.Exists(Path.Combine(_dir, "evil.txt")));
        }

        [Fact] public void Sha256_IsLowerHex()
        {
            var f = Path.Combine(_dir, "f"); File.WriteAllText(f, "abc");
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", SafeZip.Sha256(f));
        }
    }
}
