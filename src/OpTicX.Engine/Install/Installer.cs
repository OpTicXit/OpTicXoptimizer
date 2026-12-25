using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Install
{
    public class Installer
    {
        public const string UninstallKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\OpTicXoptimizer";
        const string ExeName = "OpTicXoptimizer.exe";
        const string DisplayName = "OpTicXoptimizer menu";

        readonly IRegistry _registry;
        readonly IShortcuts _shortcuts;
        readonly string _startMenuDir;
        readonly string _desktopDir;
        readonly Action<string> _scheduleDelete;
        readonly Action<string> _closeRunning;
        readonly Action<string, bool> _precompile;

        public string TargetDir { get; }
        string Exe => Path.Combine(TargetDir, ExeName);
        string Lnk => Path.Combine(_startMenuDir, DisplayName + ".lnk");
        string DesktopLnk => Path.Combine(_desktopDir, "OpTicX.lnk");

        public Installer(IRegistry registry, IShortcuts shortcuts, string targetDir, string startMenuDir, string desktopDir, Action<string> scheduleDelete, Action<string> closeRunning = null, Action<string, bool> precompile = null)
        {
            _closeRunning = closeRunning ?? (_ => { });
            _precompile = precompile ?? ((_, __) => { });
            _registry = registry;
            _shortcuts = shortcuts;
            TargetDir = Path.GetFullPath(targetDir);
            _startMenuDir = startMenuDir;
            _desktopDir = desktopDir;
            _scheduleDelete = scheduleDelete;
        }

        public static Installer CreateDefault() => new Installer(
            new WindowsRegistry(),
            new ShellShortcuts(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OpTicXoptimizer"),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            dir => Process.Start(new ProcessStartInfo("cmd.exe", DeleteCommandLine(dir))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetTempPath(), // not inside dir, or rmdir cannot remove it
            })?.Dispose(),
            CloseRunningApp,
            Precompile);

        // Windows turns the app into native code once, in the background, so every start skips that work: it matters most on a slow processor.
        // Best effort: without it the app works the same, only opens slower.
        static void Precompile(string exe, bool on)
        {
            try
            {
                var ngen = Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "ngen.exe");
                using (var p = Process.Start(new ProcessStartInfo(ngen, (on ? "install \"" + exe + "\" /queue:1" : "uninstall \"" + exe + "\"") + " /nologo /silent") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory }))
                    p?.WaitForExit(15000);
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException) { }
        }

        // An open (or hung) app locks its DLLs and the copy stops halfway, so instances running from dir are closed first.
        static void CloseRunningApp(string dir)
        {
            var prefix = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName)))
                using (p)
                {
                    try
                    {
                        if (!p.MainModule.FileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!p.CloseMainWindow() || !p.WaitForExit(5000)) { p.Kill(); p.WaitForExit(10000); }
                    }
                    catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { } // already gone or not ours to read
                }
            // Its fan guard ends right after it, once the fan is back to automatic.
            foreach (var p in Process.GetProcessesByName("OpTicX.Cli"))
                using (p)
                    try { if (p.Id != Process.GetCurrentProcess().Id && p.MainModule.FileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) p.WaitForExit(10000); }
                    catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
        }

        // Retries for about two minutes: the app (and its final message box) may keep its exe locked until the user closes it.
        public static string DeleteCommandLine(string dir)
        {
            var q = "\"" + dir + "\"";
            return "/c for /l %i in (1,1,120) do @if exist " + q + " (rmdir /s /q " + q + " 2>nul & if exist " + q + " ping -n 2 127.0.0.1 >nul)";
        }

        public void Install(string sourceDir)
        {
            var source = Norm(sourceDir);
            if (!File.Exists(Path.Combine(source, ExeName))) throw new InvalidOperationException(ExeName + " not found in " + source + "; nothing installed.");
            if (!string.Equals(source, Norm(TargetDir), StringComparison.OrdinalIgnoreCase))
            {
                _closeRunning(TargetDir);
                foreach (var sub in new[] { "catalog", "catalog-notes" })
                {
                    var d = Path.Combine(TargetDir, sub);
                    if (Directory.Exists(d)) Directory.Delete(d, true);
                }
                Directory.CreateDirectory(TargetDir);
                foreach (var d in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
                    Directory.CreateDirectory(Path.Combine(TargetDir, Relative(source, d)));
                foreach (var f in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                    File.Copy(f, Path.Combine(TargetDir, Relative(source, f)), true);
            }

            var version = FileVersionInfo.GetVersionInfo(Exe).FileVersion ?? "";
            _shortcuts.Create(Lnk, Exe, DisplayName);
            _shortcuts.Create(DesktopLnk, Exe, DisplayName);
            _registry.SetValue(UninstallKey, "DisplayName", DisplayName, RegistryValueKind.String);
            _registry.SetValue(UninstallKey, "DisplayVersion", version, RegistryValueKind.String);
            _registry.SetValue(UninstallKey, "Publisher", "OpTicX", RegistryValueKind.String);
            _registry.SetValue(UninstallKey, "InstallLocation", TargetDir, RegistryValueKind.String);
            _registry.SetValue(UninstallKey, "DisplayIcon", Exe + ",0", RegistryValueKind.String);
            _registry.SetValue(UninstallKey, "UninstallString", "\"" + Exe + "\" --uninstall", RegistryValueKind.String);
            _registry.SetValue(UninstallKey, "NoModify", 1, RegistryValueKind.DWord);
            _registry.SetValue(UninstallKey, "NoRepair", 1, RegistryValueKind.DWord);
            _precompile(Exe, true);
        }

        static string Norm(string p) => Path.GetFullPath(p).TrimEnd('\\', '/');
        static string Relative(string root, string path) => path.Substring(root.Length).TrimStart('\\', '/');

        public void Uninstall()
        {
            if (!File.Exists(Exe)) throw new InvalidOperationException(ExeName + " not found in " + TargetDir + "; nothing removed.");
            _shortcuts.Delete(Lnk);
            _shortcuts.Delete(DesktopLnk);
            _registry.DeleteKey(UninstallKey);
            _precompile(Exe, false);
            _scheduleDelete(TargetDir);
        }
    }
}
