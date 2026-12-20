using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OpTicX.Engine.Update
{
    public class UpdateRejectedException : Exception
    {
        public string Reason { get; } // signature | version | hash | zip
        public UpdateRejectedException(string reason, Exception inner = null) : base("update rejected: " + reason, inner) { Reason = reason; }
    }

    // Downloads, verifies and unpacks a release; installs nothing.
    public class UpdateInstaller
    {
        public static readonly string DefaultUpdatesRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "updates");

        readonly IUpdateSource _source;
        readonly string _root;
        readonly IReadOnlyList<string> _keys;
        readonly Action<string> _secure;

        // secure: makes a folder admin-only (SecureDataDirectory.Ensure in the app), so nothing can be slipped into staging
        // or the runner after the checks; tests pass null.
        public UpdateInstaller(IUpdateSource source, string updatesRoot, IReadOnlyList<string> publicKeys, Action<string> secure = null)
        {
            _source = source; _root = updatesRoot; _keys = publicKeys; _secure = secure ?? (_ => { });
        }

        // Copies the staged CLI and its DLLs next to staging (same admin-only folder); returns the exe to start.
        public static string PrepareRunner(string staging)
        {
            var runner = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(staging).TrimEnd('\\', '/')), "runner");
            Directory.CreateDirectory(runner);
            foreach (var f in Directory.GetFiles(staging))
            {
                var name = Path.GetFileName(f);
                if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || name.StartsWith("OpTicX.Cli.exe", StringComparison.OrdinalIgnoreCase))
                    File.Copy(f, Path.Combine(runner, name), true);
            }
            return Path.Combine(runner, "OpTicX.Cli.exe");
        }

        // Removes what earlier versions left: every folder under the updates root but keep (the runner of the last
        // update cannot delete itself), and installDir.old once the new install is in place (otherwise it is the copy Recover needs).
        public static void CleanOld(string updatesRoot, string installDir = null, string keep = null)
        {
            if (Directory.Exists(updatesRoot))
                foreach (var d in Directory.GetDirectories(updatesRoot))
                    if (keep == null || !string.Equals(Path.GetFileName(d), keep, StringComparison.OrdinalIgnoreCase))
                        try { Directory.Delete(d, true); } catch { } // still in use: the next update tries again
            if (installDir == null) return;
            var old = Path.GetFullPath(installDir).TrimEnd('\\', '/') + ".old";
            if (Directory.Exists(old) && File.Exists(Path.Combine(installDir, "OpTicXoptimizer.exe")))
                try { Directory.Delete(old, true); } catch { }
        }

        public string Stage(AvailableUpdate u)
        {
            _secure(Path.GetDirectoryName(Path.GetFullPath(_root).TrimEnd('\\', '/')));
            _secure(_root);
            CleanOld(_root, keep: u.Version.ToString(3));
            var dir = Path.Combine(_root, u.Version.ToString(3));
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            try
            {
                var manifestBytes = _source.Download(u.ManifestUrl);
                var sig = Encoding.ASCII.GetString(_source.Download(u.SigUrl));
                File.WriteAllBytes(Path.Combine(dir, UpdateChecker.ManifestName), manifestBytes);
                if (!UpdateSignature.Verify(manifestBytes, sig, _keys)) throw new UpdateRejectedException("signature");

                UpdateManifest m;
                try { m = UpdateManifest.Parse(manifestBytes); }
                catch (InvalidDataException e) { throw new UpdateRejectedException("version", e); }
                if (m.Version != u.Version.ToString(3) || !string.Equals(m.Zip, u.ZipName, StringComparison.OrdinalIgnoreCase))
                    throw new UpdateRejectedException("version");

                var zip = Path.Combine(dir, u.ZipName);
                File.WriteAllBytes(zip, _source.Download(u.ZipUrl));
                if (!string.Equals(SafeZip.Sha256(zip), m.Sha256, StringComparison.OrdinalIgnoreCase)) throw new UpdateRejectedException("hash");

                var staging = Path.Combine(dir, "staging");
                try { SafeZip.Extract(zip, staging); }
                catch (InvalidDataException e) { throw new UpdateRejectedException("zip", e); }
                foreach (var f in new[] { "OpTicXoptimizer.exe", "OpTicX.Cli.exe" })
                    if (!File.Exists(Path.Combine(staging, f))) throw new UpdateRejectedException("zip");
                return staging;
            }
            catch
            {
                try { Directory.Delete(dir, true); } catch { }
                throw;
            }
        }
    }
}
