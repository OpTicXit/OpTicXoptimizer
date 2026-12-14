using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    public enum ObsProblem { None, Gpu, Encoder, Network }

    /// <summary>One recording or stream, as OBS Studio summed it up in its own log. The three figures are % of frames.</summary>
    public class ObsSession
    {
        // The same limits OBS uses in its Stats window: yellow above 1 %, red above 5 %.
        public const double Warn = 1, Bad = 5;

        public DateTime Start;
        public TimeSpan Length;
        public bool Streamed, Recorded;
        /// <summary>The graphics card did not draw them in time.</summary>
        public double Lagged;
        /// <summary>The encoder did not finish them in time.</summary>
        public double Skipped;
        /// <summary>The connection did not send them.</summary>
        public double Dropped;
        /// <summary>The processor did the encoding (x264).</summary>
        public bool CpuEncoder;
        public bool? Admin;

        public double Worst => Math.Max(Lagged, Math.Max(Skipped, Dropped));
        // A card that cannot keep up delays the encoder too, so it goes first on a tie.
        public ObsProblem Problem => Worst <= Warn ? ObsProblem.None : Lagged == Worst ? ObsProblem.Gpu : Skipped == Worst ? ObsProblem.Encoder : ObsProblem.Network;
    }

    /// <summary>Reads the logs OBS Studio leaves in the user's folder. Read only, no connection to OBS and no password.</summary>
    public static class ObsLogs
    {
        static readonly Regex Line = new Regex(@"^(\d\d:\d\d:\d\d\.\d\d\d): (.*)$"), Percent = new Regex(@"\(([\d.,]+)%\)\s*$"), Encoder = new Regex(@"^\[([^:\]]+): '[^']*'\] settings:");

        public static string DefaultDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio", "logs");

        /// <summary>The newest sessions of at least half a minute, newest first. The one still running is left out: OBS writes its figures at the end.</summary>
        public static IReadOnlyList<ObsSession> Read(string dir, int max = 6)
        {
            var found = new List<ObsSession>();
            if (dir == null || !Directory.Exists(dir)) return found;
            // Names are dates: "2026-01-31 20-15-00.txt".
            foreach (var file in Directory.GetFiles(dir, "*.txt").OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Take(20))
            {
                if (!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file), "yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var opened)) continue;
                try { found.AddRange(Parse(Lines(file), opened).Where(s => s.Length.TotalSeconds >= 30).Reverse()); }
                catch (IOException) { continue; }
                if (found.Count >= max) break;
            }
            return found.Take(max).ToList();
        }

        /// <summary>Encoders OBS listed the last time it opened: what this version can really use on this PC.</summary>
        public static IReadOnlyList<string> Encoders(string dir)
        {
            if (dir == null || !Directory.Exists(dir)) return new string[0];
            foreach (var file in Directory.GetFiles(dir, "*.txt").OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Take(5))
                try
                {
                    // "\t- obs_nvenc_h264_tex (NVIDIA NVENC H.264)"
                    var found = Lines(file).Select(l => Regex.Match(l, @"^[\d:.]+: \t- ([a-z0-9_]+) \(")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
                    if (found.Count > 0) return found;
                }
                catch (IOException) { }
            return new string[0];
        }

        static IEnumerable<string> Lines(string file)
        {
            // OBS may have it open.
            using (var r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8))
                for (string l; (l = r.ReadLine()) != null;) yield return l;
        }

        public static IReadOnlyList<ObsSession> Parse(IEnumerable<string> lines, DateTime opened)
        {
            var done = new List<ObsSession>();
            ObsSession now = null;
            bool? admin = null;
            bool cpu = false;
            var active = 0;
            var clock = opened;
            foreach (var l in lines)
            {
                var m = Line.Match(l);
                if (!m.Success) continue;
                var time = opened.Date + TimeSpan.ParseExact(m.Groups[1].Value, @"hh\:mm\:ss\.fff", CultureInfo.InvariantCulture);
                // Only the time is written: going back hours means midnight passed.
                while (time < clock.AddHours(-12)) time = time.AddDays(1);
                clock = time;
                var text = m.Groups[2].Value;

                if (text.StartsWith("Running as administrator: ", StringComparison.Ordinal)) { admin = text.EndsWith("true", StringComparison.Ordinal); continue; }
                var e = Encoder.Match(text);
                if (e.Success) { cpu = e.Groups[1].Value == "x264 encoder"; if (now != null) now.CpuEncoder |= cpu; continue; }
                bool stream = text.StartsWith("==== Streaming St", StringComparison.Ordinal), record = text.StartsWith("==== Recording St", StringComparison.Ordinal);
                if (stream || record)
                {
                    if (text.Contains(" Start "))
                    {
                        if (now == null) now = new ObsSession { Start = time, Admin = admin, CpuEncoder = cpu };
                        now.Streamed |= stream; now.Recorded |= record;
                        active++;
                    }
                    else if (now != null && --active <= 0) { now.Length = time - now.Start; done.Add(now); now = null; active = 0; }
                    continue;
                }
                // OBS writes the figures from another thread: they may come just after the last "Stop".
                var s = now ?? done.LastOrDefault();
                if (s == null) continue;
                if (text.Contains("lagged frames due to rendering lag")) s.Lagged = Math.Max(s.Lagged, Value(text));
                else if (text.Contains("skipped frames due to encoding lag")) s.Skipped = Math.Max(s.Skipped, Value(text));
                else if (text.Contains("dropped frames due to insufficient bandwidth")) s.Dropped = Math.Max(s.Dropped, Value(text));
            }
            return done;
        }

        static double Value(string text)
        {
            var m = Percent.Match(text);
            return m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) ? v : 0;
        }
    }

    /// <summary>"Run this program as an administrator" for OBS: the same box as in the file's Compatibility tab. OBS can then ask Windows for part of the graphics card.</summary>
    public static class ObsAdmin
    {
        public const string Root = @"HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        public const string KeyPrefix = "registry:" + Root + "\\";
        const string Flag = "RUNASADMIN";

        public static string FindExe(IRegistry reg, Func<string, bool> exists)
        {
            var dir = reg.GetValue(@"HKLM\SOFTWARE\OBS Studio", "") as string;
            if (string.IsNullOrEmpty(dir)) return null;
            var exe = Path.Combine(dir, @"bin\64bit\obs64.exe");
            return exists(exe) ? exe : null;
        }

        public static bool IsOn(string exe, IRegistry reg) => (reg.GetValue(Root, exe) as string ?? "").Split(' ').Contains(Flag, StringComparer.OrdinalIgnoreCase);

        // Other compatibility options of the same file stay.
        public static IChange Change(string exe, IRegistry reg)
        {
            var now = reg.GetValue(Root, exe) as string;
            return new RegistryChange(new RegistrySpec { Path = Root, Name = exe, Kind = "string", Applied = string.IsNullOrWhiteSpace(now) ? "~ " + Flag : IsOn(exe, reg) ? now : now + " " + Flag, Default = Values.Absent }, reg);
        }

        public static IChange FromKey(string key, IRegistry reg) =>
            key.StartsWith(KeyPrefix, StringComparison.Ordinal) && key.EndsWith(@"\obs64.exe", StringComparison.OrdinalIgnoreCase) ? Change(key.Substring(KeyPrefix.Length), reg) : null;
    }
}
