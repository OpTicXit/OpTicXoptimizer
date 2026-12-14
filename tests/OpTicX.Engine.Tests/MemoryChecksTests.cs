using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class MemoryChecksTests : IDisposable
    {
        const long Gb = 1L << 30;
        const string Path = @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
        readonly string _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-mc-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        [Fact] public void Checks_only_with_8gb_or_less() =>
            Assert.Empty(MemoryChecks.Find(16 * Gb, "", "False"));

        [Fact] public void Checks_find_disabled_small_and_compression_off()
        {
            Assert.Equal(new[] { MemoryCheck.PagingDisabled }, MemoryChecks.Find(4 * Gb, "", "True"));
            Assert.Equal(new[] { MemoryCheck.PagingFixedSmall }, MemoryChecks.Find(4 * Gb, @"C:\pagefile.sys 512 1024", "True"));
            Assert.Empty(MemoryChecks.Find(4 * Gb, @"?:\pagefile.sys", "True"));
            Assert.Empty(MemoryChecks.Find(4 * Gb, @"C:\pagefile.sys 0 0", "True"));
            Assert.Empty(MemoryChecks.Find(4 * Gb, @"C:\pagefile.sys 4096 8192", "True"));
            Assert.Equal(new[] { MemoryCheck.CompressionOff }, MemoryChecks.Find(4 * Gb, @"?:\pagefile.sys", "False"));
        }

        [Fact] public void PagingFilesChange_roundtrips_multisz()
        {
            var reg = new FakeRegistry();
            var c = new PagingFilesChange(reg);
            Assert.Equal("", c.ReadCurrent());
            c.Write(@"C:\pagefile.sys 0 0|D:\pagefile.sys 0 0");
            Assert.Equal(RegistryValueKind.MultiString, reg.Kinds[FakeRegistry.K(Path, "PagingFiles")]);
            Assert.Equal(new[] { @"C:\pagefile.sys 0 0", @"D:\pagefile.sys 0 0" }, (string[])reg.Values[FakeRegistry.K(Path, "PagingFiles")]);
            Assert.Equal(@"C:\pagefile.sys 0 0|D:\pagefile.sys 0 0", c.ReadCurrent());
            Assert.Equal(@"?:\pagefile.sys", c.DefaultValue);
            Assert.True(c.TargetExists());
        }

        [Fact] public void MemoryCompressionChange_runs_enable_and_disable()
        {
            var r = new FakeCommandRunner();
            var c = new MemoryCompressionChange(r);
            c.Write("True");
            c.Write("False");
            Assert.Contains("Enable-MMAgent -MemoryCompression", r.Calls[0].Value);
            Assert.Contains("Disable-MMAgent -MemoryCompression", r.Calls[1].Value);
            r.Default = new CommandResult { ExitCode = 0, Output = "True\r\n" };
            Assert.Equal("True", c.ReadCurrent());
            r.Default = new CommandResult { ExitCode = 1, Output = "" };
            Assert.Null(c.ReadCurrent());
            Assert.False(c.TargetExists());
        }

        [Fact] public void Page_combining_uses_its_own_feature_and_key()
        {
            var r = new FakeCommandRunner { Default = new CommandResult { ExitCode = 0, Output = "False" } };
            var t = new OpTicX.Engine.Catalog.TweakDefinition { Changes = new System.Collections.Generic.List<OpTicX.Engine.Catalog.ChangeSpec> {
                new OpTicX.Engine.Catalog.ChangeSpec { Mmagent = new OpTicX.Engine.Catalog.MmagentSpec { Name = "PageCombining", Applied = "False", Default = "True" } } } };
            var c = Assert.Single(new ChangeFactory(new FakeRegistry(), r, null).Create(t));
            c.Write("False");
            Assert.Contains("Disable-MMAgent -PageCombining", r.Calls[0].Value);
            Assert.Equal("False", c.ReadCurrent());
            Assert.Equal("MMAgent|PageCombining", c.Key);
            Assert.NotEqual(new MemoryCompressionChange(r).Key, c.Key); // each one keeps its own original value
        }

        [Fact] public void SetValue_saves_original_and_revert_restores_paging()
        {
            var reg = new FakeRegistry();
            reg.SetValue(Path, "PagingFiles", new[] { @"C:\pagefile.sys 512 1024" }, RegistryValueKind.MultiString);
            var backup = new BackupStore(System.IO.Path.Combine(_dir, "m.json"), System.IO.Path.Combine(_dir, "u.json"));
            var engine = new TweakEngine(backup, t => new IChange[0], t => true, s => { }, () => false);
            var c = new PagingFilesChange(reg);
            engine.SetValue(c, c.DefaultValue, "overclock");
            Assert.Equal(@"?:\pagefile.sys", c.ReadCurrent());
            engine.RevertValue(c, "overclock");
            Assert.Equal(@"C:\pagefile.sys 512 1024", c.ReadCurrent());
        }
    }
}
