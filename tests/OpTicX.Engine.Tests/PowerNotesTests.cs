using System.IO;
using OpTicX.Engine.Power;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class PowerNotesTests
    {
        static readonly string[] Guids =
        {
            "0cc5b647-c1df-4637-891a-dec35c318583", "be337238-0d82-4146-a960-4f3749d470c7",
            "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226",
            "0853a681-27c8-4100-a2fd-82013e970683", "d4e98f31-5ffe-4ce1-be31-1b38b384c009",
            "ee12f906-d277-404b-b6da-e5fa1a576df5", "5d76a2ca-e8c0-402f-a133-2158492d58ad",
        };

        [Fact]
        public void PowerNotes_LoadsRepoFile_HasEightEntries_WithEsAndEn()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var notes = PowerNotes.Load(Path.Combine(dir.FullName, "catalog-notes", "power-notes.yml"));
            foreach (var g in Guids)
            {
                Assert.True(notes.TryGet(g, out var n), g);
                Assert.False(string.IsNullOrWhiteSpace(n.Text.Es));
                Assert.False(string.IsNullOrWhiteSpace(n.Text.En));
                Assert.False(string.IsNullOrWhiteSpace(n.Recommended.Es), g);
                Assert.False(string.IsNullOrWhiteSpace(n.Recommended.En), g);
                Assert.Contains(n.Risk, new[] { "low", "medium", "high" });
            }
            Assert.True(notes.TryGet("5d76a2ca-e8c0-402f-a133-2158492d58ad", out var idle)); Assert.Equal("high", idle.Risk);
        }

        [Fact]
        public void PowerNotes_MissingFile_Empty()
        {
            var notes = PowerNotes.Load(Path.Combine(Path.GetTempPath(), "nope-" + System.Guid.NewGuid() + ".yml"));
            Assert.False(notes.TryGet(Guids[0], out _));
        }

        [Fact]
        public void PowerNotes_InvalidYaml_Empty()
        {
            var f = Path.GetTempFileName();
            try
            {
                File.WriteAllText(f, "a: [unclosed\n  - : :");
                Assert.False(PowerNotes.Load(f).TryGet(Guids[0], out _));
            }
            finally { File.Delete(f); }
        }
    
        [Fact]
        public void PowerNotes_RepoFile_EveryEntryComplete_AndApplyValid()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            var notes = PowerNotes.Load(Path.Combine(dir.FullName, "catalog-notes", "power-notes.yml"));
            var count = 0;
            foreach (var g in notes.Guids)
            {
                count++;
                Assert.True(notes.TryGet(g, out var n));
                Assert.False(string.IsNullOrWhiteSpace(n.Text?.Es), g);
                Assert.False(string.IsNullOrWhiteSpace(n.Text?.En), g);
                Assert.False(string.IsNullOrWhiteSpace(n.Recommended?.Es), g);
                Assert.False(string.IsNullOrWhiteSpace(n.Recommended?.En), g);
                Assert.Contains(n.Risk, new[] { "low", "medium", "high" });
                if (n.Apply?.Laptop != null) Assert.True(n.Apply.Laptop == "skip" || uint.TryParse(n.Apply.Laptop, out _), g);
            }
            Assert.True(count >= 170, count.ToString());
            // The author's setup (2026-12-13), the same on laptops.
            foreach (var kv in new System.Collections.Generic.Dictionary<string, uint>
            {
                ["36687f9e-e3a5-4dbf-b1dc-15eb381c6863"] = 0, ["893dee8e-2bef-41e0-89c6-b55d0929964c"] = 100, ["0cc5b647-c1df-4637-891a-dec35c318583"] = 100,
                ["be337238-0d82-4146-a960-4f3749d470c7"] = 2, ["5d76a2ca-e8c0-402f-a133-2158492d58ad"] = 1, ["3b04d4fd-1cc7-4f23-ab1c-d1337819c4bb"] = 1,
                ["93b8b6dc-0698-4d1c-9ee4-0644e900c85d"] = 2, ["06cadf0e-64ed-448a-8927-ce7bf90eb35d"] = 0, ["12a0ab44-fe28-4fa9-b3bd-4b64f44960a6"] = 10,
                ["40fbefc7-2e9d-4d25-a185-0cfd8574bac6"] = 0, ["465e1f50-b610-473a-ab58-00d1077dc419"] = 3, ["71021b41-c749-4d21-be74-a00f335d582b"] = 1,
                ["943c8cb6-6f93-4227-ad87-e9a3feec08d1"] = 95, ["4b92d758-5a24-4851-a470-815d78aee119"] = 50, ["7b224883-b3cc-4d79-819f-8374152cbe7c"] = 60,
                ["d6ba4903-386f-4c2c-8adb-5c21b3328d25"] = 0, ["94d3a615-a899-4ac5-ae2b-e4d8f634367f"] = 1,
                ["75b0ae3f-bce0-45a7-8c89-c9611c25e100"] = 0, // no cap: a fixed MHz value would slow other processors down
            })
            { Assert.True(notes.TryGet(kv.Key, out var v), kv.Key); Assert.Equal(kv.Value, v.Apply.Ac); Assert.Null(v.Apply.Laptop); }
        }
}
}
