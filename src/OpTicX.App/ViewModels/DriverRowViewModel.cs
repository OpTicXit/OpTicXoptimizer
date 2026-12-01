using System;
using System.Globalization;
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
        bool isMarked, isExpanded;

        public DriverRowViewModel(DriverEntry entry, DriverNoteMatch match, DriverNote classNote, DriverNote vendorNote, string windowsClassName, Localizer loc, Action markedChanged)
        {
            Entry = entry; this.match = match; this.classNote = classNote; this.vendorNote = vendorNote; this.windowsClassName = windowsClassName; this.loc = loc; this.markedChanged = markedChanged;
        }

        public DriverEntry Entry { get; }

        // Called by DriversViewModel for the current rows only.
        public void OnLanguageChanged()
        {
            foreach (var n in new[] { nameof(VersionText), nameof(StatusText), nameof(GroupName), nameof(NotesLevelText), nameof(Summary), nameof(BrandSummary), nameof(GamingPros),
                nameof(GamingCons), nameof(LaptopPros), nameof(LaptopCons), nameof(OldPcPros), nameof(OldPcCons), nameof(WarningText) }) Raise(n);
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

        public string WarningText =>
            Entry.Status == DriverStatus.Unused && Entry.CanMark ? loc.Text("Drivers.UnusedWarning")
            : Entry.CannotTellUse ? loc.Text("Drivers.CannotTellUse")
            : "";
    }
}
