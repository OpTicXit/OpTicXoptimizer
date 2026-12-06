using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using OpTicX.Engine.Install;

namespace OpTicX.Engine.Update
{
    // Runs from a temp copy of the CLI: swaps the install folder for the staged one, or leaves the old one in place.
    public class SelfUpdate
    {
        public const string AfterUpdateArg = "--after-update";
        public const string FailedArg = "--update-failed";
        public const int WaitMs = 60000, StepMs = 500;

        readonly string _installDir;
        readonly Action<string> _install;
        readonly Func<bool> _appRunning;
        readonly Action<string, string> _launch;
        readonly Action<int> _sleep;
        readonly Action<string> _log;

        public SelfUpdate(string installDir, Action<string> install, Func<bool> appRunning, Action<string, string> launch, Action<int> sleep, Action<string> log = null)
        {
            _installDir = Path.GetFullPath(installDir).TrimEnd('\\', '/');
            _install = install; _appRunning = appRunning; _launch = launch; _sleep = sleep; _log = log ?? (_ => { });
        }

        string Exe => Path.Combine(_installDir, "OpTicXoptimizer.exe");
        string Old => _installDir + ".old";

        /// <returns>0 updated, 1 failed and restored, 2 aborted before touching anything.</returns>
        public int Run(string staging)
        {
            for (var waited = 0; _appRunning(); waited += StepMs)
            {
                if (waited >= WaitMs) { _log("self-update | aborted, app still running"); _launch(Exe, FailedArg); return 2; }
                _sleep(StepMs);
            }
            try
            {
                if (Directory.Exists(Old)) Directory.Delete(Old, true);
                Directory.Move(_installDir, Old);
            }
            catch (Exception e) { _log("self-update | aborted | " + e.Message); _launch(Exe, FailedArg); return 2; }
            try
            {
                _install(staging);
            }
            catch (Exception e)
            {
                _log("self-update | failed, restoring | " + e.Message);
                try
                {
                    if (Directory.Exists(_installDir)) Directory.Delete(_installDir, true);
                    Directory.Move(Old, _installDir);
                }
                catch (Exception r) { _log("self-update | restore failed | " + r.Message); }
                _launch(Exe, FailedArg);
                return 1;
            }
            _log("self-update | ok");
            try { Directory.Delete(Old, true); } catch { }
            try { Directory.Delete(Path.GetDirectoryName(Path.GetFullPath(staging).TrimEnd('\\')), true); } catch { }
            _launch(Exe, AfterUpdateArg);
            return 0;
        }

        public static SelfUpdate CreateDefault(int waitPid, Action<string> log)
        {
            var installer = Installer.CreateDefault();
            var self = Process.GetCurrentProcess().Id;
            bool Running(Process p) { try { return !p.HasExited; } catch { return false; } }
            return new SelfUpdate(installer.TargetDir, installer.Install,
                () => Process.GetProcessesByName("OpTicXoptimizer").Any(Running)
                    || Process.GetProcessesByName("OpTicX.Cli").Any(p => p.Id != self && Running(p))
                    || Process.GetProcesses().Any(p => p.Id == waitPid && Running(p)),
                (exe, arg) => Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = true })?.Dispose(),
                ms => System.Threading.Thread.Sleep(ms), log);
        }
    }
}
