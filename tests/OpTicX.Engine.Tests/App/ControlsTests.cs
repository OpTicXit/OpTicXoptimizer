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
