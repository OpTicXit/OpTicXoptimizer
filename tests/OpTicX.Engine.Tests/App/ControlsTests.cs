using System;
using System.Windows.Controls;
using OpTicX.App.Controls;
using OpTicX.App.ViewModels;
using Xunit;

public class ControlsTests
{
    [Fact]
    public void RingGauge_ClampsValue() => Sta.Run(() =>
    {
        var g = new RingGauge { Value = 1.7 };
        Assert.Equal(1.0, g.Value);
        g.Value = -0.2;
        Assert.Equal(0.0, g.Value);
    });

    [Fact]
    public void RingGauge_TickArc_Renders() => Sta.Run(() =>
    {
        var g = new RingGauge { Ticks = 40, Value = 0.6, Label = "61 °C", Caption = "Temp", Width = 140, Height = 140 };
        g.Measure(new System.Windows.Size(140, 140)); g.Arrange(new System.Windows.Rect(0, 0, 140, 140));
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(140, 140, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bmp.Render(g);
        Assert.Throws<ArgumentException>(() => g.Ticks = -1);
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
        Assert.Equal("#FF16D995", ((System.Windows.Media.SolidColorBrush)t.Foreground).Color.ToString());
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
