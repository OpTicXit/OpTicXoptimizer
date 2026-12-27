using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Drivers;
using OpTicX.Engine.Install;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.Power;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Engine
{
    public class CliContext
    {
        public Catalog.Catalog Catalog;
        public TweakEngine Engine;
        public SystemInfo System;
        public Func<string, Action<string>, bool> CreateRestorePoint;
        public string ProfileFile;
        public string TunedFile; // power values the tuner measured as best on this PC
        public string SessionFile; // profile prepared by the playbook run in progress
        public Action<string> Log; // optional
        public IPowerSettingsReader PowerSettings;
        public PowerNotes PowerNotes;
        public DriverStoreReader DriverStore;
        public DriverNotes DriverNotes;
        public DriverCleaner DriverCleaner;
        public IRegistry Registry; // same instances the ChangeFactory uses, for standalone power changes
        public ICommandRunner Commands;
        public Action<string> EnsureDataDir; // prepares the profile file's folder; null = Directory.CreateDirectory
        public Installer Installer;
        public IHardwareSource Hardware;
        public IDisplayModes Displays;
        public OverclockContent OverclockContent;
        public global::OpTicX.Engine.Hardware.IFirmwareSource Firmware;
        public global::OpTicX.Engine.Hardware.NvidiaProfileStore NvidiaProfile;
        public global::OpTicX.Engine.Hardware.RadeonStore Radeon;
        public global::OpTicX.Engine.Hardware.GpuTuningStore GpuPower; // opt-in extension: graphics-card power limit via the driver
        public global::OpTicX.Engine.Hardware.DefenderTuningStore Defender; // reads Defender state and tunes its scan preferences (reversible)
        public global::OpTicX.Engine.Hardware.IApoSource Apo; // null = read this PC
        public global::OpTicX.Engine.Hardware.BiosContent BiosContent;
        public MacmClient Macm;
        public GpuStepper GpuStepper;
        public GpuPresets GpuPresets; public GpuFanCurve GpuFan; public GpuLocks GpuLocks; public IGpuCurveReader DriverCurve;
        /// <summary>Notices the laptop holding the card back while playing. Null in tests; does nothing until something ticks it.</summary>
        public BrakeWatch Brake;
        public string BrakeFile;
        public OpTicX.Engine.Tools.IServiceList Services;
        public OpTicX.Engine.Tools.IStartupItems Startup;
        public System.Collections.Generic.IReadOnlyList<OpTicX.Engine.Tools.CleanArea> CleanAreas;
        public System.Collections.Generic.IReadOnlyList<OpTicX.Engine.Tools.Repair> Repairs;
        public OpTicX.Engine.Tools.WindowsSize WindowsSize; // null = not offered (tests)
        public OpTicX.Engine.Tools.ProgramList Programs;
        public OpTicX.Engine.Tools.Winget Winget;
        public Func<IReadOnlyList<OpTicX.Engine.Tools.DiskInfo>> Disks; // null = not read (tests)
        public Func<string, bool> OptimizeDisk; // drive letter; defrag on HDD, TRIM on SSD
        public Func<string, OpTicX.Engine.Tools.SpeedResult> TestDisk; // folder on that drive
        public OpTicX.Engine.Tools.Uninstaller Uninstaller; // null = the Installed tab is not offered (tests)
        public OpTicX.Engine.Tools.IDiagnostics Diagnostics;
        public Func<string, OpTicX.Engine.Tools.InterruptUse> InterruptUse; // what Windows gave one PCI device
        public Func<System.Collections.Generic.IReadOnlyList<CpuCore>> Cores;
        public OpTicX.Engine.Tools.UsbRates UsbRates; // null = not on this PC (tests, 32 bits)
        public OpTicX.Engine.Tools.FrameMeter Frames;
        public OpTicX.Engine.Tools.DriverLatency Latency;
        public string ObsLogDir; // where OBS Studio leaves its logs
        public string ObsExe; // null = not installed
        public Func<bool> ObsRunning;
        public OpTicX.Engine.Tools.ObsSettings ObsSettings;
        public Func<IReadOnlyList<global::OpTicX.Engine.Hardware.GpuCard>> Gpus; // null = not read (tests)
        public OpTicX.Engine.Tools.LiveSession Live; // options on only while recording or streaming
        public string LogFile;
        public string ServicePresetFile; // services the Basic/Advanced cards turned off
        public string RamTargetFile; // RAM speed before the user went to the BIOS to raise it
        public string BootGuardFile; // result of the last --boot-guard run
        public string DesktopDir; // where --finish writes the install notes
        public InstallNotesText NotesText;
        public ActivityLog Activity; // optional: recent-activity list shown by the app
        public OpTicX.Engine.Wallpaper.WallpaperStore Wallpaper; // optional: OpTicX wallpaper and the user's previous one
        public string WallpaperSource; // folder with the three official wallpapers (next to the exe)
        public string WelcomeFile; // per-user marker --finish leaves for the app's welcome panel
        public OpTicX.Engine.Analysis.AnalysisStore Analyses; // optional: the last load test of this PC
        public OpTicX.Engine.Analysis.PcAnalysis Analysis { get; private set; } // null = never measured, or expired
        public string ProfileSeenFile; // what each profile did the last time the app ran (see ProfileSeen)
        public Action OpenAtNextSignIn; // the app opens once by itself after the restart; null = not installed (tests)
        public string ReapplyFile; // last version that applied the profile (see ProfileReapply)

        public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer");
        public static readonly string DefaultSessionFile = Path.Combine(DataDir, "playbook-session.txt");
        public static readonly string DefaultLogFile = Path.Combine(DataDir, "log.txt");
        public static readonly string DefaultBootGuardFile = Path.Combine(DataDir, "boot-guard.txt");
        public static readonly string DefaultReapplyFile = Path.Combine(DataDir, "reapplied.txt");
        public static readonly string DefaultWelcomeFile = Path.Combine(OpTicX.Engine.Wallpaper.WallpaperStore.DefaultUserDir, "welcome.txt");

        public void UseAnalysis(OpTicX.Engine.Analysis.PcAnalysis a) => Analysis = a;

        // Minimal context for --boot-guard: no catalog, no WMI.
        public static CliContext ForBootGuard() => new CliContext
        {
            Commands = new ProcessRunner(),
            Registry = new WindowsRegistry(),
            Log = new FileLog(DefaultLogFile, SecureDataDirectory.Ensure).Write,
            BootGuardFile = DefaultBootGuardFile,
            EnsureDataDir = SecureDataDirectory.Ensure,
        };

        /// <summary>The daily update: only which profile is in use and what it had.</summary>
        public static CliContext ForAutoUpdate() => new CliContext
        {
            ProfileFile = Path.Combine(DataDir, "profile.txt"),
            ProfileSeenFile = Path.Combine(DataDir, "profile-seen.txt"),
            ReapplyFile = DefaultReapplyFile,
        };

        public static CliContext CreateDefault(string catalogDir)
        {
            var dir = DataDir;
            var log = new FileLog(DefaultLogFile, SecureDataDirectory.Ensure).Write;
            var registry = new WindowsRegistry();
            var commands = new BatchRunner(new ProcessRunner()) { Direct = true };
            var nvidia = new NvidiaDriver();
            var factory = new ChangeFactory(registry, commands, new ComTaskScheduler(), new TrustedInstallerRunner())
            {
                Nvidia = nvidia, Features = new WindowsFeatureStore(), DiscordFile = DiscordSettingChange.DefaultFile, DiscordRunning = () => Running("Discord"),
                DisplayHz = () => new WindowsDisplayModes().List().Select(d => d.Hz).DefaultIfEmpty(0).Max(),
                Startup = new OpTicX.Engine.Tools.WindowsStartupItems(),
            };
            var sys = SystemInfo.Detect();
            var notesDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(catalogDir.TrimEnd('\\', '/'))), "catalog-notes");
            CliContext ctx = null;
            ctx = new CliContext
            {
                Catalog = CatalogLoader.LoadFromDirectory(catalogDir),
                System = sys,
                Engine = new TweakEngine(BackupStore.CreateDefault(), factory.Create, t => Compatibility.IsCompatible(t, sys)
                    // Never turn CPU idle states off on a PC that already runs hot; what is already on can still be seen and undone.
                    && (t.Id != "cpu-idle-off" || !PowerLimits.CpuHot(ctx.Analysis, sys.IsLaptop) || ctx.Engine.HasOriginals(t)), log),
                CreateRestorePoint = RestorePoint.TryCreate,
                ProfileFile = Path.Combine(dir, "profile.txt"),
                TunedFile = Path.Combine(dir, "tuned-power.txt"),
                NvidiaProfile = new global::OpTicX.Engine.Hardware.NvidiaProfileStore(nvidia, Path.Combine(dir, "nvidia-profile.txt"), SecureDataDirectory.Ensure),
                Radeon = new global::OpTicX.Engine.Hardware.RadeonStore(new RadeonDriver(), Path.Combine(dir, "radeon.txt"), SecureDataDirectory.Ensure),
                GpuPower = new global::OpTicX.Engine.Hardware.GpuTuningStore(() => global::OpTicX.Engine.SystemAccess.GpuPower.Detect(), Path.Combine(dir, "gpu-power.txt"), SecureDataDirectory.Ensure),
                Defender = new global::OpTicX.Engine.Hardware.DefenderTuningStore(() => new global::OpTicX.Engine.Hardware.WindowsDefender(commands), Path.Combine(dir, "defender-tune.txt"), SecureDataDirectory.Ensure),
                SessionFile = DefaultSessionFile,
                BootGuardFile = DefaultBootGuardFile,
                DesktopDir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                NotesText = InstallNotesText.Load(Path.Combine(notesDir, "install-notes.yml")),
                Log = log,
                PowerSettings = new PowrProfReader(),
                PowerNotes = PowerNotes.Load(Path.Combine(notesDir, "power-notes.yml")),
                Registry = registry,
                Commands = commands,
                EnsureDataDir = SecureDataDirectory.Ensure,
                Installer = Installer.CreateDefault(),
                Activity = new ActivityLog(Path.Combine(dir, "activity.txt"), SecureDataDirectory.Ensure),
                Wallpaper = OpTicX.Engine.Wallpaper.WallpaperStore.CreateDefault(log),
                WallpaperSource = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wallpaper"),
                WelcomeFile = DefaultWelcomeFile,
                ProfileSeenFile = Path.Combine(dir, "profile-seen.txt"),
                ReapplyFile = DefaultReapplyFile,
                Analyses = new OpTicX.Engine.Analysis.AnalysisStore(Path.Combine(dir, "analysis.json"), SecureDataDirectory.Ensure),
            }.WithDrivers(registry, notesDir).WithOverclock(notesDir).WithTools(notesDir);
            ctx.Engine.Tweaks = ctx.Catalog.Tweaks;
            ctx.Engine.Kept = ctx.NvidiaProfile.Kept = ctx.Radeon.Kept = new KeptValues(new BackupStore(Path.Combine(dir, "kept-machine.json"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "kept-user.json"), SecureDataDirectory.Ensure), registry, log);
            ctx.Engine.ProfileValue = ctx.NvidiaProfile.Wanted;
            ctx.UseAnalysis(ctx.Analyses.Load(() => OpTicX.Engine.Analysis.PcAnalysis.HardwareId(ctx.Hardware.Read()), DateTime.UtcNow));
            return ctx;
        }

        // Drivers screen pieces. Own runner: exporting a big GPU package can take far longer than the shared 120 s default.
        public CliContext WithDrivers(IRegistry reg, string notesDir)
        {
            DriverStore = new DriverStoreReader(reg);
            DriverNotes = DriverNotes.Load(Path.Combine(notesDir, "driver-notes.yml"));
            DriverCleaner = new DriverCleaner(new ProcessRunner(900000), DriverCleaner.DefaultBackupRoot, CreateRestorePoint, Log);
            return this;
        }

        // Services, Programs, Cleanup, Repairs, Diagnostics and Log pages. Repairs and installs can take long: their own runner.
        public CliContext WithTools(string notesDir)
        {
            var slow = new ProcessRunner(3600000);
            Services = new OpTicX.Engine.Tools.WindowsServices(Registry);
            Startup = new OpTicX.Engine.Tools.WindowsStartupItems();
            CleanAreas = OpTicX.Engine.Tools.Cleaner.DefaultAreas(slow, Registry);
            Repairs = OpTicX.Engine.Tools.Repairs.All(Commands, slow, Registry, RevertCoreIsolation, RevertDefender);
            WindowsSize = new OpTicX.Engine.Tools.WindowsSize(slow);
            Programs = OpTicX.Engine.Tools.ProgramList.Load(Path.Combine(notesDir, "programs.yml"));
            Winget = new OpTicX.Engine.Tools.Winget(slow, OpTicX.Engine.Tools.Winget.FindExe(Registry, File.Exists)) { Offline = new OpTicX.Engine.Install.OfflinePrograms(slow, OpTicX.Engine.Install.OfflinePrograms.DefaultDir, global::System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es") };
            Disks = OpTicX.Engine.Tools.Disks.Read;
            OptimizeDisk = l => OpTicX.Engine.Tools.Disks.Optimize(slow, l);
            TestDisk = f => OpTicX.Engine.Tools.Disks.Speed(f);
            Uninstaller = new OpTicX.Engine.Tools.Uninstaller(Registry, Commands, slow, new OpTicX.Engine.Tools.WindowsAppFiles(), OpTicX.Engine.Tools.AppRoots.FromWindows(), OpTicX.Engine.Tools.Uninstaller.DefaultBackupRoot);
            Diagnostics = new OpTicX.Engine.Tools.WindowsDiagnostics();
            InterruptUse = OpTicX.Engine.Tools.Interrupts.FromWindows;
            Cores = CpuTopology.Read;
            if (Environment.Is64BitProcess && global::System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == global::System.Runtime.InteropServices.Architecture.X64)
                UsbRates = new OpTicX.Engine.Tools.UsbRates(Registry, Commands, new UsbPorts(Registry), Path.Combine(Environment.SystemDirectory, "drivers", "hidusbf.sys"),
                    Path.Combine(DataDir, "usb-driver"), UsbPorts.Inspect, () => UsbPorts.IntegrityOn(Registry), SecureDataDirectory.Ensure)
                    { Fetch = () => OpTicX.Engine.Update.GitHubUpdateSource.Get(OpTicX.Engine.Tools.UsbRates.DriverZip, "application/octet-stream", 16 << 20) };
            if (Engine != null) Engine.BeforeUndo = t => { if (t.Id == "vbs-hvci-off" && UsbRates?.BlocksIntegrity() == true) throw new InvalidOperationException(OpTicX.Engine.Tools.UsbRates.IntegrityNeeded); };
            Frames = OpTicX.Engine.Tools.FrameMeter.FromWindows(Path.Combine(DataDir, "fps.txt"), SecureDataDirectory.Ensure);
            Latency = OpTicX.Engine.Tools.DriverLatency.FromWindows();
            ObsLogDir = OpTicX.Engine.Tools.ObsLogs.DefaultDir;
            ObsExe = OpTicX.Engine.Tools.ObsAdmin.FindExe(Registry, File.Exists);
            ObsRunning = () => Running("obs64");
            ObsSettings = new OpTicX.Engine.Tools.ObsSettings(OpTicX.Engine.Tools.ObsSettings.DefaultRoot, ObsRunning);
            Live = new OpTicX.Engine.Tools.LiveSession(this, Path.Combine(DataDir, "live-session.txt"));
            LogFile = DefaultLogFile;
            ServicePresetFile = Path.Combine(DataDir, "services-preset.txt");
            return this;
        }

        static bool Running(string name)
        {
            var found = global::System.Diagnostics.Process.GetProcessesByName(name);
            foreach (var p in found) p.Dispose();
            return found.Length > 0;
        }

        // Memory integrity goes back only if OpTicX was the one that turned it off.
        // Its services come back too, not only its settings.
        string RevertDefender()
        {
            foreach (var t in Catalog?.Tweaks.Where(x => x.Id == "defender-remove" || x.Id == "defender-realtime-off") ?? new TweakDefinition[0])
                if (Engine.HasOriginals(t)) Engine.Revert(t);
            return null;
        }

        string RevertCoreIsolation()
        {
            var t = Catalog?.Tweaks.FirstOrDefault(x => x.Id == "vbs-hvci-off");
            if (t != null && Engine.HasOriginals(t)) Engine.Revert(t);
            return null;
        }

        public static string FanFile => Path.Combine(DataDir, "gpu-fan.txt");

        // Overclock screen pieces. Needs Log already set.
        public CliContext WithOverclock(string notesDir)
        {
            Hardware = new WmiHardwareSource();
            Displays = new WindowsDisplayModes();
            Gpus = () => global::OpTicX.Engine.Hardware.GpuCards.Read(Registry ?? new WindowsRegistry());
            OverclockContent = OverclockContent.Load(Path.Combine(notesDir, "overclock.yml"));
            Firmware = new global::OpTicX.Engine.Hardware.WindowsFirmwareSource(Registry ?? new WindowsRegistry());
            BiosContent = global::OpTicX.Engine.Hardware.BiosContent.Load(Path.Combine(notesDir, "bios.yml"));
            Macm = new MacmClient(() => MappedMacmView.TryOpen(), Log);
            GpuStepper = new GpuStepper(Macm, new EventLogStability(Log), Path.Combine(DataDir, "overclock-state.yml"), Log, () => DateTime.UtcNow) { Thermal = () => Analysis?.Gpu ?? OpTicX.Engine.Analysis.ThermalState.NoData };
            GpuPresets = new GpuPresets(Path.Combine(DataDir, "gpu-presets.yml"), Log, SecureDataDirectory.Ensure);
            GpuFan = new GpuFanCurve(Macm, i => AfterburnerMonitoring.Gpu(AfterburnerMonitoring.TryRead(), i, AfterburnerMonitoring.GpuTemperature), FanFile, Log, SecureDataDirectory.Ensure);
            GpuLocks = new GpuLocks(new NvidiaClocks(), Path.Combine(DataDir, "gpu-locks.txt"), () => DateTime.UtcNow - TimeSpan.FromMilliseconds(TickCount64()), Log, SecureDataDirectory.Ensure);
            DriverCurve = new NvidiaCurve();
            var brake = new NvidiaBrake(); WindowsSensors own = null; // its own reader, gone as soon as the game is
            Brake = new BrakeWatch(PlayState.FullScreen, PlayState.OnBattery, brake.Read, () => (own ?? (own = new WindowsSensors())).Read(), null, () => { brake.Rest(); own?.Dispose(); own = null; });
            BrakeFile = Path.Combine(DataDir, "gpu-brake.txt");
            RamTargetFile = Path.Combine(DataDir, "ram-target.txt");
            return this;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetTickCount64")] static extern ulong TickCount64();
    }

    public static class Cli
    {
        const string Usage = "Usage: --install | --begin | --prepare --profile <p> | --apply-group <group> --profile <p> | --finish [--lang es|en] | --detect | --revert-all | --macm-probe [--write] | --want-wallpaper | --boot-guard | --self-update <staging> --wait <pid> [--dir <folder>] | --fan-guard <pid>   [--catalog <dir>]" + "\r\n"
            + "Exit codes: 0 ok, 1 some tweaks failed, 2 usage error, 3 invalid catalog or unexpected error";

        // Pure argument check (no catalog, no WMI): true when the command line is well formed.
        public static bool ValidateArgs(string[] args)
        {
            var c = Array.IndexOf(args, "--catalog");
            if (c >= 0 && (c + 1 >= args.Length || args[c + 1].StartsWith("--"))) return false;
            var a = Strip(args);
            if (a.Count == 0) return false;
            var profile = Value(a, "--profile");
            var profileOk = profile != null && CatalogValidator.KnownProfiles.Contains(profile);
            switch (a[0])
            {
                case "--prepare": return profileOk;
                case "--apply-group": return profileOk && Value(a, "--apply-group") != null;
                case "--install":
                case "--finish": return a.Count == 1 || (a.Count == 3 && a[1] == "--lang" && (a[2] == "es" || a[2] == "en"));
                case "--begin":
                case "--want-wallpaper": return a.Count == 1;
                case "--detect":
                case "--revert-all": return true;
                case "--boot-guard": return a.Count == 1;
                case "--self-update": // --self-update <staging> --wait <pid> [--dir <installDir>]
                    return (a.Count == 4 || (a.Count == 6 && a[4] == "--dir" && !a[5].StartsWith("--")))
                        && !a[1].StartsWith("--") && a[2] == "--wait" && int.TryParse(a[3], out _);
                case "--auto-update": return a.Count == 1;
                case "--fan-guard": return a.Count == 2 && int.TryParse(a[1], out _);
                case "--macm-probe": return a.Count == 1 || (a.Count == 2 && a[1] == "--write");
                default: return false;
            }
        }

        public static int Run(string[] args, CliContext ctx, TextWriter output)
        {
            if (!ValidateArgs(args)) return Fail(output);
            var a = Strip(args);
            // Before the catalog check: the probe needs neither catalog nor session.
            if (a[0] == "--macm-probe")
                return MacmProbe(new MacmClient(() => MappedMacmView.TryOpen(), ctx?.Log ?? new FileLog(CliContext.DefaultLogFile, SecureDataDirectory.Ensure).Write),
                    a.Contains("--write"), output);
            if (a[0] == "--fan-guard")
            {
                try { using (var app = global::System.Diagnostics.Process.GetProcessById(int.Parse(a[1]))) app.WaitForExit(); }
                catch (ArgumentException) { } // already gone
                GiveFanBack(new MacmClient(() => MappedMacmView.TryOpen(), null), CliContext.FanFile, new FileLog(CliContext.DefaultLogFile, SecureDataDirectory.Ensure).Write);
                return 0;
            }
            // Also before the catalog check: the guard must always run and does not depend on it.
            if (a[0] == "--boot-guard") return BootGuardRun(ctx, output);
            // Runs from a temp copy with no catalog next to it.
            if (a[0] == "--self-update")
            {
                var log = new FileLog(CliContext.DefaultLogFile, SecureDataDirectory.Ensure).Write;
                var installDir = a.Count == 6 ? a[5] : null; // where the app runs from; null = Program Files
                // Someone may sign in while an update is under way, and that starts the task that finishes a cut one: only one at a time.
                try
                {
                    using (new FileStream(Path.Combine(OpTicX.Engine.Update.UpdateInstaller.DefaultUpdatesRoot, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose))
                        return OpTicX.Engine.Update.SelfUpdate.CreateDefault(int.Parse(a[3]), log, installDir).Run(a[1]);
                }
                catch (IOException e) { log("self-update | another one is at work | " + e.Message); return 2; }
            }
            // Started by the daily task, as SYSTEM. No catalog needed.
            if (a[0] == "--auto-update")
            {
                var log = new FileLog(CliContext.DefaultLogFile, SecureDataDirectory.Ensure).Write;
                var c = CliContext.ForAutoUpdate();
                var keys = OpTicX.Engine.Update.UpdateSignature.EmbeddedPublicKeys();
                var src = new OpTicX.Engine.Update.GitHubUpdateSource();
                return OpTicX.Engine.Update.AutoUpdate.Run(
                    () => new OpTicX.Engine.Update.UpdateChecker(src, typeof(OpTicX.Engine.Update.UpdateChecker).Assembly.GetName().Version, keys,
                        since => ProfileReapply.IsDue(c.ProfileFile, c.ReapplyFile, since)).Check(),
                    () => { var open = global::System.Diagnostics.Process.GetProcessesByName("OpTicXoptimizer"); foreach (var x in open) x.Dispose(); return open.Length > 0; },
                    u => new OpTicX.Engine.Update.UpdateInstaller(src, OpTicX.Engine.Update.UpdateInstaller.DefaultUpdatesRoot, keys, SecureDataDirectory.Ensure).Stage(u),
                    staging =>
                    {
                        var used = File.Exists(c.ProfileFile) ? File.ReadAllText(c.ProfileFile).Trim() : "";
                        return CatalogValidator.KnownProfiles.Contains(used)
                            && ProfileSeen.Added(c.ProfileSeenFile, CatalogLoader.LoadFromDirectory(Path.Combine(staging, "catalog")), used)?.Count > 0;
                    },
                    staging =>
                    {
                        var runnerExe = OpTicX.Engine.Update.UpdateInstaller.PrepareRunner(staging);
                        var here = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "."); // a final \ would swallow the closing quote
                        global::System.Diagnostics.Process.Start(new global::System.Diagnostics.ProcessStartInfo(runnerExe,
                            "--self-update \"" + staging + "\" --wait " + OpTicX.Engine.Update.SelfUpdate.AfterCut + " --dir \"" + here + "\"")
                            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(runnerExe) })?.Dispose();
                    }, log);
            }
            var profile = Value(a, "--profile");

            var errors = ctx.Catalog == null || ctx.Catalog.Tweaks.Count == 0
                ? new[] { "catalog is empty or missing" }
                : CatalogValidator.Validate(ctx.Catalog).ToArray();
            if (errors.Length > 0)
            {
                foreach (var e in errors) Report(ctx, output, "ERROR: " + e);
                return 3;
            }

            switch (a[0])
            {
                case "--install":
                    try { ctx.Installer.Install(AppDomain.CurrentDomain.BaseDirectory); }
                    catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
                    // Installed → it keeps itself up to date on its own, even if never opened. Best effort: this must not fail the install.
                    try { OpTicX.Engine.Install.StartupTask.EnsureAutoUpdate(Path.Combine(ctx.Installer.TargetDir, "OpTicX.Cli.exe")); }
                    catch (Exception e) { Report(ctx, output, "warning: auto-update task not set: " + e.Message); }
                    return 0;
                case "--begin":
                    try { if (File.Exists(ctx.SessionFile)) File.Delete(ctx.SessionFile); }
                    catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
                    return 0;
                case "--finish":
                    {
                        var finishRc = Finish(ctx, output, Value(a, "--lang"));
                        string target = null;
                        try { if (File.Exists(ctx.ProfileFile)) target = File.ReadAllText(ctx.ProfileFile).Trim(); } catch { }
                        ctx.Activity?.Append(ActivityKind.PlaybookInstall, string.IsNullOrEmpty(target) ? "?" : target, finishRc == 0);
                        return finishRc;
                    }
                case "--want-wallpaper":
                    // The playbook's wallpaper box: recorded in the session that --finish reads (after the profile line).
                    // No session (Hardcore left unconfirmed, a failed prepare): an empty profile line still records the choice
                    // and keeps every --apply-group skipped.
                    try
                    {
                        if (File.Exists(ctx.SessionFile)) File.AppendAllText(ctx.SessionFile, Environment.NewLine + WallpaperSessionLine);
                        else
                        {
                            (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.SessionFile));
                            File.WriteAllText(ctx.SessionFile, Environment.NewLine + WallpaperSessionLine);
                        }
                    }
                    catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
                    return 0;
                case "--prepare":
                    // First, so a failing prepare never leaves an earlier profile's session behind.
                    try { if (File.Exists(ctx.SessionFile)) File.Delete(ctx.SessionFile); }
                    catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
                    ctx.CreateRestorePoint("OpTicXoptimizer", m => ctx.Log?.Invoke(m));
                    try
                    {
                        (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.ProfileFile));
                        SafeFile.WriteText(ctx.ProfileFile, profile);
                        (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.SessionFile));
                        SafeFile.WriteText(ctx.SessionFile, profile);
                    }
                    catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
                    return 0;
                case "--apply-group":
                    var group = Value(a, "--apply-group");
                    if (SkipsUnprepared(args, ctx.SessionFile, output, ctx.Log)) return 0;
                    if (!ctx.Catalog.Tweaks.Any(t => t.Group == group))
                    {
                        Report(ctx, output, "ERROR: unknown group " + group);
                        return 2;
                    }
                    return ForEach(ctx, output, t => t.Group == group && t.Profiles != null && t.Profiles.Contains(profile),
                        t => { if (PowerSchemeChange.LeavesUsersPlan(t, ctx.Commands)) output.WriteLine("skip | " + t.Id + " | OpTicX Equilibrio is in use"); else if (!ctx.Engine.Apply(t)) output.WriteLine("skip | " + t.Id + " | not compatible" + TamperNote(ctx, t)); });
                case "--revert-all":
                    var revertRc = 0;
                    // USB rates first: Memory Integrity, which may come back below, refuses their driver.
                    ctx.UsbRates?.UndoAll(ctx.Engine, (key, e) => { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); });
                    // Power screen values first, so they go back into the plan that was active when they were
                    // saved, before opticx-power-plan switches the active plan back.
                    foreach (var key in PowerBackupKeys.Saved(ctx.Engine))
                    {
                        try
                        {
                            var change = PowerBackupKeys.ChangeFor(key, ctx.Commands, ctx.Registry);
                            if (change != null) ctx.Engine.RevertValue(change, "revert-all");
                        }
                        catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); }
                    }
                    // The NVIDIA profile went over the options below: off first. A second look after them catches what one of them put back.
                    void NvidiaProfile(bool last)
                    {
                        if (ctx.NvidiaProfile == null) return;
                        try { ctx.NvidiaProfile.Undo(); if (last) ctx.NvidiaProfile.Forget(); }
                        catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR nvidia-profile: " + e.Message); }
                    }
                    NvidiaProfile(false);
                    // Only functions with a saved original: never touches what OpTicX did not change.
                    revertRc = Math.Max(revertRc, ForEach(ctx, output, t => true, t => { if (ctx.Engine.HasOriginals(t)) ctx.Engine.RevertSaved(t); }));
                    NvidiaProfile(true);
                    try { ctx.Radeon?.Undo(); ctx.Radeon?.Forget(); } catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR radeon: " + e.Message); }
                    try { ctx.GpuPower?.Undo(); } catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR gpu-power: " + e.Message); }
                    try { if (ctx.Defender?.HasChanges == true) ctx.Defender.Undo(); } catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR defender-optimize: " + e.Message); }
                    if (ctx.Registry != null) global::OpTicX.Engine.Hardware.VCache.RevertAll(ctx.Engine, ctx.Registry, (what, e) => { revertRc = 1; Report(ctx, output, "ERROR " + what + ": " + e.Message); });
                    foreach (var key in ctx.Engine.SavedKeys(Scope.User, OpTicX.Engine.Tools.GameGpu.KeyPrefix))
                        try { var g = OpTicX.Engine.Tools.GameGpu.FromKey(key, ctx.Registry); if (g != null) ctx.Engine.RevertValue(g, "revert-all"); }
                        catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); }
                    // Shares UserGpuPreferences with GameGpu; GameLatency.FromKey picks up its own value names and skips the rest.
                    foreach (var key in ctx.Engine.SavedKeys(Scope.User, OpTicX.Engine.Tools.GameLatency.KeyPrefix))
                        try { var g = OpTicX.Engine.Tools.GameLatency.FromKey(key, ctx.Registry); if (g != null) ctx.Engine.RevertValue(g, "revert-all"); }
                        catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); }
                    foreach (var key in ctx.Engine.SavedKeys(Scope.User, OpTicX.Engine.Tools.ObsAdmin.KeyPrefix))
                        try { var o = OpTicX.Engine.Tools.ObsAdmin.FromKey(key, ctx.Registry); if (o != null) ctx.Engine.RevertValue(o, "revert-all"); }
                        catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); }
                    foreach (var key in OpTicX.Engine.Tools.Interrupts.SavedKeys(ctx.Engine))
                        try { OpTicX.Engine.Tools.Interrupts.Undo(ctx.Engine, key, ctx.Registry); }
                        catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); }
                    ctx.ObsSettings?.RevertAll(ctx.Engine, (key, e) => { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); });
                    try { ctx.Live?.Forget(); } catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR live: " + e.Message); }
                    // What is left was changed from the Services page and has no catalog entry.
                    foreach (var key in ctx.Engine.SavedKeys(Scope.Machine, "service:"))
                        try { OpTicX.Engine.Tools.ServiceSwitch.Undo(ctx.Engine, ctx.Registry, ctx.Commands, key.Substring(8)); }
                        catch (Exception e) { revertRc = 1; Report(ctx, output, "ERROR " + key + ": " + e.Message); }
                    if (ctx.Wallpaper != null && ctx.Wallpaper.RestoreIfOurs() == OpTicX.Engine.Wallpaper.RestoreResult.Failed)
                    {
                        revertRc = Math.Max(revertRc, 1);
                        Report(ctx, output, "ERROR wallpaper: previous wallpaper could not be restored");
                    }
                    ctx.Engine.Kept?.Forget(); // also what could not be undone: nothing comes back by itself
                    ctx.Activity?.Append(ActivityKind.RevertAll, "all", revertRc == 0);
                    return revertRc;
                default: // --detect
                    var rc = 0;
                    foreach (var t in Toggles(ctx).OrderBy(t => t.Id, StringComparer.Ordinal))
                    {
                        try { output.WriteLine(t.Id + "	" + ctx.Engine.Detect(t)); }
                        catch (Exception e)
                        {
                            rc = 1;
                            output.WriteLine(t.Id + "	ERROR: " + e.Message);
                            try { ctx.Log?.Invoke("error | " + t.Id + " | " + e.Message); } catch { }
                        }
                    }
                    return rc;
            }
        }

        // Session first (as --begin), then the notes on the desktop and the RunOnce entry that opens them at next logon.
        public const string WallpaperSessionLine = "wallpaper";

        static int Finish(CliContext ctx, TextWriter output, string lang)
        {
            var wantWallpaper = false;
            try
            {
                if (File.Exists(ctx.SessionFile))
                {
                    wantWallpaper = File.ReadAllLines(ctx.SessionFile).Skip(1).Any(l => l.Trim() == WallpaperSessionLine);
                    File.Delete(ctx.SessionFile);
                }
            }
            catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
            // Last step of a finished install: a failure here is reported in the notes, never fatal.
            string wallpaper = "declined";
            if (wantWallpaper)
            {
                var r = ctx.Wallpaper == null ? OpTicX.Engine.Wallpaper.WallpaperResult.Failed : ctx.Wallpaper.Apply(ctx.WallpaperSource);
                wallpaper = r.ToString().ToLowerInvariant();
            }
            try
            {
                lang = lang ?? (System.Threading.Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "es" ? "es" : "en");
                var profile = File.Exists(ctx.ProfileFile) ? File.ReadAllText(ctx.ProfileFile).Trim() : null;
                var boot = BootGuardResult.Load(ctx.BootGuardFile);
                var summary = new InstallSummary();
                var text = InstallNotes.Render(ctx.Catalog, ctx.Engine, ctx.System, profile, lang, boot, DateTime.Now, ctx.NotesText, wallpaper, summary);
                WriteWelcome(ctx, profile, summary, boot, wallpaper);
                var path = InstallNotes.Write(ctx.DesktopDir, lang, text, ctx.NotesText);
                ctx.Registry.SetValue(@"HKCU\Software\Microsoft\Windows\CurrentVersion\RunOnce", "OpTicXNotes", "notepad.exe \"" + path + "\"", Microsoft.Win32.RegistryValueKind.String);
                if (ctx.BootGuardFile != null && File.Exists(ctx.BootGuardFile)) File.Delete(ctx.BootGuardFile);
                // This install already carries every fix: no important-update re-apply on the next app start.
                try { if (ctx.ReapplyFile != null) ProfileReapply.MarkDone(ctx.ReapplyFile, typeof(ProfileReapply).Assembly.GetName().Version, ctx.EnsureDataDir); }
                catch (Exception e) { ctx.Log?.Invoke("error | reapply marker | " + e.Message); }
            }
            catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
            return 0;
        }

        // key=value lines for the app's first-open welcome panel; best effort, the notes are the record.
        static void WriteWelcome(CliContext ctx, string profile, InstallSummary s, BootGuardResult boot, string wallpaper)
        {
            if (ctx.WelcomeFile == null) return;
            try
            {
                var bootText = boot == null ? "none" : boot.Menu == BootOutcome.Failed || boot.Recovery == BootOutcome.Failed ? "failed" : "ok";
                Directory.CreateDirectory(Path.GetDirectoryName(ctx.WelcomeFile));
                File.WriteAllLines(ctx.WelcomeFile, new[]
                {
                    "profile=" + (profile ?? ""), "applied=" + s.Applied, "notapplied=" + s.NotApplied, "skipped=" + s.Skipped, "errors=" + s.Errors,
                    "boot=" + bootText, "wallpaper=" + wallpaper,
                });
            }
            catch (Exception e) { ctx.Log?.Invoke("welcome | " + e.Message); }
        }

        // The app is gone. Closed as usual the fan is already automatic and nothing is written; an app that opens again takes it back by itself.
        public static void GiveFanBack(MacmClient macm, string fanFile, Action<string> log) => new GpuFanCurve(macm, _ => null, fanFile, log, null).Pause();

        static int BootGuardRun(CliContext ctx, TextWriter output)
        {
            var res = BootGuard.Run(ctx.Commands, ctx.Registry, ctx.Log);
            try
            {
                (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.BootGuardFile));
                res.Save(ctx.BootGuardFile);
            }
            catch (Exception e) { Report(ctx, output, "ERROR: " + e.Message); return 1; }
            return res.Menu == BootOutcome.Failed || res.Recovery == BootOutcome.Failed ? 1 : 0;
        }

        // True for a well-formed --macm-probe: the CLI can run it before building its context (no catalog, no WMI).
        public static bool IsMacmProbe(string[] args) => ValidateArgs(args) && Strip(args)[0] == "--macm-probe";

        const int ProbeStep = 15000; // +15 MHz, in kHz

        // Checkpoint probe: 0 ok, 2 Afterburner closed or incompatible, 3 write or restore failed.
        public static int MacmProbe(MacmClient client, bool write, TextWriter output)
        {
            MacmSnapshot snap;
            try { snap = client.Read(); }
            catch (Exception e) { output.WriteLine("ERROR: " + e.Message); return 2; }
            PrintProbe(snap, output);
            if (snap.State != MacmState.Ready) return 2;
            if (!write) return 0;

            var cb = snap.Gpus[0].CoreBoost;
            if (!cb.Available || cb.Value + ProbeStep > cb.Max)
            {
                output.WriteLine("write test skipped: GPU 0 CoreBoost not available or +15000 does not fit");
                return 3;
            }
            var original = cb.Value;
            var rc = 0;
            try
            {
                var r = client.Apply(0, new System.Collections.Generic.Dictionary<string, int> { { "CoreBoost", original + ProbeStep } }, TimeSpan.FromSeconds(5));
                output.WriteLine("apply " + (original + ProbeStep) + ": " + r);
                if (r != MacmApplyResult.Applied) return 3; // not applied: on Timeout the client wrote the old values back
                var after = client.Read();
                PrintProbe(after, output);
                if (after.State != MacmState.Ready || after.Gpus[0].CoreBoost.Value != original + ProbeStep) rc = 3;
            }
            catch (Exception e) { output.WriteLine("ERROR: " + e.Message); rc = 3; }
            try
            {
                var r = client.Apply(0, new System.Collections.Generic.Dictionary<string, int> { { "CoreBoost", original } }, TimeSpan.FromSeconds(5));
                output.WriteLine("restore " + original + ": " + r);
                if (r != MacmApplyResult.Applied) rc = 3;
                PrintProbe(client.Read(), output);
            }
            catch (Exception e) { output.WriteLine("ERROR: " + e.Message); rc = 3; }
            return rc;
        }

        static void PrintProbe(MacmSnapshot s, TextWriter o)
        {
            o.WriteLine("state " + s.State + " version 0x" + s.Version.ToString("X") + (s.Reason != null ? " (" + s.Reason + ")" : ""));
            foreach (var g in s.Gpus)
            {
                o.WriteLine("gpu " + g.Index + " " + g.GpuId + " flags 0x" + g.Flags.ToString("X"));
                foreach (var c in g.Controls)
                    o.WriteLine("  " + c.Id + " value " + c.Value + " min " + c.Min + " max " + c.Max + " def " + c.Default + " available " + c.Available);
            }
        }

        // True (skip line printed and logged) for a well-formed --apply-group whose profile the session file does not hold.
        // Needs no catalog or WMI, so the CLI can call it before building its context.
        public static bool SkipsUnprepared(string[] args, string sessionFile, TextWriter output, Action<string> log)
        {
            if (!ValidateArgs(args)) return false;
            var a = Strip(args);
            if (a[0] != "--apply-group") return false;
            var profile = Value(a, "--profile");
            string session = null;
            try { if (File.Exists(sessionFile)) session = File.ReadAllLines(sessionFile).FirstOrDefault()?.Trim(); } catch { }
            if (session == profile) return false;
            var line = "skip | group " + Value(a, "--apply-group") + " | profile " + profile + " not prepared";
            output.WriteLine(line);
            try { log?.Invoke(line); } catch { }
            return true;
        }

        static string TamperNote(CliContext ctx, TweakDefinition t) =>
            t.Conditions != null && t.Conditions.Contains("tamper-off") && ctx.System != null && ctx.System.TamperProtectionOn ? " (tamper protection on)" : "";

        static void Report(CliContext ctx, TextWriter output, string line)
        {
            output.WriteLine(line);
            try { ctx.Log?.Invoke(line); } catch { }
        }

        static System.Collections.Generic.IEnumerable<TweakDefinition> Toggles(CliContext ctx) =>
            ctx.Catalog.Tweaks.Where(t => t.Type == "toggle");

        static int ForEach(CliContext ctx, TextWriter output, Func<TweakDefinition, bool> filter, Action<TweakDefinition> act)
        {
            var rc = 0;
            foreach (var t in Toggles(ctx).Where(filter))
            {
                try { act(t); }
                catch (Exception e)
                {
                    rc = 1;
                    output.WriteLine("ERROR " + t.Id + ": " + e.Message);
                    try { ctx.Log?.Invoke("error | " + t.Id + " | " + e.Message); } catch { }
                }
            }
            return rc;
        }

        // Removes "--catalog <dir>" wherever it appears.
        static System.Collections.Generic.List<string> Strip(string[] args)
        {
            var r = new System.Collections.Generic.List<string>();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--catalog") { i++; continue; }
                r.Add(args[i]);
            }
            return r;
        }

        static string Value(System.Collections.Generic.List<string> a, string name)
        {
            var i = a.IndexOf(name);
            return i >= 0 && i + 1 < a.Count && !a[i + 1].StartsWith("--") ? a[i + 1] : null;
        }

        static int Fail(TextWriter output) { output.WriteLine(Usage); return 2; }
    }
}
