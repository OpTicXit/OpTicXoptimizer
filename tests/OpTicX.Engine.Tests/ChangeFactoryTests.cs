using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class ChangeFactoryTests
{
    // Fakes are not needed: constructors only store references.
    static ChangeFactory Factory() => new ChangeFactory(null, null, null);

    [Fact]
    public void ChangeFactory_CreatesOnePerSpec_WithRightTypes()
    {
        var cat = CatalogLoader.LoadFromDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Fixtures", "catalog-basic"));
        var changes = Factory().Create(cat.Tweaks[0]);
        Assert.Equal(2, changes.Count);
        Assert.IsType<RegistryChange>(changes[0]);
        Assert.IsType<ServiceChange>(changes[1]);
    }

    class NullScheduler : ITaskScheduler
    {
        public bool? IsEnabled(string path) { return null; }
        public void SetEnabled(string path, bool enabled) { }
    }

    public static IEnumerable<object[]> AllSpecs()
    {
        yield return new object[] { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\X", Name = "n" } }, typeof(RegistryChange) };
        yield return new object[] { new ChangeSpec { Service = new ServiceSpec { Name = "s" } }, typeof(ServiceChange) };
        yield return new object[] { new ChangeSpec { Task = new TaskSpec { Path = @"\T" } }, typeof(TaskChange) };
        yield return new object[] { new ChangeSpec { Bcd = new BcdSpec { Element = "x" } }, typeof(BcdChange) };
        yield return new object[] { new ChangeSpec { PowerScheme = new PowerSchemeSpec { Applied = "balanced", Default = "balanced" } }, typeof(PowerSchemeChange) };
        yield return new object[] { new ChangeSpec { PowerSetting = new PowerSettingSpec { Subgroup = "a", Setting = "b", Mode = "ac" } }, typeof(PowerSettingChange) };
    }

    [Theory, MemberData(nameof(AllSpecs))]
    public void EachSpecKind_MapsToConcreteType(ChangeSpec spec, Type expected)
    {
        var f = new ChangeFactory(new FakeRegistry(), new FakeCommandRunner(), new NullScheduler());
        var changes = f.Create(new TweakDefinition { Id = "x", Changes = new List<ChangeSpec> { spec } });
        Assert.IsType(expected, Assert.Single(changes));
    }

    [Fact]
    public void EmptySpec_Throws() =>
        Assert.Throws<InvalidOperationException>(() => Factory().Create(new TweakDefinition { Id = "x", Changes = new System.Collections.Generic.List<ChangeSpec> { new ChangeSpec() } }));

    class OnlyAScheduler : ITaskScheduler
    {
        public bool? IsEnabled(string path) { return path == @"\A" ? (bool?)true : null; }
        public void SetEnabled(string path, bool enabled) { }
    }

    [Fact]
    public void ChangeFactory_DropsAbsentOptionalTask()
    {
        var f = new ChangeFactory(new FakeRegistry(), new FakeCommandRunner(), new OnlyAScheduler());
        var t = new TweakDefinition { Id = "x", Changes = new List<ChangeSpec> {
            new ChangeSpec { Task = new TaskSpec { Path = @"\A", Optional = true } },
            new ChangeSpec { Task = new TaskSpec { Path = @"\B", Optional = true } } } };
        Assert.Single(f.Create(t));
        t.Changes[1].Task.Optional = false;
        Assert.Equal(2, f.Create(t).Count);
    }
}
