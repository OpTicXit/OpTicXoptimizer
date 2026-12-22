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

    [Fact]
    public void Window() => Sta.Run(() =>
    {
        if (!On) return;
        var sb = new StringBuilder(); var t = Stopwatch.StartNew();
        void Lap(string what) { sb.AppendLine(what + ": " + t.ElapsedMilliseconds + " ms, " + Mb() + " MB"); t.Restart(); }
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        try
        {
            foreach (var d in new[] { "Theme/Theme.xaml", "Theme/Brand.xaml", "Strings/Strings.es.xaml" }) app.Resources.MergedDictionaries.Add(Sta.Load(d));
            Lap("theme and texts");
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
            var loc = new Localizer(Path.Combine(dir, "language.txt"), new System.Globalization.CultureInfo("es-ES")) { Resource = k => app.TryFindResource(k) as string };
            var vm = new MainViewModel(() => { var c = MainWindowSmokeTests.FakeCtx(dir); ScreenshotRender.FakeTools(c, dir); return c; }, loc, liveFactory: () => new OpTicX.Engine.SystemAccess.LiveReadings(new OpTicX.Engine.Tests.Fakes.FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage>(), (_, a) => new MemoryStream(), null));
            Lap("view model");
            var w = new OpTicX.App.MainWindow { DataContext = vm, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0, Width = 1366, Height = 768 };
            Lap("window made"); w.Show(); Settle(); Lap("window shown");
            for (var round = 1; round <= 2; round++)
                foreach (Page p in Enum.GetValues(typeof(Page))) { t.Restart(); vm.Navigate.Execute(p); w.UpdateLayout(); var first = t.ElapsedMilliseconds; Settle(); sb.AppendLine("round " + round + " " + p + ": " + first + " / " + t.ElapsedMilliseconds + " ms, " + Mb() + " MB"); }
            w.Close();
        }
        finally { Save("window", sb); app.Shutdown(); Dispatcher.CurrentDispatcher.InvokeShutdown(); }
    });
}
