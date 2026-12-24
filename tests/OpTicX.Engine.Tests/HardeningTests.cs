using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Tools;
using Xunit;

// The app runs as administrator, often from the folder it was unzipped in: what it loads and opens must not depend on what else is there.
public class HardeningTests
{
    [Theory, InlineData(typeof(BiosSupport)), InlineData(typeof(OpTicX.App.App))]
    public void Windows_libraries_are_loaded_from_System32_only(Type part)
    {
        var all = part.Assembly.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
        Assert.Equal(DllImportSearchPath.System32, all?.Paths);
        var imports = part.Assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttribute<DllImportAttribute>() != null).ToList();
        Assert.True(imports.Count > 5, imports.Count + " imports");
        Assert.All(imports, m =>
        {
            Assert.Equal(DllImportSearchPath.System32, m.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>()?.Paths ?? all.Paths); // no single one opens it up again
            Assert.Equal(Path.GetFileName(m.GetCustomAttribute<DllImportAttribute>().Value), m.GetCustomAttribute<DllImportAttribute>().Value);
        });
    }

    [Theory]
    [InlineData("ASUSTeK COMPUTER INC.", "www.asus.com")]
    [InlineData("Micro-Star International Co., Ltd.", "www.msi.com")]
    [InlineData("Gigabyte Technology Co., Ltd.", "www.gigabyte.com")]
    [InlineData("  hp ", "support.hp.com")]
    [InlineData("LENOVO", "support.lenovo.com")]
    [InlineData("Alienware", "www.dell.com")]
    public void Bios_button_goes_to_the_makers_own_site_over_https(string board, string host)
    {
        var u = new Uri(BiosSupport.Url(board));
        Assert.Equal("https", u.Scheme); Assert.Equal(host, u.Host); Assert.Equal("", u.Query); // nothing about the PC in the address
    }

    [Theory, InlineData(null), InlineData(""), InlineData("To Be Filled By O.E.M."), InlineData("Not ASUS")]
    public void Bios_button_is_missing_for_an_unknown_maker(string board) => Assert.Null(BiosSupport.Url(board));
}

public class ProcessAdviceTests
{
    [Theory, InlineData("msedge"), InlineData("MSEDGE"), InlineData("discord"), InlineData("NVIDIA Overlay")]
    public void Known_programs_are_explained_in_both_languages(string process)
    {
        var a = ProcessAdvice.For(process);
        Assert.False(string.IsNullOrWhiteSpace(a.Es)); Assert.False(string.IsNullOrWhiteSpace(a.En));
    }

    [Theory, InlineData(null), InlineData(""), InlineData("msedge.exe.bak"), InlineData("svchost")]
    public void Nothing_is_said_about_the_rest(string process) => Assert.Null(ProcessAdvice.For(process));

    // The advice sends people to the Catalog: what it names has to be there.
    [Theory, InlineData("msedge", "edge"), InlineData("chrome", "chrome"), InlineData("Widgets", "widgets"), InlineData("CrossDeviceResume", "resume")]
    public void Advice_that_points_to_the_catalog_has_something_there(string process, string word)
    {
        Assert.Contains("Catalog", ProcessAdvice.For(process).En);
        var catalog = CatalogLoader.LoadFromDirectory(Path.Combine(ScreenshotRender.RepoRoot(), "catalog"));
        Assert.Contains(catalog.Tweaks, t => t.Conditions?.Contains("undo-only") != true && (t.Id + " " + t.Name.En).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
    }
}

public class ThermalLimitsTests
{
    [Theory]
    [InlineData(40.0, 79.9, false, ThermalState.Cold)]
    [InlineData(40.0, 80.0, false, ThermalState.Warm)]
    [InlineData(40.0, 90.0, false, ThermalState.Hot)]
    [InlineData(40.0, 60.0, true, ThermalState.Hot)] // slowed down by heat, whatever the sensor says
    [InlineData(40.0, 44.9, false, ThermalState.NoData)] // did not move: not the processor's sensor
    [InlineData(null, 70.0, false, ThermalState.NoData)]
    [InlineData(40.0, null, true, ThermalState.NoData)]
    public void Processor_is_judged_by_its_temperature_under_load(double? idle, double? load, bool throttled, ThermalState expected) =>
        Assert.Equal(expected, ThermalRules.Cpu(idle, load, throttled));

    [Theory, InlineData(74.9, ThermalState.Cold), InlineData(75.0, ThermalState.Warm), InlineData(83.0, ThermalState.Hot), InlineData(null, ThermalState.NoData)]
    public void Card_is_judged_by_its_temperature_under_load(double? load, ThermalState expected) => Assert.Equal(expected, ThermalRules.Gpu(load));

    [Theory, InlineData(ThermalState.Hot, false), InlineData(ThermalState.NoData, false), InlineData(ThermalState.Cold, true), InlineData(ThermalState.Warm, true)]
    public void A_hot_unmeasured_or_failing_card_stays_at_factory(ThermalState state, bool errors)
    {
        var l = GpuLimits.For(state, errors);
        Assert.Equal(0, l.CoreKhz); Assert.Equal(0, l.MemoryKhz); Assert.False(l.MaxPower);
    }

    [Fact] public void A_warm_card_goes_less_far_than_a_cold_one()
    {
        GpuLimits cold = GpuLimits.For(ThermalState.Cold, false), warm = GpuLimits.For(ThermalState.Warm, false);
        Assert.InRange(warm.CoreKhz, 1, cold.CoreKhz - 1); Assert.InRange(warm.MemoryKhz, 1, cold.MemoryKhz - 1);
        Assert.True(cold.MaxPower); Assert.False(warm.MaxPower); // more power is more heat
    }
}
