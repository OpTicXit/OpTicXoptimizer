using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    // Task Scheduler COM API (language independent, no schtasks.exe).
    public class ComTaskScheduler : ITaskScheduler, ITaskNames
    {
        public System.Collections.Generic.IReadOnlyList<string> StartingWith(string path)
        {
            var found = new System.Collections.Generic.List<string>();
            var i = path.LastIndexOf('\\');
            string folderPath = i <= 0 ? "\\" : path.Substring(0, i), start = path.Substring(i + 1);
            var svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            object folder = null, tasks = null;
            try
            {
                Call(svc, "Connect", BindingFlags.InvokeMethod);
                folder = Call(svc, "GetFolder", BindingFlags.InvokeMethod, folderPath);
                tasks = Call(folder, "GetTasks", BindingFlags.InvokeMethod, 1); // hidden ones too
                foreach (var t in (System.Collections.IEnumerable)tasks)
                    try { var name = (string)Call(t, "Name", BindingFlags.GetProperty); if (name.StartsWith(start, StringComparison.OrdinalIgnoreCase)) found.Add((folderPath == "\\" ? "" : folderPath) + "\\" + name); }
                    finally { Marshal.FinalReleaseComObject(t); }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (COMException e) when (e.HResult == NotFound || e.HResult == PathNotFound) { }
            finally { foreach (var o in new[] { tasks, folder, svc }) if (o != null) Marshal.FinalReleaseComObject(o); }
            return found;
        }

        const int NotFound = unchecked((int)0x80070002), PathNotFound = unchecked((int)0x80070003);

        public bool? IsEnabled(string path)
        {
            var task = GetTask(path);
            if (task == null) return null;
            try { return (bool)Call(task, "Enabled", BindingFlags.GetProperty); }
            finally { Marshal.FinalReleaseComObject(task); }
        }

        public void SetEnabled(string path, bool enabled)
        {
            var task = GetTask(path);
            if (task == null) throw new InvalidOperationException("Task not found: " + path);
            try { Call(task, "Enabled", BindingFlags.SetProperty, enabled); }
            finally { Marshal.FinalReleaseComObject(task); }
        }

        // By name, without "dynamic": the first dynamic call takes half a second to get ready, and the first reading waits for it.
        static object Call(object o, string name, BindingFlags kind, params object[] args)
        {
            try { return o.GetType().InvokeMember(name, kind, null, o, args, CultureInfo.InvariantCulture); }
            catch (TargetInvocationException e) when (e.InnerException != null) { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
        }

        // Returns null only for the COM "file/path not found" errors; caller releases the task.
        static object GetTask(string path)
        {
            int i = path.LastIndexOf('\\');
            string folderPath = i <= 0 ? "\\" : path.Substring(0, i), name = path.Substring(i + 1);
            var svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            object folder = null;
            try
            {
                Call(svc, "Connect", BindingFlags.InvokeMethod);
                folder = Call(svc, "GetFolder", BindingFlags.InvokeMethod, folderPath);
                return Call(folder, "GetTask", BindingFlags.InvokeMethod, name);
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (COMException e) when (e.HResult == NotFound || e.HResult == PathNotFound) { return null; }
            finally
            {
                if (folder != null) Marshal.FinalReleaseComObject(folder);
                Marshal.FinalReleaseComObject(svc);
            }
        }
    }
}
