using System;
using System.Linq;
using OpTicX.Engine.Drivers;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DriverVersionCompareTests
    {
        static DriverEntry E(string pkg, string ver, DriverStatus st, string inf = "nv_dispi.inf", string prov = "NVIDIA", int month = 1) =>
            new DriverEntry { PackageId = pkg, VersionText = ver, Status = st, OriginalInf = inf, Provider = prov, Date = new DateTime(2025, month, 1) };

        [Fact]
        public void InUse_newest_and_old_copies()
        {
            var used = E("a", "32.0.15.7665", DriverStatus.InUse, month: 7);
            var old = E("b", "31.0.15.5000", DriverStatus.OldVersion, month: 1);
            var other = E("c", "1.0", DriverStatus.InUse, inf: "rt640x64.inf", prov: "Realtek");
            var all = new[] { used, old, other };
            var u = DriverVersionCompare.Compare(used, all);
            Assert.Equal(VersionVerdict.InUseNewest, u.Verdict);
            Assert.Same(old, u.Others.Single());
            var o = DriverVersionCompare.Compare(old, all);
            Assert.Equal(VersionVerdict.OlderThanInUse, o.Verdict);
            Assert.Same(used, o.InUse);
            Assert.Equal(VersionVerdict.Only, DriverVersionCompare.Compare(other, all).Verdict);
            var dup = E("d", "32.0.15.7665", DriverStatus.OldVersion, month: 7);
            Assert.Equal(VersionVerdict.SameAsInUse, DriverVersionCompare.Compare(dup, new[] { used, dup }).Verdict);
        }

        [Fact]
        public void Newer_saved_copy_windows_does_not_use()
        {
            var used = E("a", "1.2.0.0", DriverStatus.InUse);
            var newer = E("b", "1.10.0.0", DriverStatus.Unused); // 1.10 > 1.2: compared as versions, not text
            var all = new[] { used, newer };
            Assert.Equal(VersionVerdict.InUseNewerSaved, DriverVersionCompare.Compare(used, all).Verdict);
            Assert.Equal(VersionVerdict.NewerThanInUse, DriverVersionCompare.Compare(newer, all).Verdict);
        }

        [Fact]
        public void Unreadable_version_or_none_in_use_is_not_comparable()
        {
            var a = E("a", "bad", DriverStatus.InUse); var b = E("b", "1.0", DriverStatus.OldVersion);
            Assert.Equal(VersionVerdict.NotComparable, DriverVersionCompare.Compare(a, new[] { a, b }).Verdict);
            var c = E("c", "1.0", DriverStatus.Unused); var d = E("d", "2.0", DriverStatus.Unused);
            Assert.Equal(VersionVerdict.NotComparable, DriverVersionCompare.Compare(c, new[] { c, d }).Verdict);
        }
    }
}
