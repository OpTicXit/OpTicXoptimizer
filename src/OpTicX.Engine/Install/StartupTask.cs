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
        const int NotFound = unchecked((int)0x80070002);
        readonly string _exe, _installDir;

        public StartupTask(string exe, string installDir) { _exe = exe; _installDir = installDir; }
        public static StartupTask CreateDefault(string exe) => new StartupTask(exe, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OpTicXoptimizer"));

        // A task with administrator rights for an exe anyone can replace would hand those rights to anyone.
        public bool Available => string.Equals(Path.GetDirectoryName(Path.GetFullPath(_exe)), Path.GetFullPath(_installDir), StringComparison.OrdinalIgnoreCase);

        public bool IsOn => Work(folder =>
        {
            dynamic t = null;
            try { t = folder.GetTask(Name); return (bool)t.Enabled; }
            catch (FileNotFoundException) { return false; }
            catch (COMException e) when (e.HResult == NotFound) { return false; }
            finally { if (t != null) Marshal.FinalReleaseComObject(t); }
        });

        public void Set(bool on)
        {
            if (!on) { Remove(); return; }
            if (!Available) throw new InvalidOperationException("the app is not in its installed folder");
            string sid; using (var id = WindowsIdentity.GetCurrent()) sid = id.User.Value;
            Work(folder => { Marshal.FinalReleaseComObject(folder.RegisterTask(Name, Xml(_exe, sid), 6 /* create or update */, null, null, 3 /* only while signed in */, null)); return true; });
        }

        public static void Remove() => Work(folder =>
        {
            try { folder.DeleteTask(Name, 0); }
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
        public static string Xml(string exe, string sid) =>
            "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
            + "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>"
            + "<Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
            + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
            + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>"
            + "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>" + HiddenArg + "</Arguments></Exec></Actions></Task>";
    }
}
