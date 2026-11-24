using System;
using System.IO;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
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

    [Fact]
    public void EmptySpec_Throws() =>
        Assert.Throws<InvalidOperationException>(() => Factory().Create(new TweakDefinition { Id = "x", Changes = new System.Collections.Generic.List<ChangeSpec> { new ChangeSpec() } }));
}
