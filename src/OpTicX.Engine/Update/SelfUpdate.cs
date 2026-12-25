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
        public const int AfterCut = -1; // --wait: started by the task, there is no app to wait for
        public const int WaitMs = 60000, StepMs = 500, Tries = 10;

        readonly string _installDir;
        readonly string _updatesRoot;
        readonly Action<string> _install;
        readonly Func<bool> _appRunning;
        readonly Action<string, string> _launch;
        readonly Action<int> _sleep;
        readonly Action<string> _log;
        readonly Func<bool> _callerOpen; // the app that asked for the update
        readonly Action<bool, string> _resume; // on: at the next start of Windows, Run again with this staging
        bool _broken; // the app cannot be opened as it is now
        readonly bool _inPlace;          // a copy unpacked from the ZIP: its folder may hold the user's own files

        public SelfUpdate(string installDir, string updatesRoot, Action<string> install, Func<bool> appRunning, Action<string, string> launch, Action<int> sleep, Action<string> log = null, Func<bool> callerOpen = null, bool inPlace = false, Action<bool, string> resume = null)
        {
            _resume = resume ?? ((_, __) => { });
            _callerOpen = callerOpen ?? (() => true); _inPlace = inPlace;
            _installDir = Norm(installDir);
            _updatesRoot = Path.GetFullPath(updatesRoot).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            _install = install; _appRunning = appRunning; _launch = launch; _sleep = sleep; _log = log ?? (_ => { });
        }

        /// <summary>Before every change on the disk, with the file about to be written: tests look at what a power cut there would leave.</summary>
        public Action<string> Step { get; set; } = _ => { };

        const string ExeName = "OpTicXoptimizer.exe";
        string Exe => Path.Combine(_installDir, ExeName);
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
            if (!_inPlace) Recover();
            for (var waited = 0; _appRunning(); waited += StepMs)
            {
                // The app is still open: it keeps its version, no second instance.
                if (waited >= WaitMs)
                {
                    Log("self-update | aborted, app still running");
                    if (!_callerOpen()) Launch(FailedArg); // another copy holds the folder: the user gets the app back
                    return 2;
                }
                _sleep(StepMs);
            }
            if (_inPlace && !File.Exists(Exe)) { Log("self-update | no app in " + _installDir); Resume(false, stagingFull); return 2; }
            // A task left by a cut, and meanwhile the user installed something newer by hand.
            if (VersionOf(Exe).CompareTo(VersionOf(Path.Combine(stagingFull, ExeName))) > 0) { Log("self-update | a newer version is installed"); Resume(false, stagingFull); return 2; }

            // From here to the end a power cut is finished by the task at the next start, so what it needs must be on the disk first.
            Resume(true, stagingFull);
            _broken = false;
            var result = _inPlace ? RunInPlace(stagingFull) : Swap(stagingFull);
            if (result == 0) Log("self-update | ok");
            Launch(result == 0 ? AfterUpdateArg : FailedArg);
            if (!_broken) Resume(false, stagingFull);
            // The version folder also holds the running runner; what cannot go now the new app removes on its first start (UpdateInstaller.CleanOld).
            if (result == 0) try { Directory.Delete(Path.GetDirectoryName(stagingFull), true); } catch { }
            return result;
        }

        void Resume(bool on, string staging)
        {
            try
            {
                if (on) { FlushAll(staging); FlushAll(Path.Combine(Path.GetDirectoryName(staging), "runner")); }
                _resume(on, staging);
            }
            catch (Exception e) { Log("self-update | " + (on ? "no" : "still a") + " task to finish after a cut | " + e.Message); }
            Step(null);
        }

        // The new version is written whole beside the old one; two renames put it in place.
        int Swap(string staging)
        {
            var fresh = _installDir + ".new";
            void Drop() { if (Directory.Exists(fresh)) Retry(() => Directory.Delete(fresh, true), "delete new"); }
            if (!Retry(() =>
                {
                    if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                    foreach (var f in Files(staging, "*")) Copy(staging, fresh, f);
                    FlushAll(fresh);
                }, "prepare")) { Drop(); return 2; }
            // Nothing installed (an older version started from the ZIP does not say where it is): this is the first install.
            var had = Directory.Exists(_installDir);
            if (had && !Retry(() => { if (Directory.Exists(Old)) Directory.Delete(Old, true); Step(null); Directory.Move(_installDir, Old); }, "rename"))
            {
                if (!Directory.Exists(_installDir)) Retry(() => Directory.Move(Old, _installDir), "restore");
                _broken = !File.Exists(Exe);
                Drop();
                return 2;
            }
            Step(null);
            try
            {
                if (!Retry(() => Directory.Move(fresh, _installDir), "swap")) throw new IOException("the new version could not be put in place");
                Flush(Exe); // the renames too, before the old version goes
                Step(null);
                _install(_installDir);
            }
            catch (Exception e)
            {
                Log("self-update | failed, restoring | " + e.Message);
                if (Directory.Exists(_installDir)) Retry(() => Directory.Delete(_installDir, true), "delete partial");
                if (had) Retry(() => Directory.Move(Old, _installDir), "restore");
                _broken = had && !File.Exists(Exe); // still in .old: the task puts it back
                Drop();
                return 1;
            }
            Step(null);
            try { Directory.Delete(Old, true); } catch { }
            return 0;
        }

        // Only the files that come in the update are touched. The folder may be Downloads itself, so it is never moved or deleted.
        int RunInPlace(string staging)
        {
            var before = Path.Combine(Path.GetDirectoryName(staging), "previous");
            var complete = before + ".ok";
            string[] fresh, had, stale;
            try
            {
                fresh = Files(staging, "*");
                // An option that is no longer in the catalog must not stay behind.
                stale = new[] { "catalog", "catalog-notes" }.Where(d => Directory.Exists(Path.Combine(_installDir, d)))
                    .SelectMany(d => Files(Path.Combine(_installDir, d), "*.yml").Select(f => Path.Combine(d, f))).Except(fresh, StringComparer.OrdinalIgnoreCase).ToArray();
                // Already there after a cut: the folder is then a mix of both versions, and only this copy is the old one.
                if (!File.Exists(complete))
                {
                    if (Directory.Exists(before)) Directory.Delete(before, true);
                    foreach (var f in fresh.Where(f => File.Exists(Path.Combine(_installDir, f))).Concat(stale)) Copy(_installDir, before, f);
                    FlushAll(before);
                    File.WriteAllText(complete, "ok"); Flush(complete);
                }
                had = Files(before, "*");
            }
            catch (Exception e) { Log("self-update | nothing changed | " + e.Message); return 2; }
            if (Retry(() =>
                {
                    foreach (var f in fresh) Copy(staging, _installDir, f);
                    foreach (var f in stale) { Step(null); File.Delete(Path.Combine(_installDir, f)); }
                    foreach (var f in fresh) Flush(Path.Combine(_installDir, f));
                }, "copy")) return 0;
            _broken = !Retry(() =>
                {
                    foreach (var f in had) { Copy(before, _installDir, f); Flush(Path.Combine(_installDir, f)); }
                    foreach (var f in fresh.Except(had, StringComparer.OrdinalIgnoreCase).Select(f => Path.Combine(_installDir, f)).Where(File.Exists)) File.Delete(f);
                }, "restore");
            return 1;
        }

        // Windows keeps what was just written in memory for a while: after a cut, a copied file could be there but empty.
        static void Flush(string file) { using (var s = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete)) s.Flush(true); }
        static void FlushAll(string dir) { if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) Flush(f); }

        static Version VersionOf(string exe)
        {
            // 0.0 when it is missing or cut in half: anything is better.
            try { var v = FileVersionInfo.GetVersionInfo(exe); return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart); }
            catch (FileNotFoundException) { return new Version(0, 0, 0, 0); }
        }

        static string[] Files(string dir, string pattern) => Directory.GetFiles(dir, pattern, SearchOption.AllDirectories).Select(f => f.Substring(dir.Length).TrimStart('\\', '/')).ToArray();
        void Copy(string from, string to, string file)
        {
            var target = Path.Combine(to, file);
            Step(target);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(Path.Combine(from, file), target, true);
        }

        // installDir: the folder the running app lives in, passed by the app (--dir). Null falls back to the folder of the
        // waiting process, then to Program Files, so a portable ZIP copy updates itself in place instead of trying to
        // swap a Program Files folder that does not exist (which left the app closed and never updated).
        public static SelfUpdate CreateDefault(int waitPid, Action<string> log, string installDir = null)
        {
            var programFiles = Installer.CreateDefault().TargetDir;
            var dir = Norm(installDir) ?? DirOf(waitPid) ?? programFiles;
            var installed = string.Equals(dir, programFiles, StringComparison.OrdinalIgnoreCase);
            var installer = Installer.CreateDefault();
            var self = Process.GetCurrentProcess().Id;
            bool Running(Process p) { try { return !p.HasExited; } catch { return false; } }
            bool Alive(int pid) { try { using (var p = Process.GetProcessById(pid)) return Running(p); } catch { return false; } }
            // Only what runs from this folder is in the way; one that does not say where it runs from counts.
            bool Here(Process p) { try { return string.Equals(Norm(Path.GetDirectoryName(p.MainModule.FileName)), dir, StringComparison.OrdinalIgnoreCase); } catch { return Running(p); } }
            return new SelfUpdate(dir, UpdateInstaller.DefaultUpdatesRoot, installer.Install,
                () => Process.GetProcessesByName("OpTicXoptimizer").Any(p => Running(p) && Here(p))
                    || Process.GetProcessesByName("OpTicX.Cli").Any(p => p.Id != self && Running(p) && Here(p))
                    || Alive(waitPid),
                (exe, arg) =>
                {
                    using (var me = System.Security.Principal.WindowsIdentity.GetCurrent()) if (me.IsSystem) return; // finishing after a cut, before anyone signs in
                    Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = true })?.Dispose();
                },
                ms => System.Threading.Thread.Sleep(ms), log, () => waitPid == AfterCut || Alive(waitPid), !installed,
                (on, staging) =>
                {
                    if (!on) { StartupTask.Remove(StartupTask.UpdateName); return; }
                    var runner = System.Reflection.Assembly.GetEntryAssembly().Location;
                    // The task has administrator rights: only for the copy in the admin-only folder.
                    if (!runner.StartsWith(UpdateInstaller.DefaultUpdatesRoot + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("not running from the updates folder");
                    StartupTask.FinishUpdate(runner, "--self-update \"" + staging + "\" --wait " + AfterCut + " --dir \"" + Path.Combine(dir, ".") + "\"", installed);
                });
        }

        static string Norm(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return null;
            var full = Path.GetFullPath(dir);
            return full.Length <= Path.GetPathRoot(full).Length ? full : full.TrimEnd('\\', '/'); // "C:" alone would be another folder
        }

        // The folder of the still-running app, read while it is waited on. Best effort: null if it already exited or cannot be read.
        static string DirOf(int pid)
        {
            try { using (var p = Process.GetProcessById(pid)) { var f = p.MainModule?.FileName; return string.Equals(Path.GetFileName(f), "OpTicXoptimizer.exe", StringComparison.OrdinalIgnoreCase) ? Norm(Path.GetDirectoryName(f)) : null; } }
            catch { return null; }
        }
    }
}
