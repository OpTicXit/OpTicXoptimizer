using System;
using System.IO;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DriverContextTests
    {
        // CreateDefault itself touches the real system (WMI, log, backups), so its driver wiring is tested through WithDrivers.
        [Fact] public void WithDrivers_sets_the_three_driver_pieces_even_without_a_notes_file()
        {
            var c = new CliContext { CreateRestorePoint = (n, l) => true }.WithDrivers(new FakeRegistry(), Path.Combine(Path.GetTempPath(), "opticx-none-" + Guid.NewGuid().ToString("N")));
            Assert.NotNull(c.DriverStore);
            Assert.NotNull(c.DriverNotes);
            Assert.NotNull(c.DriverCleaner);
        }
    }
}
