using System;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>The right-click menu of the desktop and of folders: OpTicX's own shortcuts to Windows tools, and Windows 11's full menu. For this user only.</summary>
    public class DesktopMenu
    {
        const string Root = @"HKCU\Software\Classes\Directory\Background\shell\OpTicX";
        // Empty server for Windows 11's short menu: Explorer falls back to the full one.
        const string Short = @"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";

        // Text key "Menu.<id>", command, icon. No command = a submenu with the ones that follow, up to the next null.
        static readonly string[][] Entries =
        {
            new[] { "open", "{exe}", "{exe}" },
            new[] { "capture", "explorer.exe ms-screenclip:", "SnippingTool.exe" },
            new[] { "tools", null, "imageres.dll,-114" },
            new[] { "taskmgr", "taskmgr.exe", "taskmgr.exe" },
            new[] { "cmd", "cmd.exe", "cmd.exe" },
            new[] { "powershell", "powershell.exe", "powershell.exe" },
            new[] { "devices", "mmc.exe devmgmt.msc", "devmgr.dll,-201" },
            new[] { "services", "mmc.exe services.msc", "filemgmt.dll,-236" },
            new[] { "regedit", "regedit.exe", "regedit.exe" },
            new[] { "sysinfo", "msinfo32.exe", "msinfo32.exe" },
            null,
            new[] { "settings", null, "shell32.dll,-16826" },
            new[] { "allsettings", "explorer.exe ms-settings:", null },
            new[] { "display", "explorer.exe ms-settings:display", null },
            new[] { "network", "explorer.exe ms-settings:network", null },
            new[] { "apps", "explorer.exe ms-settings:appsfeatures", null },
            new[] { "energy", "control.exe powercfg.cpl", null },
            new[] { "control", "control.exe", "control.exe" },
            null,
            new[] { "fix", null, "cleanmgr.exe" },
            new[] { "explorer", "cmd.exe /c taskkill /f /im explorer.exe & start explorer.exe", "explorer.exe" },
            new[] { "icons", "ie4uinit.exe -show", null },
            new[] { "clean", "cleanmgr.exe", "cleanmgr.exe" },
            null,
            new[] { "power", null, "shell32.dll,-28" },
            new[] { "lock", "rundll32.exe user32.dll,LockWorkStation", null },
            // Without /f: a program with unsaved work can still stop it.
            new[] { "restart", "shutdown.exe /r /t 0", null },
            new[] { "recovery", "shutdown.exe /r /o /t 0", null },
            new[] { "off", "shutdown.exe /s /t 0", null },
            null,
        };

        readonly IRegistry _reg;
        readonly string _exe;

        public DesktopMenu(IRegistry reg, string exe) { _reg = reg; _exe = exe; }

        public bool IsOn => _reg.GetValue(Root, "MUIVerb") != null;
        public bool IsFull => _reg.GetValue(Short + @"\InprocServer32", "") != null;

        public void Set(bool on, Func<string, string> text = null)
        {
            _reg.DeleteKey(Root);
            if (!on) return;
            void Write(string key, string name, string value) => _reg.SetValue(key, name, value, RegistryValueKind.String);
            Write(Root, "Icon", _exe);
            Write(Root, "SubCommands", ""); // empty: the entries are the subkeys below
            string parent = Root; var n = 10; var saved = 0;
            foreach (var e in Entries)
            {
                if (e == null) { parent = Root; n = saved; continue; }
                var key = parent + @"\shell\" + n++; // two digits: Explorer sorts them by name
                Write(key, "MUIVerb", text("Menu." + e[0]));
                if (e[2] != null) Write(key, "Icon", e[2].Replace("{exe}", _exe));
                if (e[1] != null) { Write(key + @"\command", "", e[1].Replace("{exe}", "\"" + _exe + "\"")); continue; }
                Write(key, "SubCommands", "");
                parent = key; saved = n; n = 10;
            }
            Write(Root, "MUIVerb", "OpTicX"); // last: it is what says the menu is on
        }

        public void SetFull(bool on)
        {
            if (on) _reg.SetValue(Short + @"\InprocServer32", "", "", RegistryValueKind.String);
            else _reg.DeleteKey(Short);
        }
    }
}
