using System.IO;
using OpTicX.Engine.Catalog;
using Xunit;

public class CatalogLoaderTests
{
    [Fact]
    public void LoadsAllFields()
    {
        var cat = CatalogLoader.LoadFromDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Fixtures", "catalog-basic"));
        Assert.Single(cat.Tweaks);
        var t = cat.Tweaks[0];
        Assert.Equal("gamedvr-off", t.Id);
        Assert.Equal(new[] { "seguro", "competitivo", "extremo" }, t.Profiles);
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
