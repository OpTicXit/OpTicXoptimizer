using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Drivers;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

[Collection("ApplicationCurrent")] // MainWindowSmokeTests creates an Application; DriversViewModel posts to Application.Current.
public class DriversViewModelTests : IDisposable
{
    const string Pk = @"HKLM\SYSTEM\DriverDatabase\DriverPackages\";
    const string Cl = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\";
    const string Display = "{4d36e968-e325-11ce-bfc1-08002be10318}";

    static readonly string Pnp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe");

    // Creates the INF when asked to export, like pnputil does.
    class ExportRunner : FakeCommandRunner, ICommandRunner
    {
        CommandResult ICommandRunner.Run(string exe, string args)
        {
            var r = Run(exe, args);
            if (args.StartsWith("/export-driver "))
            {
                var q = args.IndexOf('"');
                var dir = args.Substring(q + 1, args.Length - q - 2);
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "amdfendr.inf"), "x");
            }
            return r;
        }
    }

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-dvm-" + Guid.NewGuid().ToString("N"));
    readonly FakeRegistry reg = new FakeRegistry();
    readonly ExportRunner cmd = new ExportRunner();
    readonly Localizer loc;
    int runs, failOnRun;
    readonly OperationRunner runner;
    readonly DriverNotes notes;
    readonly DriverCleaner cleaner;
    int restorePoints;

    static readonly Dictionary<string, string> Es = new Dictionary<string, string>
    {
        ["Drivers.Result.Removed"] = "Borrados: {0}", ["Drivers.UnknownVersion"] = "desconocida", ["Drivers.GeneralNotes"] = "Notas generales del tipo",
        ["Drivers.OtherGroup"] = "Otros", ["Drivers.ConfirmDelete"] = "Se van a borrar estos drivers.", ["Drivers.ConfirmDeleteBackup"] = "La copia se borrará",
        ["Drivers.UnusedWarning"] = "Puede ser de un dispositivo que conectas a veces.", ["Drivers.Status.OldVersion"] = "Versión vieja",
        ["Drivers.Status.InUse"] = "En uso", ["Drivers.RestoreOk"] = "Driver restaurado.", ["Drivers.NoRestorePoint"] = "Sin punto",
        ["Drivers.AboutBrand"] = "Sobre {0}", ["Drivers.CreatingRestorePoint"] = "Creando punto de restauración…",
    };

    static LocalizedText T(string es, string en) => new LocalizedText { Es = es, En = en };

    static DriverNote Note(string name, string pros) => new DriverNote
    {
        Name = T(name, name), Summary = T("resumen " + name, "summary " + name),
        Gaming = new DriverNoteSide { Pros = T(pros, pros + " en"), Cons = T("c", "c") },
    };

    public DriversViewModelTests()
    {
        runner = new OperationRunner(a => { if (++runs == failOnRun) throw new IOException("boom"); a(); return Task.CompletedTask; });
        Directory.CreateDirectory(dir);
        loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("es-ES"));
        loc.Resource = k => Es.TryGetValue(k, out var v) ? v : k;
        notes = DriverNotes.From(new DriverNotesData
        {
            Vendors = new Dictionary<string, DriverVendor> { ["amd"] = new DriverVendor { Aliases = new List<string> { "AMD" }, Note = Note("AMD", "Ventaja marca") } },
            Classes = new Dictionary<string, DriverNote> { [Display] = new DriverNote { Name = T("Tarjeta gráfica", "Graphics card"), Summary = T("s", "s") } },
            VendorClasses = new Dictionary<string, DriverNote> { ["amd|" + Display] = Note("AMD gráfica", "Ventaja AMD") },
        });
        cleaner = new DriverCleaner(cmd, Path.Combine(dir, "backups"), (n, l) => { restorePoints++; return true; }, null,
            d => 0L, () => 100L << 30, d => Directory.CreateDirectory(d));
        // The device uses oem2 (v2); oem1 is an older package of the same INF.
        Pkg("amdfendr.inf_amd64_new", "oem2.inf", "AMD", 2);
        Pkg("amdfendr.inf_amd64_old", "oem1.inf", "AMD", 1);
        Device("0000", "AMD Radeon", "AMD", "oem2.inf");
        Set(Cl + Display, "Class", "Display"); // Windows lists the class, so its packages can be marked
    }

    public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }

    void Set(string path, string name, object v) => reg.Values[FakeRegistry.K(path, name)] = v;

    void Pkg(string id, string published, string provider, int major)
    {
        var blob = new byte[40];
        Array.Copy(new Guid(Display).ToByteArray(), 0, blob, 8, 16);
        Array.Copy(BitConverter.GetBytes(new DateTime(2026, 3, 5, 0, 0, 0, DateTimeKind.Utc).ToFileTimeUtc()), 0, blob, 24, 8);
        Array.Copy(BitConverter.GetBytes((ulong)major << 48), 0, blob, 32, 8);
        Set(Pk + id, "", published); Set(Pk + id, "InfName", "amdfendr.inf"); Set(Pk + id, "Provider", provider); Set(Pk + id, "Version", blob);
    }

    void Device(string n, string desc, string provider, string inf)
    {
        var k = Cl + Display + "\\" + n;
        Set(k, "DriverDesc", desc); Set(k, "ProviderName", provider); Set(k, "InfPath", inf); Set(k, "DriverVersion", "2.0.0.0");
    }

    DriversViewModel Vm(Func<string, bool> confirm = null) =>
        new DriversViewModel(new DriverStoreReader(reg), notes, cleaner, runner, loc, confirm);

    static List<DriverRowViewModel> Visible(DriversViewModel v) => v.Rows.Cast<DriverRowViewModel>().ToList();

    [Fact] public void Loads_rows_grouped_by_type_with_notes()
    {
        var v = Vm();
        var rows = Visible(v);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal("Tarjeta gráfica", r.GroupName));
        Assert.Single(v.Rows.Groups);
        var dev = rows.Single(r => r.Name == "AMD Radeon");
        Assert.Equal("Ventaja AMD", dev.GamingPros);
        Assert.Equal("", dev.NotesLevelText);
        Assert.Equal("En uso", dev.StatusText);
        Assert.False(dev.CanMark);
        var old = rows.Single(r => r.Name == "amdfendr.inf");
        Assert.True(old.CanMark);
        Assert.Equal("Versión vieja", old.StatusText);
        Assert.Equal("03/2026", old.DateText);
        Assert.Equal("1.0.0.0", old.VersionText);
    }

    [Fact] public void CountsByStatus_MatchEntries()
    {
        var c = Vm().CountsByStatus;
        Assert.Equal(new[] { 1, 0, 1, 0 }, new[] { c[DriverStatus.InUse], c[DriverStatus.Windows], c[DriverStatus.OldVersion], c[DriverStatus.Unused] });
    }

    [Fact] public void Only_old_and_unused_filter()
    {
        var v = Vm();
        v.OnlyOldAndUnused = true;
        Assert.Equal("amdfendr.inf", Assert.Single(Visible(v)).Name);
    }

    [Fact] public void Search_filters_by_name_or_provider()
    {
        Device("0001", "Realtek Audio", "Realtek", "oem9.inf");
        var v = Vm();
        v.Search = "RADEON";
        Assert.Equal("AMD Radeon", Assert.Single(Visible(v)).Name);
        v.Search = "realtek";
        Assert.Equal("Realtek Audio", Assert.Single(Visible(v)).Name);
        v.Search = "";
        Assert.Equal(3, Visible(v).Count);
    }

    [Fact] public void Unknown_vendor_shows_general_notes_label()
    {
        Device("0001", "Acme GPU", "Acme", "oem9.inf");
        var r = Visible(Vm()).Single(x => x.Name == "Acme GPU");
        Assert.Equal("Notas generales del tipo", r.NotesLevelText);
        Assert.Equal("Tarjeta gráfica", r.GroupName);
    }

    [Fact] public void Group_falls_back_to_other_when_no_class_name()
    {
        Set(Cl + "{11111111-2222-3333-4444-555555555555}\\0000", "DriverDesc", "Thing");
        Set(Cl + "{11111111-2222-3333-4444-555555555555}\\0000", "InfPath", "oem7.inf");
        Assert.Equal("Otros", Visible(Vm()).Single(x => x.Name == "Thing").GroupName);
    }

    [Fact] public void Mark_all_marks_only_removable_visible_rows_and_clear_unmarks()
    {
        var v = Vm();
        v.MarkAll.Execute(null);
        Assert.Equal(Visible(v).Count(r => r.CanMark), v.MarkedCount);
        Assert.True(v.MarkedCount > 0);
        Assert.All(Visible(v).Where(r => !r.CanMark), r => Assert.False(r.IsMarked));
        v.ClearMarks.Execute(null);
        Assert.Equal(0, v.MarkedCount);
    }

    DriversViewModel MarkOld(Func<string, bool> confirm)
    {
        var v = Vm(confirm);
        Visible(v).Single(r => r.CanMark).IsMarked = true;
        return v;
    }

    [Fact] public void Delete_marked_asks_and_does_nothing_on_no()
    {
        string asked = null;
        var v = MarkOld(t => { asked = t; return false; });
        Assert.Equal(1, v.MarkedCount);
        v.DeleteMarked.Execute(null);
        Assert.Contains("amdfendr.inf", asked);
        Assert.Empty(cmd.Calls);
        Assert.Equal(0, restorePoints);
    }

    [Fact] public void Delete_marked_with_null_confirm_does_nothing()
    {
        var v = MarkOld(null);
        v.DeleteMarked.Execute(null);
        Assert.Empty(cmd.Calls);
        Assert.Equal(0, restorePoints);
    }

    [Fact] public void Delete_marked_needs_a_mark()
    {
        Assert.False(Vm(t => true).DeleteMarked.CanExecute(null));
    }

    [Fact] public void Delete_marked_runs_cleaner_and_reloads()
    {
        var v = MarkOld(t => true);
        v.DeleteMarked.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Key == Pnp && c.Value.StartsWith("/export-driver oem1.inf"));
        Assert.Contains(cmd.Calls, c => c.Value == "/delete-driver oem1.inf");
        Assert.Contains("Borrados: 1", v.Summary);
        Assert.Equal(1, restorePoints);
        Assert.Single(v.Backups);
        Assert.Equal("", v.ProgressText);
        Assert.Equal(0, v.MarkedCount);
    }

    [Fact] public void Delete_marked_reports_failures_by_reason()
    {
        cmd.Results[Pnp + " /delete-driver oem1.inf"] = new CommandResult { ExitCode = 1 };
        var v = MarkOld(t => true);
        v.DeleteMarked.Execute(null);
        Assert.Contains("Borrados: 0", v.Summary);
        Assert.Contains("amdfendr.inf: Drivers.Result.DeleteFailed", v.Summary);
    }

    [Fact] public void Delete_backup_asks_first()
    {
        var v = MarkOld(t => true);
        v.DeleteMarked.Execute(null);
        var row = v.Backups.Single();
        Assert.True(Directory.Exists(row.Backup.Folder));

        var no = Vm(t => false);
        no.DeleteBackup.Execute(no.Backups.Single());
        Assert.True(Directory.Exists(row.Backup.Folder));
        var nul = Vm(null);
        nul.DeleteBackup.Execute(nul.Backups.Single());
        Assert.True(Directory.Exists(row.Backup.Folder));

        v.DeleteBackup.Execute(v.Backups.Single());
        Assert.False(Directory.Exists(row.Backup.Folder));
        Assert.Empty(v.Backups);
    }

    [Fact] public void Restore_runs_add_driver_and_reports()
    {
        var v = MarkOld(t => true);
        v.DeleteMarked.Execute(null);
        v.Restore.Execute(v.Backups.Single());
        Assert.Contains(cmd.Calls, c => c.Value.StartsWith("/add-driver ") && !c.Value.Contains("/install"));
        Assert.Equal("Driver restaurado.", v.Summary);
    }

    [Fact] public void Language_change_refreshes_texts_without_rereading()
    {
        var v = Vm();
        var dev = Visible(v).Single(r => r.Name == "AMD Radeon");
        var changed = new List<string>();
        dev.PropertyChanged += (s, e) => changed.Add(e.PropertyName);
        reg.Values.Clear(); // a re-read would now find nothing
        loc.Language = "en";
        Assert.Contains("GroupName", changed);
        Assert.Contains("BrandSummary", changed);
        Assert.Equal(2, Visible(v).Count);
        Assert.Equal("Graphics card", dev.GroupName);
        Assert.Equal("Ventaja AMD en", dev.GamingPros);
    }

    [Fact] public void Failed_reload_keeps_rows_resets_loading_and_shows_error()
    {
        var v = Vm();
        failOnRun = runs + 1;
        v.Reload.Execute(null);
        Assert.False(v.IsLoading);
        Assert.Equal(2, Visible(v).Count);
        Assert.Equal("boom", v.LoadError);
        v.Reload.Execute(null);
        Assert.Equal("", v.LoadError);
    }

    [Fact] public void Brand_summary_shows_when_brand_note_is_not_the_chosen_note()
    {
        Set(Cl + "{11111111-2222-3333-4444-555555555555}\\0000", "DriverDesc", "AMD Thing");
        Set(Cl + "{11111111-2222-3333-4444-555555555555}\\0000", "ProviderName", "AMD");
        Set(Cl + "{11111111-2222-3333-4444-555555555555}\\0000", "InfPath", "oem7.inf");
        Device("0001", "Acme GPU", "Acme", "oem9.inf");
        var rows = Visible(Vm());
        Assert.Equal("Sobre AMD: resumen AMD", rows.Single(r => r.Name == "AMD Radeon").BrandSummary); // brand + type note chosen
        var vendorOnly = rows.Single(r => r.Name == "AMD Thing"); // no type note: the brand note is the chosen one
        Assert.Equal("resumen AMD", vendorOnly.Summary);
        Assert.Equal("", vendorOnly.BrandSummary);
        Assert.Equal("", rows.Single(r => r.Name == "Acme GPU").BrandSummary);
    }

    [Fact] public void Package_of_a_class_windows_does_not_list_is_not_markable()
    {
        reg.Values.Remove(FakeRegistry.K(Cl + Display, "Class"));
        Assert.DoesNotContain(Visible(Vm()), r => r.CanMark);
    }

    [Fact] public void Delete_shows_restore_point_text_first()
    {
        var v = MarkOld(t => true);
        var texts = new List<string>();
        v.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(DriversViewModel.ProgressText)) texts.Add(v.ProgressText); };
        v.DeleteMarked.Execute(null);
        Assert.Equal("Creando punto de restauración…", texts.First());
        Assert.Equal("", v.ProgressText);
    }

    [Fact] public void All_invalid_delete_does_not_report_missing_restore_point()
    {
        Pkg("bad id", "oem3.inf", "AMD", 1); // the id fails the cleaner's pattern
        var v = Vm(t => true);
        Visible(v).Single(r => r.Entry.PackageId == "bad id").IsMarked = true;
        v.DeleteMarked.Execute(null);
        Assert.Equal(0, restorePoints);
        Assert.Contains("Drivers.Result.Invalid", v.Summary);
        Assert.DoesNotContain("Sin punto", v.Summary);
    }

    [Fact] public void Failed_reload_after_delete_keeps_delete_summary()
    {
        var v = MarkOld(t => true);
        failOnRun = runs + 2; // the delete is the next run, its reload the one after
        v.DeleteMarked.Execute(null);
        Assert.Contains("Borrados: 1", v.Summary);
        Assert.Equal("boom", v.LoadError);
    }
}
