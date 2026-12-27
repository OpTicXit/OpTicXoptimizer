using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using Xunit;

// Opt-in (OPTICX_SCREENSHOTS=1): renders every page at four window sizes with fake data into docs/redesign-screens.
[Collection("ApplicationCurrent")]
public class ScreenshotRender
{
    static void Wait(int ms)
    {
        var end = System.DateTime.UtcNow.AddMilliseconds(ms);
        while (System.DateTime.UtcNow < end)
        {
            var f = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new System.Action(() => f.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(f);
            System.Threading.Thread.Sleep(30);
        }
    }

    static IEnumerable<T> Descend<T>(System.Windows.DependencyObject d) where T : System.Windows.DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(d, i);
            if (c is T t) yield return t;
            foreach (var x in Descend<T>(c)) yield return x;
        }
    }

    static string OutDir()
    {
        var d = new DirectoryInfo(System.AppDomain.CurrentDomain.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "docs"))) d = d.Parent;
        return Path.Combine(d.FullName, "docs", "redesign-screens");
    }

    /// <summary>The real window, off the screen, over a made-up PC with every page filled in: nothing reaches Windows.</summary>
    internal static OpTicX.App.MainWindow FakeWindow(System.Windows.Application app)
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
        var loc = new Localizer(Path.Combine(dir, "language.txt"), new System.Globalization.CultureInfo("es-ES")) { Resource = k => app.TryFindResource(k) as string };
        var vm = new MainViewModel(() => { var c = MainWindowSmokeTests.FakeCtx(dir); FakeTools(c, dir); c.System = c.System ?? new OpTicX.Engine.SystemAccess.SystemInfo(26100, false, new List<string>(), true, 16L << 30) { Revision = 4000, CpuName = "12th Gen Intel(R) Core(TM) i5-12450H", HybridCpu = true }; c.Firmware = new FakeFirmware(); c.BiosContent = OpTicX.Engine.Hardware.BiosContent.Load(Path.Combine(RepoRoot(), "catalog-notes", "bios.yml")); return c; }, loc,
            liveFactory: () => new OpTicX.Engine.SystemAccess.LiveReadings(new OpTicX.Engine.Tests.Fakes.FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage>(), (_, a) => new MemoryStream(), new FakeSensors())) { NetworkReader = new FakeNet() };
        return new OpTicX.App.MainWindow { DataContext = vm, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0, Width = 1300, Height = 640 };
    }

    /// <summary>Turns the wheel at many points of every page and lists where nothing moved although the page has more below.
    /// Runs inside MainWindowSmokeTests: one Application per test process.</summary>
    internal static List<string> WheelDeadPoints(System.Windows.Application app, out int tried)
    {
        var dead = new List<string>(); tried = 0;
        var w = FakeWindow(app); var vm = (MainViewModel)w.DataContext;
        w.Show(); Wait(200);
        if (vm.Guide.IsOpen) vm.Guide.Skip.Execute(null);
        // OPTICX_WHEEL_PART=1, 2 or 3: a third of the pages, so three runs side by side cover them all. Without it, every page.
        int.TryParse(System.Environment.GetEnvironmentVariable("OPTICX_WHEEL_PART"), out var third);
        foreach (Page page in System.Enum.GetValues(typeof(Page)))
        {
            if (third > 0 && (int)page % 3 != third - 1) continue;
            vm.Navigate.Execute(page); Wait(500); w.UpdateLayout();
            var host = (System.Windows.FrameworkElement)w.FindName("Page");
            List<System.Windows.Controls.ScrollViewer> Bars() => Descend<System.Windows.Controls.ScrollViewer>(host).Where(b => b.IsVisible && b.ScrollableHeight > 1).ToList();
            foreach (var b in Descend<System.Windows.Controls.Primitives.ButtonBase>(host).Where(b => b.IsVisible && b.IsEnabled && b.ActualWidth > 0 && !(b is System.Windows.Controls.Primitives.RepeatButton)))
            {
                var c = b.TranslatePoint(new System.Windows.Point(b.ActualWidth / 2, b.ActualHeight / 2), host);
                if (c.Y > host.ActualHeight - 60 || c.Y < 0) continue;
                var at = w.InputHitTest(host.TranslatePoint(c, w)) as System.Windows.Media.Visual;
                if (at is System.Windows.Controls.ScrollViewer && !at.IsDescendantOf(b)) dead.Add(page + " click " + System.Windows.Automation.AutomationProperties.GetName(b));
            }
            if (Bars().Count == 0) continue;
            var o = host.TranslatePoint(new System.Windows.Point(0, 0), w);
            for (var y = 5.0; y < host.ActualHeight; y += 23) for (var x = 5.0; x < host.ActualWidth; x += 61)
            {
                foreach (var b in Bars()) b.ScrollToTop(); w.UpdateLayout();
                if (!(w.InputHitTest(new System.Windows.Point(o.X + x, o.Y + y)) is System.Windows.UIElement hit)) continue;
                tried++;
                var e = new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120) { RoutedEvent = System.Windows.UIElement.PreviewMouseWheelEvent };
                hit.RaiseEvent(e);
                if (!e.Handled) { e = new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120) { RoutedEvent = System.Windows.UIElement.MouseWheelEvent }; hit.RaiseEvent(e); }
                w.UpdateLayout();
                if (Bars().All(b => b.VerticalOffset < 1)) dead.Add(page + " " + x + "," + y + " " + hit.GetType().Name);
            }
        }
        w.Close();
        return dead;
    }

    [Fact]
    public void Render_AllPagesAtAllSizes() => Sta.Run(() =>
    {
        if (System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS") != "1") return;
        var lang = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_LANG") ?? "es"; var en = lang != "es"; // English shots for the landing page; pt/fr/de to check translations
        var outDir = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_DIR") ?? OutDir(); Directory.CreateDirectory(outDir);
        var broken = new HashSet<string>();
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        try
        {
            System.Diagnostics.PresentationTraceSources.Refresh();
            System.Diagnostics.PresentationTraceSources.DataBindingSource.Switch.Level = System.Diagnostics.SourceLevels.Error;
            System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Add(new BrokenBindings { Found = broken });
            app.Resources.MergedDictionaries.Add(Sta.Load("Theme/Theme.xaml"));
            var themeDict = app.Resources.MergedDictionaries[app.Resources.MergedDictionaries.Count - 1];
            var look = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_THEME") ?? "dark"; var palette = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_PALETTE") ?? "original"; var festive = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_FESTIVE") == "1"; // any palette, dressed for Christmas or not
            OpTicX.App.Controls.Festive.On = festive;
            OpTicX.App.App.UsePalette(themeDict, () => Palettes.Load(look, palette, festive));
            app.Resources.MergedDictionaries.Add(Sta.Load("Theme/Festive.xaml")); OpTicX.App.Controls.Festive.Wear(app.Resources, look);
            if (System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_RAINBOW") == "1") app.Resources["Accent.Cool"] = OpTicX.App.Controls.Rainbow.Create((System.Windows.Media.Color[])app.TryFindResource("Rainbow.Colors"), out _);
            app.Resources.MergedDictionaries.Add(Sta.Load("Theme/Brand.xaml"));
            app.Resources.MergedDictionaries.Add(Sta.Load("Strings/Strings." + lang + ".xaml"));
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));
            var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
            var loc = new Localizer(Path.Combine(dir, "language.txt"), new System.Globalization.CultureInfo(en ? "en-US" : "es-ES"));
            loc.Resource = k => app.TryFindResource(k) as string;
            var counters = new OpTicX.Engine.Tests.Fakes.FakeCounters(); var sensors = new FakeSensors(); System.Action liveTick = null;
            var vm = new MainViewModel(() => { var c = MainWindowSmokeTests.FakeCtx(dir); FakeTools(c, dir); c.DriverCurve = new ShotDriver(); c.BrakeFile = Path.Combine(dir, "brake.txt"); OpTicX.Engine.SystemAccess.BrakeFile.Write(c.BrakeFile, new OpTicX.Engine.SystemAccess.BrakeEpisode { At = System.DateTime.Now.AddHours(-2), Seconds = 73, CpuC = 99, GpuC = 87 }); c.System = c.System ?? new OpTicX.Engine.SystemAccess.SystemInfo(26100, true, new System.Collections.Generic.List<string> { "nvidia" }); c.WindowsSize = new OpTicX.Engine.Tools.WindowsSize(new Quiet(), () => false, () => 50L << 30); if (en) c.Services = new FakeServices { En = true }; c.System = c.System ?? new OpTicX.Engine.SystemAccess.SystemInfo(26100, false, new List<string>(), true, 16L << 30) { Revision = 4000, CpuName = "12th Gen Intel(R) Core(TM) i5-12450H", HybridCpu = true }; c.Firmware = new FakeFirmware(); c.BiosContent = OpTicX.Engine.Hardware.BiosContent.Load(Path.Combine(RepoRoot(), "catalog-notes", "bios.yml")); return c; }, loc,
                confirm: _ => sayYes, liveFactory: () => new OpTicX.Engine.SystemAccess.LiveReadings(counters, () => new List<OpTicX.Engine.SystemAccess.DriveUsage> { new OpTicX.Engine.SystemAccess.DriveUsage { Name = "C:\\", TotalBytes = 100L << 30, FreeBytes = 40L << 30 } }, (_, a) => { liveTick = a; return new MemoryStream(); }, sensors), userName: en ? "User" : "Usuario");
            vm.Settings.Options.Theme = look; vm.Settings.Options.Christmas = festive; vm.Settings.Options.Palette = palette;
            vm.Settings.UserFolder = @"C:\Users\Usuario\AppData\Local\OpTicXoptimizer"; // neutral, never the real user path
            var bySoftware = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_SOFTWARE") == "1" || System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_PART") == "cost"; vm.Settings.Options.SoftwareDrawing = bySoftware;
            if (bySoftware) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; // as the app does: before the window
            var w = new OpTicX.App.MainWindow { DataContext = vm, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0 };
            w.Show(); Wait(300);
            if (vm.Guide.IsOpen) { vm.Guide.Next.Execute(null); vm.Guide.Next.Execute(null); Wait(900); w.Width = 1366; w.Height = 768; w.UpdateLayout(); Wait(400);
                var g = new System.Windows.Media.Imaging.RenderTargetBitmap(1366, 768, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); g.Render(w);
                var ge = new System.Windows.Media.Imaging.PngBitmapEncoder(); ge.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(g));
                using (var fs = File.Create(Path.Combine(outDir, "guia-1366x768.png"))) ge.Save(fs);
                vm.Guide.Skip.Execute(null); }
            var names = new Dictionary<Page, string> { { Page.Home, "inicio" }, { Page.Catalog, "optimizacion" }, { Page.Profiles, "perfiles" }, { Page.Power, "energia" }, { Page.Drivers, "controladores" }, { Page.Overclock, "overclock" }, { Page.Mouse, "raton" }, { Page.Settings, "ajustes" } };
            // A third of the pages per run (1, 2 or 3): each page waits for its animations, so three runs side by side take a third of the time.
            var part = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_PART"); bool Runs(string p) => string.IsNullOrEmpty(part) || part == p;
            if (Runs("1")) foreach (var kv in names)
            {
                vm.Navigate.Execute(kv.Key);
                Wait(900);
                foreach (var ex in Descend<System.Windows.Controls.Expander>(w)) ex.IsExpanded = true;
                Wait(900);
                var sizes = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_QUICK") == "1" ? new[] { new[] { 1366, 768 } } : new[] { new[] { 1920, 1080 }, new[] { 1600, 900 }, new[] { 1366, 768 }, new[] { 1024, 640 } };
                var only = System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_WIDTH"); // one size per run: they can go side by side
                if (only != null) sizes = new[] { new[] { 1920, 1080 }, new[] { 1600, 900 }, new[] { 1366, 768 }, new[] { 1024, 640 } }.Where(x => x[0].ToString() == only).ToArray();
                foreach (var s in sizes)
                {
                    w.Width = s[0]; w.Height = s[1]; w.UpdateLayout(); Wait(400);
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rtb.Render(w);
                    var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using (var fs = File.Create(Path.Combine(outDir, kv.Value + "-" + s[0] + "x" + s[1] + ".png"))) enc.Save(fs);
                }
            }
            // Extra shots at 1366x768: the mouse check with two buttons pressed.
            // The windows that are not the main one, as they look with the palette asked for.
            if (System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_PART") == "windows")
            {
                void Save(System.Windows.Window x, string name)
                {
                    var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)x.ActualWidth, (int)x.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); b.Render(x);
                    var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b));
                    using (var fs = File.Create(Path.Combine(outDir, name + ".png"))) e.Save(fs);
                    x.Close();
                }
                var intro = new OpTicX.App.Views.IntroWindow { ShowActivated = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0 };
                intro.Show(); Wait(2200); Save(intro, "intro");
                var ask = OpTicX.App.Controls.ConfirmDialog.CreateAsk(null, loc.Text("Settings.RevertAllConfirm"), loc.Text("Dialog.Yes"), loc.Text("Dialog.No"));
                ask.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual; ask.Left = -20000; ask.Top = 0; ask.ShowActivated = false; ask.Show(); Wait(500); Save(ask, "dialogo");
                vm.Navigate.Execute(Page.Settings); Wait(900); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToVerticalOffset(300); Shot("ajustes-paletas");
                typeof(NewsViewModel).GetProperty("IsOpen").SetValue(vm.News, true); Wait(700); Shot("novedades");
                typeof(NewsViewModel).GetProperty("IsOpen").SetValue(vm.News, false);
                foreach (var need in new[] { OpTicX.Engine.Update.RestartNeed.No, OpTicX.Engine.Update.RestartNeed.Yes })
                {
                    typeof(UpdateViewModel).GetProperty("Available").SetValue(vm.Updates, new OpTicX.Engine.Update.AvailableUpdate { Version = new System.Version(9, 9, 9), Restart = need }); Wait(700);
                    Shot(need == OpTicX.Engine.Update.RestartNeed.No ? "actualizar" : "actualizar-reinicio");
                }
                vm.HideUpdateBanner.Execute(null);
            }
            // What the window costs when the processor draws it: standing still in front, and while a page scrolls.
            if (System.Environment.GetEnvironmentVariable("OPTICX_SCREENSHOTS_PART") == "cost")
            {
                vm.Navigate.Execute(Page.Settings); w.Width = 1366; w.Height = 768; w.UpdateLayout(); Wait(1500);
                typeof(System.Windows.Window).GetMethod("OnActivated", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(w, new object[] { System.EventArgs.Empty });
                var me = System.Diagnostics.Process.GetCurrentProcess();
                double Cores(System.Action during) { me.Refresh(); var cpu = me.TotalProcessorTime; var t = System.Diagnostics.Stopwatch.StartNew(); during(); me.Refresh(); return (me.TotalProcessorTime - cpu).TotalMilliseconds / t.Elapsed.TotalMilliseconds * 100; }
                Wait(1000);
                var still = Cores(() => Wait(5000));
                // A frame is timed until it is really drawn: CompleteRender waits for WPF's own drawing thread.
                var list = Descend<System.Windows.Controls.ScrollViewer>(w).First(v => v.ActualWidth > 700); var mc = typeof(System.Windows.Media.Visual).Assembly.GetType("System.Windows.Media.MediaContext"); var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                var media = mc.GetMethod("From", bf).Invoke(null, new object[] { w.Dispatcher }); var complete = mc.GetMethod("CompleteRender", bf); var ms = new List<double>();
                for (var i = 0; i < 40; i++) { var t = System.Diagnostics.Stopwatch.StartNew(); list.ScrollToVerticalOffset(i * 20); w.UpdateLayout(); w.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Loaded); complete.Invoke(media, null); if (i > 4) ms.Add(t.Elapsed.TotalMilliseconds); Wait(1); }
                ms.Sort();
                File.WriteAllText(Path.Combine(outDir, "coste.txt"), look + " " + palette + (festive ? " con Navidad" : "") + ": quieto " + still.ToString("0.0") + " % de un nucleo; al desplazar " + ms[ms.Count / 2].ToString("0") + " ms por cuadro");
            }
            void Shot(string name)
            {
                w.Width = 1366; w.Height = 768; w.UpdateLayout(); Wait(400);
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(w);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using (var fs = File.Create(Path.Combine(outDir, name + "-1366x768.png"))) enc.Save(fs);
            }
            if (Runs("2")) { vm.Navigate.Execute(Page.Profiles); var pp = (ProfilesViewModel)vm.CurrentContent; pp.OpenReviewFor("seguro"); Wait(700); Shot("perfil-revision");
            foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 400) sv.ScrollToEnd(); Wait(400); Shot("perfil-revision-abajo");
            pp.Review.Apply.Execute(null); Wait(1500); Shot("perfil-hecho"); pp.Review.Cancel.Execute(null);
            var three = vm.Catalog.Rows.Take(3).Select(r => r.Tweak.Id).ToList();
            var check = new OpTicX.Engine.Install.ProfileConfirmation { Profile = "torneo", Total = 84 }; check.Fixed.Add(three[0]); check.Failed.Add(three[1]); pp.ShowConfirmation(check); Wait(600); Shot("perfil-confirmado"); pp.CloseConfirmation.Execute(null); }
            if (Runs("2")) { vm.Navigate.Execute(Page.Mouse); Wait(600);
            if (vm.CurrentContent is MouseTestViewModel m) { m.ShowCheck = true; m.ButtonDown("Left", 0); m.WheelMoved(120); Wait(600); Shot("raton-chequeo"); m.ShowCheck = false; }
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "opticx-obs-shot", "live.txt"), new[] { "stream", "+delivery-optimization-off", "+gamedvr-off", "-discord-low-priority" });
            foreach (var kv in new Dictionary<Page, string> { { Page.Privacy, "privacidad" }, { Page.Services, "servicios" }, { Page.Debloat, "debloat" }, { Page.Programs, "programas" }, { Page.Cleanup, "limpieza" },
                { Page.Repairs, "arreglos" }, { Page.Graphics, "grafica" }, { Page.GameGpu, "grafica-por-juego" }, { Page.GameLatency, "latencia-por-juego" }, { Page.GpuTuning, "energia-gpu" }, { Page.Fps, "medidor-fps" }, { Page.Streaming, "grabar-y-emitir" }, { Page.Latency, "latencia" }, { Page.Interrupts, "interrupciones" }, { Page.UsbRate, "hz-usb" }, { Page.Disks, "discos" }, { Page.Featured, "windows-featured" }, { Page.Info, "tarjetas-informativas" }, { Page.IntelApo, "intel-apo" }, { Page.NvidiaProfiles, "perfiles-nvidia" }, { Page.Diagnostics, "diagnostico" }, { Page.Log, "registro" }, { Page.Defender, "defender" } })
            { vm.Navigate.Execute(kv.Key); Wait(900); Shot(kv.Value); }
            { vm.Navigate.Execute(Page.RadeonProfiles); Wait(900); Shot("perfiles-radeon"); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToEnd(); Wait(500); Shot("perfiles-radeon-abajo"); }
            { var pc = vm.Context.System; vm.Context.System = new OpTicX.Engine.SystemAccess.SystemInfo(26100, false, new List<string> { "amd" }) { CpuName = "AMD Ryzen 9 9950X3D 16-Core Processor" };
              vm.Context.Registry.SetValue(OpTicX.Engine.Hardware.VCache.Service, "Start", 3, Microsoft.Win32.RegistryValueKind.DWord);
              vm.Navigate.Execute(Page.Ryzen); Wait(900); Shot("ryzen"); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToEnd(); Wait(500); Shot("ryzen-abajo"); vm.Context.System = pc; }
            { vm.Navigate.Execute(Page.Privacy); Wait(900); vm.ShowDetails.Execute(((CatalogSliceViewModel)vm.CurrentContent).Rows.First()); Wait(900); Shot("mas-informacion");
              vm.ShowDetails.Execute(vm.Catalog.Rows.OrderByDescending(r => r.Does.Length + r.Benefit.Length + r.Tradeoff.Length).First()); Wait(900); Shot("mas-informacion-larga"); vm.CloseDetails.Execute(null); }
            { vm.Navigate.Execute(Page.NvidiaProfiles); Wait(600); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToEnd(); Wait(700); Shot("perfiles-nvidia-abajo"); }
            { vm.Navigate.Execute(Page.Info); Wait(600); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToVerticalOffset(760); Wait(700); Shot("tarjetas-informativas-abajo"); }
            { vm.Navigate.Execute(Page.Defender); Wait(600); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToEnd(); Wait(500); Shot("defender-abajo"); } }
            if (Runs("3"))
            {
            { vm.Navigate.Execute(Page.Programs); var pg = (ToolPageViewModel)vm.CurrentContent; Wait(900); Shot("programas-instalar"); pg.SetFilter.Execute("installed"); Wait(900); Shot("programas-instalados");
              sayYes = true; pg.Rows.Single(r => r.Title == "Zap Player").Actions.Last().Command.Execute(null); Wait(900); sayYes = false; Shot("programas-restos"); pg.Actions[1].Command.Execute(null); pg.SetFilter.Execute("catalog"); }
            vm.Navigate.Execute(Page.Power); Wait(900); Shot("energia-resumen"); ((PowerViewModel)vm.CurrentContent).ApplyRecommended.Execute("ultra"); Wait(900); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToVerticalOffset(330); Wait(500); Shot("energia-planes"); ((PowerViewModel)vm.CurrentContent).CancelRecommended.Execute(null); ((PowerViewModel)vm.CurrentContent).SetTab.Execute("processor"); Wait(700); Shot("energia-procesador"); vm.ShowHelp = true; Wait(500); Shot("guia-de-pagina"); vm.ShowHelp = false;
            vm.PickZip = () => UsbSample.Zip("NoPatch", "K1", "K4", "K8"); vm.Navigate.Execute(Page.UsbRate); Wait(900); ((ToolPageViewModel)vm.CurrentContent).Rows.Single(r => r.Id == "driver").Actions[1].Command.Execute(null); Wait(900); Shot("hz-usb-listo");
            { var r = ((ToolPageViewModel)vm.CurrentContent).Rows.Single(x => x.Title == "Wireless Controller"); sayYes = true; r.Option = r.Options.Single(o => o.Id == "1000"); Wait(900); sayYes = false; Shot("hz-usb-a-prueba"); UsbSample.Dispose(); }
            vm.Navigate.Execute(Page.Latency); ((ToolPageViewModel)vm.CurrentContent).Actions[0].Command.Execute(null); Wait(900); Shot("latencia-medida");
            vm.Navigate.Execute(Page.Streaming); Wait(600); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 400) sv.ScrollToEnd();
            Wait(600); Shot("grabar-y-emitir-abajo");
            vm.Navigate.Execute(Page.Overclock); Wait(900); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 400) sv.ScrollToVerticalOffset(350); Wait(500); Shot("overclock-ajustar-2");
            { var oc = (OverclockViewModel)vm.CurrentContent; void Down(double y) { foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 700) sv.ScrollToVerticalOffset(y); Wait(500); }
              Down(1150); Shot("overclock-ajustar-3"); Down(1800); Shot("overclock-ajustar-4"); Down(99999); Shot("overclock-ajustar-fin");
              for (var i = 0; i < 4; i++) liveTick?.Invoke(); Wait(500); oc.FanCurve.Execute(null); Wait(400); Down(1150); Shot("overclock-ventilador"); oc.FanAuto.Execute(null); Down(0); Shot("overclock-ajustar"); oc.Tab = "curve"; oc.SelectedPoint = 72; oc.CurveUp.Execute(null); oc.CurveUp.Execute(null); oc.CurveUp.Execute(null); oc.Flatten.Execute(null); Wait(700); Down(0); Shot("overclock-curva"); Down(99999); Shot("overclock-curva-abajo"); oc.ApplyTune.Execute(null); Wait(500); Down(0); sayYes = true; oc.ApplyTune.Execute(null); Wait(900); sayYes = false; Shot("overclock-mantener"); oc.DropTune.Execute(null); Wait(500);
              { oc.Tab = "curve"; oc.RestoreFactory.Execute(null); Wait(900); var chip = new OpTicX.Engine.Tests.Fakes.FakeSilicon(ShotCard) { Heat = 58 }; oc.OpenBench = _ => chip; oc.UndervoltSample = chip.Sample; var hold = new System.Threading.ManualResetEventSlim();
                oc.UndervoltSleep = _ => { }; chip.OnRun = n => { if (n == 3) hold.Wait(8000); }; sayYes = true; oc.UndervoltStart.Execute(null); Wait(1200); Down(0); Shot("overclock-undervolt-midiendo"); hold.Set(); while (!oc.Undervolt.IsCompleted) Wait(200); sayYes = false; Wait(900); Down(0); Shot("overclock-undervolt"); sayYes = true; oc.RestoreFactory.Execute(null); Wait(900); sayYes = false; Down(0); Shot("overclock-undervolt-quitado"); }
              oc.Tab = "limit"; Wait(600); Down(0); Shot("overclock-buscar"); Down(99999); Shot("overclock-buscar-abajo"); oc.Tab = "live"; Wait(600); Down(0); Shot("overclock-en-vivo"); oc.Tab = "cpu"; Wait(600); Down(0); Shot("overclock-cpu"); oc.Tab = "tune"; }
            vm.Navigate.Execute(Page.Catalog);
            vm.NetworkReader = new FakeNet();
            vm.Navigate.Execute(Page.Network); Wait(900); Shot("red");
            vm.Navigate.Execute(Page.Monitor); Wait(300);
            for (int i = 0; i < 180; i++) { counters.Cpu = 25 + 20 * System.Math.Sin(i / 9.0); counters.Gpu = 60 + 25 * System.Math.Sin(i / 14.0); counters.Ram = (5L << 30) + (i % 40) * (20L << 20); liveTick?.Invoke(); }
            Wait(900); Shot("monitor");
            vm.Navigate.Execute(Page.Bios); Wait(1200); Shot("bios");
            var isOpen = typeof(NewsViewModel).GetProperty("IsOpen"); vm.Navigate.Execute(Page.Home); Wait(600); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 400) sv.ScrollToVerticalOffset(480);
            foreach (var b in Descend<System.Windows.Controls.Button>(w).Where(b => b.Command != null && System.Windows.Automation.AutomationProperties.GetName(b) == (string)app.TryFindResource("Home.Proc.Show")).ToList()) b.Command.Execute(null);
            Wait(900); Shot("inicio-abajo"); foreach (var sv in Descend<System.Windows.Controls.ScrollViewer>(w)) if (sv.ActualWidth > 400) sv.ScrollToEnd(); Wait(500); Shot("inicio-final"); isOpen.SetValue(vm.News, true); Wait(600); Shot("novedades"); isOpen.SetValue(vm.News, false);
            w.Width = 1366; w.Height = 768; w.UpdateLayout(); w.IsCompact = true; vm.Navigate.Execute(Page.Home); Wait(600); Shot("menu-plegado"); w.IsCompact = false;
            }
            w.Close();
            // WPF only writes these to a debugger: the text is simply missing on screen.
            Assert.True(broken.Count == 0, string.Join("\n", broken));
        }
        finally
        {
            app.Shutdown();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    });

    // Fake sensors for the monitor shot: a dedicated GPU with full sensors, an integrated one with temperature only, one disk.
    class BrokenBindings : System.Diagnostics.TraceListener
    {
        public HashSet<string> Found; string line = "";
        public override void Write(string message) => line += message;
        public override void WriteLine(string message) { var t = line + message; line = ""; if (t.Contains("path error")) Found.Add(t.Length > 400 ? t.Substring(0, 400) : t); }
    }
    class FakeRoutines : OpTicX.Engine.SystemAccess.IRoutineTrace
    {
        public void Start(System.Action<ulong, double> on) { for (var i = 0; i < 9000; i++) { on(10, 40 + i % 90); on(20, i % 700 == 0 ? 1340 : 30); on(30, 12); } }
        public int Stop() => 0;
        public int Discarded => 0;
        public IReadOnlyList<OpTicX.Engine.SystemAccess.LoadedDriver> Drivers() => new[] { new OpTicX.Engine.SystemAccess.LoadedDriver { Start = 10, File = "ndis.sys" }, new OpTicX.Engine.SystemAccess.LoadedDriver { Start = 20, File = "nvlddmkm.sys" }, new OpTicX.Engine.SystemAccess.LoadedDriver { Start = 30, File = "USBXHCI.SYS" } };
    }
    class RichPower : OpTicX.Engine.Power.IPowerSettingsReader
    {
        const string Cpu = "54533251-82be-4824-96c1-47b60b740d00";
        static OpTicX.Engine.Power.PowerSettingInfo R(string sub, string id, string name, uint ac, uint dc, string units, uint max = 100) => new OpTicX.Engine.Power.PowerSettingInfo { SubgroupGuid = sub, SettingGuid = id, Name = name, Ac = ac, Dc = dc, AcWindows = 5, AcDefault = 5, DcDefault = 5, Min = 0, Max = max, Units = units };
        public IReadOnlyList<OpTicX.Engine.Power.PowerSettingInfo> ReadAll(out IReadOnlyList<string> errors)
        {
            errors = new string[0];
            return new[]
            {
                R(Cpu, "893dee8e-2bef-41e0-89c6-b55d0929964c", "Estado mínimo del procesador", 5, 5, "%"), R(Cpu, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", "Preferencia de energía del procesador", 0, 50, "%"),
                R(Cpu, "bc5038f7-23e0-4960-96da-33abaf5935ec", "Estado máximo del procesador", 100, 100, "%"), R(Cpu, "00000000-0000-0000-0000-000000000001", "Ajuste sin nota", 3, 3, ""),
                new OpTicX.Engine.Power.PowerSettingInfo { SubgroupGuid = Cpu, SettingGuid = "be337238-0d82-4146-a960-4f3749d470c7", Name = "Modo de rendimiento del procesador", Ac = 1, Dc = 1, AcWindows = 1, AcDefault = 1, DcDefault = 1, Options = new[] { new OpTicX.Engine.Power.PowerOption { Value = 1, Name = "Habilitado" }, new OpTicX.Engine.Power.PowerOption { Value = 2, Name = "Agresivo" } } },
                R("238c9fa8-0aad-41ed-83f4-97be242c8f20", "9d7815a6-7ee4-497e-8888-515a05f02364", "Tiempo para suspender", 0, 15, "min"), R("7516b95f-f776-4464-8c53-06167f40cc99", "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e", "Apagar pantalla tras", 10, 5, "min"),
            };
        }
    }
    class Quiet : OpTicX.Engine.SystemAccess.ICommandRunner { public OpTicX.Engine.SystemAccess.CommandResult Run(string exe, string args) => new OpTicX.Engine.SystemAccess.CommandResult { Output = "" }; }
    class Still : OpTicX.Engine.Changes.IChange, OpTicX.Engine.Changes.IFromWindows
    {
        public bool FromWindows => Id == "low-latency-shell-on" || Id == "explorer-fast-start-on";
        public bool On; public string Id;
        public string Key => "still:" + Id; public OpTicX.Engine.Changes.Scope Scope => OpTicX.Engine.Changes.Scope.User; public string AppliedValue => "1"; public string DefaultValue => "0";
        public bool TargetExists() => Id != "low-latency-apps-on"; public string ReadCurrent() => On || FromWindows ? "1" : "0"; public void Write(string value) { }
    }
    class FakeServices : OpTicX.Engine.Tools.IServiceList
    {
        public bool En;
        static OpTicX.Engine.Tools.ServiceItem I(string n, string d, string start, bool on, string what = "") => new OpTicX.Engine.Tools.ServiceItem { Name = n, DisplayName = d, Description = what, Start = start, Running = on, Level = OpTicX.Engine.Tools.ServiceRules.Level(n, d) };
        public IReadOnlyList<OpTicX.Engine.Tools.ServiceItem> List() => new[] { I("bthserv", En ? "Bluetooth Support Service" : "Servicio de compatibilidad con Bluetooth", "manual", true), I("RpcSs", En ? "Remote Procedure Call (RPC)" : "Llamada a procedimiento remoto (RPC)", "auto", true),
            I("WinDefend", En ? "Microsoft Defender Antivirus Service" : "Servicio de antivirus de Microsoft Defender", "auto", true), I("Fax", "Fax", "manual", false, En ? "Sends and receives faxes using this computer and the network." : "Permite enviar y recibir faxes con los recursos de este equipo y de la red."), I("DiagTrack", En ? "Connected User Experiences and Telemetry" : "Experiencias del usuario y telemetría asociadas", "auto", true, En ? "Collects usage and diagnostic data about the computer." : "Reúne información de uso y diagnóstico del equipo."), I("MapsBroker", En ? "Downloaded Maps Manager" : "Administrador de mapas descargados", "delayed-auto", false, En ? "Gives apps access to downloaded maps." : "Da a las aplicaciones acceso a los mapas descargados."), I("WSearch", "Windows Search", "delayed-auto", true, En ? "Indexes files, email and other content so they are found sooner." : "Indexa archivos, correo y otros contenidos para encontrarlos antes."), I("AcmeUpdater", "Acme Updater", "auto", true), I("Spooler", En ? "Print Spooler" : "Cola de impresión", "auto", true) };
    }
    class FakeDiag : OpTicX.Engine.Tools.IDiagnostics
    {
        public IReadOnlyList<OpTicX.Engine.Tools.ErrorGroup> Errors(int days) => new[] { new OpTicX.Engine.Tools.ErrorGroup { Kind = "gpu-reset", Count = 2, Last = new System.DateTime(2026, 12, 10, 21, 5, 0) } };
        public IReadOnlyList<OpTicX.Engine.Tools.TimerSample> TimerTest() => new OpTicX.Engine.Tools.TimerSample[0];
        public IReadOnlyList<OpTicX.Engine.Tools.DiskHealth> Disks() => new[] { new OpTicX.Engine.Tools.DiskHealth { Name = "NVMe 1 TB", Status = "healthy" } };
        public IReadOnlyList<OpTicX.Engine.Tools.DriverProblem> Drivers() => new OpTicX.Engine.Tools.DriverProblem[0];
    }

    class Calm : OpTicX.Engine.Overclock.IStabilityEvents { public bool CrashSince(System.DateTime utc) => false; }

    class FakeClocks : OpTicX.Engine.SystemAccess.IGpuClocks
    {
        public OpTicX.Engine.SystemAccess.GpuClockRange Read(string id) => new OpTicX.Engine.SystemAccess.GpuClockRange { CoreMin = 210, CoreMax = 2100, MemoryMax = 6000 };
        public string LockCore(string id, int min, int max) => null; public string FreeCore(string id) => null; public string LockMemory(string id, int mhz) => null; public string FreeMemory(string id) => null; public string SetPower(string id, int w) => null;
    }
    class ShotDriver : OpTicX.Engine.SystemAccess.IGpuCurveReader { public int[] Offsets(string id) => new OpTicX.Engine.Overclock.Macm.MacmClient(() => ShotCard, null, _ => { }).Read().Gpus[0].Curve.Select(x => x.OffsetKhz).ToArray(); }
    static OpTicX.Engine.Tests.Fakes.FakeMacmView ShotCard;
    static OpTicX.Engine.Tests.UsbPc UsbSample;
    static bool sayYes;
    class FakeApo : OpTicX.Engine.Hardware.IApoSource { public OpTicX.Engine.Hardware.ApoState Read() => new OpTicX.Engine.Hardware.ApoState { Framework = true, FastCores = 4 }; }
    internal static void FakeTools(OpTicX.Engine.Engine.CliContext c, string dir)
    {
        c.GpuPower = new OpTicX.Engine.Hardware.GpuTuningStore(new OpTicX.Engine.Tests.FakeGpuPower(), Path.Combine(dir, "gpu-power.txt"));
        c.Defender = new OpTicX.Engine.Hardware.DefenderTuningStore(new OpTicX.Engine.Tests.FakeDefender(), Path.Combine(dir, "defender-tune.txt"));
        c.Apo = new FakeApo(); c.Radeon = new OpTicX.Engine.Hardware.RadeonStore(new OpTicX.Engine.Tests.FakeRadeon(), Path.Combine(dir, "radeon.txt")); c.NvidiaProfile = new OpTicX.Engine.Hardware.NvidiaProfileStore(new OpTicX.Engine.Tests.FakeNvidia(), Path.Combine(dir, "nv.txt"));
        // The real texts over an engine that never touches the PC.
        c.Catalog = OpTicX.Engine.Catalog.CatalogLoader.LoadFromDirectory(Path.Combine(RepoRoot(), "catalog"));
        c.Engine = new OpTicX.Engine.Engine.TweakEngine(new OpTicX.Engine.Backup.BackupStore(Path.Combine(dir, "bm"), Path.Combine(dir, "bu")), t => new List<OpTicX.Engine.Changes.IChange> { new Still { Id = t.Id, On = t.Id.GetHashCode() % 3 == 0 } }, _ => true, _ => { });
        var ab = ShotCard = OpTicX.Engine.Tests.Fakes.FakeMacmView.WithCurve(true, false);
        c.Macm = new OpTicX.Engine.Overclock.Macm.MacmClient(() => ab, null, _ => { });
        c.GpuStepper = new OpTicX.Engine.Overclock.GpuStepper(c.Macm, new Calm(), Path.Combine(dir, "gpu-steps.yml"), null, () => System.DateTime.UtcNow, _ => { }) { Thermal = () => OpTicX.Engine.Analysis.ThermalState.Cold };
        c.GpuPresets = new OpTicX.Engine.Overclock.GpuPresets(Path.Combine(dir, "gpu-presets.yml"), null, _ => { }); c.GpuFan = new OpTicX.Engine.Overclock.GpuFanCurve(c.Macm, _ => 62, Path.Combine(dir, "gpu-fan.txt"), null, _ => { });
        c.GpuLocks = new OpTicX.Engine.Overclock.GpuLocks(new FakeClocks(), Path.Combine(dir, "gpu-locks.txt"), () => System.DateTime.UtcNow, null, _ => { });
        c.Gpus = () => new[] { new OpTicX.Engine.Hardware.GpuCard { Name = "NVIDIA GeForce RTX 4060 Laptop GPU", Vendor = "nvidia", Driver = "32.0.16.1714", MemoryBytes = 8L << 30 }, new OpTicX.Engine.Hardware.GpuCard { Name = "Intel(R) UHD Graphics", Vendor = "intel", Driver = "31.0.101.4502", Integrated = true } };
        var quiet = new Quiet(); var reg = new OpTicX.Engine.Tests.Fakes.FakeRegistry();
        c.Registry = c.Registry ?? reg; foreach (var g in new[] { "Counter-Strike 2\\cs2", "Fortnite\\FortniteClient" }) c.Registry.SetValue(OpTicX.Engine.Tools.GameGpu.Root, "D:\\Juegos\\" + g + ".exe", "GpuPreference=2;", Microsoft.Win32.RegistryValueKind.String);
        const string Pci = @"HKLM\SYSTEM\CurrentControlSet\Enum\PCI\";
        foreach (var (id, name, guid) in new[] { ("G", "NVIDIA GeForce RTX 4060", "{4d36e968-e325-11ce-bfc1-08002be10318}"), ("U", "USB 3.20 eXtensible Host Controller", "{36fc9e60-c465-11cf-8056-444553540000}"), ("N", "Realtek Gaming GbE Family Controller", "{4d36e972-e325-11ce-bfc1-08002be10318}"),
            ("A", "High Definition Audio Controller", "{4d36e96c-e325-11ce-bfc1-08002be10318}"), ("D", "Standard NVM Express Controller", "{4d36e97b-e325-11ce-bfc1-08002be10318}") })
        { c.Registry.SetValue(Pci + id + @"\1", "ClassGUID", guid, Microsoft.Win32.RegistryValueKind.String); c.Registry.SetValue(Pci + id + @"\1", "FriendlyName", name, Microsoft.Win32.RegistryValueKind.String); }
        UsbSample = new OpTicX.Engine.Tests.UsbPc(); c.UsbRates = UsbSample.Rates; c.CreateRestorePoint = (_, __) => true;
        UsbSample.Add("Wireless Controller", 2, 4, true, "pad"); UsbSample.Add("USB Optical Mouse", 1, 10); UsbSample.Add("Gaming Mouse", 2, 1); UsbSample.Add("Gaming Keyboard", 2, 1, true, "keyboard");
        c.InterruptUse = id => new OpTicX.Engine.Tools.InterruptUse { Support = 3, Irqs = { id.Contains(@"\A\") ? 17u : 4294967273u } };
        var fps = new OpTicX.Engine.Tools.FrameTest { Game = "game" };
        foreach (var v in new[] { 118.2, 121.4, 119.9 }) { fps.Before.Add(new OpTicX.Engine.Tools.FrameRun { At = new System.DateTime(2026, 1, 2, 18, 30, 0), Fps = v, Low = v * 0.61, Jitter = 1.4 }); fps.After.Add(new OpTicX.Engine.Tools.FrameRun { At = new System.DateTime(2026, 1, 2, 19, 10, 0), Fps = v + 7, Low = v * 0.67, Jitter = 1.1 }); }
        c.Frames = new OpTicX.Engine.Tools.FrameMeter { FilePath = Path.Combine(Path.GetTempPath(), "opticx-fps-shot.txt") }; c.Frames.Save(fps);
        var obs = Path.Combine(Path.GetTempPath(), "opticx-obs-shot"); Directory.CreateDirectory(obs);
        string[] Obs(string lag, string skip, string drop) => new[] { "18:00:00.000: ==== Streaming Start ====", "19:12:00.000: Output 's': Number of lagged frames due to rendering lag/stalls: 9 (" + lag + "%)", "19:12:00.000: Output 's': Number of dropped frames due to insufficient bandwidth/connection stalls: 9 (" + drop + "%)", "19:12:00.000: Video stopped, number of skipped frames due to encoding lag: 9/99 (" + skip + "%)", "19:12:00.000: ==== Streaming Stop ====" };
        File.WriteAllLines(Path.Combine(obs, "2026-01-03 17-55-00.txt"), Obs("6.4", "1.8", "0.3")); File.WriteAllLines(Path.Combine(obs, "2026-01-02 17-55-00.txt"), Obs("0.1", "0.2", "3.1"));
        c.Live = new OpTicX.Engine.Tools.LiveSession(c, Path.Combine(obs, "live.txt"));
        Directory.CreateDirectory(Path.Combine(obs, "cfg", "basic", "profiles", "Directo")); File.WriteAllText(Path.Combine(obs, "cfg", "user.ini"), "[Basic]\nProfileDir=Directo\n");
        File.WriteAllText(Path.Combine(obs, "cfg", "basic", "profiles", "Directo", "basic.ini"), "[Output]\nMode=Simple\n[SimpleOutput]\nStreamEncoder=nvenc\nRecEncoder=nvenc\nNVENCPreset2=p5\n[Video]\nBaseCX=1920\nOutputCX=1280\nScaleType=bicubic\n");
        c.ObsSettings = new OpTicX.Engine.Tools.ObsSettings(Path.Combine(obs, "cfg"), () => false);
        c.Latency = new OpTicX.Engine.Tools.DriverLatency { Trace = new FakeRoutines(), Wait = _ => { }, Describe = f => new KeyValuePair<string, string>(f[0] == 'n' && f[1] == 'v' ? "NVIDIA Windows Kernel Mode Driver" : f[0] == 'n' ? "Network Driver Interface Specification" : "USB XHCI Driver", f[1] == 'v' ? "NVIDIA Corporation" : "Microsoft Corporation") };
        c.ObsLogDir = obs; c.ObsExe = @"C:\Program Files\obs-studio\bin\64bit\obs64.exe";
        c.PowerSettings = new RichPower(); c.PowerNotes = OpTicX.Engine.Power.PowerNotes.Load(Path.Combine(RepoRoot(), "catalog-notes", "power-notes.yml"));
        c.Cores = () => Enumerable.Range(0, 8).Select(i => new OpTicX.Engine.SystemAccess.CpuCore { Index = i, First = i < 4 ? i * 2 : i + 4, Threads = i < 4 ? 2 : 1, Efficiency = i < 4 ? 1 : 0 }).ToList();
        c.Services = new FakeServices(); c.Diagnostics = new FakeDiag(); c.Repairs = OpTicX.Engine.Tools.Repairs.All(quiet, quiet, reg);
        c.CleanAreas = OpTicX.Engine.Tools.Cleaner.DefaultAreas(quiet, reg).Select((a, i) => new OpTicX.Engine.Tools.CleanArea { Id = a.Id, OnByDefault = a.OnByDefault, Scan = () => new OpTicX.Engine.Tools.CleanResult { Files = 120 * (i + 1), Bytes = (i + 1) * (310L << 20) }, Clean = () => new OpTicX.Engine.Tools.CleanResult() }).ToList();
        c.Programs = OpTicX.Engine.Tools.ProgramList.Load(Path.Combine(OutDir(), "..", "..", "catalog-notes", "programs.yml")); c.Winget = new OpTicX.Engine.Tools.Winget(quiet, "winget.exe");
        { // Installed tab: three programs, one shared piece and one whose uninstaller is gone
            var files = new OpTicX.Engine.Tests.UninstallerTests.FakeFiles();
            void App(string id, string name, string pub, string ver, string folder, int kb, string unins)
            {
                var k = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + id;
                reg.SetValue(k, "DisplayName", name, Microsoft.Win32.RegistryValueKind.String); reg.SetValue(k, "Publisher", pub, Microsoft.Win32.RegistryValueKind.String);
                reg.SetValue(k, "DisplayVersion", ver, Microsoft.Win32.RegistryValueKind.String); reg.SetValue(k, "EstimatedSize", kb, Microsoft.Win32.RegistryValueKind.DWord);
                reg.SetValue(k, "InstallDate", "20261128", Microsoft.Win32.RegistryValueKind.String);
                if (folder != null) { reg.SetValue(k, "InstallLocation", folder, Microsoft.Win32.RegistryValueKind.String); files.Dirs.Add(folder); }
                if (unins != null) { reg.SetValue(k, "UninstallString", unins, Microsoft.Win32.RegistryValueKind.String); files.Text[unins] = ""; }
            }
            App("7-Zip", "7-Zip 24.08 (x64)", "Igor Pavlov", "24.08", @"C:\PF\7-Zip", 5900, @"C:\PF\7-Zip\Uninstall.exe");
            App("Zap", "Zap Player", "Zap Software Inc.", "2.4.1", @"C:\PF\Zap Player", 182000, null);
            App("Vlc", "VLC media player", "VideoLAN", "3.0.21", @"C:\PF\VideoLAN\VLC", 165000, @"C:\PF\VideoLAN\VLC\uninstall.exe");
            App("Vc", "Microsoft Visual C++ 2015-2022 Redistributable (x64)", "Microsoft Corporation", "14.42", null, 20000, @"C:\PD\Package Cache\vc.exe");
            files.Dirs.Add(@"C:\U\me\AppData\Roaming\Zap Player"); files.Text[@"C:\U\me\Desktop\Zap Player.lnk"] = @"C:\PF\Zap Player\zap.exe";
            reg.SetValue(@"HKCU\Software\Zap Player\Settings", "Volume", 80, Microsoft.Win32.RegistryValueKind.DWord);
            c.Uninstaller = new OpTicX.Engine.Tools.Uninstaller(reg, quiet, quiet, files, OpTicX.Engine.Tests.UninstallerTests.Roots, dir);
        }
        c.Disks = () => new List<OpTicX.Engine.Tools.DiskInfo>
        {
            new OpTicX.Engine.Tools.DiskInfo { Number = 0, Model = "ST500DM002-1BD142", Bytes = 500_107_862_016, Kind = "hdd", Letters = { "C" }, System = true, Health = 0, Temperature = 38, Hours = 31840 },
            new OpTicX.Engine.Tools.DiskInfo { Number = 1, Model = "SanDisk Ultra USB 3.0", Bytes = 30_752_636_928, Kind = "usb", Letters = { "E" }, Health = 0 },
        };
        c.LogFile = Path.Combine(dir, "fake-log.txt"); Directory.CreateDirectory(dir);
        File.WriteAllLines(c.LogFile, new[] { "2026-12-10 18:00:00 | apply | game-mode-off | HKCU\\Software\\Microsoft\\GameBar:AutoGameModeEnabled | 1 -> 0", "2026-12-11 19:30:00 | revert | game-mode-off | HKCU\\Software\\Microsoft\\GameBar:AutoGameModeEnabled | 0 -> 1", "2026-12-12 09:10:00 | error | wu-off | sc.exe failed (5)" });
    }

    class FakeSensors : OpTicX.Engine.SystemAccess.ISensorReader
    {
        int i;
        public OpTicX.Engine.SystemAccess.SensorSnapshot Read()
        {
            i++;
            var s = new OpTicX.Engine.SystemAccess.SensorSnapshot { CpuMhz = 3600 + 600 * System.Math.Sin(i / 7.0), CpuTempC = 55 + 12 * System.Math.Sin(i / 11.0) };
            s.Gpus.Add(new OpTicX.Engine.SystemAccess.GpuSensors { Name = "NVIDIA GeForce RTX 4060", HeldBackBy = 0x4, TempC = 62 + 8 * System.Math.Sin(i / 13.0), HotspotC = 74 + 8 * System.Math.Sin(i / 13.0),
                CoreMhz = 2400 + 200 * System.Math.Sin(i / 5.0), MemMhz = 8500, PowerW = 95 + 25 * System.Math.Sin(i / 6.0), FanPercent = 45 + 10 * System.Math.Sin(i / 20.0),
                LoadPercent = 70 + 25 * System.Math.Sin(i / 14.0), VramUsedBytes = 5L << 30, VramTotalBytes = 8L << 30 });
            s.Gpus.Add(new OpTicX.Engine.SystemAccess.GpuSensors { Name = "AMD Radeon Graphics", TempC = 48 + 4 * System.Math.Sin(i / 9.0) });
            s.Disks.Add(new OpTicX.Engine.SystemAccess.DiskSensors { Name = "Samsung SSD 980 1TB", TempC = 41, WearPercent = 3 });
            return s;
        }
    }

    class FakeFirmware : OpTicX.Engine.Hardware.IFirmwareSource
    {
        public OpTicX.Engine.Hardware.FirmwareInfo Read() => new OpTicX.Engine.Hardware.FirmwareInfo { BoardMaker = "ASUSTeK COMPUTER INC.", BoardModel = "TUF GAMING B550-PLUS",
            BiosMaker = "American Megatrends Inc.", BiosVersion = "2803", BiosDate = new System.DateTime(2023, 4, 12), Uefi = true, SecureBoot = false, Virtualization = true };
    }

    internal static string RepoRoot()
    {
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (root != null && !File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        return root.FullName;
    }

    class FakeNet : OpTicX.App.Network.INetworkReader
    {
        public OpTicX.App.Network.NetworkSnapshot Read() => new OpTicX.App.Network.NetworkSnapshot { Name = "Ethernet", Kind = "cable", SpeedMbps = 1000, Ipv4 = "192.168.1.20", Dns = "192.168.1.1" };
    }
}
