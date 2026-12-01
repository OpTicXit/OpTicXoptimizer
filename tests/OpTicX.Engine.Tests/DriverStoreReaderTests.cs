using System;
using Microsoft.Win32;
using OpTicX.Engine.Drivers;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DriverStoreReaderTests
    {
        // Muestra real (Intel AlderLakePCH-PSystem.inf, oem1.inf)
        const string Hex = "00FF0900000000007DE9364D25E3CE11BFC108002BE1031800807BB1D20F9C010700240001000A000000000000000000";
        const string Pk = @"HKLM\SYSTEM\DriverDatabase\DriverPackages\";
        const string Cl = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\";
        const string Gpu = "{4d36e968-e325-11ce-bfc1-08002be10318}";

        static byte[] FromHex(string h)
        {
            var b = new byte[h.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16);
            return b;
        }
        static void Set(FakeRegistry r, string path, string name, object v) { r.Values[FakeRegistry.K(path, name)] = v; }

        [Fact] public void VersionBlob_parses_real_sample()
        {
            Assert.True(DriverVersionBlob.TryParse(FromHex(Hex), out var cls, out var date, out var ver));
            Assert.Equal(new Guid("4d36e97d-e325-11ce-bfc1-08002be10318"), cls);
            Assert.Equal(new Version(10, 1, 36, 7), ver);
            Assert.Equal(new DateTime(1968, 7, 18), date.Value.Date);
        }

        [Fact] public void VersionBlob_rejects_short_or_null()
        {
            Assert.False(DriverVersionBlob.TryParse(null, out _, out _, out _));
            Assert.False(DriverVersionBlob.TryParse(new byte[39], out _, out _, out _));
        }

        [Fact] public void VersionBlob_zero_filetime_gives_null_date()
        {
            Assert.True(DriverVersionBlob.TryParse(new byte[40], out _, out var date, out _));
            Assert.Null(date);
        }

        [Fact] public void ReadPackages_reads_third_party_and_inbox()
        {
            var r = new FakeRegistry();
            var p = Pk + "alderlakepch-psystem.inf_amd64_c27b";
            Set(r, p, "", "oem1.inf");
            Set(r, p, "InfName", "AlderLakePCH-PSystem.inf");
            Set(r, p, "Provider", "INTEL");
            Set(r, p, "Version", FromHex(Hex));
            Set(r, Pk + "display.inf_amd64_aaaa", "InfName", "display.inf");
            var list = new DriverStoreReader(r).ReadPackages();
            Assert.Equal(2, list.Count);
            var oem = list[0].Id.StartsWith("alderlake") ? list[0] : list[1];
            var inbox = list[0] == oem ? list[1] : list[0];
            Assert.Equal("oem1.inf", oem.PublishedName);
            Assert.True(oem.IsThirdParty);
            Assert.Equal("AlderLakePCH-PSystem.inf", oem.OriginalInf);
            Assert.Equal("INTEL", oem.Provider);
            Assert.Equal(new Version(10, 1, 36, 7), oem.Version);
            Assert.Equal(new Guid("4d36e97d-e325-11ce-bfc1-08002be10318"), oem.ClassGuid);
            Assert.False(inbox.IsThirdParty);
        }

        [Fact] public void ReadPackages_bad_blob_gives_null_version()
        {
            var r = new FakeRegistry();
            var p = Pk + "x.inf_amd64_1";
            Set(r, p, "InfName", "x.inf");
            Set(r, p, "Version", new byte[3]);
            var d = new DriverStoreReader(r).ReadPackages()[0];
            Assert.Null(d.Version);
            Assert.Null(d.Date);
            Assert.Equal(Guid.Empty, d.ClassGuid);
        }

        [Fact] public void ReadPackages_ignores_default_that_is_not_oem()
        {
            var r = new FakeRegistry();
            var p = Pk + "x.inf_amd64_1";
            Set(r, p, "", @"..\evil.inf");
            Set(r, p, "InfName", "x.inf");
            Assert.Null(new DriverStoreReader(r).ReadPackages()[0].PublishedName);
        }

        [Theory]
        [InlineData("oem123456.inf")]
        [InlineData("oem1.inf\n")]
        [InlineData("oem١.inf")]
        public void ReadPackages_rejects_malformed_oem_names(string def)
        {
            var r = new FakeRegistry();
            var p = Pk + "x.inf_amd64_1";
            Set(r, p, "", def);
            Set(r, p, "InfName", "x.inf");
            Assert.Null(new DriverStoreReader(r).ReadPackages()[0].PublishedName);
        }

        [Fact] public void ReadPackages_accepts_uppercase_oem()
        {
            var r = new FakeRegistry();
            var p = Pk + "x.inf_amd64_1";
            Set(r, p, "", "OEM12.INF");
            Assert.Equal("OEM12.INF", new DriverStoreReader(r).ReadPackages()[0].PublishedName);
        }

        [Fact] public void ReadDevices_reads_numbered_subkeys_only()
        {
            var r = new FakeRegistry();
            var k = Cl + Gpu + @"\0000";
            Set(r, k, "DriverDesc", "NVIDIA GeForce RTX 3050 Laptop GPU");
            Set(r, k, "ProviderName", "NVIDIA");
            Set(r, k, "DriverVersion", "32.0.16.1714");
            Set(r, k, "DriverDate", "9-17-2026");
            Set(r, k, "InfPath", "oem91.inf");
            Set(r, Cl + Gpu + @"\Properties", "InfPath", "oem1.inf");
            Set(r, Cl + Gpu + @"\0001", "DriverDesc", "sin inf");
            var list = new DriverStoreReader(r).ReadDevices();
            var d = Assert.Single(list);
            Assert.Equal(new DateTime(2026, 9, 17), d.Date);
            Assert.Equal("oem91.inf", d.InfPath);
            Assert.Equal(k, d.Key);
            Assert.Equal(new Guid(Gpu), d.ClassGuid);
            Assert.Equal("NVIDIA", d.Provider);
            Assert.Equal("32.0.16.1714", d.Version);
        }

        [Fact] public void ReadDevices_skips_denied_keys()
        {
            var r = new FakeRegistry();
            var g2 = "{4d36e97d-e325-11ce-bfc1-08002be10318}";
            Set(r, Cl + Gpu + @"\0000", "InfPath", "oem91.inf");
            Set(r, Cl + Gpu + @"\Properties", "x", "y");
            Set(r, Cl + g2 + @"\0000", "InfPath", "oem1.inf");
            r.Denied.Add(Cl + Gpu + @"\Properties");
            r.Denied.Add(Cl + g2);
            Assert.Single(new DriverStoreReader(r).ReadDevices());
        }

        [Fact] public void ReadClassNames_prefers_default_then_class()
        {
            var r = new FakeRegistry();
            Set(r, Cl + Gpu, "", "Display adapters");
            Set(r, Cl + Gpu, "Class", "Display");
            var g2 = "{4d36e97d-e325-11ce-bfc1-08002be10318}";
            Set(r, Cl + g2, "Class", "System");
            var n = new DriverStoreReader(r).ReadClassNames();
            Assert.Equal("Display adapters", n[new Guid(Gpu)]);
            Assert.Equal("System", n[new Guid(g2)]);
        }
    }
}
