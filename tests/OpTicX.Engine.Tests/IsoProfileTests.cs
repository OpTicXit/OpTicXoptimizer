using System.IO;
using OpTicX.Engine.Install;
using Xunit;

public class IsoProfileTests
{
    static string Temp(string text)
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-iso-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        var f = Path.Combine(dir, "profile.txt");
        if (text != null) File.WriteAllText(f, text);
        return f;
    }

    [Fact] public void Take_ReadsTheProfileOnce()
    {
        var f = Temp(" Torneo\r\n");
        Assert.Equal("torneo", IsoProfile.Take(f));
        Assert.False(File.Exists(f));
        Assert.Null(IsoProfile.Take(f)); // shown once
    }

    [Fact] public void TakeUse_LaptopDesktopOrNotPicked()
    {
        Assert.True(IsoProfile.TakeUse(Temp("laptop \r\n")));
        Assert.False(IsoProfile.TakeUse(Temp("desktop")));
        Assert.Null(IsoProfile.TakeUse(Temp(null)));
    }

    [Fact] public void Take_UnknownTextOrNoFile_IsNull()
    {
        var f = Temp("ultra");
        Assert.Null(IsoProfile.Take(f));
        Assert.False(File.Exists(f));
        Assert.Null(IsoProfile.Take(Temp(null)));
        Assert.Null(IsoProfile.Take(null));
    }
}
