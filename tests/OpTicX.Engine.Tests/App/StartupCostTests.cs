using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Threading;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using Xunit;

// Opt-in (OPTICX_MEASURE=1): what opening the app costs, written to OPTICX_MEASURE_FILE. Reads only; changes nothing on the PC.
public class StartupCostTests
{
    static bool On => Environment.GetEnvironmentVariable("OPTICX_MEASURE") == "1";
    static void Save(string name, StringBuilder sb) => File.WriteAllText((Environment.GetEnvironmentVariable("OPTICX_MEASURE_FILE") ?? Path.Combine(Path.GetTempPath(), "opticx-cost")) + "-" + name + ".txt", sb.ToString());
    static void Settle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    static int Count(System.Windows.DependencyObject d) { var n = 1; for (var i = System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i-- > 0;) n += Count(System.Windows.Media.VisualTreeHelper.GetChild(d, i)); return n; }
    static long Mb() { using (var p = Process.GetCurrentProcess()) return p.PrivateMemorySize64 >> 20; }

    [Fact]
    public void Readings()
    {
        if (!On) return;
        var sb = new StringBuilder(); var t = Stopwatch.StartNew();
        var dir = Path.Combine(ScreenshotRender.RepoRoot(), "catalog");
        var cat = OpTicX.Engine.Catalog.CatalogLoader.LoadFromDirectory(dir); sb.AppendLine("catalog yaml: " + t.ElapsedMilliseconds); t.Restart();
        cat = OpTicX.Engine.Catalog.CatalogLoader.LoadFromDirectory(dir); sb.AppendLine("catalog yaml again: " + t.ElapsedMilliseconds); t.Restart();
        var ctx = OpTicX.Engine.Engine.CliContext.CreateDefault(dir); sb.AppendLine("CreateDefault: " + t.ElapsedMilliseconds); t.Restart();
        CatalogViewModel.ReadAll(ctx); sb.AppendLine("ReadAll: " + t.ElapsedMilliseconds);
        foreach (var x in ctx.Catalog.Tweaks.Where(x => x.Id != null).Select(x => { var w = Stopwatch.StartNew(); TweakRowViewModel.Read(ctx, x); return new { x.Id, w.ElapsedMilliseconds }; }).OrderByDescending(x => x.ElapsedMilliseconds).Take(14))
            sb.AppendLine("  " + x.Id + ": " + x.ElapsedMilliseconds);
        Save("readings", sb);
    }

    class Counting : OpTicX.Engine.SystemAccess.ICommandRunner
    {
        readonly OpTicX.Engine.SystemAccess.ICommandRunner inner; public readonly System.Collections.Concurrent.ConcurrentBag<string> Log = new System.Collections.Concurrent.ConcurrentBag<string>();
        public Counting(OpTicX.Engine.SystemAccess.ICommandRunner r) { inner = r; }
        public OpTicX.Engine.SystemAccess.CommandResult Run(string exe, string args) { var w = Stopwatch.StartNew(); try { return inner.Run(exe, args); } finally { Log.Add(w.ElapsedMilliseconds + " ms | " + exe + " " + args); } }
    }

    // Which programs the first reading starts, and what each piece of the detection takes.
    [Fact]
    public void Pieces()
    {
        if (!On) return;
        var sb = new StringBuilder(); var t = Stopwatch.StartNew();
        void Lap(string what) { sb.AppendLine(what + ": " + t.ElapsedMilliseconds); t.Restart(); }
        OpTicX.Engine.Hardware.GpuCards.Vendors(); Lap("  graphics makers"); OpTicX.Engine.SystemAccess.SystemInfo.Detect(); Lap("SystemInfo.Detect");
        OpTicX.Engine.SystemAccess.SystemInfo.Detect(); Lap("SystemInfo.Detect again");
        OpTicX.Engine.Tools.Disks.SystemKind(); Lap("  disk kind");
        OpTicX.Engine.Tools.ServiceNeeds.Detect(new OpTicX.Engine.SystemAccess.WindowsRegistry(), true); Lap("  needs");
        var hw = new OpTicX.Engine.Overclock.WmiHardwareSource(); hw.Read(); Lap("hardware"); hw.Read(); Lap("hardware again");
        var dir = Path.Combine(ScreenshotRender.RepoRoot(), "catalog");
        var ctx = OpTicX.Engine.Engine.CliContext.CreateDefault(dir);
        t.Restart();
        var count = new Counting(new OpTicX.Engine.SystemAccess.ProcessRunner());
        var inner = typeof(OpTicX.Engine.SystemAccess.BatchRunner).GetField("_inner", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        inner.SetValue(ctx.Commands, count);
        ReadAllTimes(ctx, sb); Lap("ReadAll");
        foreach (var l in count.Log.OrderBy(x => x.Substring(x.IndexOf('|')))) sb.AppendLine("  " + l);
        Save("pieces", sb);
    }

    // The same reading as the app's, with when each option started and ended: the ones that hold it up are the last to end.
    static void ReadAllTimes(OpTicX.Engine.Engine.CliContext ctx, StringBuilder sb)
    {
        var t = Stopwatch.StartNew(); var log = new System.Collections.Concurrent.ConcurrentBag<(long From, long To, string Id)>();
        CatalogViewModel.ReadAll(ctx, x => { var from = t.ElapsedMilliseconds; var r = TweakRowViewModel.Read(ctx, x); log.Add((from, t.ElapsedMilliseconds, x.Id)); return r; });
        sb.AppendLine("  quick ones: " + log.Where(x => x.To - x.From <= 60).Sum(x => x.To - x.From) + " ms in " + log.Count(x => x.To - x.From <= 60)); sb.AppendLine("  " + string.Join(", ", log.Where(x => x.To - x.From <= 60 && x.To - x.From > 14).Select(x => x.Id + " " + (x.To - x.From)))); foreach (var l in log.Where(x => x.To - x.From > 60).OrderBy(x => x.From)) sb.AppendLine("  " + l.From + " - " + l.To + " " + l.Id);
    }

    [Fact]
    public void Window() => Sta.Run(() =>
    {
        if (!On) return;
        var sb = new StringBuilder(); var t = Stopwatch.StartNew();
        void Lap(string what) { sb.AppendLine(what + ": " + t.ElapsedMilliseconds + " ms, " + Mb() + " MB"); t.Restart(); }
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        try
        {
            if (Environment.GetEnvironmentVariable("OPTICX_MEASURE_SOFTWARE") == "1") System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            foreach (var d in new[] { "Theme/Theme.xaml", "Theme/Brand.xaml", "Strings/Strings.es.xaml" }) app.Resources.MergedDictionaries.Add(Sta.Load(d));
            Lap("theme and texts");
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
            var loc = new Localizer(Path.Combine(dir, "language.txt"), new System.Globalization.CultureInfo("es-ES")) { Resource = k => app.TryFindResource(k) as string };
            var vm = new MainViewModel(() => { var c = MainWindowSmokeTests.FakeCtx(dir); ScreenshotRender.FakeTools(c, dir); return c; }, loc, liveFactory: () => new OpTicX.Engine.SystemAccess.LiveReadings(new OpTicX.Engine.Tests.Fakes.FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage>(), (_, a) => new MemoryStream(), null));
            Lap("view model");
            var w = new OpTicX.App.MainWindow { DataContext = vm, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0, Width = 1366, Height = 768 };
            Lap("window made");
            // An empty window first: what Windows and the graphics driver take on their own.
            var bare = new System.Windows.Window { ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0, Width = 1366, Height = 768 };
            bare.Show(); Settle(); Lap("empty window shown"); bare.Close();
            w.Show(); Settle(); Lap("window shown (managed " + GC.GetTotalMemory(true) / 1048576 + " MB)");
            for (var round = 1; round <= 2; round++)
                foreach (Page p in Enum.GetValues(typeof(Page))) { t.Restart(); vm.Navigate.Execute(p); w.UpdateLayout(); var first = t.ElapsedMilliseconds; Settle(); sb.AppendLine("round " + round + " " + p + ": " + first + " / " + t.ElapsedMilliseconds + " ms, " + Mb() + " MB, " + Count(w) + " pieces" + (round == 1 && p == Page.Catalog ? ", managed " + GC.GetTotalMemory(true) / 1048576 + " MB" : "")); }
            // What a second of live readings costs while the page just sits there.
            foreach (var p in new[] { Page.Home, Page.Monitor })
            {
                vm.Navigate.Execute(p); Settle();
                var live = (OpTicX.Engine.SystemAccess.LiveReadings)typeof(MainViewModel).GetField("live", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(vm); var raise = (Action)(() => ((EventHandler)typeof(OpTicX.Engine.SystemAccess.LiveReadings).GetField("Sampled", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(live))?.Invoke(live, EventArgs.Empty));
                raise(); Settle(); GC.Collect(); var cpu = Process.GetCurrentProcess().TotalProcessorTime; var gen = GC.CollectionCount(0); AppDomain.MonitoringIsEnabled = true; var bytes = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize; t.Restart();
                for (var i = 0; i < 40; i++) { raise(); w.UpdateLayout(); Settle(); }
                sb.AppendLine("live second on " + p + ": " + t.Elapsed.TotalMilliseconds / 40 + " ms, cpu " + (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds / 40 + " ms, " + (AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - bytes) / 40 / 1024 + " KB");
            }
            w.Close();
        }
        finally { Save("window", sb); app.Shutdown(); Dispatcher.CurrentDispatcher.InvokeShutdown(); }
    });
}
