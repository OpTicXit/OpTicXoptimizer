using System.IO;
using OpTicX.Engine.Catalog;
using Xunit;

public class CatalogLoaderTests
{
    [Fact]
    public void ParseError_NamesTheFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-cat-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "a-good.yml"), "id: ok\n");
            var bad = Path.Combine(dir, "b-bad.yml");
            File.WriteAllText(bad, "id: x\nchanges: [ { registry: \n");
            var ex = Assert.Throws<InvalidDataException>(() => CatalogLoader.LoadFromDirectory(dir));
            Assert.StartsWith(bad + ": ", ex.Message);
            Assert.NotNull(ex.InnerException);

            File.WriteAllText(bad, "id: x\nunknown-field: 1\n");
            Assert.StartsWith(bad + ": ", Assert.Throws<InvalidDataException>(() => CatalogLoader.LoadFromDirectory(dir)).Message);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void OptIn_DefaultsFalse() =>
        Assert.False(CatalogLoader.LoadFromDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Fixtures", "catalog-basic")).Tweaks[0].OptIn);

    [Fact]
    public void OptIn_LoadsTrue()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-cat-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.yml"), "id: ok\nopt-in: true\n");
            Assert.True(CatalogLoader.LoadFromDirectory(dir).Tweaks[0].OptIn);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void LoadsAllFields()
    {
        var cat = CatalogLoader.LoadFromDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Fixtures", "catalog-basic"));
        Assert.Single(cat.Tweaks);
        var t = cat.Tweaks[0];
        Assert.Equal("gamedvr-off", t.Id);
        Assert.Equal(new[] { "seguro", "competitivo", "extremo", "torneo", "hardcore" }, t.Profiles);
        Assert.Equal(19045, t.Windows.Min);
        Assert.Null(t.Windows.Max);
        Assert.Equal("Desactivar Game DVR", t.Name.Es);
        Assert.Equal("Disable Game DVR", t.Name.En);
        Assert.Equal("toggle", t.Type);
        Assert.Equal("GameDVR_Enabled", t.Changes[0].Registry.Name);
        Assert.Equal("0", t.Changes[0].Registry.Applied);
        Assert.Equal("manual", t.Changes[1].Service.Default);
        Assert.Null(t.Changes[1].Registry);
        Assert.Equal("pending", t.Evidence.Status);
        Assert.Single(t.Sources);
    }
}
