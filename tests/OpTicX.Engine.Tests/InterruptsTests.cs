using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class InterruptsTests : IDisposable
    {
        const string Enum = @"HKLM\SYSTEM\CurrentControlSet\Enum\", Gpu = "{4d36e968-e325-11ce-bfc1-08002be10318}", Usb = "{36fc9e60-c465-11cf-8056-444553540000}", Disk = "{4d36e97b-e325-11ce-bfc1-08002be10318}";
        const string Msi = @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties", Aff = @"\Device Parameters\Interrupt Management\Affinity Policy";
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-irq-" + Guid.NewGuid().ToString("N"));
        readonly FakeRegistry _reg = new FakeRegistry();
        readonly Dictionary<string, InterruptUse> _live = new Dictionary<string, InterruptUse>();
        readonly TweakEngine _engine;
        public InterruptsTests() { _engine = new TweakEngine(new BackupStore(Path.Combine(_dir, "m"), Path.Combine(_dir, "u")), t => Factory().Create(t), _ => true, _ => { }, () => false); }
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        IReadOnlyList<CpuCore> _cores = Hybrid();
        ChangeFactory Factory() => new ChangeFactory(_reg, null, null, cores: () => _cores);

        string Add(string id, string guid, uint support, params uint[] irqs)
        {
            var path = @"PCI\" + id + @"\1";
            _reg.SetValue(Enum + path, "ClassGUID", guid, RegistryValueKind.String);
            _reg.SetValue(Enum + path, "DeviceDesc", "@x.inf,%k%;Device " + id, RegistryValueKind.String);
            if (irqs.Length > 0) _live[path] = new InterruptUse { Support = support, Irqs = irqs.ToList() };
            return path;
        }
        IReadOnlyList<InterruptDevice> List() => Interrupts.List(_reg, id => _live.TryGetValue(id, out var u) ? u : null);
        InterruptDevice One(string id) => List().Single(d => d.Instance == id);

        // ---- cores

        static byte[] Core(ulong mask, byte efficiency, ushort group = 0)
        {
            var b = new byte[48];
            b[4] = 48; b[9] = efficiency; b[30] = 1;
            BitConverter.GetBytes(mask).CopyTo(b, 32); BitConverter.GetBytes(group).CopyTo(b, 40);
            return b;
        }
        // 2 fast cores with two threads each and 2 slow ones, listed slow first.
        static IReadOnlyList<CpuCore> Hybrid() => CpuTopology.Parse(new[] { Core(0x10, 0), Core(0x3, 1), Core(0xC, 1), Core(0x20, 0), Core(0x1, 1, group: 1) }.SelectMany(x => x).ToArray(), 8);

        [Fact] public void Cores_KnowTheirThreads_AndTheBestIsNeverTheSiblingOfZero()
        {
            var c = Hybrid();
            Assert.Equal(new[] { 0, 2, 4, 5 }, c.Select(x => x.First)); Assert.Equal(new[] { 2, 2, 1, 1 }, c.Select(x => x.Threads));
            Assert.Equal(2, CpuTopology.Best(c).First);
            Assert.Equal(1, CpuTopology.Best(CpuTopology.Parse(Core(1, 0).Concat(Core(2, 0)).ToArray(), 8)).First);
            Assert.Null(CpuTopology.Best(CpuTopology.Parse(Core(3, 0), 8)));
        }

        [Theory] [InlineData(1, "02")] [InlineData(2, "04")] [InlineData(8, "0001")] [InlineData(15, "0080")]
        public void Mask_IsLittleEndian_AndReadsBack(int processor, string hex)
        { Assert.Equal(hex, CpuTopology.Mask(processor)); Assert.Equal(processor, CpuTopology.Processor(hex)); Assert.Equal(processor, CpuTopology.Processor(hex + "0000")); }

        [Fact] public void Mask_OfSeveral_IsNotOneProcessor() { Assert.Null(CpuTopology.Processor("06")); Assert.Null(CpuTopology.Processor("")); Assert.Null(CpuTopology.Processor(Values.Absent)); }

        // Reads this PC; changes nothing.
        [Fact] public void Cores_OfThisPc_AddUp() => Assert.Equal(Math.Min(64, Environment.ProcessorCount), CpuTopology.Read().Sum(c => c.Threads));

        // ---- devices

        [Fact] public void List_TellsTheModeAndWhatCanBeChanged()
        {
            var gpu = Add("G", Gpu, 3, 4294967273); var usb = Add("U", Usb, 3, 17); var old = Add("O", Usb, 1, 16); var disk = Add("D", Disk, 7, 4294967289, 4294967288);
            Add("X", "{other}", 3, 5); Add("GONE", Gpu, 3);
            Assert.Equal(new[] { gpu, old, usb, disk }, List().Select(d => d.Instance));
            Assert.Equal("Device G", One(gpu).Name);
            Assert.True(One(gpu).UsesMsi); Assert.False(One(gpu).CanTurnOn);
            Assert.True(One(usb).CanTurnOn); Assert.False(One(old).CanTurnOn);
            Assert.True(One(usb).CanMove); Assert.False(One(disk).CanMove);
            _reg.SetValue(Enum + usb + Aff, "DevicePolicy", 5, RegistryValueKind.DWord); // the driver's own choice
            Assert.False(One(usb).CanMove);
        }

        [Fact] public void Names_AreFilledIn() => Assert.Equal("Intel(R) USB 3.20 eXtensible Host Controller - 1.20 (Microsoft)",
            Interrupts.NameOf("@usbxhci.inf,%PCI\\CC_0C0330.DeviceDesc%;%1 USB %2 eXtensible Host Controller - %3 (Microsoft);(Intel(R),3.20,1.20)"));

        [Fact] public void Msi_TurnsOn_AndUndoPutsBackTheDriversValue()
        {
            var id = Add("U", Usb, 3, 17);
            _reg.SetValue(Enum + id + Msi, "MSISupported", 0, RegistryValueKind.DWord);
            Interrupts.TurnOnMsi(_engine, id, _reg);
            Assert.Equal(1, _reg.GetValue(Enum + id + Msi, "MSISupported")); Assert.True(One(id).WaitsForRestart); Assert.False(One(id).CanTurnOn);
            foreach (var k in Interrupts.SavedKeys(_engine)) Interrupts.Undo(_engine, k, _reg);
            Assert.Equal(0, _reg.GetValue(Enum + id + Msi, "MSISupported")); Assert.Empty(Interrupts.SavedKeys(_engine));
        }

        [Fact] public void Move_SharesItsOriginalWithTheUsbOption()
        {
            var id = Add("U", Usb, 3, 4294967275); _reg.SetValue(Enum + id, "Service", "USBXHCI", RegistryValueKind.String);
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); while (!File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            var usb = CatalogLoader.LoadFromDirectory(Path.Combine(dir.FullName, "catalog")).Tweaks.Single(t => t.Id == "xhci-msi-affinity");
            _engine.Apply(usb);
            Assert.Equal(new byte[] { 4 }, _reg.GetValue(Enum + id + Aff, "AssignmentSetOverride")); // core 1 = processor 2, not 0's sibling
            Interrupts.Move(_engine, id, 4, _reg);
            Assert.Equal(new byte[] { 16 }, _reg.GetValue(Enum + id + Aff, "AssignmentSetOverride")); Assert.Equal("4", One(id).Policy);
            Interrupts.Move(_engine, id, null, _reg);
            Assert.Null(_reg.GetValue(Enum + id + Aff, "AssignmentSetOverride")); Assert.Null(_reg.GetValue(Enum + id + Aff, "DevicePolicy"));
            Assert.False(_engine.HasOriginals(usb));
            _cores = CpuTopology.Parse(Core(3, 0), 8); // one core: nowhere to move
            Assert.Equal(TweakState.NotCompatible, _engine.Detect(usb));
        }

        [Theory] [InlineData(@"device:USB\A\1\Device Parameters\Interrupt Management\Affinity Policy\DevicePolicy")] [InlineData(@"device:PCI\A\1\Device Parameters\Other")]
        public void Undo_RefusesOtherKeys(string key) => Assert.Throws<ArgumentException>(() => Interrupts.Undo(_engine, key, _reg));
    }
}
