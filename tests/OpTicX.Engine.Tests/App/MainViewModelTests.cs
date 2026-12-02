using System.Collections.Generic;
using System.Globalization;
using System.IO;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using Xunit;

public class MainViewModelTests
{
    static Localizer Loc() => new Localizer(Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "language.txt"), new CultureInfo("en-US"));

    static TweakDefinition Valid() => new TweakDefinition
    {
        Id = "t1", Group = "g", Category = "c", Risk = "low", Type = "toggle",
        Profiles = new List<string> { "seguro", "competitivo", "extremo", "torneo", "hardcore" },
        Name = new LocalizedText { Es = "n", En = "n" },
        Does = new LocalizedText { Es = "d", En = "d" },
        Tradeoff = new LocalizedText(),
        Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\X", Name = "v", Kind = "dword", Applied = "0", Default = "1" } } }
    };

    static CliContext Ctx(TweakDefinition t) => new CliContext { Catalog = new Catalog { Tweaks = new List<TweakDefinition> { t } } };

    [Fact]
    public void Main_ValidCatalog_Loaded()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        Assert.True(vm.IsLoaded);
        Assert.Empty(vm.LoadErrors);
    }

    [Fact]
    public void Main_InvalidCatalog_NotLoadedWithErrors()
    {
        var t = Valid(); t.Name.Es = null;
        var vm = new MainViewModel(() => Ctx(t), Loc());
        Assert.False(vm.IsLoaded);
        Assert.NotEmpty(vm.LoadErrors);
    }

    [Fact]
    public void Main_EmptyCatalog_NotLoaded()
    {
        var vm = new MainViewModel(() => new CliContext { Catalog = new Catalog() }, Loc());
        Assert.False(vm.IsLoaded);
        Assert.NotEmpty(vm.LoadErrors);
    }

    [Fact]
    public void Main_LoaderThrows_NotLoaded()
    {
        var vm = new MainViewModel(() => throw new DirectoryNotFoundException("catalog"), Loc());
        Assert.False(vm.IsLoaded);
        Assert.Contains("catalog", vm.LoadErrors[0]);
    }

    [Fact]
    public void Main_Navigate_ChangesPage()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        vm.Navigate.Execute(Page.Settings);
        Assert.Equal(Page.Settings, vm.CurrentPage);
    }

    [Fact]
    public void Main_NotLoaded_NavigateHasNoEffect()
    {
        var vm = new MainViewModel(() => throw new DirectoryNotFoundException("catalog"), Loc());
        Assert.False(vm.Navigate.CanExecute(Page.Catalog));
        vm.Navigate.Execute(Page.Catalog);
        Assert.Equal(Page.Home, vm.CurrentPage);
    }

    [Fact]
    public void Navigate_drivers_builds_drivers_page()
    {
        var ctx = Ctx(Valid());
        ctx.DriverStore = new OpTicX.Engine.Drivers.DriverStoreReader(new OpTicX.Engine.Tests.Fakes.FakeRegistry());
        ctx.DriverNotes = OpTicX.Engine.Drivers.DriverNotes.From(null);
        ctx.DriverCleaner = new OpTicX.Engine.Drivers.DriverCleaner(new OpTicX.Engine.Tests.Fakes.FakeCommandRunner(),
            Path.Combine(Path.GetTempPath(), "opticx-main-" + Path.GetRandomFileName()), (n, l) => true, null);
        var vm = new MainViewModel(() => ctx, Loc());
        vm.Navigate.Execute(Page.Drivers);
        Assert.IsType<DriversViewModel>(vm.CurrentContent);
    }

    [Fact]
    public void Navigate_drivers_without_engine_pieces_has_no_content()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        vm.Navigate.Execute(Page.Drivers);
        Assert.Null(vm.CurrentContent);
    }
    class NoHardware : OpTicX.Engine.Overclock.IHardwareSource { public OpTicX.Engine.Overclock.HardwareInfo Read() => new OpTicX.Engine.Overclock.HardwareInfo(); }

    [Fact]
    public void Navigate_overclock_builds_page()
    {
        var ctx = Ctx(Valid());
        ctx.Hardware = new NoHardware();
        ctx.OverclockContent = OpTicX.Engine.Overclock.OverclockContent.Empty;
        var vm = new MainViewModel(() => ctx, Loc());
        vm.Navigate.Execute(Page.Overclock);
        Assert.IsType<OverclockViewModel>(vm.CurrentContent);
    }

    [Fact]
    public void Navigate_overclock_without_engine_pieces_has_no_content()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        vm.Navigate.Execute(Page.Overclock);
        Assert.Null(vm.CurrentContent);
    }
}
