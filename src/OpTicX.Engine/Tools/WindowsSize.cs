using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    public class SizeResult { public string Error; public long Freed; }

    /// <summary>Makes the installed Windows smaller with its own two tools: compressed system files (compact.exe) and old copies of updates (DISM). Neither deletes anything in use.</summary>
    public class WindowsSize
    {
        /// <summary>Undoing takes back what was saved: below this it could fill the disk.</summary>
        public const long RoomToUndo = 10L << 30;

        readonly ICommandRunner slow;
        readonly Func<bool?> compacted;
        readonly Func<long> free;

        public WindowsSize(ICommandRunner slow, Func<bool?> compacted = null, Func<long> free = null)
        { this.slow = slow; this.compacted = compacted ?? FromFiles; this.free = free ?? FreeBytes; }

        /// <summary>Null = Windows did not say.</summary>
        public bool? Compacted() { try { return compacted(); } catch (Exception) { return null; } }
        public bool RoomForUndo() { try { return free() >= RoomToUndo; } catch (Exception) { return false; } }

        public SizeResult Compact(bool on) => Measured(() =>
        {
            var r = slow.Run("compact.exe", "/CompactOS:" + (on ? "always" : "never"));
            if (r.ExitCode != 0) return "compact.exe: " + r.ExitCode;
            var now = Compacted();
            return now == null || now == on ? null : "compact.exe: no change"; // it answers 0 even when Windows refused
        });

        /// <summary>Copies of files that updates already replaced. Without /ResetBase: installed updates can still be removed.</summary>
        public SizeResult CleanStore() => Measured(() =>
        {
            var r = slow.Run("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup");
            return r.ExitCode == 0 || r.ExitCode == 3010 ? null : "dism.exe: " + r.ExitCode;
        });

        SizeResult Measured(Func<string> work)
        {
            long before = 0; try { before = free(); } catch (Exception) { }
            var res = new SizeResult();
            try { res.Error = work(); } catch (Exception e) { res.Error = e.Message; }
            try { res.Freed = free() - before; } catch (Exception) { }
            return res;
        }

        static long FreeBytes() => new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace;

        [DllImport("wofutil.dll", CharSet = CharSet.Unicode)]
        static extern int WofIsExternalFile(string path, [MarshalAs(UnmanagedType.Bool)] out bool external, out uint provider, IntPtr info, IntPtr length);

        // The program's own answer is in the language of Windows, so this looks at the files: most of these compressed = compacted.
        static bool? FromFiles()
        {
            var seen = new List<bool>();
            foreach (var n in new[] { "ntdll.dll", "kernel32.dll", "shell32.dll", "explorerframe.dll", "notepad.exe", "cmd.exe", "mshtml.dll" })
            {
                var f = Path.Combine(Environment.SystemDirectory, n);
                if (File.Exists(f) && WofIsExternalFile(f, out var ext, out _, IntPtr.Zero, IntPtr.Zero) == 0) seen.Add(ext);
            }
            return seen.Count == 0 ? (bool?)null : seen.Count(x => x) * 2 > seen.Count;
        }
    }
}
