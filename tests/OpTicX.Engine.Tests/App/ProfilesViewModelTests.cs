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
}
