using System;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;

namespace OpTicX.Engine.Overclock
{
    public interface IStabilityEvents { bool CrashSince(DateTime utc); }

    // Display 4101 (driver reset) or Kernel-Power 41 (unexpected reboot) in the System log.
    public class EventLogStability : IStabilityEvents
    {
        readonly Action<string> _log;
        public EventLogStability(Action<string> log) { _log = log ?? (_ => { }); }

        public bool CrashSince(DateTime utc)
        {
            try
            {
                var t = utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
                var q = "*[System[((Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41)) and TimeCreated[@SystemTime>='" + t + "']]]";
                using (var r = new EventLogReader(new EventLogQuery("System", PathType.LogName, q)))
                using (var e = r.ReadEvent())
                    return e != null;
            }
            catch (Exception ex)
            {
                try { _log("stability | event log read failed | " + ex.Message); } catch { }
                return false;
            }
        }
    }
}
