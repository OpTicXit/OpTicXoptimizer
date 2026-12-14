using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
    // A PC in memory: a device that restarts with the filter and no working driver is dead, as in Windows.
    public class UsbPc : IUsbPorts, ICommandRunner, IDisposable
    {
        public const string Enum = @"HKLM\SYSTEM\CurrentControlSet\Enum\", Class = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\", Svc = @"HKLM\SYSTEM\CurrentControlSet\Services\hidusbf";
        public readonly string Dir = Path.Combine(Path.GetTempPath(), "opticx-usb-" + Guid.NewGuid().ToString("N"));
        public readonly FakeRegistry Reg = new FakeRegistry();
        public readonly List<RateDevice> Devices = new List<RateDevice>();
        public readonly HashSet<string> Dead = new HashSet<string>(), Picky = new HashSet<string>(), Unplugged = new HashSet<string>();
        public readonly List<string> Log = new List<string>();
        public int StartCode; public string FailBuild; public bool Integrity, Loaded;
        public readonly TweakEngine Engine;
        public readonly UsbRates Rates;
        public string DriverFile => Path.Combine(Dir, "hidusbf.sys");

        public UsbPc()
        {
            Directory.CreateDirectory(Dir);
            Engine = new TweakEngine(new BackupStore(Path.Combine(Dir, "m"), Path.Combine(Dir, "u")), _ => new List<IChange>(), _ => true, _ => { }, () => false);
            Rates = new UsbRates(Reg, this, this, DriverFile, Path.Combine(Dir, "store"), Inspect, () => Integrity, d => Directory.CreateDirectory(d));
        }
        public void Dispose() => Directory.Delete(Dir, true);
        static RateBuild? Inspect(string f) => System.Enum.TryParse(File.ReadAllText(f), out RateBuild b) ? b : (RateBuild?)null;

        public string Zip(params string[] builds)
        {
            var file = Path.Combine(Dir, Guid.NewGuid().ToString("N") + ".zip");
            using (var z = ZipFile.Open(file, ZipArchiveMode.Create))
                foreach (var b in builds) using (var w = new StreamWriter(z.CreateEntry("DRIVER/" + b + "/hidusbf.sys").Open())) w.Write(b);
            return file;
        }
        public void ImportAll() => Rates.Import(Zip("NoPatch", "K1", "K4", "K8"));

        public RateDevice Add(string id, int speed, int interval, bool xhci = true, string kind = "mouse")
        {
            var d = new RateDevice { Instance = @"USB\" + id + @"\1", Name = id, Kind = kind, Speed = speed, Interval = interval, Xhci = xhci };
            Devices.Add(d);
            Reg.SetValue(Enum + d.Instance, "ClassGUID", "{usb}", RegistryValueKind.String);
            Reg.SetValue(Enum + d.Instance, "Driver", @"{usb}\" + id, RegistryValueKind.String);
            return d;
        }
        public string[] Filters(RateDevice d) => Reg.GetValue(Enum + d.Instance, "LowerFilters") as string[] ?? new string[0];
        public object Interval(RateDevice d) => Reg.GetValue(Class + @"{usb}\" + d.Name, "bInterval");

        public IReadOnlyList<RateDevice> List() => Devices.Where(d => !Unplugged.Contains(d.Instance)).ToList();
        public void SetLowerFilters(string id, string[] f) { if (f.Length == 0) Reg.DeleteValue(Enum + id, "LowerFilters"); else Reg.SetValue(Enum + id, "LowerFilters", f, RegistryValueKind.MultiString); }
        public RestartResult Restart(string id)
        {
            if (Unplugged.Contains(id)) return RestartResult.NotConnected;
            var d = Devices.Single(x => x.Instance == id);
            var filtered = Filters(d).Contains("hidusbf");
            Log.Add("restart " + d.Name + (filtered ? " +" : " -"));
            var bad = filtered && (!Loaded || Picky.Contains(id));
            if (bad) Dead.Add(id); else Dead.Remove(id);
            return bad ? RestartResult.Failed : RestartResult.Started;
        }
        public CommandResult Run(string exe, string args)
        {
            Assert.Equal("sc.exe", exe);
            var verb = args.Split(' ')[0]; var code = 0;
            if (verb == "create") { if (Reg.GetValue(Svc, "ImagePath") != null) code = 1073; else Reg.SetValue(Svc, "ImagePath", "x", RegistryValueKind.ExpandString); }
            if (verb == "start") { code = FailBuild != null && File.ReadAllText(DriverFile) == FailBuild ? 193 : StartCode; Loaded = code == 0; }
            if (verb == "stop") { Assert.DoesNotContain(Devices, d => Filters(d).Contains("hidusbf") && !Unplugged.Contains(d.Instance)); Loaded = false; }
            if (verb == "delete") { if (Reg.GetValue(Svc, "ImagePath") == null) code = 1060; Reg.DeleteValue(Svc, "ImagePath"); }
            return new CommandResult { ExitCode = code, Output = "" };
        }
        public void AllAlive() { Assert.Empty(Dead); foreach (var d in Devices) if (Filters(d).Contains("hidusbf")) Assert.NotNull(Rates.Installed()); }
    }

    public class UsbRatesTests : IDisposable
    {
        readonly UsbPc _pc = new UsbPc();
        UsbRates Rates => _pc.Rates;
        public void Dispose() { _pc.AllAlive(); _pc.Dispose(); }
        string Fails(Action a) => Assert.Throws<UsbRateException>(a).Reason;

        [Theory]
        [InlineData(1, 10, true, 125, "1000:K1,500:K1,250:K1,125:NoPatch")]
        [InlineData(2, 10, false, 125, "1000:NoPatch,500:NoPatch,250:NoPatch,125:NoPatch")]
        [InlineData(2, 1, true, 1000, "8000:K8,4000:K4,2000:K4,1000:NoPatch,500:NoPatch,250:NoPatch,125:NoPatch")]
        [InlineData(3, 4, true, 1000, "8000:NoPatch,4000:NoPatch,2000:NoPatch,1000:NoPatch,500:NoPatch,250:NoPatch,125:NoPatch")]
        [InlineData(0, 0, true, 0, "")]
        public void Options_DependOnTheSpeed(int speed, int interval, bool xhci, int native, string options)
        {
            var d = new RateDevice { Speed = speed, Interval = interval, Xhci = xhci };
            Assert.Equal(native, UsbRates.NativeHz(d));
            Assert.Equal(options, string.Join(",", UsbRates.Options(d).Select(o => o.Hz + ":" + o.Build)));
            foreach (var o in UsbRates.Options(d)) Assert.Equal(o.Hz, UsbRates.HzOf(d, o.Interval, o.Build));
        }

        [Fact]
        public void Set_ThenUndo_LeavesNothing()
        {
            _pc.ImportAll(); var d = _pc.Add("m", 2, 10);
            _pc.SetLowerFilters(d.Instance, new[] { "other" });
            Rates.Set(_pc.Engine, d, 1000);
            Assert.Equal(new[] { "other", "hidusbf" }, _pc.Filters(d)); Assert.Equal(1, _pc.Interval(d));
            Assert.Equal(RateBuild.NoPatch, Rates.Installed()); Assert.Equal(1000, Rates.CurrentHz(d));
            Rates.Undo(_pc.Engine, d.Instance);
            Assert.Equal(new[] { "other" }, _pc.Filters(d)); Assert.Null(_pc.Interval(d));
            Assert.Null(Rates.Installed()); Assert.False(File.Exists(_pc.DriverFile)); Assert.False(Rates.AnyChange(_pc.Engine));
        }

        [Fact]
        public void ADriverThatDoesNotStart_TouchesNoDevice()
        {
            _pc.ImportAll(); var d = _pc.Add("m", 2, 10); _pc.StartCode = 577;
            Assert.Equal("driver", Fails(() => Rates.Set(_pc.Engine, d, 1000)));
            Assert.Empty(_pc.Filters(d)); Assert.Empty(_pc.Log); Assert.Null(Rates.Installed()); Assert.False(Rates.AnyChange(_pc.Engine));
        }

        [Fact]
        public void ADeviceThatDoesNotComeBack_IsPutBack()
        {
            _pc.ImportAll(); var d = _pc.Add("m", 2, 10); _pc.Picky.Add(d.Instance);
            Assert.Equal("refused", Fails(() => Rates.Set(_pc.Engine, d, 1000)));
            Assert.Empty(_pc.Filters(d)); Assert.Null(_pc.Interval(d)); Assert.False(Rates.Changed(_pc.Engine, d.Instance));
            Rates.UndoAll(_pc.Engine, (k, e) => throw e);
            Assert.Null(Rates.Installed());
        }

        [Fact]
        public void ChangingBuild_LetsGoFirst_AndKeepsTheOtherRate()
        {
            _pc.ImportAll(); var a = _pc.Add("a", 2, 1); var b = _pc.Add("b", 2, 1); var old = _pc.Add("old", 1, 10);
            Rates.Set(_pc.Engine, a, 4000); Rates.Set(_pc.Engine, old, 500);
            Assert.Equal(RateBuild.K4, Rates.Installed()); Assert.Equal(16, _pc.Interval(a)); _pc.Log.Clear();
            Rates.Set(_pc.Engine, b, 8000);
            Assert.Equal(RateBuild.K8, Rates.Installed());
            Assert.Equal(32, _pc.Interval(a)); Assert.Equal(4000, Rates.CurrentHz(a)); Assert.Equal(8000, Rates.CurrentHz(b)); Assert.Equal(500, Rates.CurrentHz(old));
            Assert.Equal(new[] { "restart a -", "restart old -", "restart a +", "restart old +", "restart b +" }, _pc.Log);
            Rates.UndoAll(_pc.Engine, (k, e) => throw e);
            Assert.All(_pc.Devices, d => Assert.Empty(_pc.Filters(d))); Assert.Null(Rates.Installed());
        }

        [Fact]
        public void ABuildThatFailsToLoad_PutsTheOldOneBack()
        {
            _pc.ImportAll(); var a = _pc.Add("a", 2, 1); var b = _pc.Add("b", 2, 1);
            Rates.Set(_pc.Engine, a, 4000); _pc.FailBuild = "K8";
            Assert.Equal("driver", Fails(() => Rates.Set(_pc.Engine, b, 8000)));
            Assert.Equal(RateBuild.K4, Rates.Installed()); Assert.Equal(4000, Rates.CurrentHz(a)); Assert.Equal(16, _pc.Interval(a)); Assert.Empty(_pc.Filters(b));
            Assert.True(Rates.Changed(_pc.Engine, a.Instance)); Assert.False(Rates.Changed(_pc.Engine, b.Instance));
        }

        [Fact]
        public void TwoThousandAndEightThousand_DoNotFitTogether()
        {
            _pc.ImportAll(); var a = _pc.Add("a", 2, 1); var b = _pc.Add("b", 2, 1);
            Rates.Set(_pc.Engine, a, 2000);
            var e = Assert.Throws<UsbRateException>(() => Rates.Set(_pc.Engine, b, 8000));
            Assert.Equal("conflict", e.Reason); Assert.Equal(a.Instance, e.Device); Assert.Equal(2000, Rates.CurrentHz(a));
        }

        [Fact]
        public void MemoryIntegrity_AllowsOnlyTheFirstBuild()
        {
            _pc.ImportAll(); var a = _pc.Add("a", 2, 10); _pc.Integrity = true;
            Assert.Equal("integrity", Fails(() => Rates.Set(_pc.Engine, a, 8000)));
            Rates.Set(_pc.Engine, a, 1000); Assert.False(Rates.BlocksIntegrity());
            _pc.Integrity = false; Rates.Set(_pc.Engine, a, 8000); Assert.True(Rates.BlocksIntegrity());
        }

        [Fact]
        public void BeforeUndo_StopsAnUndo()
        {
            _pc.Engine.BeforeUndo = t => throw new InvalidOperationException(t.Id);
            var tweak = new TweakDefinition { Id = "x" };
            Assert.Throws<InvalidOperationException>(() => _pc.Engine.Revert(tweak)); Assert.Throws<InvalidOperationException>(() => _pc.Engine.RestoreDefaults(tweak));
            _pc.Engine.RevertSaved(tweak); // nothing of ours in it
        }

        [Fact]
        public void TheDriverStays_WhileAnythingUsesIt()
        {
            _pc.ImportAll(); var a = _pc.Add("a", 2, 10); var b = _pc.Add("b", 2, 10);
            Rates.Set(_pc.Engine, a, 1000);
            _pc.SetLowerFilters(b.Instance, new[] { "hidusbf" }); // added with another program
            var failed = new List<string>();
            Rates.UndoAll(_pc.Engine, (k, e) => failed.Add(k + " " + ((UsbRateException)e).Reason));
            Assert.Equal(new[] { "usbdriver still-used" }, failed); Assert.Equal(RateBuild.NoPatch, Rates.Installed()); Assert.Empty(_pc.Filters(a));
        }

        [Fact]
        public void RevertAll_PutsTheDevicesBack_AndTakesTheDriverOut()
        {
            _pc.ImportAll(); var a = _pc.Add("a", 2, 1); Rates.Set(_pc.Engine, a, 8000);
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
            var ctx = new CliContext { Catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog")), Engine = _pc.Engine, Registry = _pc.Reg, Commands = _pc, UsbRates = Rates };
            var said = new StringWriter(); Cli.Run(new[] { "--revert-all" }, ctx, said); Assert.Equal("", said.ToString());
            Assert.Empty(_pc.Filters(a)); Assert.Null(Rates.Installed());
        }

        [Fact]
        public void UnpluggedOrForgottenDevices_AreUndoneToo()
        {
            _pc.ImportAll(); var a = _pc.Add("a", 2, 10); var b = _pc.Add("b", 2, 10);
            Rates.Set(_pc.Engine, a, 1000); Rates.Set(_pc.Engine, b, 500);
            _pc.Unplugged.Add(a.Instance); _pc.Reg.DeleteKey(UsbPc.Enum + b.Instance); _pc.Devices.Remove(b);
            Rates.UndoAll(_pc.Engine, (k, e) => throw e);
            Assert.Empty(_pc.Filters(a)); Assert.Null(Rates.Installed()); Assert.False(Rates.AnyChange(_pc.Engine));
        }

        [Fact]
        public void Import_TakesOnlyKnownBuilds_AndForeignSetupsAreLeftAlone()
        {
            var d = _pc.Add("a", 2, 10);
            Assert.Equal("no-files", Fails(() => Rates.Set(_pc.Engine, d, 1000)));
            Assert.Equal(0, Rates.Import(_pc.Zip("evil"))); Assert.Empty(Rates.Available());
            Assert.Equal(1, Rates.Import(_pc.Zip("evil", "NoPatch", "NoPatch"))); Assert.Equal(new[] { RateBuild.NoPatch }, Rates.Available());
            _pc.Reg.SetValue(UsbPc.Svc + @"\Parameters", "PatchUSBXHCI", 3, RegistryValueKind.DWord);
            Assert.Equal("foreign", Fails(() => Rates.Set(_pc.Engine, d, 1000))); Assert.Empty(_pc.Filters(d));
        }

        [Fact]
        public void Download_GoesThroughTheSameChecks()
        {
            var good = File.ReadAllBytes(_pc.Zip("NoPatch", "K8")); var bad = File.ReadAllBytes(_pc.Zip("evil"));
            Rates.Fetch = () => bad; Assert.Equal(0, Rates.Download()); Assert.Empty(Rates.Available());
            Rates.Fetch = () => good; Assert.Equal(2, Rates.Download()); Assert.Equal(new[] { RateBuild.NoPatch, RateBuild.K8 }, Rates.Available());
            Assert.Equal(2, Directory.GetFiles(Path.Combine(_pc.Dir, "store")).Length); // the zip is gone
        }

        [Fact]
        public void FastestInput_ReadsTheDescriptor()
        {
            // configuration, interface, interrupt IN every 10, interrupt OUT every 1, interrupt IN every 4
            var c = new byte[] { 9, 2, 39, 0, 1, 1, 0, 0xA0, 50, 9, 4, 0, 0, 3, 3, 1, 2, 0, 7, 5, 0x81, 3, 8, 0, 10, 7, 5, 0x01, 3, 8, 0, 1, 7, 5, 0x82, 3, 8, 0, 4 };
            Assert.Equal(4, UsbPorts.FastestInput(c)); Assert.Equal(0, UsbPorts.FastestInput(new byte[] { 0, 0 })); Assert.Equal(0, UsbPorts.FastestInput(c.Take(22).ToArray()));
        }
    }
}
