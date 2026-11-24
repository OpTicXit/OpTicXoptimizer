using System;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;
using Xunit;

namespace OpTicX.Engine.Tests
{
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
            var ids = cat.Tweaks.Select(t => t.Id).ToList();
            Assert.Contains("gamedvr-off", ids);
            Assert.Contains("network-throttling-off", ids);
            Assert.Contains("print-spooler-off", ids);
        }
    }
}
