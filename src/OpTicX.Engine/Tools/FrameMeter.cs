using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>One measured minute of a game.</summary>
    public class FrameRun
    {
        public DateTime At;
        public double Fps;
        /// <summary>FPS of the slowest 1 % of the frames.</summary>
        public double Low;
        /// <summary>Average change between one frame and the next, in ms.</summary>
        public double Jitter;

        /// <summary>From the moment of each frame (100 ns). Null when there are too few to say anything.</summary>
        public static FrameRun From(IEnumerable<long> ticks)
        {
            var t = ticks.OrderBy(x => x).ToList();
            if (t.Count < 100) return null;
            var ms = t.Skip(1).Select((x, i) => (x - t[i]) / 10000.0).ToList();
            var worst = ms.OrderByDescending(x => x).Take(Math.Max(1, ms.Count / 100)).Average();
            return new FrameRun { Fps = 1000 / ms.Average(), Low = 1000 / worst, Jitter = ms.Skip(1).Select((x, i) => Math.Abs(x - ms[i])).Average() };
        }
    }

    public enum FrameVerdict { Pending, Better, Same, Worse, Mixed }

    /// <summary>Runs of one game before and after a change.</summary>
    public class FrameTest
    {
        /// <summary>Smallest difference that counts, in %. It grows with how much the runs differ among themselves.</summary>
        public const double MinChange = 3;
        public const int WantedRuns = 3;

        public string Game = "";
        public readonly List<FrameRun> Before = new List<FrameRun>(), After = new List<FrameRun>();

        public bool Enough => Before.Count >= WantedRuns && After.Count >= WantedRuns;

        public static double Median(IEnumerable<double> values)
        {
            var v = values.OrderBy(x => x).ToList();
            return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
        }

        public double Change(Func<FrameRun, double> what) => (Median(After.Select(what)) / Median(Before.Select(what)) - 1) * 100;

        public double Margin(Func<FrameRun, double> what) => new[] { Before, After }.Select(r => (r.Max(what) - r.Min(what)) / Median(r.Select(what)) * 100).Concat(new[] { MinChange }).Max();

        public FrameVerdict Verdict
        {
            get
            {
                if (Before.Count == 0 || After.Count == 0) return FrameVerdict.Pending;
                int Side(Func<FrameRun, double> what) { double c = Change(what), m = Margin(what); return c >= m ? 1 : c <= -m ? -1 : 0; }
                int fps = Side(r => r.Fps), low = Side(r => r.Low);
                return fps * low < 0 ? FrameVerdict.Mixed : fps + low > 0 ? FrameVerdict.Better : fps + low < 0 ? FrameVerdict.Worse : FrameVerdict.Same;
            }
        }
    }

    /// <summary>Why a run was thrown away; the app has one text for each.</summary>
    public enum FrameProblem { None, NoGame, OtherGame, LeftGame, NoFrames, Lost }

    /// <summary>Measures the game in front and keeps the runs on this PC.</summary>
    public class FrameMeter
    {
        public const int CountdownSeconds = 10, RunSeconds = 60;

        public IFrameTrace Trace;
        public Func<int> Foreground;      // process of the window in front, 0 = none
        public Func<int, string> NameOf;
        public Action<int> Wait;          // ms
        public Action<int> Beep;          // how many
        public string FilePath;
        public Action<string> EnsureDir;

        public static FrameMeter FromWindows(string file, Action<string> ensureDir) => new FrameMeter
        {
            Trace = new FrameTrace(), FilePath = file, EnsureDir = ensureDir, Wait = Thread.Sleep,
            Foreground = () => { GetWindowThreadProcessId(GetForegroundWindow(), out var pid); return pid; },
            NameOf = pid => { try { using (var p = Process.GetProcessById(pid)) return p.ProcessName; } catch (Exception) { return ""; } },
            Beep = n => { try { for (var i = 0; i < n; i++) { Console.Beep(880, 150); Thread.Sleep(80); } } catch (Exception) { } },
        };

        /// <summary>Waits for the user to reach the game, records a minute and adds the run. Going back to OpTicX cancels it.</summary>
        public FrameProblem Measure(FrameTest test, bool after, Action measuring = null)
        {
            Wait(CountdownSeconds * 1000);
            var pid = Foreground();
            var name = pid == 0 || pid == Process.GetCurrentProcess().Id ? "" : NameOf(pid);
            if (name == "" || name.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return FrameProblem.NoGame;
            if (test.Before.Count + test.After.Count > 0 && !name.Equals(test.Game, StringComparison.OrdinalIgnoreCase)) return FrameProblem.OtherGame;

            measuring?.Invoke();
            Beep(1);
            var frames = new List<FrameEvent>();
            int away = 0, lost;
            Trace.Start(f => { if (f.Pid == pid) lock (frames) frames.Add(f); });
            try
            {
                // Two seconds in a row: a notification may take the focus for a moment.
                for (var s = 0; s < RunSeconds && away < 2; s++) { Wait(1000); away = Foreground() == pid ? 0 : away + 1; }
            }
            finally { lost = Trace.Stop(); }
            Beep(2);
            if (away >= 2) return FrameProblem.LeftGame;
            if (lost > 0) return FrameProblem.Lost;
            FrameRun run;
            lock (frames) run = FrameRun.From(Pick(frames));
            if (run == null) return FrameProblem.NoFrames;
            run.At = DateTime.Now;
            test.Game = name;
            (after ? test.After : test.Before).Add(run);
            Save(test);
            return FrameProblem.None;
        }

        // A DirectX game shows up in its runtime and in the kernel; Vulkan and OpenGL only in the kernel. An overlay may add a slow second chain.
        public static IEnumerable<long> Pick(IReadOnlyList<FrameEvent> frames)
        {
            var kernel = frames.Where(f => f.Origin == FrameOrigin.Kernel).ToList();
            var runtime = frames.Where(f => f.Origin != FrameOrigin.Kernel).GroupBy(f => new { f.Origin, f.Chain }).OrderByDescending(g => g.Count()).FirstOrDefault()?.ToList() ?? new List<FrameEvent>();
            return (runtime.Count * 2 >= kernel.Count ? runtime : kernel).Select(f => f.Ticks);
        }

        // One line per run: side|date|fps|low|jitter, after a first line with the game. It survives the restart many options need.
        public FrameTest Load()
        {
            var test = new FrameTest();
            try
            {
                if (FilePath == null || !File.Exists(FilePath)) return test;
                var lines = File.ReadAllLines(FilePath);
                test.Game = lines.FirstOrDefault() ?? "";
                foreach (var p in lines.Skip(1).Select(l => l.Split('|')))
                {
                    if (p.Length != 5) continue;
                    double N(int i) => double.Parse(p[i], CultureInfo.InvariantCulture);
                    var run = new FrameRun { At = DateTime.Parse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind), Fps = N(2), Low = N(3), Jitter = N(4) };
                    if (run.Fps > 0 && run.Low > 0) (p[0] == "after" ? test.After : test.Before).Add(run);
                }
                return test;
            }
            catch (Exception) { return new FrameTest(); } // unreadable: start again
        }

        public void Save(FrameTest test)
        {
            if (FilePath == null) return;
            EnsureDir?.Invoke(Path.GetDirectoryName(FilePath));
            string Line(string side, FrameRun r) => string.Join("|", side, r.At.ToString("o", CultureInfo.InvariantCulture), r.Fps.ToString("R", CultureInfo.InvariantCulture), r.Low.ToString("R", CultureInfo.InvariantCulture), r.Jitter.ToString("R", CultureInfo.InvariantCulture));
            File.WriteAllLines(FilePath, new[] { test.Game }.Concat(test.Before.Select(r => Line("before", r))).Concat(test.After.Select(r => Line("after", r))));
        }

        [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    }
}
