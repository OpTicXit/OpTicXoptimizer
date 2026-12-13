using System;
using System.IO;
using System.Linq;
using OpTicX.Engine.Power;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class PowerRecommendationsTests : IDisposable
    {
        readonly string file = Path.Combine(Path.GetTempPath(), "opticx-prec-" + Guid.NewGuid().ToString("N") + ".yml");
        public void Dispose() { if (File.Exists(file)) File.Delete(file); }

        PowerNotes Notes(string yaml) { File.WriteAllText(file, yaml); return PowerNotes.Load(file); }

        static PowerSettingInfo Range(string guid, uint ac, uint min = 0, uint max = 100) =>
            new PowerSettingInfo { SettingGuid = guid, Name = guid, Ac = ac, Dc = 5, Min = min, Max = max };
        static PowerSettingInfo Opts(string guid, uint ac, params uint[] values) =>
            new PowerSettingInfo { SettingGuid = guid, Name = guid, Ac = ac, Options = values.Select(v => new PowerOption { Value = v, Name = "o" + v }).ToArray() };

        const string Yaml =
            "a:\n  apply: { ac: 100 }\n" +
            "b:\n  apply: { ac: 2, laptop: '4' }\n" +
            "c:\n  apply: { ac: 1, laptop: skip }\n" +
            "d:\n  text: { es: x, en: x }\n" +
            "e:\n  apply: { ac: 200 }\n" +
            "f:\n  apply: { ac: 3 }\n";

        [Fact]
        public void Desktop_UsesAcValues_SkipsInvalid_CountsAlreadySet()
        {
            var p = PowerRecommendations.Build(new[]
            {
                Range("a", 4), Opts("b", 0, 0, 2, 4), Opts("c", 0, 0, 1), Range("d", 1), Range("e", 0), Opts("f", 3, 0, 3), Range("zz", 1),
            }, Notes(Yaml), PowerColumn.ColdDesktop);
            Assert.Equal(new[] { "a:100", "b:2", "c:1" }, p.Changes.Select(c => c.Setting.SettingGuid + ":" + c.Value));
            Assert.Equal(new[] { "e:invalid" }, p.Skipped.Select(s => s.Setting.SettingGuid + ":" + s.Reason));
            Assert.Equal(1, p.AlreadySet);
        }

        [Fact]
        public void Laptop_UsesLaptopValue_OrSkips()
        {
            var p = PowerRecommendations.Build(new[] { Range("a", 4), Opts("b", 0, 0, 2, 4), Opts("c", 0, 0, 1) }, Notes(Yaml), PowerColumn.Laptop);
            Assert.Equal(new[] { "a:100", "b:4" }, p.Changes.Select(c => c.Setting.SettingGuid + ":" + c.Value));
            Assert.Equal(new[] { "c:laptop" }, p.Skipped.Select(s => s.Setting.SettingGuid + ":" + s.Reason));
        }

        [Fact]
        public void OptionNotListedOnThisPc_IsSkipped()
        {
            var p = PowerRecommendations.Build(new[] { Opts("b", 0, 0, 1) }, Notes(Yaml), PowerColumn.WarmDesktop);
            Assert.Empty(p.Changes);
            Assert.Equal("invalid", p.Skipped.Single().Reason);
        }
    }
}
