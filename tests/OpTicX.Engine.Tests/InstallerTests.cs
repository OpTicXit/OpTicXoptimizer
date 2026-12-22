using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Install;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class InstallerTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "opticx-inst-" + Guid.NewGuid().ToString("N"));
        private readonly string _src, _dst, _menu, _desk;
        private readonly FakeRegistry _reg = new FakeRegistry();
        private readonly FakeShortcuts _links = new FakeShortcuts();
        private readonly List<string> _scheduled = new List<string>();
        private readonly Installer _inst;

        public InstallerTests()
        {
            _src = Path.Combine(_root, "src");
            _dst = Path.Combine(_root, "dst");
            _menu = Path.Combine(_root, "menu");
            _desk = Path.Combine(_root, "desk");
            Directory.CreateDirectory(Path.Combine(_src, "catalog"));
            Directory.CreateDirectory(Path.Combine(_src, "catalog-notes"));
            Directory.CreateDirectory(_menu);
            File.WriteAllText(Path.Combine(_src, "OpTicXoptimizer.exe"), "x");
            File.WriteAllText(Path.Combine(_src, "catalog", "a.yml"), "a");
            File.WriteAllText(Path.Combine(_src, "catalog-notes", "p.yml"), "p");
            _inst = new Installer(_reg, _links, _dst, _menu, _desk, _scheduled.Add);
        }

        public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        private string Exe => Path.Combine(_dst, "OpTicXoptimizer.exe");
        private object Reg(string name) => _reg.GetValue(Installer.UninstallKey, name);

        [Fact] public void Install_CopiesTreeAndRegisters()
        {
            _inst.Install(_src);
            Assert.True(File.Exists(Exe));
            Assert.True(File.Exists(Path.Combine(_dst, "catalog", "a.yml")));
            Assert.True(File.Exists(Path.Combine(_dst, "catalog-notes", "p.yml")));
            Assert.Contains(Exe, _links.Links.Values);
            Assert.Equal("\"" + Exe + "\" --uninstall", Reg("UninstallString"));
            Assert.Equal(1, Reg("NoModify"));
            Assert.Equal(1, Reg("NoRepair"));
            Assert.Equal("OpTicXoptimizer menu", Reg("DisplayName"));
        }

        // A running app locks its DLLs: the installer closes it before copying anything.
        [Fact] public void Install_ClosesRunningAppBeforeCopying()
        {
            string closed = null; var copiedFirst = false;
            var inst = new Installer(_reg, _links, _dst, _menu, _desk, _scheduled.Add, d => { closed = d; copiedFirst = File.Exists(Exe); });
            inst.Install(_src);
            Assert.Equal(Path.GetFullPath(_dst), closed);
            Assert.False(copiedFirst);
        }

        // Native code is prepared once everything is in place, and dropped before the folder goes.
        [Fact] public void Install_PrecompilesTheApp_UninstallUndoesIt()
        {
            var calls = new System.Collections.Generic.List<string>();
            var inst = new Installer(_reg, _links, _dst, _menu, _desk, _scheduled.Add, null, (exe, on) => calls.Add(exe + " " + on + " " + File.Exists(exe)));
            inst.Install(_src); inst.Uninstall();
            Assert.Equal(new[] { Exe + " True True", Exe + " False True" }, calls);
        }

        [Fact] public void Install_CreatesDesktopShortcut_UninstallDeletesIt()
        {
            var lnk = Path.Combine(_desk, "OpTicX.lnk");
            _inst.Install(_src);
            Assert.Equal(Exe, _links.Links[lnk]);
            _inst.Uninstall();
            Assert.False(_links.Links.ContainsKey(lnk));
        }

        [Fact] public void Install_ReplacesCatalogFolders()
        {
            Directory.CreateDirectory(Path.Combine(_dst, "catalog"));
            File.WriteAllText(Path.Combine(_dst, "catalog", "old.yml"), "o");
            _inst.Install(_src);
            Assert.False(File.Exists(Path.Combine(_dst, "catalog", "old.yml")));
            Assert.True(File.Exists(Path.Combine(_dst, "catalog", "a.yml")));
        }

        [Fact] public void Install_RefusesSourceWithoutApp()
        {
            Directory.CreateDirectory(Path.Combine(_dst, "catalog"));
            File.WriteAllText(Path.Combine(_dst, "catalog", "old.yml"), "o");
            File.Delete(Path.Combine(_src, "OpTicXoptimizer.exe"));
            Assert.Throws<InvalidOperationException>(() => _inst.Install(_src));
            Assert.True(File.Exists(Path.Combine(_dst, "catalog", "old.yml")));
            Assert.Null(Reg("UninstallString"));
        }

        [Fact] public void UninstallCommandLine_RetriesQuotedDir()
        {
            var cmd = Installer.DeleteCommandLine(@"C:\Program Files\OpTicXoptimizer");
            Assert.Contains("\"C:\\Program Files\\OpTicXoptimizer\"", cmd);
            Assert.Contains("(1,1,120)", cmd);
        }

        [Fact] public void Install_KeepsOtherFiles()
        {
            Directory.CreateDirectory(_dst);
            File.WriteAllText(Path.Combine(_dst, "keep.txt"), "k");
            _inst.Install(_src);
            Assert.True(File.Exists(Path.Combine(_dst, "keep.txt")));
        }

        [Fact] public void Install_FromTargetDirOnlyRewritesShortcutAndKey()
        {
            _inst.Install(_src);
            _links.Links.Clear();
            _reg.DeleteKey(Installer.UninstallKey);
            _inst.Install(_dst + "\\");
            Assert.True(File.Exists(Path.Combine(_dst, "catalog", "a.yml")));
            Assert.Contains(Exe, _links.Links.Values);
            Assert.NotNull(Reg("UninstallString"));
        }

        [Fact] public void Uninstall_RefusesDirectoryWithoutApp()
        {
            Directory.CreateDirectory(_dst);
            _reg.SetValue(Installer.UninstallKey, "DisplayName", "x", Microsoft.Win32.RegistryValueKind.String);
            Assert.Throws<InvalidOperationException>(() => _inst.Uninstall());
            Assert.Empty(_scheduled);
            Assert.Equal("x", Reg("DisplayName"));
        }

        [Fact] public void Uninstall_RemovesShortcutKeyAndSchedulesDelete()
        {
            _inst.Install(_src);
            _inst.Uninstall();
            Assert.Empty(_links.Links);
            Assert.Null(Reg("UninstallString"));
            Assert.Equal(new[] { _dst }, _scheduled);
        }

        [Fact] public void FakeRegistry_DeleteKeyRemovesSubkeys()
        {
            _reg.SetValue(@"HKLM\A\B", "v", 1, Microsoft.Win32.RegistryValueKind.DWord);
            _reg.SetValue(@"HKLM\A\B\C", "v", 1, Microsoft.Win32.RegistryValueKind.DWord);
            _reg.SetValue(@"HKLM\A\BB", "v", 1, Microsoft.Win32.RegistryValueKind.DWord);
            _reg.DeleteKey(@"HKLM\A\B");
            Assert.Null(_reg.GetValue(@"HKLM\A\B", "v"));
            Assert.Null(_reg.GetValue(@"HKLM\A\B\C", "v"));
            Assert.Equal(1, _reg.GetValue(@"HKLM\A\BB", "v"));
        }
    }
}
