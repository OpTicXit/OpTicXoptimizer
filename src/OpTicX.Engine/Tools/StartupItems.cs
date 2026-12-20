using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace OpTicX.Engine.Tools
{
    public class StartupItem
    {
        public string Name;       // registry value name or shortcut file name
        public string Command;
        public string Where;      // "HKCU Run", "HKLM Run", "HKLM Run32", "User folder", "All users folder"
        public bool Enabled;
        public bool Flagged;      // has a StartupApproved value; false = Windows never recorded a choice
    }

    public interface IStartupItems
    {
        IReadOnlyList<StartupItem> List();
        void SetEnabled(StartupItem item, bool enabled);
        // Removes the StartupApproved value, so the item is on again exactly as before anyone touched it.
        void ClearFlag(StartupItem item);
    }

    /// <summary>
    /// Programs that start with Windows. On/off is the same StartupApproved flag Task Manager writes: the program
    /// is not removed, and turning it back on restores it exactly.
    /// </summary>
    public class WindowsStartupItems : IStartupItems
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        class Source { public string Where; public RegistryHive Hive; public RegistryView View; public string Key; public string Folder; public string ApprovedName; }

        static IEnumerable<Source> Sources() => new[]
        {
            new Source { Where = "HKCU Run", Hive = RegistryHive.CurrentUser, View = RegistryView.Registry64, Key = RunKey, ApprovedName = "Run" },
            new Source { Where = "HKLM Run", Hive = RegistryHive.LocalMachine, View = RegistryView.Registry64, Key = RunKey, ApprovedName = "Run" },
            new Source { Where = "HKLM Run32", Hive = RegistryHive.LocalMachine, View = RegistryView.Registry32, Key = RunKey, ApprovedName = "Run32" },
            new Source { Where = "User folder", Hive = RegistryHive.CurrentUser, Folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup), ApprovedName = "StartupFolder" },
            new Source { Where = "All users folder", Hive = RegistryHive.LocalMachine, Folder = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), ApprovedName = "StartupFolder" },
        };

        // First byte even (02, 06) = on; odd (03, 07) = off. No value = on.
        public static bool IsEnabled(byte[] approved) => approved == null || approved.Length == 0 || (approved[0] & 1) == 0;

        public static byte[] Flag(bool enabled, DateTime utcNow)
        {
            var b = new byte[12];
            b[0] = (byte)(enabled ? 2 : 3);
            if (!enabled) BitConverter.GetBytes(utcNow.ToFileTimeUtc()).CopyTo(b, 4); // when it was turned off, as Task Manager does
            return b;
        }

        public IReadOnlyList<StartupItem> List()
        {
            var list = new List<StartupItem>();
            foreach (var s in Sources())
            {
                var entries = new List<KeyValuePair<string, string>>();
                try
                {
                    if (s.Folder != null)
                    {
                        if (Directory.Exists(s.Folder))
                            foreach (var f in Directory.GetFiles(s.Folder).Where(f => !Path.GetFileName(f).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                                entries.Add(new KeyValuePair<string, string>(Path.GetFileName(f), f));
                    }
                    else
                        using (var b = RegistryKey.OpenBaseKey(s.Hive, s.View))
                        using (var k = b.OpenSubKey(s.Key))
                            if (k != null) foreach (var n in k.GetValueNames().Where(n => n.Length > 0)) entries.Add(new KeyValuePair<string, string>(n, k.GetValue(n)?.ToString()));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException) { continue; }
                using (var b = RegistryKey.OpenBaseKey(s.Hive, RegistryView.Registry64))
                using (var a = b.OpenSubKey(Approved + s.ApprovedName))
                    foreach (var e in entries)
                        list.Add(new StartupItem { Name = e.Key, Command = e.Value, Where = s.Where, Enabled = IsEnabled(a?.GetValue(e.Key) as byte[]), Flagged = a?.GetValue(e.Key) != null });
            }
            return list;
        }

        public void SetEnabled(StartupItem item, bool enabled)
        {
            var s = Sources().First(x => x.Where == item.Where);
            using (var b = RegistryKey.OpenBaseKey(s.Hive, RegistryView.Registry64))
            using (var a = b.CreateSubKey(Approved + s.ApprovedName))
                a.SetValue(item.Name, Flag(enabled, DateTime.UtcNow), RegistryValueKind.Binary);
            item.Enabled = enabled; item.Flagged = true;
        }

        public void ClearFlag(StartupItem item)
        {
            var s = Sources().First(x => x.Where == item.Where);
            using (var b = RegistryKey.OpenBaseKey(s.Hive, RegistryView.Registry64))
            using (var a = b.OpenSubKey(Approved + s.ApprovedName, true))
                a?.DeleteValue(item.Name, false);
            item.Enabled = true; item.Flagged = false;
        }
    }
}
