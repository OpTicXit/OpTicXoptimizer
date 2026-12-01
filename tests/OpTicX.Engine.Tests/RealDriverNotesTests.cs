using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Drivers;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class RealDriverNotesTests
    {
        static DriverNotes Notes()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return DriverNotes.Load(Path.Combine(dir.FullName, "catalog-notes", "driver-notes.yml"));
        }

        static DriverNotesData Load() => Notes().Data;

        // Checked against Microsoft's "System-Defined Device Setup Classes Available to Vendors" (USB: "...Reserved for System Use";
        // Firmware: the UEFI firmware update INF docs).
        static readonly string[] Classes =
        {
            "4d36e968-e325-11ce-bfc1-08002be10318", // Display
            "4d36e96c-e325-11ce-bfc1-08002be10318", // Media
            "4d36e972-e325-11ce-bfc1-08002be10318", // Net
            "e0cbf06c-cd8b-4647-bb8a-263b43f0f974", // Bluetooth
            "4d36e97d-e325-11ce-bfc1-08002be10318", // System
            "4d36e96a-e325-11ce-bfc1-08002be10318", // HDC
            "4d36e97b-e325-11ce-bfc1-08002be10318", // SCSIAdapter
            "36fc9e60-c465-11cf-8056-444553540000", // USB
            "4d36e96f-e325-11ce-bfc1-08002be10318", // Mouse
            "4d36e96b-e325-11ce-bfc1-08002be10318", // Keyboard
            "745a17a0-74d3-11d0-b6fe-00a0c90f57da", // HIDClass
            "ca3e7ab9-b4c3-4ae6-8251-579ef933890f", // Camera
            "6bdd1fc6-810f-11d0-bec7-08002be2092f", // Image
            "53d29ef7-377c-4d14-864b-eb3a85769359", // Biometric
            "72631e54-78a4-11d0-bcf7-00aa00b7b32a", // Battery
            "4d36e96e-e325-11ce-bfc1-08002be10318", // Monitor
            "4d36e979-e325-11ce-bfc1-08002be10318", // Printer
            "4d36e978-e325-11ce-bfc1-08002be10318", // Ports
            "5175d334-c371-4806-b3ba-71fd53c9258d", // Sensor
            "f2e7dd72-6468-4e36-b6f1-6488f42c1b52", // Firmware
            "e2f84ce7-8efa-411c-aa69-97454ca4cb57", // Extension
            "5c4c3332-344d-483c-8739-259e934c9cc8", // SoftwareComponent
            "50127dc3-0f36-415e-a6cc-4cb3be910b65", // Processor
        };

        static IEnumerable<string> ClassKeys => Classes.Select(g => "{" + g + "}").Concat(new[] { DriverTypeKey.Wifi });

        static readonly Dictionary<string, string[]> Vendors = new Dictionary<string, string[]>
        {
            ["amd"] = new[] { "AMD", "Advanced Micro Devices", "ATI Technologies" }, ["intel"] = new[] { "Intel" },
            ["nvidia"] = new[] { "NVIDIA" }, ["realtek"] = new[] { "Realtek" }, ["mediatek"] = new[] { "MediaTek" },
            ["qualcomm"] = new[] { "Qualcomm", "Atheros", "Killer", "Rivet Networks" }, ["broadcom"] = new[] { "Broadcom" },
            ["marvell"] = new[] { "Marvell", "Aquantia" }, ["synaptics"] = new[] { "Synaptics" }, ["elan"] = new[] { "ELAN", "ELANTECH" },
            ["conexant"] = new[] { "Conexant" }, ["cirrus-logic"] = new[] { "Cirrus Logic" }, ["via"] = new[] { "VIA" },
            ["asmedia"] = new[] { "ASMedia" }, ["logitech"] = new[] { "Logitech" }, ["razer"] = new[] { "Razer" },
            ["corsair"] = new[] { "Corsair" }, ["steelseries"] = new[] { "SteelSeries" }, ["hp"] = new[] { "HP", "Hewlett-Packard" },
            ["dell"] = new[] { "Dell" }, ["lenovo"] = new[] { "Lenovo" }, ["asus"] = new[] { "ASUS", "ASUSTeK" },
            ["msi"] = new[] { "MSI", "Micro-Star" }, ["gigabyte"] = new[] { "Gigabyte" }, ["acer"] = new[] { "Acer" },
            ["samsung"] = new[] { "Samsung" }, ["western-digital"] = new[] { "Western Digital", "SanDisk" },
            ["micron"] = new[] { "Micron", "Crucial" }, ["kingston"] = new[] { "Kingston" }, ["microsoft"] = new[] { "Microsoft" },
        };

        const string Display = "{4d36e968-e325-11ce-bfc1-08002be10318}", Media = "{4d36e96c-e325-11ce-bfc1-08002be10318}",
            Net = "{4d36e972-e325-11ce-bfc1-08002be10318}", SystemClass = "{4d36e97d-e325-11ce-bfc1-08002be10318}";

        static readonly string[] VendorClasses =
        {
            "amd|" + Display, "nvidia|" + Display, "intel|" + Display,
            "intel|wifi", "realtek|wifi", "mediatek|wifi", "qualcomm|wifi", "broadcom|wifi",
            "realtek|" + Net, "intel|" + Net, "qualcomm|" + Net,
            "realtek|" + Media, "conexant|" + Media, "cirrus-logic|" + Media,
            "amd|" + SystemClass, "intel|" + SystemClass,
        };

        static IEnumerable<(string Where, DriverNote Note)> AllNotes(DriverNotesData d) =>
            d.Classes.Select(kv => ("classes." + kv.Key, kv.Value))
                .Concat(d.Vendors.Select(kv => ("vendors." + kv.Key, kv.Value.Note)))
                .Concat(d.VendorClasses.Select(kv => ("vendor-classes." + kv.Key, kv.Value)))
                .Concat(new[] { ("generic", d.Generic) });

        static void Text(LocalizedText t, string where)
        {
            Assert.True(t != null && !string.IsNullOrWhiteSpace(t.Es) && !string.IsNullOrWhiteSpace(t.En), where + " missing es/en");
        }

        [Fact]
        public void File_loads_and_has_generic()
        {
            var d = Load();
            Assert.NotNull(d.Generic);
            Assert.NotSame(DriverNotes.BuiltInGeneric, d.Generic);
            Assert.Equal("Otro dispositivo", d.Generic.Name?.Es);
        }

        [Fact]
        public void Every_required_class_is_present()
        {
            var d = Load();
            Assert.Equal(24, ClassKeys.Count());
            foreach (var k in ClassKeys) Assert.True(d.Classes.ContainsKey(k), "no class " + k);
            Assert.Equal(24, d.Classes.Count);
        }

        [Fact]
        public void Every_required_vendor_is_present_with_aliases()
        {
            var d = Load();
            Assert.Equal(30, d.Vendors.Count);
            foreach (var kv in Vendors)
            {
                Assert.True(d.Vendors.ContainsKey(kv.Key), "no vendor " + kv.Key);
                foreach (var a in kv.Value) Assert.Contains(a, d.Vendors[kv.Key].Aliases);
            }
            var notes = Notes();
            Assert.Equal("amd", notes.VendorOf("Advanced Micro Devices, Inc."));
            Assert.Equal("qualcomm", notes.VendorOf("Rivet Networks"));
            Assert.Equal("micron", notes.VendorOf("Crucial"));
        }

        [Fact]
        public void Every_required_vendor_class_is_present()
        {
            var d = Load();
            Assert.Equal(16, d.VendorClasses.Count);
            foreach (var k in VendorClasses) Assert.True(d.VendorClasses.ContainsKey(k), "no vendor-class " + k);
        }

        [Fact]
        public void Every_note_is_complete_in_both_languages()
        {
            var d = Load();
            foreach (var (where, n) in AllNotes(d))
            {
                Assert.True(n != null, where + " is empty");
                Text(n.Summary, where + ".summary");
                foreach (var (side, s) in new[] { ("gaming", n.Gaming), ("laptop", n.Laptop), ("old-pc", n.OldPc) })
                {
                    Assert.True(s != null, where + "." + side + " missing");
                    Text(s.Pros, where + "." + side + ".pros");
                    Text(s.Cons, where + "." + side + ".cons");
                }
                if (!where.StartsWith("vendor-classes.")) Text(n.Name, where + ".name");
            }
        }

        [Fact]
        public void Every_class_key_is_guid_or_wifi_and_vendor_class_refers_to_known_vendor()
        {
            var d = Load();
            var guid = new Regex(@"\A\{[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\}\z", RegexOptions.CultureInvariant);
            bool IsType(string k) => k == DriverTypeKey.Wifi || guid.IsMatch(k);
            foreach (var k in d.Classes.Keys) Assert.True(IsType(k), "bad class key " + k);
            foreach (var k in d.VendorClasses.Keys)
            {
                var parts = k.Split('|');
                Assert.True(parts.Length == 2 && d.Vendors.ContainsKey(parts[0]) && d.Classes.ContainsKey(parts[1]), "bad vendor-class key " + k);
            }
        }
    }
}
