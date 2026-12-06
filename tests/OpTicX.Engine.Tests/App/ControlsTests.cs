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
