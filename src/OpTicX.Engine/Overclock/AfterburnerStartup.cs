using System;
using System.IO;

namespace OpTicX.Engine.Overclock
{
    public enum StartupApply { Off, On, Unknown }

    public static class AfterburnerStartup
    {
        // Seen on a real PC: with nothing applied at sign-in, [Startup] still has «Format=2» once a profile has been saved, and its settings are empty.
        public static StartupApply Read(string installDir, Func<string, string[]> listFiles, Func<string, string> readText)
        {
            try
            {
                var files = listFiles(Path.Combine(installDir, "Profiles"));
                var any = false;
                if (files != null)
                    foreach (var f in files)
                    {
                        var n = Path.GetFileName(f);
                        if (!n.StartsWith("VEN_", StringComparison.OrdinalIgnoreCase) || !n.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)) continue;
                        any = true;
                        if (HasStartup(readText(f))) return StartupApply.On;
                    }
                return any ? StartupApply.Off : StartupApply.Unknown;
            }
            catch (Exception) { return StartupApply.Unknown; }
        }

        static bool HasStartup(string text)
        {
            var inside = false;
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("[")) { inside = line.Equals("[Startup]", StringComparison.OrdinalIgnoreCase); continue; }
                var eq = line.IndexOf('=');
                if (inside && eq > 0 && !line.Substring(0, eq).Trim().Equals("Format", StringComparison.OrdinalIgnoreCase) && line.Substring(eq + 1).Trim().Length > 0) return true;
            }
            return false;
        }
    }
}
