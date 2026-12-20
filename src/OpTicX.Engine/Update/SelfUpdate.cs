using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using OpTicX.Engine.Install;

namespace OpTicX.Engine.Update
{
    // Runs from the admin-only runner folder: swaps the install folder for the staged one, or leaves the old one in place.
    public class SelfUpdate
    {
        public const string AfterUpdateArg = "--after-update";
        public const string FailedArg = "--update-failed";
        public const int WaitMs = 60000, StepMs = 500, Tries = 10;

        readonly string _installDir;
        readonly string _updatesRoot;
        readonly Action<string> _install;
        readonly Func<bool> _appRunning;
        readonly Action<string, string> _launch;
        readonly Action<int> _sleep;
        readonly Action<string> _log;

        public SelfUpdate(string installDir, string updatesRoot, Action<string> install, Func<bool> appRunning, Action<string, string> launch, Action<int> sleep, Action<string> log = null)
        {
            _installDir = Path.GetFullPath(installDir).TrimEnd('\\', '/');
            _updatesRoot = Path.GetFullPath(updatesRoot).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            _install = install; _appRunning = appRunning; _launch = launch; _sleep = sleep; _log = log ?? (_ => { });
        }

        string Exe => Path.Combine(_installDir, "OpTicXoptimizer.exe");
        string Old => _installDir + ".old";

        void Log(string m) { try { _log(m); } catch { } }
        void Launch(string arg) { try { _launch(Exe, arg); } catch (Exception e) { Log("self-update | relaunch failed | " + e.Message); } }

        // Transient locks (antivirus, Explorer reading the new shortcut) clear within seconds.
        bool Retry(Action a, string what)
        {
            for (var i = 1; ; i++)
            {
                try { a(); return true; }
                catch (Exception e) when (i < Tries) { Log("self-update | retry " + what + " | " + e.Message); _sleep(StepMs); }
                catch (Exception e) { Log("self-update | " + what + " failed | " + e.Message); return false; }
            }
        }

        // A swap cut short (power loss) leaves the good copy in .old; put it back before anything else.
        public void Recover()
        {
            if (!File.Exists(Exe) && File.Exists(Path.Combine(Old, "OpTicXoptimizer.exe")))
            {
                Log("self-update | recovering previous version");
                if (Directory.Exists(_installDir)) Retry(() => Directory.Delete(_installDir, true), "delete partial");
                Retry(() => Directory.Move(Old, _installDir), "restore");
            }
        }

        /// <returns>0 updated, 1 failed and restored, 2 aborted before touching anything.</returns>
        public int Run(string staging)
        {
            var stagingFull = Path.GetFullPath(staging).TrimEnd('\\', '/');
            if (!stagingFull.StartsWith(_updatesRoot, StringComparison.OrdinalIgnoreCase)) { Log("self-update | staging outside updates folder: " + staging); return 2; }
            Recover();
            for (var waited = 0; _appRunning(); waited += StepMs)
            {
                // The app is still open: it keeps its version, no second instance.
                if (waited >= WaitMs) { Log("self-update | aborted, app still running"); return 2; }
                _sleep(StepMs);
            }
            if (!Retry(() => { if (Directory.Exists(Old)) Directory.Delete(Old, true); Directory.Move(_installDir, Old); }, "rename"))
            {
                if (!Directory.Exists(_installDir)) Retry(() => Directory.Move(Old, _installDir), "restore");
                Launch(FailedArg);
                return 2;
            }
            try
            {
                _install(stagingFull);
            }
            catch (Exception e)
            {
                Log("self-update | failed, restoring | " + e.Message);
                if (Directory.Exists(_installDir)) Retry(() => Directory.Delete(_installDir, true), "delete partial");
                Retry(() => Directory.Move(Old, _installDir), "restore");
                Launch(FailedArg);
                return 1;
            }
            Log("self-update | ok");
            try { Directory.Delete(Old, true); } catch { }
            // The version folder also holds the running runner; what cannot go now the new app removes on its first start (UpdateInstaller.CleanOld).
            try { Directory.Delete(Path.GetDirectoryName(stagingFull), true); } catch { }
            Launch(AfterUpdateArg);
            return 0;
        }

        public static SelfUpdate CreateDefault(int waitPid, Action<string> log)
        {
            var installer = Installer.CreateDefault();
            var self = Process.GetCurrentProcess().Id;
            bool Running(Process p) { try { return !p.HasExited; } catch { return false; } }
            bool Alive(int pid) { try { using (var p = Process.GetProcessById(pid)) return Running(p); } catch { return false; } }
            return new SelfUpdate(installer.TargetDir, UpdateInstaller.DefaultUpdatesRoot, installer.Install,
                () => Process.GetProcessesByName("OpTicXoptimizer").Any(Running)
                    || Process.GetProcessesByName("OpTicX.Cli").Any(p => p.Id != self && Running(p))
                    || Alive(waitPid),
                (exe, arg) => Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = true })?.Dispose(),
                ms => System.Threading.Thread.Sleep(ms), log);
        }
    }
}
