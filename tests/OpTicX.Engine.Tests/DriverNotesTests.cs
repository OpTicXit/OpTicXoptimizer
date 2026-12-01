using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Drivers;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DriverNotesTests
    {
        const string Display = "{4d36e968-e325-11ce-bfc1-08002be10318}";
        const string Net = "{4d36e972-e325-11ce-bfc1-08002be10318}";

        static DriverNote N(string id) { return new DriverNote { Name = new LocalizedText { Es = id, En = id } }; }

        static DriverNotesData Data()
        {
            return new DriverNotesData
            {
                Vendors = new Dictionary<string, DriverVendor>
                {
                    ["amd"] = new DriverVendor { Aliases = new List<string> { "AMD", "Advanced Micro Devices" }, Note = N("vendor") },
                },
                Classes = new Dictionary<string, DriverNote> { [Display] = N("class") },
                VendorClasses = new Dictionary<string, DriverNote> { ["amd|" + Display] = N("vendorclass") },
                Generic = N("generic"),
            };
        }

        [Fact]
        public void Find_prefers_vendor_class_then_class_then_vendor_then_generic()
        {
            var d = Data();
            var m = DriverNotes.From(d).Find("AMD", Display);
            Assert.Equal(DriverNoteLevel.VendorClass, m.Level); Assert.Equal("vendorclass", m.Note.Name.Es);

            d.VendorClasses.Clear();
            m = DriverNotes.From(d).Find("AMD", Display);
            Assert.Equal(DriverNoteLevel.Class, m.Level); Assert.Equal("class", m.Note.Name.Es);

            d.Classes.Clear();
            m = DriverNotes.From(d).Find("AMD", Display);
            Assert.Equal(DriverNoteLevel.Vendor, m.Level); Assert.Equal("vendor", m.Note.Name.Es);

            d.Vendors["amd"].Note = null;
            m = DriverNotes.From(d).Find("AMD", Display);
            Assert.Equal(DriverNoteLevel.Generic, m.Level); Assert.Equal("generic", m.Note.Name.Es);

            d.Generic = null;
            m = DriverNotes.From(d).Find("AMD", Display);
            Assert.Equal(DriverNoteLevel.Generic, m.Level); Assert.Same(DriverNotes.BuiltInGeneric, m.Note);
        }

        [Fact]
        public void Find_class_keys_ignore_case()
        {
            var m = DriverNotes.From(Data()).Find("AMD", Display.ToUpperInvariant());
            Assert.Equal(DriverNoteLevel.VendorClass, m.Level);
        }

        [Fact]
        public void VendorOf_matches_whole_words_only()
        {
            var n = DriverNotes.From(Data());
            Assert.Equal("amd", n.VendorOf("Advanced Micro Devices, Inc."));
            Assert.Equal("amd", n.VendorOf("AMD"));
            Assert.Equal("amd", n.VendorOf("amd"));
            Assert.Null(n.VendorOf("Samdisk"));
            Assert.Null(n.VendorOf(null));
        }

        [Fact]
        public void Unknown_vendor_uses_class_note()
        {
            var m = DriverNotes.From(Data()).Find("Contoso", Display);
            Assert.Equal(DriverNoteLevel.Class, m.Level);
            m = DriverNotes.From(Data()).Find(null, Display);
            Assert.Equal(DriverNoteLevel.Class, m.Level);
        }

        [Fact]
        public void VendorNote_returns_brand_note_or_null()
        {
            var n = DriverNotes.From(Data());
            Assert.Equal("vendor", n.VendorNote("Advanced Micro Devices, Inc.").Name.Es);
            Assert.Null(n.VendorNote("Contoso"));
            Assert.Null(n.VendorNote(null));
        }

        [Fact]
        public void ClassNote_returns_class_or_null()
        {
            var n = DriverNotes.From(Data());
            Assert.Equal("class", n.ClassNote(Display).Name.Es);
            Assert.Null(n.ClassNote(Net));
        }

        [Fact]
        public void Missing_file_gives_builtin_generic()
        {
            var n = DriverNotes.Load(Path.Combine(Path.GetTempPath(), "no-existe-" + Guid.NewGuid() + ".yml"));
            var m = n.Find("x", Display);
            Assert.Equal(DriverNoteLevel.Generic, m.Level);
            Assert.Same(DriverNotes.BuiltInGeneric, m.Note);
            Assert.Equal("Otro dispositivo", m.Note.Name.Es);
            Assert.Equal("No notes for this case.", m.Note.Gaming.Pros.En);
        }

        [Fact]
        public void Invalid_yaml_gives_builtin_generic()
        {
            var f = Path.GetTempFileName();
            try
            {
                File.WriteAllText(f, "a: [unclosed\n  - : :");
                Assert.Same(DriverNotes.BuiltInGeneric, DriverNotes.Load(f).Find("x", Display).Note);
            }
            finally { File.Delete(f); }
        }

        [Fact]
        public void TypeKey_detects_wifi_by_name_or_inf()
        {
            var net = new Guid("4d36e972-e325-11ce-bfc1-08002be10318");
            var display = new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
            Assert.Equal(DriverTypeKey.Wifi, DriverTypeKey.For(net, "Intel(R) Wi-Fi 6 AX201 160MHz"));
            Assert.Equal(DriverTypeKey.Wifi, DriverTypeKey.For(net, "netwtw10.inf"));
            Assert.Equal(Net, DriverTypeKey.For(net, "Realtek PCIe GbE Family Controller"));
            Assert.Equal(Display, DriverTypeKey.For(display, "Wireless Display"));
        }

        [Fact]
        public void Load_reads_hyphenated_yaml()
        {
            var f = Path.GetTempFileName();
            try
            {
                File.WriteAllText(f, @"vendors:
  amd:
    aliases: [AMD]
    note:
      name: {es: Vendor, en: Vendor}
vendor-classes:
  'amd|{4D36E968-E325-11CE-BFC1-08002BE10318}':
    name: {es: Combo, en: Combo}
    old-pc:
      pros: {es: Ventaja, en: Pro}
      cons: {es: Riesgo, en: Con}
generic:
  name: {es: G, en: G}
");
                var m = DriverNotes.Load(f).Find("AMD Inc", Display);
                Assert.Equal(DriverNoteLevel.VendorClass, m.Level);
                Assert.Equal("Pro", m.Note.OldPc.Pros.En);
                Assert.Equal("Riesgo", m.Note.OldPc.Cons.Es);
            }
            finally { File.Delete(f); }
        }
    }
}
