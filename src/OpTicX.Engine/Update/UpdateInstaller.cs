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

        public UpdateInstaller(IUpdateSource source, string updatesRoot, IReadOnlyList<string> publicKeys)
        {
            _source = source; _root = updatesRoot; _keys = publicKeys;
        }

        public string Stage(AvailableUpdate u)
        {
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
