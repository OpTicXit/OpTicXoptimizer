using System;
using System.Globalization;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Drivers;

namespace OpTicX.App.ViewModels
{
    public class DriverRowViewModel : ObservableObject
    {
        readonly Localizer loc;
        readonly DriverNoteMatch match;
        readonly DriverNote classNote, vendorNote;
        readonly string windowsClassName;
        readonly Action markedChanged;
        readonly VersionComparison comparison;
        bool isMarked, isExpanded;

        public DriverRowViewModel(DriverEntry entry, DriverNoteMatch match, DriverNote classNote, DriverNote vendorNote, string windowsClassName, Localizer loc, Action markedChanged,
            VersionComparison comparison = null)
        {
            this.comparison = comparison ?? new VersionComparison();
            Entry = entry; this.match = match; this.classNote = classNote; this.vendorNote = vendorNote; this.windowsClassName = windowsClassName; this.loc = loc; this.markedChanged = markedChanged;
        }

        public DriverEntry Entry { get; }
        public DriverStatus Status => Entry.Status; // DriverEntry has fields; bindings need a property

        // Called by DriversViewModel for the current rows only.
        public void OnLanguageChanged()
        {
            foreach (var n in new[] { nameof(VersionText), nameof(StatusText), nameof(GroupName), nameof(NotesLevelText), nameof(Summary), nameof(BrandSummary), nameof(GamingPros),
                nameof(GamingCons), nameof(LaptopPros), nameof(LaptopCons), nameof(OldPcPros), nameof(OldPcCons), nameof(WarningText), nameof(CompareText), nameof(RecommendationText), nameof(OtherVersions) }) Raise(n);
        }

        string P(LocalizedText t) => t == null ? "" : loc.Pick(t);

        public string Name => Entry.Name ?? "";
        public string Provider => Entry.Provider ?? "";
        public string VersionText => string.IsNullOrEmpty(Entry.VersionText) ? loc.Text("Drivers.UnknownVersion") : Entry.VersionText;
        public string DateText => Entry.Date.HasValue ? Entry.Date.Value.ToString("MM/yyyy", CultureInfo.InvariantCulture) : "";
        public string StatusText => loc.Text("Drivers.Status." + Entry.Status);
        public bool CanMark => Entry.CanMark;

        public bool IsMarked
        {
            get => isMarked;
            set { if (value && !Entry.CanMark) value = false; if (Set(ref isMarked, value)) markedChanged?.Invoke(); }
        }

        public bool IsExpanded { get => isExpanded; set => Set(ref isExpanded, value); }

        public string GroupName =>
            classNote != null && classNote.Name != null ? loc.Pick(classNote.Name)
            : !string.IsNullOrEmpty(windowsClassName) ? windowsClassName
            : loc.Text("Drivers.OtherGroup");

        public string NotesLevelText =>
            match.Level == DriverNoteLevel.Class || match.Level == DriverNoteLevel.Generic ? loc.Text("Drivers.GeneralNotes") : "";

        public string Summary => P(match.Note.Summary);

        // The brand's note, one line, when the type note was chosen over it.
        public string BrandSummary =>
            vendorNote == null || vendorNote.Summary == null || match.Level == DriverNoteLevel.Vendor ? ""
            : string.Format(loc.Text("Drivers.AboutBrand"), P(vendorNote.Name)) + ": " + P(vendorNote.Summary);
        public string GamingPros => P(match.Note.Gaming?.Pros);
        public string GamingCons => P(match.Note.Gaming?.Cons);
        public string LaptopPros => P(match.Note.Laptop?.Pros);
        public string LaptopCons => P(match.Note.Laptop?.Cons);
        public string OldPcPros => P(match.Note.OldPc?.Pros);
        public string OldPcCons => P(match.Note.OldPc?.Cons);

        // ---- version comparison with the other copies of the same driver on this PC ----
        string Ver(DriverEntry d) => (string.IsNullOrEmpty(d.VersionText) ? loc.Text("Drivers.UnknownVersion") : d.VersionText)
            + (d.Date.HasValue ? " (" + d.Date.Value.ToString("MM/yyyy", CultureInfo.InvariantCulture) + ")" : "");
        public bool HasOtherVersions => comparison.Others.Count > 0;
        public string OtherVersions => !HasOtherVersions ? "" : loc.Text("Drivers.Cmp.Others") + " " + string.Join(" · ",
            comparison.Others.Select(o => Ver(o) + " " + loc.Text("Drivers.Status." + o.Status)));
        public string CompareText
        {
            get
            {
                switch (comparison.Verdict)
                {
                    case VersionVerdict.InUseNewest: return string.Format(loc.Text("Drivers.Cmp.InUseNewest"), comparison.Others.Count + 1);
                    case VersionVerdict.InUseNewerSaved: return string.Format(loc.Text("Drivers.Cmp.InUseNewerSaved"), Ver(comparison.Newest));
                    case VersionVerdict.OlderThanInUse: return string.Format(loc.Text("Drivers.Cmp.OlderThanInUse"), Ver(comparison.InUse), Months(comparison.InUse));
                    case VersionVerdict.SameAsInUse: return loc.Text("Drivers.Cmp.SameAsInUse");
                    case VersionVerdict.NewerThanInUse: return string.Format(loc.Text("Drivers.Cmp.NewerThanInUse"), Ver(comparison.InUse));
                    case VersionVerdict.NotComparable: return loc.Text("Drivers.Cmp.NotComparable");
                    default: return loc.Text("Drivers.Cmp.Only");
                }
            }
        }
        public string RecommendationText => loc.Text("Drivers.Rec.Title") + " " + loc.Text("Drivers.Rec." + comparison.Verdict);

        // "n months newer" between the one in use and this one; empty when a date is missing.
        string Months(DriverEntry newer)
        {
            if (newer?.Date == null || Entry.Date == null) return "";
            var m = (newer.Date.Value.Year - Entry.Date.Value.Year) * 12 + newer.Date.Value.Month - Entry.Date.Value.Month;
            return m > 0 ? string.Format(loc.Text("Drivers.Cmp.MonthsNewer"), m) : "";
        }

        public string WarningText =>
            Entry.Status == DriverStatus.Unused && Entry.CanMark ? loc.Text("Drivers.UnusedWarning")
            : Entry.CannotTellUse ? loc.Text("Drivers.CannotTellUse")
            : "";
    }
}
