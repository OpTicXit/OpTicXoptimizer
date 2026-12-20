using System.Collections.Generic;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class StartupItemChangeTests
    {
        class FakeItems : IStartupItems
        {
            public List<StartupItem> Items = new List<StartupItem>();
            public IReadOnlyList<StartupItem> List() => Items;
            public void SetEnabled(StartupItem item, bool enabled) { item.Enabled = enabled; item.Flagged = true; }
            public void ClearFlag(StartupItem item) { item.Enabled = true; item.Flagged = false; }
        }

        static StartupItemChange Change(IStartupItems items) => new StartupItemChange(new StartupItemSpec { Name = "OneDrive", Applied = "off", Default = "on" }, items);

        [Fact] public void Reads_and_turns_off_and_back_on()
        {
            var f = new FakeItems();
            f.Items.Add(new StartupItem { Name = "onedrive", Where = "HKCU Run", Enabled = true, Flagged = true });
            var c = Change(f);
            Assert.True(c.TargetExists());
            Assert.Equal("on", c.ReadCurrent());
            c.Write("off");
            Assert.Equal("off", c.ReadCurrent());
            c.Write("on");
            Assert.True(f.Items[0].Enabled);
            Assert.Throws<System.ArgumentException>(() => c.Write("disabled"));
        }

        [Fact] public void Undo_of_a_never_touched_item_removes_the_flag_again()
        {
            var f = new FakeItems();
            f.Items.Add(new StartupItem { Name = "OneDrive", Where = "HKCU Run", Enabled = true });
            var c = Change(f);
            var saved = c.ReadCurrent();
            Assert.Equal(StartupItemChange.Unset, saved);
            c.Write("off");
            Assert.True(f.Items[0].Flagged);
            c.Write(saved);
            Assert.True(f.Items[0].Enabled);
            Assert.False(f.Items[0].Flagged);
        }

        [Fact] public void Not_offered_without_the_item_or_the_list()
        {
            Assert.False(Change(new FakeItems()).TargetExists());
            Assert.False(Change(null).TargetExists());
        }
    }
}
