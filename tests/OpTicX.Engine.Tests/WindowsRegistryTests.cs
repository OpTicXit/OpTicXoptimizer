using System;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class WindowsRegistryTests : IDisposable
    {
        const string Root = @"HKCU\Software\OpTicXTests";
        public WindowsRegistryTests() { Cleanup(); }
        public void Dispose() { Cleanup(); }

        static void Cleanup()
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view))
                    b.DeleteSubKeyTree(@"Software\OpTicXTests", false);
        }

        [Fact] public void RoundTrip_UsesTestKey()
        {
            var r = new WindowsRegistry();
            Assert.Null(r.GetValue(Root, "Probe"));
            r.SetValue(Root, "Probe", 5, RegistryValueKind.DWord);
            Assert.Equal(5, r.GetValue(Root, "Probe"));
            r.DeleteValue(Root, "Probe");
            Assert.Null(r.GetValue(Root, "Probe"));
            r.DeleteValue(Root, "Probe"); // missing value must not throw
        }

        [Fact] public void GetValueKind_ReturnsKind_OrNullWhenMissing()
        {
            var r = new WindowsRegistry();
            Assert.Null(r.GetValueKind(Root, "Probe"));            // key missing
            r.SetValue(Root, "Probe", 5, RegistryValueKind.DWord);
            Assert.Equal(RegistryValueKind.DWord, r.GetValueKind(Root, "Probe"));
            Assert.Null(r.GetValueKind(Root, "Other"));            // value missing
            Assert.Equal(RegistryValueKind.DWord, r.GetValueKind(Root, "PROBE")); // names are case-insensitive
            r.SetValue(Root, "Text", "%TEMP%", RegistryValueKind.ExpandString);
            Assert.Equal(RegistryValueKind.ExpandString, r.GetValueKind(Root, "Text"));
        }

        [Fact] public void Uses64BitView()
        {
            new WindowsRegistry().SetValue(Root, "Probe", 5, RegistryValueKind.DWord);
            using (var b = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
            using (var k = b.OpenSubKey(@"Software\OpTicXTests"))
            {
                Assert.NotNull(k);
                Assert.Equal(5, k.GetValue("Probe"));
            }
            using (var b = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                Assert.Null(b.OpenSubKey(@"Software\WOW6432Node\OpTicXTests"));
        }

        [Fact] public void GetSubKeyNames_MissingKey_Empty() =>
            Assert.Empty(new WindowsRegistry().GetSubKeyNames(@"HKCU\Software\OpTicX-test-" + Guid.NewGuid().ToString("N")));
    }
}
