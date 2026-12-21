using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Install
{
    /// <summary>Installers that came on the OpTicX ISO, so the welcome needs no internet. In a folder of Windows only administrators can write.</summary>
    public class OfflinePrograms
    {
        public static readonly string DefaultDir = Path.Combine(Path.GetDirectoryName(IsoProfile.DefaultFile), "programs");

        readonly ICommandRunner _run;
        readonly string _dir;
        readonly bool _spanish;

        public OfflinePrograms(ICommandRunner run, string dir, bool spanish) { _run = run; _dir = dir; _spanish = spanish; }

        // Each step: a file of the folder and its silent arguments. The first file must be there; later ones come out of it.
        string[][] Steps(string id)
        {
            switch (id)
            {
                case "Microsoft.VCRedist.2015+.x64": return new[] { new[] { "VC_redist.x64.exe", "/install /quiet /norestart" } };
                case "Microsoft.VCRedist.2015+.x86": return new[] { new[] { "VC_redist.x86.exe", "/install /quiet /norestart" } };
                case "Microsoft.DirectX": return new[] { new[] { "directx_Jun2010_redist.exe", "/Q /C /T:\"" + Path.Combine(_dir, "directx") + "\"" }, new[] { @"directx\DXSETUP.exe", "/silent" } };
                case "RARLab.WinRAR": return new[] { new[] { _spanish ? "winrar-es.exe" : "winrar-en.exe", "-s1" } };
                case "Guru3D.Afterburner": return new[] { new[] { "MSIAfterburnerSetup.exe", "/S" } };
                case "Valve.Steam": return new[] { new[] { "SteamSetup.exe", "/S" } };
                default: return null;
            }
        }

        public bool Has(string id) => Steps(id) is var s && s != null && File.Exists(Path.Combine(_dir, s[0][0]));

        /// <summary>Null = done; else the exit code.</summary>
        public string Install(string id)
        {
            foreach (var s in Steps(id))
            {
                var code = _run.Run(Path.Combine(_dir, s[0]), s[1]).ExitCode;
                // 3010, 1641: done, restart pending. 1638: a newer version is already there.
                if (code != 0 && code != 3010 && code != 1641 && code != 1638) return code.ToString();
            }
            return null;
        }

        /// <summary>The space comes back once the welcome has used them.</summary>
        public void Remove() { try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
