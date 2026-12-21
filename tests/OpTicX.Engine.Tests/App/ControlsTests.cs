using System;
using System.Linq;
using System.Windows.Controls;
using OpTicX.App.Controls;
using OpTicX.App.ViewModels;
using Xunit;

public class ControlsTests
{
    [Fact]
    public void FirstBootWindow_ShowsThePickedProfile_AndReviewIsOffUntilClicked() => Sta.Run(() =>
    {
        var vm = new OpTicX.App.ViewModels.FirstBootViewModel(new OpTicX.Engine.Engine.CliContext(), new OpTicX.App.Infrastructure.Localizer(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName(), "l.txt"), new System.Globalization.CultureInfo("es-ES")), "torneo", true, "nvme", (p, l, d, t) => throw new System.InvalidOperationException("not asked"));
        var w = new OpTicX.App.Views.FirstBootWindow(k => "[" + k + "]", () => { }, () => { }, () => false);
        Assert.False(((Button)w.FindName("MainButton")).IsEnabled); // nothing to choose until the PC has been read
        w.Ready(vm);
        Assert.True(((Button)w.FindName("MainButton")).IsEnabled);
        Assert.True(((RadioButton)w.FindName("DiskNvme")).IsChecked);
        void Click(string b) => ((Button)w.FindName(b)).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        bool Seen(string p) => ((System.Windows.UIElement)w.FindName(p)).Visibility == System.Windows.Visibility.Visible;
        Click("MainButton"); Assert.True(Seen("UsePart")); Assert.False(Seen("DiskPart"));
        Click("ApplyButton"); Assert.True(Seen("DiskPart")); Assert.False(Seen("UsePart"));
        Click("ApplyButton"); Assert.True(Seen("ProfilePart"));
        Assert.Equal("[FirstBoot.Apply]", ((Button)w.FindName("ApplyButton")).Content); // no programs or settings here: the last page
        Click("BackButton"); Assert.True(Seen("DiskPart"));
        var cards = ((System.Windows.Controls.Primitives.UniformGrid)w.FindName("ProfileCards")).Children.OfType<RadioButton>().ToList();
        Assert.Equal(new[] { "seguro", "competitivo", "extremo", "torneo", "hardcore", "" }, cards.Select(c => (string)c.Tag));
        Assert.Equal("torneo", cards.Single(c => c.IsChecked == true).Tag);
        Assert.Equal("[FirstBoot.Offline]", ((TextBlock)w.FindName("ProgramsNote")).Text);
        Assert.Equal("[Prof.Desc.torneo]", System.Windows.Automation.AutomationProperties.GetHelpText(cards[3]));
        Assert.Equal("[FirstBoot.Review]", System.Windows.Automation.AutomationProperties.GetName((System.Windows.DependencyObject)w.FindName("ReviewButton")));
        Assert.True(((RadioButton)w.FindName("LaptopCard")).IsChecked);
        Assert.False(w.Review);
        w.Close();
    });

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

    [Fact]
    public void RingGauge_ClampsValue() => Sta.Run(() =>
    {
        var g = new RingGauge { Value = 1.7 };
        Assert.Equal(1.0, g.Value);
        g.Value = -0.2;
        Assert.Equal(0.0, g.Value);
    });

    [Fact]
    public void RingGauge_OpenArc_Renders() => Sta.Run(() =>
    {
        var g = new RingGauge { Open = true, Value = 0.6, Label = "61 °C", Caption = "Temp", Width = 140, Height = 140 };
        g.Measure(new System.Windows.Size(140, 140)); g.Arrange(new System.Windows.Rect(0, 0, 140, 140));
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(140, 140, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bmp.Render(g);
    });

    [Fact]
    public void PendingCard_AutomationNameSaysPending() => Sta.Run(() =>
    {
        var c = new PendingCard();
        c.Resources.MergedDictionaries.Add(Sta.Load("Strings/Strings.es.xaml"));
        c.Title = "Limpieza";
        var name = System.Windows.Automation.AutomationProperties.GetName(c);
        Assert.Contains("Limpieza", name);
        Assert.Contains("Pendiente", name);
    });

    static void AssertKeys(string lang, params string[] keys) => Sta.Run(() =>
    {
        var d = Sta.Load("Strings/Strings." + lang + ".xaml");
        foreach (var k in keys) Assert.True(d[k] is string s && s.Length > 0, lang + " missing " + k);
    });

    [Theory, InlineData("es"), InlineData("en")]
    public void StatusTag_EveryRowStatusHasTextKey(string lang)
    {
        var keys = Array.ConvertAll((RowStatus[])Enum.GetValues(typeof(RowStatus)), s => "Status." + s);
        AssertKeys(lang, keys);
    }

    [Theory, InlineData("es"), InlineData("en")]
    public void RiskBadge_EveryRiskHasTextKey(string lang) => AssertKeys(lang, "Risk.low", "Risk.medium", "Risk.high");

    [Theory, InlineData("es"), InlineData("en")]
    public void CommonAndDialogKeysExist(string lang) => AssertKeys(lang, "Common.Pending", "Dialog.Yes", "Dialog.No", "Dialog.Cancel");

    [Fact]
    public void SmoothButton_DetachedFromTree_CanBeCollected() => Sta.Run(() =>
    {
        void Idle() => System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        WeakReference Make()
        {
            var b = new System.Windows.Controls.Button();
            OpTicX.App.Controls.Fx.SetSmooth(b, true);
            var w = new System.Windows.Window { Content = b, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000 };
            w.Show(); Idle(); w.Content = null; w.Close(); Idle(); // Loaded then Unloaded
            return new WeakReference(b);
        }
        var wr = Make();
        for (int i = 0; i < 5 && wr.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.False(wr.IsAlive);
    });

    [Theory]
    [InlineData("Windows 10 Pro", "26300", "Windows 11 Pro (26300)")]
    [InlineData("Windows 10 Pro", "19045", "Windows 10 Pro (19045)")]
    [InlineData("Windows 10 Home", null, "Windows 10 Home")]
    public void WindowsName_UsesBuildToTellWindows11(string name, string build, string expected) =>
        Assert.Equal(expected, OpTicX.App.ViewModels.MainViewModel.FormatWindowsName(name, build));

    [Fact]
    public void StatusTag_ResolvesTextAndColourFromKeys() => Sta.Run(() =>
    {
        var t = new StatusTag();
        t.Resources.MergedDictionaries.Add(Sta.Load("Theme/Theme.xaml"));
        t.Resources.MergedDictionaries.Add(Sta.Load("Strings/Strings.es.xaml"));
        t.Status = RowStatus.Applied;
        Assert.Equal("Aplicada", t.Text);
        Assert.Equal("#FF22E39B", ((System.Windows.Media.SolidColorBrush)t.Foreground).Color.ToString()); // State.Success
        t.Status = RowStatus.NotCompatible;
        Assert.Equal(0.6, t.Opacity);
    });

    [Fact]
    public void ToastHost_ShowsThenIsHiddenInitially() => Sta.Run(() =>
    {
        var h = new ToastHost();
        Assert.Equal(System.Windows.Visibility.Collapsed, h.Visibility);
        h.Show("hola", ToastKind.Success);
        Assert.Equal(System.Windows.Visibility.Visible, h.Visibility);
        Assert.Equal("hola", h.Content);
    });
}

public class ConfirmDialogTests
{
    static void Click(ConfirmDialog d, string name) =>
        ((System.Windows.Controls.Primitives.ButtonBase)d.FindName(name)).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

    // Esc presses whichever button has IsCancel.
    static void Esc(ConfirmDialog d) { foreach (var n in new[] { "Yes", "No", "Cancel" }) if (((System.Windows.Controls.Button)d.FindName(n)).IsCancel) { Click(d, n); return; } }

    [Fact] public void Ask_Yes_IsTrue() => Sta.Run(() => { var d = ConfirmDialog.CreateAsk(null, "m", "Y", "N"); Click(d, "Yes"); Assert.True(d.Accepted); });
    [Fact] public void Ask_No_IsFalse() => Sta.Run(() => { var d = ConfirmDialog.CreateAsk(null, "m", "Y", "N"); Click(d, "No"); Assert.False(d.Accepted); });
    [Fact] public void Ask_Esc_IsFalse() => Sta.Run(() => { var d = ConfirmDialog.CreateAsk(null, "m", "Y", "N"); Esc(d); Assert.False(d.Accepted); });
    [Fact] public void Ask_ClosedWithoutChoice_IsFalse() => Sta.Run(() => Assert.False(ConfirmDialog.CreateAsk(null, "m", "Y", "N").Accepted));

    [Fact] public void Uninstall_Yes() => Sta.Run(() => { var d = ConfirmDialog.CreateUninstall(null, "m"); Click(d, "Yes"); Assert.Equal(OpTicX.App.Infrastructure.UninstallChoice.RevertAndUninstall, d.Choice); });
    [Fact] public void Uninstall_No() => Sta.Run(() => { var d = ConfirmDialog.CreateUninstall(null, "m"); Click(d, "No"); Assert.Equal(OpTicX.App.Infrastructure.UninstallChoice.UninstallOnly, d.Choice); });
    [Fact] public void Uninstall_Esc_IsCancel() => Sta.Run(() => { var d = ConfirmDialog.CreateUninstall(null, "m"); Esc(d); Assert.Equal(OpTicX.App.Infrastructure.UninstallChoice.Cancel, d.Choice); });
    [Fact] public void Uninstall_ClosedWithoutChoice_IsCancel() => Sta.Run(() => Assert.Equal(OpTicX.App.Infrastructure.UninstallChoice.Cancel, ConfirmDialog.CreateUninstall(null, "m").Choice));
}

public class FxTests
{
    [Fact] public void Target_PressBeatsHoverBeatsRest() { Assert.True(Fx.Target(true, true) > Fx.Target(true, false)); Assert.True(Fx.Target(true, false) > Fx.Target(false, false)); Assert.Equal(0, Fx.Target(false, false)); }

    [Fact] public void ButtonTemplate_HasOverlayAndSmoothStyle() => Sta.Run(() =>
    {
        var theme = Sta.Load("Theme/Theme.xaml");
        var b = new System.Windows.Controls.Button();
        b.Resources.MergedDictionaries.Add(theme);
        Assert.True(Fx.GetSmooth(b));
        b.ApplyTemplate();
        Assert.NotNull(b.Template.FindName("Overlay", b));
    });
}
