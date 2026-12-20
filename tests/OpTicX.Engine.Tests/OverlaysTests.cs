using System.Linq;
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class OverlaysTests
    {
        [Fact] public void Finds_open_overlay_programs_once_each_ignoring_case()
        {
            var r = Overlays.Running(new[] { "discord", "Discord", "explorer", "NVIDIA Share", "NVIDIA Overlay", "rtss" });
            Assert.Equal(new[] { "discord", "nvidia", "rtss" }, r.Select(o => o.Id));
        }

        [Fact] public void Nothing_open_or_no_list_gives_nothing()
        {
            Assert.Empty(Overlays.Running(new[] { "explorer", "svchost" }));
            Assert.Empty(Overlays.Running(null));
        }
    }
}
