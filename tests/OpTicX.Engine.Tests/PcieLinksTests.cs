using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class PcieLinksTests
    {
        const string Enum = @"HKLM\SYSTEM\CurrentControlSet\Enum\";

        [Fact]
        public void Gpus_ListsCardsWithALink_AndFlagsOnlyMissingLanes()
        {
            var reg = new FakeRegistry();
            var links = new Dictionary<string, PcieLink>();
            void Add(string id, string guid, PcieLink link)
            {
                var path = @"PCI\" + id + @"\1";
                reg.SetValue(Enum + path, "ClassGUID", guid, RegistryValueKind.String);
                reg.SetValue(Enum + path, "DeviceDesc", "@x.inf,%k%;Card " + id, RegistryValueKind.String);
                if (link != null) links[path] = link;
            }
            const string Display = "{4d36e968-e325-11ce-bfc1-08002be10318}";
            Add("NARROW", Display, new PcieLink { Width = 8, MaxWidth = 16, Gen = 4, MaxGen = 4 });
            Add("IDLE", Display, new PcieLink { Width = 16, MaxWidth = 16, Gen = 1, MaxGen = 4 }); // lower generation at rest is normal
            Add("IGPU", Display, new PcieLink());                                                     // integrated: no link
            Add("OFF", Display, null);                                                                // laptop card switched off
            Add("NIC", "{4d36e972-e325-11ce-bfc1-08002be10318}", new PcieLink { Width = 1, MaxWidth = 4 });

            var list = PcieLinks.Gpus(reg, id => links.TryGetValue(id, out var l) ? l : null);

            Assert.Equal(new[] { "Card IDLE", "Card NARROW" }, list.Select(g => g.Name).OrderBy(n => n));
            Assert.Equal(new[] { "Card NARROW" }, list.Where(g => g.Narrow).Select(g => g.Name));
        }
    }
}
