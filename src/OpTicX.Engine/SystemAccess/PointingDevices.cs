using System;
using System.Collections.Generic;
using System.Management;

namespace OpTicX.Engine.SystemAccess
{
    public class PointingDeviceInfo { public string Name, Manufacturer, Status; public bool Ok; }

    public static class PointingDevices
    {
        // Mice and touchpads Windows knows (Device Manager). Status "OK" means the driver reports no problem.
        public static IReadOnlyList<PointingDeviceInfo> List()
        {
            var list = new List<PointingDeviceInfo>();
            using (var q = new ManagementObjectSearcher("SELECT Name, Manufacturer, Status FROM Win32_PointingDevice"))
                foreach (ManagementObject o in q.Get())
                    using (o)
                    {
                        var st = Convert.ToString(o["Status"]);
                        list.Add(new PointingDeviceInfo { Name = Convert.ToString(o["Name"]), Manufacturer = Convert.ToString(o["Manufacturer"]), Status = st, Ok = string.Equals(st, "OK", StringComparison.OrdinalIgnoreCase) });
                    }
            return list;
        }
    }
}
