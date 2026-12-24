using System;
using System.Collections.Generic;
using System.Globalization;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.App.Views;
using Xunit;

// The little pieces every page leans on.
public class SmallPartsTests
{
    static readonly CultureInfo Es = new CultureInfo("es-ES");

    [Fact] public void Command_that_cannot_run_does_nothing_even_when_called()
    {
        var ran = new List<object>(); var allowed = false;
        var c = new RelayCommand(ran.Add, _ => allowed);
        c.Execute("a"); Assert.Empty(ran); // Enter on a disabled default button gets here
        allowed = true; c.Execute("b"); Assert.Equal(new object[] { "b" }, ran);
    }

    [Fact] public void Command_tells_its_buttons_to_look_again()
    {
        var told = 0; var c = new RelayCommand(_ => { });
        c.RaiseCanExecuteChanged(); // nobody listening
        c.CanExecuteChanged += (s, e) => told++;
        c.RaiseCanExecuteChanged(); Assert.Equal(1, told); Assert.True(c.CanExecute(null));
    }

    class Thing : ObservableObject { int n; public int N { get => n; set => Same = !Set(ref n, value); } public bool Same; }
    [Fact] public void Only_a_real_change_is_announced()
    {
        var names = new List<string>(); var t = new Thing(); t.PropertyChanged += (s, e) => names.Add(e.PropertyName);
        t.N = 5; t.N = 5; Assert.True(t.Same); Assert.Equal(new[] { "N" }, names);
    }

    [Theory, InlineData(799.9, true), InlineData(800.0, false), InlineData(0.0, false), InlineData(double.NaN, false)] // 0 and NaN: not measured yet
    public void Narrow_only_once_the_width_is_known(double width, bool narrow) => Assert.Equal(narrow, NarrowConverter.Instance.Convert(width, null, "800", Es));

    [Fact] public void Menu_badge_is_the_one_of_its_page()
    {
        var badges = (IReadOnlyDictionary<Page, string>)new Dictionary<Page, string> { [Page.Catalog] = "3" };
        object Of(object b, object p) => BadgeConverter.Instance.Convert(new[] { b, p }, null, null, Es);
        Assert.Equal("3", Of(badges, Page.Catalog)); Assert.Equal("", Of(badges, Page.Home)); Assert.Equal("", Of(null, Page.Catalog));
        Assert.Equal("", Of(System.Windows.DependencyProperty.UnsetValue, Page.Catalog)); // before the window has its data
    }

    [Fact] public void Menu_row_lights_up_on_its_own_page()
    {
        object Of(object a, object b) => PageMatchConverter.Instance.Convert(new[] { a, b }, null, null, Es);
        Assert.Equal(true, Of(Page.Power, Page.Power)); Assert.Equal(false, Of(Page.Power, Page.Home)); Assert.Equal(false, Of(System.Windows.DependencyProperty.UnsetValue, Page.Home));
    }

    [Theory, InlineData(1073741824L, "1 GB"), InlineData(1610612736L, "1.5 GB"), InlineData(0L, "0 GB"), InlineData(null, "—")]
    public void Sizes_read_the_same_whatever_the_language_of_Windows(long? bytes, string text) => Assert.Equal(text, new BytesToGbConverter().Convert(bytes, null, null, Es));

    [Fact] public void Card_buttons_say_which_profile_and_its_state()
    {
        // Without the app's texts the keys come out as they are: enough to see the order.
        Assert.Equal("Prof.Activate Profile.seguro", ActionNameConverter.Instance.Convert(new object[] { "Prof.Activate", "Profile.seguro" }, null, null, Es));
        object State(params object[] v) => ProfileStateNameConverter.Instance.Convert(v, null, null, Es);
        Assert.Equal("Profile.torneo, Prof.Active", State("Profile.torneo", "es", true, false));
        Assert.Equal("Profile.torneo, Prof.Selected", State("Profile.torneo", "es", false, true));
        Assert.Equal("Profile.torneo", State("Profile.torneo", "es"));
    }

    [Theory, InlineData(1, "1 Prof.Function"), InlineData(0, "0 Prof.Functions"), InlineData(12, "12 Prof.Functions")]
    public void Counts_use_the_singular_for_one(int n, string text) => Assert.Equal(text, CountLabelConverter.Instance.Convert(new object[] { n, "es" }, null, null, Es));
}
