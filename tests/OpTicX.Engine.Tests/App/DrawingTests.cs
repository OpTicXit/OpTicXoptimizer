using OpTicX.App.ViewModels;
using OpTicX.App.Controls;
using System.Windows.Controls;
using System.Linq;
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using OpTicX.App.Infrastructure;
using Xunit;

// Hardware acceleration and the animations switch are one for the whole process: these run alone, or the tests beside them would find them off.
[CollectionDefinition("Drawing", DisableParallelization = true)]
public class DrawingCollection { }

[Collection("Drawing")]
public class DrawingTests
{
    // Drawn by the processor nothing may move: snow, bulbs and every transition stand still, and move again with the graphics card.
    [Fact]
    public void WithoutHardwareAcceleration_NothingMoves() => Sta.Run(() =>
    {
        if (!OpTicX.App.Controls.Motion.Enabled || OpTicX.App.Controls.Motion.Light) return; // here it never moves
        try
        {
            OpTicX.App.Controls.Festive.On = true;
            foreach (var software in new[] { true, false })
            {
                RenderOptions.ProcessRenderMode = software ? System.Windows.Interop.RenderMode.SoftwareOnly : System.Windows.Interop.RenderMode.Default;
                Assert.Equal(!software, OpTicX.App.Controls.Motion.Enabled);
                var snow = new OpTicX.App.Controls.Snowfall(); var lights = new OpTicX.App.Controls.LightString();
                // No window: this group runs last, when another test has ended its Application and WPF no longer tells windows they have loaded.
                foreach (var x in new FrameworkElement[] { snow, lights }) x.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.Equal(software ? 1 : 3, snow.Children.Count); // still there, just quiet
                Assert.Equal(!software, snow.Children[snow.Children.Count - 1].RenderTransform is TranslateTransform move && move.HasAnimatedProperties);
                Assert.Equal(!software, lights.Children[1].HasAnimatedProperties);
                foreach (var x in new FrameworkElement[] { snow, lights }) x.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            }
        }
        finally { RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default; OpTicX.App.Controls.Festive.On = false; }
    });

    // What the app does at start and on every change in Settings: each look, palette and Christmas on or off, with the graphics card and without.
    [Fact]
    public void ApplyingALook_WearsItsColours_AndMovesOnlyWithTheGraphicsCard() => Sta.Run(() =>
    {
        _ = Application.ResourceAssembly; // registers pack://
        // Not constructed on purpose: Application's constructor would start the program.
        var app = (OpTicX.App.App)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(OpTicX.App.App));
        var res = new ResourceDictionary(); foreach (var f in new[] { "Theme", "Brand", "Festive" }) res.MergedDictionaries.Add(Sta.Load("Theme/" + f + ".xaml"));
        app.Resources = res; var apply = typeof(OpTicX.App.App).GetMethod("ApplyTheme", BindingFlags.Instance | BindingFlags.NonPublic);
        try
        {
            foreach (var software in new[] { false, true }) foreach (var look in new[] { "dark", "light", "neon" }) foreach (var id in new[] { "original", "gold", "christmas" }) foreach (var festive in new[] { true, false })
            {
                RenderOptions.ProcessRenderMode = software ? System.Windows.Interop.RenderMode.SoftwareOnly : System.Windows.Interop.RenderMode.Default;
                apply.Invoke(app, new object[] { new AppOptions(null) { Theme = look, Palette = id, Christmas = festive }, false });
                Assert.Equal(((SolidColorBrush)Palettes.Load(look, id)["Accent.Primary"]).Color, ((SolidColorBrush)app.Resources["Accent.Primary"]).Color);
                var bar = (LinearGradientBrush)app.Resources["Accent.Cool"];
                Assert.Equal(!software && OpTicX.App.Controls.Motion.Enabled && !OpTicX.App.Controls.Motion.Light, (bar.Transform?.HasAnimatedProperties ?? false) || (bar.RelativeTransform?.HasAnimatedProperties ?? false));
                Assert.Equal(festive, bar.MappingMode == BrushMappingMode.Absolute); // candy stripes
                Assert.Equal(festive, OpTicX.App.Controls.Festive.On);
            }
        }
        finally { RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default; OpTicX.App.Controls.Festive.On = false; }
    });

    // Here because it turns every animation off while it runs.
    [Fact]
    public void FirstBootWindow_EndsInTheRestart_WithNoWayToTheApp() => Sta.Run(() =>
    {
        OpTicX.App.Controls.Motion.AppEnabled = false; var restarts = 0;
        try
        {
            var vm = new FirstBootViewModel(new OpTicX.Engine.Engine.CliContext(), new OpTicX.App.Infrastructure.Localizer(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName(), "l.txt"), new System.Globalization.CultureInfo("es-ES")), "torneo", true, "nvme", (p, l, d, t) => System.Threading.Tasks.Task.FromResult(0));
            var w = new OpTicX.App.Views.FirstBootWindow(k => k == "FirstBoot.Countdown" ? "in {0}" : k, () => { }, () => restarts++, () => false);
            w.Ready(vm);
            void Click(string b) => ((Button)w.FindName(b)).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            foreach (var b in new[] { "MainButton", "ApplyButton", "ApplyButton", "ApplyButton" }) Click(b);
            Assert.Equal("in 20", ((TextBlock)w.FindName("Message")).Text);
            Assert.Equal(System.Windows.Visibility.Collapsed, ((Button)w.FindName("LaterButton")).Visibility);
            Assert.Equal(0, restarts);
            Click("MainButton"); Click("MainButton");
            Assert.Equal(1, restarts); Assert.True(w.Restarting);
            w.Close();
        }
        finally { OpTicX.App.Controls.Motion.AppEnabled = true; }
    });
}
