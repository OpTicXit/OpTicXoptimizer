using System;
using System.IO;
using OpTicX.Engine.Engine;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class OverclockContextTests
    {
        static void AssertWired(CliContext c)
        {
            Assert.NotNull(c.Hardware);
            Assert.NotNull(c.OverclockContent);
            Assert.NotNull(c.Macm);
            Assert.NotNull(c.GpuStepper);
        }

        [Fact] public void WithOverclock_sets_the_four_pieces_even_without_a_notes_file()
        {
            AssertWired(new CliContext().WithOverclock(Path.Combine(Path.GetTempPath(), "opticx-none-" + Guid.NewGuid().ToString("N"))));
        }

        [Fact] public void WithOverclock_loads_the_real_notes()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var c = new CliContext().WithOverclock(Path.Combine(dir.FullName, "catalog-notes"));
            AssertWired(c);
            Assert.NotEmpty(c.OverclockContent.Guides);
        }
    }
}
