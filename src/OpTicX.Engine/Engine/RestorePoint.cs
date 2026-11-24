using System;
using System.Management;

namespace OpTicX.Engine.Engine
{
    public static class RestorePoint
    {
        // Never throws. 12 = MODIFY_SETTINGS, 100 = BEGIN_SYSTEM_CHANGE.
        public static bool TryCreate(string description, Action<string> log)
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
                try { log("restore point failed: " + e.Message); } catch { }
                return false;
            }
        }
    }
}
