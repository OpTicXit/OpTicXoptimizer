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
            // Safety: the button keeps processor idle states on and Windows' throttling on automatic.
            Assert.True(notes.TryGet("5d76a2ca-e8c0-402f-a133-2158492d58ad", out var idle)); Assert.Equal(0u, idle.Apply.Ac);
            Assert.True(notes.TryGet("3b04d4fd-1cc7-4f23-ab1c-d1337819c4bb", out var thr)); Assert.Equal(2u, thr.Apply.Ac);
            Assert.True(notes.TryGet("94d3a615-a899-4ac5-ae2b-e4d8f634367f", out var cool)); Assert.Equal(1u, cool.Apply.Ac); // index 1 = Active
            Assert.True(notes.TryGet("0cc5b647-c1df-4637-891a-dec35c318583", out var park)); Assert.Equal("skip", park.Apply.Laptop);
        }
}
}
