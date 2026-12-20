using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class SnapshotsTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-snap-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        class Services : IServiceList { public List<ServiceItem> Items = new List<ServiceItem>(); public IReadOnlyList<ServiceItem> List() => Items; }
        class Startup : IStartupItems
        {
            public List<StartupItem> Items = new List<StartupItem>();
            public IReadOnlyList<StartupItem> List() => Items;
            public void SetEnabled(StartupItem item, bool enabled) => throw new InvalidOperationException("a photo only reads");
            public void ClearFlag(StartupItem item) => throw new InvalidOperationException("a photo only reads");
        }

        [Fact]
        public void Photo_SavedAndCompared_ShowsOnlyWhatChanged()
        {
            var svc = new Services { Items = { new ServiceItem { Name = "Spooler", Start = "auto" }, new ServiceItem { Name = "WSearch", Start = "delayed-auto" } } };
            var run = new Startup { Items = { new StartupItem { Where = "HKCU Run", Name = "Tab\tName", Enabled = true } } };
            var tweaks = new[] { new TweakDefinition { Id = "a" }, new TweakDefinition { Id = "bad" } };
            var state = TweakState.NotApplied;
            TweakState Detect(TweakDefinition t) => t.Id == "bad" ? throw new InvalidOperationException() : state;

            var path = Snapshots.Save(_dir, new DateTime(2026, 12, 20, 10, 0, 0), Snapshots.Take(svc, run, tweaks, Detect));
            Assert.Equal(new DateTime(2026, 12, 20, 10, 0, 0), Snapshots.TakenAt(path));

            svc.Items[0].Start = "disabled";       // changed by someone
            svc.Items.RemoveAt(1);                 // removed
            svc.Items.Add(new ServiceItem { Name = "NewSvc", Start = "manual" }); // installed later
            state = TweakState.Applied;

            var diff = Snapshots.Compare(Snapshots.Load(path), Snapshots.Take(svc, run, tweaks, Detect));

            Assert.Equal(new[] { "option a NotApplied>Applied", "service NewSvc >manual", "service Spooler auto>disabled", "service WSearch delayed-auto>" },
                diff.Select(d => d.Kind + " " + d.Name + " " + d.Before + ">" + d.After));
        }

        [Fact]
        public void Save_KeepsTheNewest20()
        {
            for (var i = 0; i < 22; i++) Snapshots.Save(_dir, new DateTime(2026, 1, 1).AddMinutes(i), new Dictionary<string, string> { ["service|x"] = "auto" });
            var all = Snapshots.All(_dir);
            Assert.Equal(20, all.Count);
            Assert.Equal(new DateTime(2026, 1, 1).AddMinutes(21), Snapshots.TakenAt(all[0]));
        }
    }
}
