using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class AfterburnerTests
    {
        const string Root = @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

        static FakeRegistry RegWith(string sub, string name, string loc)
        {
            var r = new FakeRegistry();
            r.Values[FakeRegistry.K(Root + "\\" + sub, "DisplayName")] = name;
            if (loc != null) r.Values[FakeRegistry.K(Root + "\\" + sub, "InstallLocation")] = loc;
            return r;
        }

        [Theory, InlineData("", "", StartupApply.Off), InlineData("15000", "", StartupApply.On), InlineData("", "0000020 07F", StartupApply.On)]
    public void Startup_WithASavedProfile_OnlyCountsRealValues(string core, string curve, StartupApply expected) =>
        Assert.Equal(expected, AfterburnerStartup.Read("x", _ => new[] { "VEN_10DE&DEV_25A2.cfg" }, _ => "[Startup]\r\nFormat=2\r\nCoreClkBoost=" + core + "\r\nVFCurve=" + curve + "\r\nMemClkBoost=\r\n[Profile1]\r\nFormat=2\r\nCoreClkBoost=-502000\r\n"));

    [Fact]
        public void FindExe_uses_uninstall_then_default_path()
        {
            var reg = RegWith("MSI Afterburner", "MSI Afterburner 4.6.5", @"D:\Tools\AB");
            Assert.Equal(@"D:\Tools\AB\MSIAfterburner.exe", AfterburnerInstall.FindExe(reg, p => true));
            // file missing at the registered place and at the default one -> null
            Assert.Null(AfterburnerInstall.FindExe(reg, p => false));

            var old = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            try
            {
                Environment.SetEnvironmentVariable("ProgramFiles(x86)", @"C:\PF86");
                var other = RegWith("Foo", "Something else", @"D:\Foo");
                Assert.Equal(@"C:\PF86\MSI Afterburner\MSIAfterburner.exe",
                    AfterburnerInstall.FindExe(other, p => p == @"C:\PF86\MSI Afterburner\MSIAfterburner.exe"));
            }
            finally { Environment.SetEnvironmentVariable("ProgramFiles(x86)", old); }
        }

        [Fact]
        public void IsRunning_asks_for_the_afterburner_process()
        {
            string asked = null;
            Assert.True(AfterburnerInstall.IsRunning(n => { asked = n; return true; }));
            Assert.Equal("MSIAfterburner", asked);
        }

        static StartupApply Read(params string[] texts)
        {
            var files = new string[texts.Length];
            for (var i = 0; i < files.Length; i++) files[i] = @"C:\AB\Profiles\VEN_10DE&DEV_" + i + ".cfg";
            return AfterburnerStartup.Read(@"C:\AB", d => files, f => texts[Array.IndexOf(files, f)]);
        }

        [Fact]
        public void Startup_reader_on_off_unknown()
        {
            Assert.Equal(StartupApply.On, Read("[Startup]\r\nCoreClkBoost=15000\r\n"));
            Assert.Equal(StartupApply.Off, Read("[Settings]\r\nA=1\r\n"));
            Assert.Equal(StartupApply.Off, Read("[Startup]\r\nCoreClkBoost=\r\n[Other]\r\nB=2\r\n"));  // empty value, other section
            Assert.Equal(StartupApply.On, Read("[Settings]\r\nA=1\r\n", "[startup]\r\nFormat=2\r\nMemClkBoost=50000\r\n")); // any of the files, any case
            Assert.Equal(StartupApply.Unknown, AfterburnerStartup.Read(@"C:\AB", d => new string[0], f => ""));
            Assert.Equal(StartupApply.Unknown, AfterburnerStartup.Read(@"C:\AB", d => new[] { @"C:\AB\Profiles\notes.txt" }, f => "[Startup]\r\nA=1"));
            Assert.Equal(StartupApply.Unknown, AfterburnerStartup.Read(@"C:\AB", d => throw new IOException(), f => ""));
        }
    }
}
