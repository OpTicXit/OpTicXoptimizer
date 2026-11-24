using System;
using System.IO;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    // Task Scheduler COM API (language independent, no schtasks.exe).
    public class ComTaskScheduler : ITaskScheduler
    {
        const int NotFound = unchecked((int)0x80070002), PathNotFound = unchecked((int)0x80070003);

        public bool? IsEnabled(string path)
        {
            dynamic task = GetTask(path);
            if (task == null) return null;
            try { return (bool)task.Enabled; }
            finally { Marshal.FinalReleaseComObject(task); }
        }

        public void SetEnabled(string path, bool enabled)
        {
            dynamic task = GetTask(path);
            if (task == null) throw new InvalidOperationException("Task not found: " + path);
            try { task.Enabled = enabled; }
            finally { Marshal.FinalReleaseComObject(task); }
        }

        // Returns null only for the COM "file/path not found" errors; caller releases the task.
        static dynamic GetTask(string path)
        {
            int i = path.LastIndexOf('\\');
            string folderPath = i <= 0 ? "\\" : path.Substring(0, i), name = path.Substring(i + 1);
            dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            dynamic folder = null;
            try
            {
                svc.Connect();
                folder = svc.GetFolder(folderPath);
                return folder.GetTask(name);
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
