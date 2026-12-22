using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>One thing the Cleanup page can delete. Never downloads, documents or browser data.</summary>
    public class CleanArea
    {
        public string Id;
        public bool OnByDefault;
        public Func<CleanResult> Scan, Clean;
        public Func<string> Blocked = () => null; // text key of why it cannot run now; null = it can
    }

    public static class Cleaner
    {
        public static IReadOnlyList<CleanArea> DefaultAreas(ICommandRunner commands, IRegistry reg)
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var drive = Path.GetPathRoot(win);
            var wer = @"Microsoft\Windows\WER\";
            var old = Path.Combine(drive, "Windows.old");
            return new[]
            {
                Files("temp", true, TimeSpan.FromDays(1), null, TempCleaner.DefaultFolders()),
                Files("reports", true, TimeSpan.Zero, null, new[] { Path.Combine(common, wer + "ReportArchive"), Path.Combine(common, wer + "ReportQueue"),
                    Path.Combine(local, wer + "ReportArchive"), Path.Combine(local, wer + "ReportQueue"), Path.Combine(local, "CrashDumps") }),
                Files("thumbnails", true, TimeSpan.Zero, "thumbcache_*.db", new[] { Path.Combine(local, @"Microsoft\Windows\Explorer") }),
                // A half-installed update still needs its files.
                Files("updates", true, TimeSpan.FromDays(1), null, new[] { Path.Combine(win, @"SoftwareDistribution\Download") }, () => PendingRestart.Any(reg) ? "Clean.Blocked.Restart" : null),
                Files("apps", false, TimeSpan.Zero, null, new[] { "discord", "discordptb", "discordcanary" }.SelectMany(a => new[] { "Cache", "Code Cache", "GPUCache" }.Select(c => Path.Combine(roaming, a, c)))
                    .Concat(new[] { Path.Combine(local, @"Microsoft\Windows\INetCache") })),
                new CleanArea { Id = "recycle", Scan = RecycleBin.Query, Clean = RecycleBin.Empty },
                Files("shaders", false, TimeSpan.Zero, null, new[] { Path.Combine(local, "D3DSCache"), Path.Combine(local, @"NVIDIA\DXCache"), Path.Combine(local, @"NVIDIA\GLCache"),
                    Path.Combine(local, @"AMD\DxCache"), Path.Combine(local, @"AMD\DxcCache"), Path.Combine(local, @"AMD\VkCache") }),
                new CleanArea
                {
                    Id = "windows-old",
                    Scan = () => new TempCleaner(new[] { old }, TimeSpan.Zero).Scan(),
                    // Windows' own cleaner: the folder belongs to the system and has files nobody else may delete.
                    Clean = () => WindowsOld(commands, reg, () => Directory.Exists(old) ? new TempCleaner(new[] { old }, TimeSpan.Zero).Scan() : new CleanResult()),
                    Blocked = () => Directory.Exists(old) ? null : "Clean.Blocked.None",
                },
            };
        }

        public static CleanArea Files(string id, bool on, TimeSpan minAge, string pattern, IEnumerable<string> folders, Func<string> blocked = null)
        {
            var list = folders.ToList();
            return new CleanArea
            {
                Id = id, OnByDefault = on, Blocked = blocked ?? (() => null),
                Scan = () => new TempCleaner(list, minAge, null, pattern).Scan(),
                Clean = () => new TempCleaner(list, minAge, null, pattern).Clean(),
            };
        }

        const string Caches = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\";

        static CleanResult WindowsOld(ICommandRunner commands, IRegistry reg, Func<CleanResult> scan)
        {
            var before = scan();
            // Set 707 only ever contains this category, so /sagerun:707 cannot touch anything else.
            reg.SetValue(Caches + "Previous Installations", "StateFlags0707", 2, RegistryValueKind.DWord);
            try { commands.Run("cleanmgr.exe", "/sagerun:707"); }
            finally { reg.DeleteValue(Caches + "Previous Installations", "StateFlags0707"); }
            var after = scan();
            return new CleanResult { Files = Math.Max(0, before.Files - after.Files), Bytes = Math.Max(0, before.Bytes - after.Bytes), Skipped = after.Files };
        }
    }

    public static class TestMode
    {
        // Windows started accepting drivers without a real signature (bcdedit testsigning): several anti-cheats refuse to run.
        public static bool On(IRegistry reg)
        {
            try { return (reg.GetValue(@"HKLM\SYSTEM\CurrentControlSet\Control", "SystemStartOptions") as string ?? "").ToUpperInvariant().Split(' ', '/').Contains("TESTSIGNING"); }
            catch (Exception) { return false; }
        }
    }

    public static class PendingRestart
    {
        // Windows Update or a component change is waiting for a restart.
        public static bool Any(IRegistry reg)
        {
            try
            {
                return reg.GetSubKeyNames(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing").Contains("RebootPending", StringComparer.OrdinalIgnoreCase)
                    || reg.GetSubKeyNames(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update").Contains("RebootRequired", StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }
    }

    static class RecycleBin
    {
        [StructLayout(LayoutKind.Sequential)] struct Info { public int Size; public long Bytes; public long Items; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref Info info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr window, string root, uint flags);

        public static CleanResult Query()
        {
            var i = new Info { Size = Marshal.SizeOf(typeof(Info)) };
            return SHQueryRecycleBin(null, ref i) == 0 ? new CleanResult { Files = (int)Math.Min(int.MaxValue, i.Items), Bytes = i.Bytes } : new CleanResult();
        }

        public static CleanResult Empty()
        {
            var before = Query();
            if (before.Files == 0) return before;
            SHEmptyRecycleBin(IntPtr.Zero, null, 7); // no confirmation, progress or sound: the page already asked
            var after = Query();
            return new CleanResult { Files = before.Files - after.Files, Bytes = before.Bytes - after.Bytes, Skipped = after.Files };
        }
    }
}
