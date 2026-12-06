using System.Linq;
using OpTicX.App.ViewModels;
using Xunit;

public class ProfilesViewModelTests : ReviewFixture
{
    ProfilesViewModel Make()
    {
        var rows = RowsWithCtx(out var ctx, Def("a", "competitivo"), Def("b", "extremo"), Def("c", "torneo"), Def("d", "hardcore"));
        return new ProfilesViewModel(rows, ctx, runner, loc);
    }

    [Fact]
    public void Choose_Competitivo_OpensReviewDirectly()
    {
        var p = Make();
        p.Choose.Execute("competitivo");
        Assert.False(p.ShowWarning);
        Assert.NotNull(p.Review);
    }

    [Theory]
    [InlineData("extremo")]
    [InlineData("torneo")]
    public void Choose_WarnedProfile_ShowsWarningFirst(string id)
    {
        var p = Make();
        p.Choose.Execute(id);
        Assert.True(p.ShowWarning);
        Assert.Equal(id, p.WarningProfile);
        Assert.Null(p.Review);
        Assert.False(p.NeedsTypedConfirmation);
    }

    [Fact]
    public void ConfirmWarning_OpensReview()
    {
        var p = Make();
        p.Choose.Execute("extremo");
        p.ConfirmWarning.Execute(null);
        Assert.False(p.ShowWarning);
        Assert.NotNull(p.Review);
    }

    [Fact]
    public void CancelWarning_NoReview()
    {
        var p = Make();
        p.Choose.Execute("torneo");
        p.CancelWarning.Execute(null);
        Assert.False(p.ShowWarning);
        Assert.Null(p.WarningProfile);
        Assert.Null(p.Review);
    }

    [Fact]
    public void Choose_Hardcore_ConfirmDisabledUntilNameTyped()
    {
        var p = Make();
        p.Choose.Execute("hardcore");
        Assert.True(p.NeedsTypedConfirmation);
        p.ConfirmText = "";
        Assert.False(p.ConfirmWarning.CanExecute(null));
        p.ConfirmText = "hard";
        Assert.False(p.ConfirmWarning.CanExecute(null));
        p.ConfirmWarning.Execute(null);
        Assert.Null(p.Review);
        p.ConfirmText = " hardcore ";
        Assert.True(p.ConfirmWarning.CanExecute(null));
        p.ConfirmWarning.Execute(null);
        Assert.NotNull(p.Review);
    }

    [Fact]
    public void Review_Cancel_ClosesReview()
    {
        var p = Make();
        p.Choose.Execute("competitivo");
        p.Review.Cancel.Execute(null);
        Assert.Null(p.Review);
    }

    [Fact]
    public void Card_IsActiveForCurrentProfile()
    {
        var rows = RowsWithCtx(out var ctx, Def("a", "seguro"), Def("b", "competitivo"));
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ctx.ProfileFile));
        System.IO.File.WriteAllText(ctx.ProfileFile, "competitivo");
        var p = new ProfilesViewModel(rows, ctx, runner, loc);
        Assert.Equal(new[] { "competitivo" }, p.Cards.Where(c => c.IsActive).Select(c => c.Id));
        Assert.Equal("competitivo", p.SelectedPreview);
    }

    [Fact]
    public void Card_CountExcludesNotCompatible()
    {
        incompatible.Add("b");
        var rows = RowsWithCtx(out var ctx, Def("a", "seguro"), Def("b", "seguro"), Def("act", "seguro", "action"));
        var p = new ProfilesViewModel(rows, ctx, runner, loc);
        Assert.Equal(1, p.Cards.Single(c => c.Id == "seguro").Count);
        Assert.Equal("Prof.Benefits.seguro", p.Cards.Single(c => c.Id == "seguro").BenefitsKey);
    }

    [Fact]
    public void Activate_StillShowsWarningForRiskyProfiles()
    {
        var p = Make();
        p.Activate.Execute("torneo");
        Assert.Equal("torneo", p.WarningProfile);
        Assert.Null(p.Review);
    }

    [Theory]
    [InlineData("competitivo", false)]
    [InlineData("hardcore", true)]
    public void Customize_OpensReview_KeepsWarnings(string id, bool warned)
    {
        var p = Make();
        p.Customize.Execute(id);
        Assert.Equal(warned, p.ShowWarning);
        Assert.Equal(!warned, p.Review != null);
    }

    [Fact]
    public void Preview_IsEmptyWhenProfileAlreadyApplied_AndGroupsByCategory()
    {
        var rows = RowsWithCtx(out var ctx, Def("a", "seguro"), Def("b", "extremo"));
        var p = new ProfilesViewModel(rows, ctx, runner, loc) { SelectedPreview = "seguro" };
        Assert.False(p.Preview.IsEmpty);
        Assert.Equal("c", p.Preview.ApplyGroups.Single().Category);
        ctx.Engine.Apply(rows[0].Tweak); rows[0].Refresh();
        p.SelectedPreview = "extremo"; p.SelectedPreview = "seguro";
        Assert.True(p.Preview.IsEmpty);
    }
}
