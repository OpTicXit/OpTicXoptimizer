using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using Xunit;

public class MouseTestViewModelTests
{
    static MouseTestViewModel Make(string lang)
    {
        var loc = new Localizer(Path.Combine(Path.GetTempPath(), "opticx-mtvm-" + System.Guid.NewGuid().ToString("N") + ".txt"), new CultureInfo(lang == "es" ? "es-ES" : "en-US"));
        return new MouseTestViewModel(loc);
    }

    static void Run(MouseTestViewModel vm, double hz)
    {
        vm.Start.Execute(null);
        for (var i = 0; i < (int)hz; i++) vm.OnEvent((long)(i / hz * Stopwatch.Frequency));
    }

    [Fact]
    public void HzValue_IsLogScale_125To1000()
    {
        Assert.Equal(0, Make("es").HzValue);
        var a = Make("es"); Run(a, 1000); Assert.InRange(a.HzValue, 0.97, 1.0);
        var b = Make("es"); Run(b, 125); Assert.InRange(b.HzValue, 0.22, 0.28);
    }

    [Fact]
    public void Spots_LightUpOnlyWhatWasPressed()
    {
        var vm = Make("es");
        Assert.Equal(6, vm.Spots.Count);
        Assert.All(vm.Spots, s => Assert.False(s.Seen));
        vm.ButtonDown("Left", 0); vm.WheelMoved(-120);
        Assert.Equal(new[] { 1, 6 }, vm.Spots.Where(s => s.Seen).Select(s => s.Number));
        vm.ResetCheck.Execute(null);
        Assert.All(vm.Spots, s => Assert.False(s.Seen));
    }

    [Fact]
    public void BeforeMeasuring_ShowsDashesNotZeros()
    {
        var vm = Make("es");
        Assert.Equal("—", vm.HzText); Assert.Equal("—", vm.PeakText); Assert.Equal("—", vm.JitterText);
        Run(vm, 1000);
        Assert.EndsWith(" Hz", vm.HzText); Assert.EndsWith(" µs", vm.JitterText);
    }

    [Theory]
    [InlineData("es", 8000, "Tu ratón llega a ~8000 Hz")]
    [InlineData("en", 8000, "Your mouse reaches ~8000 Hz")]
    [InlineData("es", 2000, "Llega a ~2000 Hz: comprueba el software del fabricante y el puerto")]
    [InlineData("en", 2000, "Reaches ~2000 Hz: check the maker's software and the port")]
    [InlineData("es", 1000, "~1000 Hz o menos")]
    [InlineData("en", 1000, "~1000 Hz or less")]
    public void Verdict_Thresholds(string lang, int hz, string expected)
    {
        var vm = Make(lang);
        Run(vm, hz);
        Assert.Equal(expected, vm.Verdict);
    }

    [Fact]
    public void Verdict_EmptyBeforeData() => Assert.Equal("", Make("es").Verdict);

    [Fact]
    public void StartStop_TogglesAndIgnoresEventsWhenStopped()
    {
        var vm = Make("en");
        vm.OnEvent(1);
        Assert.Equal(0, vm.Stats.Samples);
        vm.Start.Execute(null);
        Assert.True(vm.IsRunning);
        vm.OnEvent(1);
        Assert.Equal(1, vm.Stats.Samples);
        vm.Stop.Execute(null);
        Assert.False(vm.IsRunning);
        vm.OnEvent(2);
        Assert.Equal(1, vm.Stats.Samples);
    }

    [Fact]
    public void Start_AfterStopFromPreviousSession_ResetsStats()
    {
        var vm = Make("en");
        Run(vm, 1000);
        vm.Stop.Execute(null);
        vm.Start.Execute(null);
        Assert.Equal(0, vm.Stats.Samples);
        Assert.Equal(0, vm.Stats.PeakHz);
    }

    [Fact]
    public void Error_SetAndCleared()
    {
        var vm = Make("en");
        vm.Error = "boom";
        Assert.True(vm.HasError);
        vm.Start.Execute(null);
        Assert.Null(vm.Error);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void Refresh_RaisesTexts()
    {
        var vm = Make("en");
        Run(vm, 1000);
        Assert.Equal("1000 Hz", vm.HzText);
        var raised = new System.Collections.Generic.List<string>();
        vm.PropertyChanged += (s, e) => raised.Add(e.PropertyName);
        vm.Refresh();
        Assert.Contains("HzText", raised); Assert.Contains("JitterText", raised); Assert.Contains("Verdict", raised);
    }

    [Fact]
    public void ReportError_SetsLocalizedErrorAndLogsDetail()
    {
        var lines = new System.Collections.Generic.List<string>();
        var loc = new Localizer(Path.Combine(Path.GetTempPath(), "opticx-mtvm-" + System.Guid.NewGuid().ToString("N") + ".txt"), new CultureInfo("es-ES"));
        var vm = new MouseTestViewModel(loc, lines.Add);
        vm.ReportError("No se pudo empezar a medir el ratón.", "RegisterRawInputDevices failed (Win32 error 5)");
        Assert.Equal("No se pudo empezar a medir el ratón.", vm.Error);
        Assert.True(vm.HasError);
        Assert.Equal(new[] { "error | mouse-test | RegisterRawInputDevices failed (Win32 error 5)" }, lines);
    }
}
