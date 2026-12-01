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

public class HomeViewModelTests : AppRowsFixture
{
    string File_() { Directory.CreateDirectory(dir); return Path.Combine(dir, "profile.txt"); }

    HomeViewModel Home(List<TweakRowViewModel> rows, string profile)
    {
        var f = File_();
        if (profile != null) File.WriteAllText(f, profile);
        return new HomeViewModel(rows, f, loc, () => { });
    }

    [Fact]
    public async Task Home_Counts()
    {
        var rows = Rows(Def("a", "seguro"), Def("b", "seguro"), Def("c", "seguro"));
        await rows[0].ToggleAsync();
        await rows[1].ToggleAsync();
        fakes["b"].Value = "7"; rows[1].Refresh(); // Windows reverted it: originals are still saved
        var h = Home(rows, "seguro");
        h.Refresh();
        Assert.Equal(1, h.AppliedCount);
        Assert.Equal(1, h.NotAppliedCount);
        Assert.Equal(1, h.RevertedByWindowsCount);
    }

    [Fact]
    public void Home_NoProfileFile_LabelNone()
    {
        var h = Home(Rows(Def("a", "seguro")), null);
        Assert.Null(h.ProfileId);
        Assert.Equal("None", h.ProfileLabel);
        loc.Language = "es";
        Assert.Equal("Ninguno", h.ProfileLabel);
    }

    [Fact]
    public void Home_Label_ProfileCustomized_ES()
    {
        loc.Language = "es";
        Assert.Equal("Competitivo (personalizado)", Home(Rows(Def("a", "competitivo")), "competitivo").ProfileLabel);
    }

    [Fact]
    public void Home_Label_ProfileCustomized_EN() =>
        Assert.Equal("Competitive (customized)", Home(Rows(Def("a", "competitivo")), "competitivo").ProfileLabel);

    [Fact]
    public void Home_Label_Torneo_EN() =>
        Assert.Equal("Tournament", Home(Rows(Def("a", "torneo", optIn: true)), "torneo").ProfileLabel);

    [Fact]
    public void ProfileNames_IdsEqualKnownProfiles() =>
        Assert.Equal(CatalogValidator.KnownProfiles.ToList(), ProfileNames.Ids.ToList());
}
