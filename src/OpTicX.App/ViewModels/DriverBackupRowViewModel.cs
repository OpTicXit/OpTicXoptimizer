using System.Globalization;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Drivers;

namespace OpTicX.App.ViewModels
{
    public class DriverBackupRowViewModel : ObservableObject
    {
        readonly Localizer loc;

        public DriverBackupRowViewModel(DriverBackup backup, Localizer loc) { Backup = backup; this.loc = loc; }

        public DriverBackup Backup { get; }
        public void OnLanguageChanged() => Raise(nameof(VersionText));

        public string Name => Backup.Name ?? Backup.PackageId ?? "";
        public string VersionText => string.IsNullOrEmpty(Backup.VersionText) ? loc.Text("Drivers.UnknownVersion") : Backup.VersionText;
        public string SizeText => Backup.SizeBytes >= (1L << 30)
            ? (Backup.SizeBytes / (double)(1L << 30)).ToString("0.0", CultureInfo.InvariantCulture) + " GB"
            : (Backup.SizeBytes / (double)(1L << 20)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        public string DateText => Backup.BackupDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }
}
