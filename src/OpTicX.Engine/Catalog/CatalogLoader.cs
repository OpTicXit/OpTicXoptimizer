using System.Collections.Generic;
using System.IO;
using System.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Catalog
{
    public static class CatalogLoader
    {
        public static Catalog LoadFromDirectory(string dir) =>
            LoadFromYaml(Directory.GetFiles(dir, "*.yml", SearchOption.AllDirectories).OrderBy(f => f).Select(File.ReadAllText));

        public static Catalog LoadFromYaml(IEnumerable<string> yamlDocs)
        {
            var de = new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build();
            return new Catalog { Tweaks = yamlDocs.Select(d => de.Deserialize<TweakDefinition>(d)).ToList() };
        }
    }
}
