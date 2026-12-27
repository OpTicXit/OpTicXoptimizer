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
        /// <summary>FPS of the slowest 0.1 % of the frames; 0 in runs saved before 0.9.8.</summary>
        public double Low01;
        /// <summary>Frame time in ms: average, and the 95th and 99th percentile (lower is better); 0 in older runs.</summary>
        public double FrameMs, P95, P99;

        /// <summary>From the moment of each frame (100 ns). Null when there are too few to say anything.</summary>
        public static FrameRun From(IEnumerable<long> ticks)
        {
            var t = ticks.OrderBy(x => x).ToList();
            if (t.Count < 100) return null;
            var ms = t.Skip(1).Select((x, i) => (x - t[i]) / 10000.0).ToList();
            var slow = ms.OrderByDescending(x => x).ToList();
            var worst = slow.Take(Math.Max(1, ms.Count / 100)).Average();
            var worst01 = slow.Take(Math.Max(1, ms.Count / 1000)).Average();
            var fast = slow.AsEnumerable().Reverse().ToList();
            double Pct(double p) => fast[Math.Min(fast.Count - 1, (int)Math.Ceiling(p * fast.Count) - 1)]; // nearest-rank
            return new FrameRun { Fps = 1000 / ms.Average(), Low = 1000 / worst, Low01 = 1000 / worst01, Jitter = ms.Skip(1).Select((x, i) => Math.Abs(x - ms[i])).Average(), FrameMs = ms.Average(), P95 = Pct(0.95), P99 = Pct(0.99) };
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

        // One line per run: side|date|fps|low|jitter[|low01|frame|p95|p99], after a first line with the game. It survives the restart many options need.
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
                    if (p.Length != 5 && p.Length != 9) continue;
                    double N(int i) => i < p.Length ? double.Parse(p[i], CultureInfo.InvariantCulture) : 0;
                    var run = new FrameRun { At = DateTime.Parse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind), Fps = N(2), Low = N(3), Jitter = N(4), Low01 = N(5), FrameMs = N(6), P95 = N(7), P99 = N(8) };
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
            string D(double v) => v.ToString("R", CultureInfo.InvariantCulture);
            string Line(string side, FrameRun r) => string.Join("|", side, r.At.ToString("o", CultureInfo.InvariantCulture), D(r.Fps), D(r.Low), D(r.Jitter), D(r.Low01), D(r.FrameMs), D(r.P95), D(r.P99));
            SafeFile.WriteLines(FilePath, new[] { test.Game }.Concat(test.Before.Select(r => Line("before", r))).Concat(test.After.Select(r => Line("after", r))));
        }

        [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    }
}
