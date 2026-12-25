using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;

namespace OpTicX.Engine.Install
{
    public interface IStartupTask
    {
        /// <summary>False when the app does not run from its installed folder.</summary>
        bool Available { get; }
        bool IsOn { get; }
        void Set(bool on);
    }

    /// <summary>Opens the app, hidden, when this user signs in. Windows never starts an administrator app from the Run key, so it is a scheduled task.</summary>
    public class StartupTask : IStartupTask
    {
        public const string Name = "OpTicXoptimizer startup", HiddenArg = "--hidden";
        // Once, after the restart that ends the welcome of an OpTicX ISO install.
        public const string ReadyName = "OpTicXoptimizer ready", ReadyArg = "--ready";
        // Once, after the restart that follows a profile, to check that Windows kept it.
        public const string ConfirmName = "OpTicXoptimizer confirm", ConfirmArg = "--confirm";
        // Every sign-in, without a window: puts back what Windows undid and closes.
        public const string KeepName = "OpTicXoptimizer keep", KeepArg = "--keep";
        // Only while an update is replacing files: finishes it if the power goes.
        public const string UpdateName = "OpTicXoptimizer update";
        const int NotFound = unchecked((int)0x80070002);
        readonly string _exe, _installDir, _name, _arg;

        public StartupTask(string exe, string installDir, string name = Name, string arg = HiddenArg) { _exe = exe; _installDir = installDir; _name = name; _arg = arg; }
        static readonly string DefaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OpTicXoptimizer");
        public static StartupTask CreateDefault(string exe) => new StartupTask(exe, DefaultDir);
        public static StartupTask Confirm(string exe) => new StartupTask(exe, DefaultDir, ConfirmName, ConfirmArg);
        public static StartupTask Keep(string exe) => new StartupTask(exe, DefaultDir, KeepName, KeepArg);
        public static StartupTask Ready(string exe) => new StartupTask(exe, DefaultDir, ReadyName, ReadyArg);

        // A task with administrator rights for an exe anyone can replace would hand those rights to anyone.
        public bool Available => string.Equals(Path.GetDirectoryName(Path.GetFullPath(_exe)), Path.GetFullPath(_installDir), StringComparison.OrdinalIgnoreCase);

        public bool IsOn => Work(folder =>
        {
            dynamic t = null;
            try { t = folder.GetTask(_name); return (bool)t.Enabled; }
            catch (FileNotFoundException) { return false; }
            catch (COMException e) when (e.HResult == NotFound) { return false; }
            finally { if (t != null) Marshal.FinalReleaseComObject(t); }
        });

        public void Set(bool on)
        {
            if (!on) { Remove(_name); return; }
            if (!Available) throw new InvalidOperationException("the app is not in its installed folder");
            string sid; using (var id = WindowsIdentity.GetCurrent()) sid = id.User.Value;
            Work(folder => { Marshal.FinalReleaseComObject(folder.RegisterTask(_name, Xml(_exe, sid, _arg), 6 /* create or update */, null, null, 3 /* only while signed in */, null)); return true; });
        }

        /// <summary>For the installed app, Windows itself finishes it before anyone signs in. A copy from the ZIP is in a folder of the user's, so it is done as that user.</summary>
        public static void FinishUpdate(string exe, string args, bool installed)
        {
            string sid; using (var id = WindowsIdentity.GetCurrent()) sid = id.User.Value;
            Work(folder => { Marshal.FinalReleaseComObject(folder.RegisterTask(UpdateName, UpdateXml(exe, args, installed ? null : sid), 6, null, null, installed ? 5 /* service account */ : 3, null)); return true; });
        }

        // Also at sign-in: after a shutdown with fast startup, Windows does not count the next start as a boot.
        public static string UpdateXml(string exe, string args, string sid) => Task(
            (sid == null ? "<BootTrigger><Enabled>true</Enabled></BootTrigger>" : "") + "<LogonTrigger><Enabled>true</Enabled>" + (sid == null ? "" : "<UserId>" + sid + "</UserId>") + "</LogonTrigger>",
            sid == null ? "<UserId>S-1-5-18</UserId>" : "<UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType>", exe, SecurityElement.Escape(args));

        public static void Remove(string name = Name) => Work(folder =>
        {
            try { folder.DeleteTask(name, 0); }
            catch (FileNotFoundException) { }
            catch (COMException e) when (e.HResult == NotFound) { }
            return true;
        });

        static bool Work(Func<dynamic, bool> work)
        {
            dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)), folder = null;
            try { svc.Connect(); folder = svc.GetFolder("\\"); return work(folder); }
            finally { if (folder != null) Marshal.FinalReleaseComObject(folder); Marshal.FinalReleaseComObject(svc); }
        }

        // On battery too, with no time limit: Windows' defaults would skip it on an unplugged laptop and close the app after three days.
        public static string Xml(string exe, string sid, string arg = HiddenArg) => Task(
            "<LogonTrigger><Enabled>true</Enabled><UserId>" + sid + "</UserId><Delay>" + (arg == KeepArg ? "PT1M" : "PT10S") + "</Delay></LogonTrigger>",
            "<UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType>", exe, arg);

        static string Task(string triggers, string who, string exe, string arg) =>
            "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
            + "<Triggers>" + triggers + "</Triggers>"
            + "<Principals><Principal id=\"Author\">" + who + "<RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
            + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
            + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>"
            + "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>" + arg + "</Arguments></Exec></Actions></Task>";
    }
}
