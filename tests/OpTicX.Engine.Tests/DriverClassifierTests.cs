using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Drivers;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DriverClassifierTests
    {
        static readonly Guid Gpu = new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
        static readonly Guid Extension = new Guid("e2f84ce7-8efa-411c-aa69-97454ca4cb57");

        static DriverPackage Pkg(string oem, string inf, string ver, Guid? cls = null, DateTime? date = null) => new DriverPackage
        {
            Id = inf + "_" + oem, PublishedName = oem, OriginalInf = inf, Provider = "P",
            ClassGuid = cls ?? Gpu, Version = ver == null ? null : Version.Parse(ver), Date = date
        };

        static DriverDevice Dev(string inf) => new DriverDevice { Description = "Dev", ClassGuid = Gpu, Provider = "P", Version = "1.0", InfPath = inf };

        static DriverEntry Row(IReadOnlyList<DriverEntry> r, string oem) => r.Single(e => !e.IsDevice && e.PublishedName == oem);

        [Fact]
        public void Device_with_oem_inf_is_in_use_and_not_markable()
        {
            var r = DriverClassifier.Classify(new[] { Pkg("oem91.inf", "a.inf", "1.0.0.0") }, new[] { Dev("oem91.inf") });
            var e = r.Single();
            Assert.True(e.IsDevice);
            Assert.Equal(DriverStatus.InUse, e.Status);
            Assert.False(e.CanMark);
            Assert.Equal("Dev", e.Name);
            Assert.Equal("1.0", e.VersionText);
            Assert.Equal("a.inf", e.OriginalInf);
            Assert.Equal("oem91.inf", e.PublishedName);
        }

        [Fact]
        public void Device_with_windows_inf_is_windows()
        {
            var e = DriverClassifier.Classify(new DriverPackage[0], new[] { Dev("display.inf") }).Single();
            Assert.Equal(DriverStatus.Windows, e.Status);
            Assert.Null(e.PublishedName);
            Assert.False(e.CanMark);
        }

        [Fact]
        public void Used_package_gets_no_extra_row()
        {
            var r = DriverClassifier.Classify(new[] { Pkg("oem91.inf", "a.inf", "1.0.0.0") }, new[] { Dev("oem91.inf") });
            Assert.Single(r);
        }

        [Fact]
        public void Unused_inbox_package_is_hidden()
        {
            var inbox = new DriverPackage { Id = "x", OriginalInf = "w.inf", Version = new Version(1, 0) };
            Assert.Empty(DriverClassifier.Classify(new[] { inbox }, new DriverDevice[0]));
        }

        [Fact]
        public void Lower_version_of_same_inf_is_old_and_markable()
        {
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem5.inf", "amdfendr.inf", "30.0.13044.1000"), Pkg("oem7.inf", "amdfendr.inf", "31.0.21921.1000") },
                new[] { Dev("oem7.inf") });
            var e = Row(r, "oem5.inf");
            Assert.Equal(DriverStatus.OldVersion, e.Status);
            Assert.True(e.CanMark);
            Assert.Equal("30.0.13044.1000", e.VersionText);
        }

        [Fact]
        public void Newer_unused_version_is_unused_not_old()
        {
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem5.inf", "amdfendr.inf", "30.0.0.0"), Pkg("oem7.inf", "amdfendr.inf", "31.0.0.0") },
                new[] { Dev("oem5.inf") });
            var e = Row(r, "oem7.inf");
            Assert.Equal(DriverStatus.Unused, e.Status);
            Assert.True(e.CanMark);
        }

        [Fact]
        public void Three_unused_same_inf_only_lower_two_are_old()
        {
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem1.inf", "a.inf", "1.0.0.0"), Pkg("oem2.inf", "a.inf", "2.0.0.0"), Pkg("oem3.inf", "a.inf", "3.0.0.0") },
                new DriverDevice[0]);
            Assert.Equal(DriverStatus.OldVersion, Row(r, "oem1.inf").Status);
            Assert.Equal(DriverStatus.OldVersion, Row(r, "oem2.inf").Status);
            Assert.Equal(DriverStatus.Unused, Row(r, "oem3.inf").Status);
        }

        [Fact]
        public void Equal_version_compares_date()
        {
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem1.inf", "a.inf", "1.0.0.0", null, new DateTime(2020, 1, 1)), Pkg("oem2.inf", "a.inf", "1.0.0.0", null, new DateTime(2021, 1, 1)) },
                new DriverDevice[0]);
            Assert.Equal(DriverStatus.OldVersion, Row(r, "oem1.inf").Status);
            Assert.Equal(DriverStatus.Unused, Row(r, "oem2.inf").Status);
        }

        [Fact]
        public void Null_version_is_never_old()
        {
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem1.inf", "a.inf", null), Pkg("oem2.inf", "a.inf", "2.0.0.0") },
                new DriverDevice[0]);
            Assert.Equal(DriverStatus.Unused, Row(r, "oem1.inf").Status);
            Assert.Null(Row(r, "oem1.inf").VersionText);
            Assert.Equal(DriverStatus.Unused, Row(r, "oem2.inf").Status);
        }

        [Fact]
        public void Extension_unused_cannot_be_marked()
        {
            var e = DriverClassifier.Classify(new[] { Pkg("oem1.inf", "e.inf", "1.0.0.0", Extension) }, new DriverDevice[0]).Single();
            Assert.Equal(DriverStatus.Unused, e.Status);
            Assert.False(e.CanMark);
            Assert.True(e.CannotTellUse);
        }

        [Fact]
        public void Extension_old_version_can_be_marked()
        {
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem1.inf", "e.inf", "1.0.0.0", Extension), Pkg("oem2.inf", "e.inf", "2.0.0.0", Extension) },
                new DriverDevice[0]);
            var e = Row(r, "oem1.inf");
            Assert.Equal(DriverStatus.OldVersion, e.Status);
            Assert.True(e.CanMark);
            Assert.False(e.CannotTellUse);
        }

        [Fact]
        public void Bad_blob_package_is_not_markable()
        {
            // An unreadable Version blob leaves ClassGuid empty and Version null.
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem1.inf", "a.inf", null, Guid.Empty), Pkg("oem2.inf", "b.inf", "1.0.0.0") },
                new DriverDevice[0], new HashSet<Guid> { Gpu });
            var e = Row(r, "oem1.inf");
            Assert.False(e.CanMark);
            Assert.True(e.CannotTellUse);
            Assert.True(Row(r, "oem2.inf").CanMark);
        }

        [Fact]
        public void Unknown_class_package_is_not_markable()
        {
            var other = new Guid("11111111-2222-3333-4444-555555555555");
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem1.inf", "a.inf", "1.0.0.0", other), Pkg("oem2.inf", "a.inf", "2.0.0.0", other) },
                new DriverDevice[0], new HashSet<Guid> { Gpu });
            Assert.Equal(DriverStatus.OldVersion, Row(r, "oem1.inf").Status);
            Assert.All(r, e => { Assert.False(e.CanMark); Assert.True(e.CannotTellUse); });
        }

        [Fact]
        public void Shared_published_name_is_not_markable()
        {
            var r = DriverClassifier.Classify(
                new[] { Pkg("oem1.inf", "a.inf", "1.0.0.0"), Pkg("OEM1.INF", "a.inf", "2.0.0.0"), Pkg("oem2.inf", "b.inf", "1.0.0.0") },
                new DriverDevice[0]);
            Assert.All(r.Where(e => e.OriginalInf == "a.inf"), e => { Assert.False(e.CanMark); Assert.True(e.CannotTellUse); });
            Assert.True(Row(r, "oem2.inf").CanMark);
        }

        [Fact]
        public void InfPath_match_ignores_case()
        {
            var r = DriverClassifier.Classify(new[] { Pkg("oem5.inf", "a.inf", "1.0.0.0") }, new[] { Dev("OEM5.INF") });
            Assert.Single(r);
            Assert.Equal(DriverStatus.InUse, r[0].Status);
        }
    }
}
