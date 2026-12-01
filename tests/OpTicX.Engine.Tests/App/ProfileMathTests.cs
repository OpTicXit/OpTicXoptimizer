using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.Profiles;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public abstract class AppRowsFixture : IDisposable
{
    protected readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-pm-" + Guid.NewGuid().ToString("N"));
    protected readonly Dictionary<string, FakeChange> fakes = new Dictionary<string, FakeChange>();
    protected readonly HashSet<string> incompatible = new HashSet<string>();
    protected readonly Localizer loc;
    protected CliContext LastContext;
    readonly BackupStore backup;
    readonly OperationRunner runner = new OperationRunner(a => { a(); return Task.CompletedTask; });

    protected AppRowsFixture()
    {
        backup = new BackupStore(Path.Combine(dir, "m.json"), Path.Combine(dir, "u.json"));
        loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("en-US"));
    }

    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    protected static TweakDefinition Def(string id, string profile, string type = "toggle", bool optIn = false) => new TweakDefinition
    {
        Id = id, Category = "c", Risk = "low", Type = type, OptIn = optIn,
        Profiles = profile == null ? new List<string>() : new List<string> { profile },
        Name = new LocalizedText { Es = id, En = id }, Does = new LocalizedText { Es = id, En = id },
    };

    protected List<TweakRowViewModel> Rows(params TweakDefinition[] defs)
    {
        foreach (var d in defs) fakes[d.Id] = new FakeChange("k-" + d.Id, "7", "0", "1");
        var ctx = new CliContext
        {
            Catalog = new Catalog { Tweaks = defs.ToList() },
            Engine = new TweakEngine(backup, t => new IChange[] { fakes[t.Id] }, t => !incompatible.Contains(t.Id), s => { }, () => false),
            Log = s => { },
        };
        LastContext = ctx;
        return defs.Select(d => new TweakRowViewModel(d, ctx, loc, runner)).ToList();
    }

}

public class ProfileMathTests : AppRowsFixture
{
    [Fact]
    public void Members_OnlyCompatibleTogglesInProfile()
    {
        incompatible.Add("inc");
        var rows = Rows(Def("a", "seguro"), Def("act", "seguro", "action"), Def("inc", "seguro"), Def("other", "extremo"));
        Assert.Equal(new[] { "a" }, ProfileMath.Members(rows, "seguro").Select(r => r.Tweak.Id));
    }

    [Fact]
    public async Task Customized_FalseWhenExactlyProfileApplied()
    {
        var rows = Rows(Def("a", "seguro"), Def("b", "extremo"));
        await rows[0].ToggleAsync();
        Assert.False(ProfileMath.IsCustomized(rows, "seguro"));
    }

    [Fact]
    public void Customized_TrueWhenMemberNotApplied() =>
        Assert.True(ProfileMath.IsCustomized(Rows(Def("a", "seguro")), "seguro"));

    [Fact]
    public async Task Customized_TrueWhenExtraApplied()
    {
        var rows = Rows(Def("a", "seguro"), Def("b", "extremo"));
        await rows[0].ToggleAsync();
        await rows[1].ToggleAsync();
        Assert.True(ProfileMath.IsCustomized(rows, "seguro"));
    }

    [Fact]
    public void Customized_FalseWhenOptInMemberNotApplied() =>
        Assert.False(ProfileMath.IsCustomized(Rows(Def("o", "seguro", optIn: true)), "seguro"));

    [Fact]
    public async Task Customized_FalseWhenOptInMemberApplied()
    {
        var rows = Rows(Def("o", "seguro", optIn: true));
        await rows[0].ToggleAsync();
        Assert.False(ProfileMath.IsCustomized(rows, "seguro"));
    }
}
