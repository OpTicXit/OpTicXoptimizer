using System;
using System.Management;
using System.Threading.Tasks;

namespace OpTicX.Engine.Engine
{
    public static class RestorePoint
    {
        static readonly TimeSpan Limit = TimeSpan.FromMinutes(3);

        // Never throws. Windows gives no time limit for this call: past ours it counts as not created and Windows goes on by itself.
        public static bool TryCreate(string description, Action<string> log) => Within(Limit, () => Create(description, log), log);

        public static bool Within(TimeSpan limit, Func<bool> create, Action<string> log)
        {
            var t = Task.Run(create);
            if (t.Wait(limit)) return t.Result;
            try { log("restore point failed: no answer from Windows in " + limit.TotalSeconds + " s"); } catch { }
            return false;
        }

        // 12 = MODIFY_SETTINGS, 100 = BEGIN_SYSTEM_CHANGE.
        static bool Create(string description, Action<string> log)
        {
            try
            {
                using (var sr = new ManagementClass(@"root\default", "SystemRestore", null))
                using (var args = sr.GetMethodParameters("CreateRestorePoint"))
                {
                    args["Description"] = description;
                    args["RestorePointType"] = 12;
                    args["EventType"] = 100;
                    using (var res = sr.InvokeMethod("CreateRestorePoint", args, null))
                    {
                        var rc = Convert.ToUInt32(res["ReturnValue"]);
                        if (rc == 0) return true;
                        log("restore point failed: CreateRestorePoint returned " + rc);
                        return false;
                    }
                }
            }
            catch (Exception e)
            {
                try { log("restore point failed: " + (string.IsNullOrWhiteSpace(e.Message) ? e.GetType().Name + " 0x" + e.HResult.ToString("X8") : e.Message)); } catch { }
                return false;
            }
        }
    }
}
