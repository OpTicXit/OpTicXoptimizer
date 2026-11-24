using System;
using System.IO;
using OpTicX.Engine.Catalog;
using Xunit;

public class RealCatalogTests
{
    [Fact]
    public void RealCatalog_LoadsAndIsValid()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var cat = CatalogLoader.LoadFromDirectory(Path.Combine(dir.FullName, "catalog"));
        Assert.Empty(CatalogValidator.Validate(cat));
        Assert.Equal(3, cat.Tweaks.Count);
    }
}
