using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Catalog
{
    public static class CatalogLoader
    {
        static IDeserializer NewDeserializer() => new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build();

        // Parse errors are rethrown as InvalidDataException("<file>: <message>").
        public static Catalog LoadFromDirectory(string dir)
        {
            var de = NewDeserializer();
            var tweaks = new List<TweakDefinition>();
            foreach (var f in Directory.GetFiles(dir, "*.yml", SearchOption.AllDirectories).OrderBy(f => f))
            {
                try { tweaks.Add(de.Deserialize<TweakDefinition>(File.ReadAllText(f))); }
                catch (YamlDotNet.Core.YamlException e) { throw new InvalidDataException(f + ": " + e.Message, e); }
            }
            return new Catalog { Tweaks = tweaks };
        }

        public static Catalog LoadFromYaml(IEnumerable<string> yamlDocs)
        {
            var de = NewDeserializer();
            return new Catalog { Tweaks = yamlDocs.Select(d => de.Deserialize<TweakDefinition>(d)).ToList() };
        }
    }
}
