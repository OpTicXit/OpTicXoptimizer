using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class BatchRunnerTests
    {
        readonly FakeCommandRunner inner = new FakeCommandRunner();

        [Fact]
        public void Batch_AsksOnce_AndAWriteOfThatProgramForgets()
        {
            var r = new BatchRunner(inner);
            r.Run("powercfg.exe", "/list"); r.Run("powercfg.exe", "/list");
            Assert.Equal(2, inner.Calls.Count); // no batch: always fresh
            using (r.Batch())
            {
                r.Run("powercfg.exe", "/list"); r.Run("powercfg.exe", "/list"); r.Run("bcdedit.exe", "/enum {current}");
                Assert.Equal(4, inner.Calls.Count);
                r.Run("powercfg.exe", "/setactive x"); r.Run("powercfg.exe", "/setactive x"); // writes always run
                r.Run("powercfg.exe", "/list"); r.Run("bcdedit.exe", "/enum {current}");
                Assert.Equal(7, inner.Calls.Count);
            }
            r.Run("powercfg.exe", "/list");
            Assert.Equal(8, inner.Calls.Count);
        }

        class NoTasks : ITaskScheduler { public bool? IsEnabled(string path) => null; public void SetEnabled(string path, bool enabled) { } }
        class Stuck : ICommandRunner { public int N; public CommandResult Run(string e, string a) { N++; throw new TimeoutException("busy"); } }

        [Fact]
        public void BusyDism_IsWaitedForOnce_PerBatch()
        {
            var s = new Stuck(); var r = new BatchRunner(s);
            using (r.Batch())
                foreach (var f in new[] { "A", "B", "A" })
                    Assert.Throws<TimeoutException>(() => r.Run("dism.exe", "/English /Online /Get-FeatureInfo /FeatureName:" + f));
            Assert.Equal(1, s.N);
        }

        // The real catalog, read three times as a profile apply does.
        [Fact]
        public void ReadingTheCatalogAgain_StartsNoReadOnlyProgramTwice()
        {
            var root = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (root != null && !File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
            var catalog = CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog"));
            int Starts(bool batch)
            {
                var f = new FakeCommandRunner { Default = new CommandResult { ExitCode = 0, Output = "State : Enabled\n0x00000001 0x00000002" } };
                var r = new BatchRunner(f);
                var factory = new ChangeFactory(new FakeRegistry(), r, new NoTasks(), null, () => new string[0], () => new CpuCore[0]);
                using (batch ? r.Batch() : null)
                    for (var i = 0; i < 3; i++)
                        foreach (var c in catalog.Tweaks.Where(t => t.Type == "toggle"))
                            try { foreach (var x in factory.Create(c)) if (x.TargetExists()) x.ReadCurrent(); } catch (Exception) { }
                if (batch) Assert.All(f.Calls.GroupBy(c => c.Key + " " + c.Value).Where(g => g.Key.StartsWith("dism") || g.Key.StartsWith("powercfg") || g.Key.StartsWith("bcdedit")), g => Assert.Single(g));
                return f.Calls.Count;
            }
            int before = Starts(false), after = Starts(true);
            Assert.True(after * 4 < before, before + " -> " + after);
            Console.WriteLine("program starts: " + before + " -> " + after);
        }

        [Fact]
        public void RestorePoint_StopsWaiting()
        {
            var said = ""; var go = new ManualResetEventSlim();
            Assert.False(RestorePoint.Within(TimeSpan.FromMilliseconds(50), () => { go.Wait(); return true; }, m => said = m));
            go.Set();
            Assert.Contains("no answer", said);
            Assert.True(RestorePoint.Within(TimeSpan.FromSeconds(30), () => true, _ => { }));
        }

        // cmd ends at once and leaves ping holding its output.
        [Fact]
        public void Runner_DoesNotWaitForAProgramLeftBehind()
        {
            var sw = Stopwatch.StartNew();
            Assert.Equal(0, new ProcessRunner().Run("cmd.exe", "/c start /b ping.exe -n 20 127.0.0.1").ExitCode);
            Assert.True(sw.ElapsedMilliseconds < 14000, "waited " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
