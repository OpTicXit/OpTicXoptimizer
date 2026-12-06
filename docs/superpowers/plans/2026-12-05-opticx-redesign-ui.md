# OpTicX redesign — visual system and the 8 screens (plan 9) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Re-skin the OpTicX WPF app with the author's palette and a reusable component set, and rebuild each of the 8 screens around its purpose. Live readings and recent activity are real. Missing tools are shown as "Pendiente".

**Architecture:**
- The theme is split into colours, control templates and components under `src/OpTicX.App/Theme/`.
- Small reusable controls live in `src/OpTicX.App/Controls/`.
- Each view is rewritten on its existing ViewModel, and new ViewModel members carry only real data.
- Two small engine additions: `LiveReadings` (read-only performance counters, sampled only while a screen is visible) and `ActivityLog` (append-only `activity.txt`, written by the app and the CLI).

**Tech Stack:** C# net48, WPF MVVM, xUnit, existing `OpTicX.Engine`. No new NuGet packages.

**Spec:** `docs/specs/2026-12-05-opticx-redesign-design.md`. Plan 9 covers spec §1–3, §7, the live-readings, activity, revert-all and gauge rulings, and §8 for these parts. Brand (§4) is plan 10; wallpaper and welcome (§5, §6) are plan 11.

## Global Constraints
- Palette, verbatim:
  - backgrounds `#080D1B` main, `#0D1630` secondary, `#111B32` cards, `#172442` elevated;
  - accents `#168BFF` blue, `#08C9F5` cyan, `#7655F7` violet;
  - states `#16D995` success, `#FFC857` warning, `#FF5575` error;
  - text `#F4F7FF` primary, `#9EABC7` secondary.
- Brand gradient: cyan → blue → violet, diagonal. Used only on the primary button, ring gauge, active-nav bar and logo; never on large backgrounds.
- Cards: `#111B32` at 85–90 % opacity, a 1 px border of `#168BFF` at 25 %, a 1 px lighter top highlight and a `#172442`→`#111B32` vertical gradient. No live blur. `DropShadowEffect` only on dialogs, menus and toasts.
- Type and spacing:
  - Segoe UI: page titles 24 semibold, card titles 16 semibold, body 13–14, secondary 12;
  - icons from Segoe MDL2 Assets;
  - spacing in multiples of 4; corner radius 12 on cards, 8 on controls.
- Animations:
  - page change: fade plus a small slide, about 150 ms;
  - hover and press: about 100 ms;
  - gauges and bars animate only when their value changes;
  - **nothing loops**;
  - no animation when `SystemParameters.ClientAreaAnimation` is false.
- Window: initial size 1280×760, minimum 1024×640. The sidebar collapses to icons below 1200 px of width.
- Name **OpTicX**. Every new string goes in both `Strings.es.xaml` and `Strings.en.xaml`, written by the project. Page titles and descriptions are the author's (es) as written in this plan.
- Never show a number that is not measured. Missing tools use the "Pendiente" card: no command, and `AutomationProperties.Name` says it is pending.
- Keep every existing `AutomationProperties` name, keyboard focus and confirmation. Status and risk use text as well as colour.
- The engine catalog, profiles and playbook logic are unchanged, except `ActivityLog` writes from the CLI (Task 4) and the new `LiveReadings` (Task 3).
- Tests never write the real registry, desktop or wallpaper, and never run bcdedit, reagentc or the playbook. The app is opened on the dev machine only to look, never to apply.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus
1. **The app opens with no profile, an empty catalog state or no activity file.** Each card shows an honest empty state; nothing throws. Tests are in Tasks 4 and 5.
2. **Performance counters are missing or throw on this PC** (GPU Engine is absent on many Windows 10 drivers; counters can be corrupted). The reading is null, the UI shows "Pendiente" or "—", and the sampler keeps running. Test in Task 3.
3. **Leaving a live screen or minimising stops sampling,** so there is no CPU cost on the 4 GB Athlon. Tests in Tasks 3 and 9.
4. **The search box with text that matches nothing, or matches across categories.** It opens Catalog with that filter and an empty-state message. Test in Task 2.
5. **Window at 1024×640 with 150 % scaling:** nothing is clipped and there is no horizontal scrollbar. Checked in Task 11's screenshot pass.

---

### Task 1: Theme and reusable controls

**Files:**
- Create: `src/OpTicX.App/Theme/Colors.xaml`, `src/OpTicX.App/Theme/Controls.xaml`, `src/OpTicX.App/Theme/Components.xaml`
- Modify: `src/OpTicX.App/Theme/Theme.xaml`, which becomes a dictionary that merges the three above and keeps every existing key name as an alias, so old views still load. Modify `src/OpTicX.App/App.xaml` if needed.
- Create: `src/OpTicX.App/Controls/RingGauge.cs`, `Sparkline.cs`, `StatusTag.cs`, `RiskBadge.cs`, `PendingCard.cs`, `ConfirmDialog.xaml(.cs)`, `ToastHost.cs`
- Modify: `src/OpTicX.App/App.xaml.cs`. The confirm `Func<string,bool>` and the uninstall prompts use `ConfirmDialog` instead of `MessageBox`, with the same results. The crash handler keeps `MessageBox`.
- Test: `tests/OpTicX.Engine.Tests/App/ThemeTests.cs`, `tests/OpTicX.Engine.Tests/App/ControlsTests.cs`

**Interfaces:**
- Produces:
  - brush keys `Bg.Main`, `Bg.Secondary`, `Bg.Card`, `Bg.Elevated`, `Accent.Blue`, `Accent.Cyan`, `Accent.Violet`, `State.Success`, `State.Warning`, `State.Error`, `Text.Primary`, `Text.Secondary`, `Brand.Gradient`;
  - style keys `Card`, `PrimaryButton`, `SecondaryButton`, `DangerButton`, `PageTitle`, `PageSubtitle`, `CardTitle`;
  - implicit styles for `Button`, `ToggleButton` (switch), `Slider`, `CheckBox`, `RadioButton`, `ComboBox`, `TextBox`, `ScrollBar` and `ToolTip`.
  - Old keys (`BackgroundBrush`, `CardBrush`, `AccentBrush`, `TextBrush`, `TextSecondaryBrush`, `WarnBrush`, `AccentButton`, `MenuRow`, `Pill`, `WarnPill`, …) stay as aliases.
- Produces controls in `OpTicX.App.Controls`:
  - `RingGauge : Control`, with dependency properties `double Value` (0..1, clamped), `string Label` and `string Caption`. It animates `Value` changes over 400 ms unless `Motion.Enabled` is false.
  - `Sparkline : FrameworkElement`, with `IReadOnlyList<double> Points` (each 0..1) and `Brush Stroke`. It draws a polyline, and nothing when `Points` is empty.
  - `StatusTag : Control`, with `RowStatus Status`. Its text comes from string keys `Status.Applied|NotApplied|Partial|RevertedByWindows|NotCompatible|Error`, and its colour is success, secondary, warning, warning, secondary at 60 % or error.
  - `RiskBadge : Control`, with `string Risk` ("low"|"medium"|"high"). Text keys `Risk.low|medium|high`; colours success, warning and error.
  - `PendingCard : Control`, with `string Title` and `string Icon`. It shows the `Common.Pending` tag and sets `AutomationProperties.Name` = Title + " — " + Pending.
  - `ConfirmDialog`: `static bool Ask(Window owner, string message, string yesText, string noText)` plus `static UninstallChoice AskUninstall(Window owner, string message)` with three buttons.
  - `ToastHost : ContentControl`, with `void Show(string text, ToastKind kind)` (`enum ToastKind { Info, Success, Warning, Error }`). It auto-hides after 4 s and there is one per window.
  - `static class Motion { public static bool Enabled => SystemParameters.ClientAreaAnimation; }`. Every animation checks it.

- [ ] **Step 1: Write failing tests.** Run them on an STA thread (helper `Sta.Run(Action)` in `ThemeTests.cs`, using `new Thread(..){ApartmentState=STA}`):

```csharp
[Fact] public void Palette_ExactColors() { Sta.Run(() => {
    var d = new ResourceDictionary { Source = new Uri("pack://application:,,,/OpTicX;component/Theme/Theme.xaml") };
    Assert.Equal("#FF080D1B", ((SolidColorBrush)d["Bg.Main"]).Color.ToString());
    // likewise Bg.Secondary #0D1630, Bg.Card #111B32, Bg.Elevated #172442, Accent.Blue #168BFF, Accent.Cyan #08C9F5,
    // Accent.Violet #7655F7, State.Success #16D995, State.Warning #FFC857, State.Error #FF5575, Text.Primary #F4F7FF, Text.Secondary #9EABC7
}); }
[Fact] public void Theme_KeepsOldKeys() // BackgroundBrush, CardBrush, AccentBrush, TextBrush, TextSecondaryBrush, WarnBrush, AccentButton, MenuRow, Pill, WarnPill all resolve
[Fact] public void RingGauge_ClampsValue() // Value = 1.7 -> 1.0, Value = -0.2 -> 0.0
[Fact] public void PendingCard_AutomationNameSaysPending() // Title "Limpieza" -> name contains "Limpieza" and the Common.Pending text
[Fact] public void StatusTag_EveryRowStatusHasTextKey() // every RowStatus value has Status.<name> in both Strings files
[Fact] public void RiskBadge_EveryRiskHasTextKey() // low/medium/high have Risk.<x> in both Strings files
```

Use the app assembly's real pack name; check `OpTicX.App.csproj` `AssemblyName`.

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter "FullyQualifiedName~ThemeTests|FullyQualifiedName~ControlsTests"`. Expected: FAIL (keys and controls missing).
- [ ] **Step 3: Implement** the dictionaries, the controls and their default templates in `Components.xaml`, and the `App.xaml.cs` confirm swap. Add string keys `Common.Pending` (es "Pendiente", en "Coming soon"), `Status.*`, `Risk.*` and `Dialog.Yes|No|Cancel` to both Strings files.
- [ ] **Step 4: Run** the filter above, then `dotnet test tests/OpTicX.Engine.Tests`. Expected: all pass (868 + new).
- [ ] **Step 5: Commit** `feat(ui): theme palette, control templates and reusable controls`.

### Task 2: Window shell, sidebar and top bar

**Files:**
- Modify: `src/OpTicX.App/MainWindow.xaml(.cs)`, `src/OpTicX.App/ViewModels/MainViewModel.cs`, `src/OpTicX.App/ViewModels/CatalogViewModel.cs` (filter enum only)
- Test: `tests/OpTicX.Engine.Tests/App/MainViewModelTests.cs` (extend)

**Interfaces:**
- Consumes: Task 1 keys and controls.
- Produces:
  - `public enum SystemState { Stable, Review, Error }`, in `MainViewModel.cs`.
  - New `MainViewModel` members:
    - `SystemState State { get; }`: Error if any catalog row is `Error`, else Review if any is `RevertedByWindows`, else Stable. Computed from `Catalog.Rows` and raised when a row's `Status` changes.
    - `int NotificationCount { get; }`: rows `RevertedByWindows` + `Error`.
    - `string SearchText { get; set; }`.
    - `ICommand Search`: sets `Catalog.Search = SearchText`, `Catalog.Filter = All`, navigates to Catalog.
    - `ICommand OpenNotifications`: sets the Catalog filter to `Error` if any rows are in error, else `RevertedByWindows`, and navigates to Catalog.
    - `ICommand OpenSettings`: navigates to Settings.
  - `CatalogFilter` gains `NotApplied`, `RevertedByWindows`, `Error`. The order becomes `{ All, Applied, NotApplied, HighRisk, RevertedByWindows, Error }`.
- Window:
  - `WindowChrome` with caption height 40 and a resize border. Min/max/close buttons styled; snap and double-click to maximize kept. Width 1280, Height 760, MinWidth 1024, MinHeight 640.
  - Sidebar: placeholder isotype (the "Cristal X" sketch: four rhombi at 0.86 scale with fills `#08C9F5` top, `#168BFF` right, `#7655F7` bottom, `#1F5FE0` left, as a `DrawingImage` resource `Brand.IsotypeSketch`), then "OpTicX", the 8 nav rows with MDL2 icons, a gradient bar on the active row, and the version at the bottom. Below 1200 px of window width the rows show icon-only with a tooltip.
  - Top bar: search box (Enter → `Search`), state pill (`Shell.State.Stable|Review|Error`: es "Sistema estable" / "Revisar" / "Error"), bell with a count badge hidden at 0, gear.
  - Page content in a `ContentControl` with a fade and slide transition on `CurrentContent` change, gated by `Motion.Enabled`.
  - A `ToastHost` overlay.

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public async Task State_ErrorBeatsReview()  // one row Error + one RevertedByWindows -> State == Error, NotificationCount == 2
[Fact] public async Task State_StableWhenClean()   // no Error/Reverted -> Stable, NotificationCount == 0
[Fact] public void Search_OpensCatalogWithText()   // SearchText "zzz-no-match"; Search.Execute -> CurrentPage == Catalog, Catalog.Search == "zzz-no-match", Catalog.View is empty
[Fact] public async Task Notifications_PrefersErrorFilter() // with an Error row -> Catalog.Filter == Error; with only Reverted -> RevertedByWindows
[Fact] public void CatalogFilter_NewValuesFilterRows() // NotApplied/RevertedByWindows/Error each show only rows in that status
```

Build the VM with the existing `MainViewModelTests` context helper.

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~MainViewModelTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the VM members, the filter values (in the existing `CatalogViewModel` filter predicate) and the new `MainWindow.xaml`. Catalog shows an empty-state text `Catalog.Empty` (es "Ninguna función coincide con la búsqueda o el filtro.") when the view is empty.
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(ui): window shell, sidebar, top bar with search, state and notifications`.

### Task 3: Live readings (engine)

**Files:**
- Create: `src/OpTicX.Engine/SystemAccess/LiveReadings.cs`, `src/OpTicX.Engine/SystemAccess/WindowsCounters.cs`
- Test: `tests/OpTicX.Engine.Tests/LiveReadingsTests.cs`

**Interfaces:**
- Produces:

```csharp
public interface ILiveCounters { double? CpuPercent(); double? GpuPercent(); long? AvailableRamBytes(); }
public class DriveUsage { public string Name; public long TotalBytes; public long FreeBytes; }
public class LiveSample { public DateTime At; public double? Cpu; public double? Gpu; public long? AvailableRam; }
public class LiveReadings
{
    public LiveReadings(ILiveCounters counters, Func<IReadOnlyList<DriveUsage>> drives, Func<TimeSpan, Action, IDisposable> timer = null);
    public event EventHandler Sampled;                 // raised after each sample
    public LiveSample Last { get; }
    public IReadOnlyList<LiveSample> History { get; }  // newest last, at most 60
    public IReadOnlyList<DriveUsage> Drives();         // fixed drives only, read on demand
    public void Start();  // idempotent; samples now, then every 1 s
    public void Stop();   // idempotent; disposes the timer
    public bool IsRunning { get; }
}
public class WindowsCounters : ILiveCounters // "Processor Information(_Total)\% Processor Utility", falling back to
                                             // "Processor(_Total)\% Processor Time"; GPU = sum of "GPU Engine(*engtype_3D)\Utilization Percentage"
                                             // capped at 100; RAM from GlobalMemoryStatusEx (ullAvailPhys)
```

- A counter that is missing or throws returns null and never throws, and it is not retried more than once a minute.
- `timer` defaults to a `System.Threading.Timer` wrapper; tests pass a manual one.
- The default drives func is `DriveInfo.GetDrives()` where `DriveType == Fixed && IsReady`.

- [ ] **Step 1: Write failing tests** with `FakeCounters` (settable values, optional throw) and a manual timer:

```csharp
[Fact] public void Start_SamplesImmediatelyAndOnTick()     // Start -> History.Count == 1; tick x2 -> 3; Last.Cpu == fake value
[Fact] public void History_KeepsLast60()                    // 70 ticks -> 60, oldest dropped
[Fact] public void ThrowingCounter_GivesNullAndKeepsRunning() // Gpu throws -> Last.Gpu == null, Cpu still read, IsRunning
[Fact] public void Stop_DisposesTimerAndStopsSampling()     // Stop -> timer disposed, further ticks ignored, Start/Stop twice safe
```

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~LiveReadingsTests`. Expected: FAIL.
- [ ] **Step 3: Implement** both classes. Shield every counter call with try/catch.
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(engine): read-only live readings (CPU, GPU, RAM, drives)`.

### Task 4: Activity log (engine, app and CLI)

**Files:**
- Create: `src/OpTicX.Engine/Engine/ActivityLog.cs`
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (add `ActivityFile` to `CliContext` = DataDir/`activity.txt`; write entries), `src/OpTicX.App/ViewModels/TweakRowViewModel.cs`, `src/OpTicX.App/ViewModels/ReviewViewModel.cs`
- Test: `tests/OpTicX.Engine.Tests/ActivityLogTests.cs`, plus a case each in `CliTests` and `ReviewViewModelTests`

**Interfaces:**
- Produces:

```csharp
public enum ActivityKind { Apply, Revert, ProfileChange, PlaybookInstall, RevertAll }
public class ActivityEntry { public DateTime At; public ActivityKind Kind; public string Target; public bool Ok; public string Detail; }
public class ActivityLog
{
    public ActivityLog(string path, Action<string> ensureDir = null);
    public void Append(ActivityKind kind, string target, bool ok, string detail = null); // never throws
    public IReadOnlyList<ActivityEntry> ReadLast(int n);   // newest first; skips malformed lines; missing file -> empty
}
```

- Line format: `yyyy-MM-ddTHH:mm:ss<TAB>Kind<TAB>target<TAB>ok|fail<TAB>detail`. Tabs and newlines inside fields become spaces.
- Writers:
  - `TweakRowViewModel`: after apply or revert, `Apply|Revert`, target = tweak id.
  - `ReviewViewModel`: after it finishes, one `ProfileChange`, target = profile, ok = no errors, detail = "N aplicadas, M revertidas".
  - CLI `--finish`: `PlaybookInstall`, target = profile from profile.txt or "?".
  - CLI `--revert-all`: `RevertAll`, ok = rc == 0.
- `CliContext.Activity` (an `ActivityLog`) is null-safe: if null, nothing is written. Test contexts set it to a temp file.

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public void Append_ThenReadLast_NewestFirst()   // 3 appends -> ReadLast(2) returns the 3rd then the 2nd, fields round-trip
[Fact] public void ReadLast_MissingFile_Empty()
[Fact] public void ReadLast_SkipsMalformedLines()      // a garbage line between two good ones -> 2 entries
[Fact] public void Append_SanitizesTabsAndNewlines()
[Fact] public void Append_UnwritablePath_DoesNotThrow()
// CliTests:            Finish_WritesPlaybookInstallActivity ; RevertAll_WritesRevertAllActivity
// ReviewViewModelTests: Review_WritesOneProfileChangeActivity
```

- [ ] **Step 2: Run** the three filters. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat: activity log written by the app and the CLI`.

### Task 5: Inicio

**Files:**
- Modify: `src/OpTicX.App/ViewModels/HomeViewModel.cs`, `src/OpTicX.App/Views/HomeView.xaml`, `src/OpTicX.App/ViewModels/MainViewModel.cs` (construction)
- Test: `tests/OpTicX.Engine.Tests/App/HomeViewModelTests.cs` (extend)

**Interfaces:**
- Consumes: `LiveReadings` (Task 3), `ActivityLog` (Task 4), `SystemState` (Task 2), `ProfileMath.Members`, `IHardwareSource`, `ProfilesViewModel` review opening.
- Produces new `HomeViewModel` members:
  - `string UserName`, from the constructor parameter (`Environment.UserName` in production).
  - `int GaugeApplied`, `int GaugeTotal` and `double GaugeValue` (= applied / total, 0 when total is 0). Total = profile members whose status is not `NotCompatible`; applied = those `Applied`.
  - `IReadOnlyList<InfoLine> System` (`class InfoLine { string LabelKey; string Value; }`) with Windows (product name + build), CPU (name + cores/threads), RAM total, GPU names and drive C:. Values are "—" when unknown.
  - `LiveReadings Live`.
  - `IReadOnlyList<ActivityEntry> Recent` (last 5).
  - `IReadOnlyList<DriveUsage> Drives`.
  - `ICommand Optimize`: if a profile is set, call `openReview(profileId)`, else `goToProfiles()`.
  - `void OnShown()` / `void OnHidden()`, which start and stop `Live`.
- New constructor (old one removed, callers updated):

```csharp
HomeViewModel(IEnumerable<TweakRowViewModel> rows, string profileFile, Localizer loc, Action goToProfiles,
              Action<string> openReview, LiveReadings live, ActivityLog activity, IHardwareSource hardware,
              Func<string> windowsName, string userName)
```

- `openReview` in `MainViewModel` navigates to Profiles and opens that profile's review (add `ProfilesViewModel.OpenReviewFor(string id)`, a public wrapper over the existing `Choose` path, warnings included). `MainViewModel` calls `home.OnShown()/OnHidden()` on navigation; minimising the window calls `OnHidden()` through `MainWindow.StateChanged`.
- Layout:
  - greeting "¡Hola, {UserName}!" and a state sentence (`Home.State.Stable|Review|Error`);
  - main card with a `RingGauge` (caption `Home.GaugeCaption`, es "Funciones del perfil {0} aplicadas: {1} de {2}"), the three existing counters and `PrimaryButton` "Optimizar ahora";
  - system card with live CPU/RAM/GPU and `Sparkline`s (null → "—");
  - tools grid: Catálogo, Perfiles, Energía, Drivers, Overclock and Ratón navigate; Limpieza de archivos, Gestor de procesos and Gestor de inicio are `PendingCard`s; temperature is a `PendingCard`;
  - storage card;
  - recent activity (empty → `Home.NoActivity`, es "Todavía no hay operaciones.");
  - footer with the active power plan name, via the existing `PowerSettings`/plan reader if present, else hidden.

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public async Task Gauge_ExcludesNotCompatible()  // profile members: 2 applied, 1 not applied, 1 NotCompatible -> 2 of 3, GaugeValue 0.666..
[Fact] public void Gauge_NoProfile_ZeroAndOptimizeGoesToProfiles()
[Fact] public void Optimize_WithProfile_OpensReview()     // openReview called with "seguro"
[Fact] public void Recent_TakesLastFive()                 // 7 entries in the temp activity file -> 5, newest first
[Fact] public void System_UnknownValuesShowDash()         // hardware returns null Cpu -> CPU line value "—"
[Fact] public void ShownHidden_StartsAndStopsLive()       // OnShown -> Live.IsRunning; OnHidden -> false
```

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~HomeViewModelTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the VM, the view and the `MainViewModel` wiring.
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(ui): Inicio with real gauge, system info, live readings and activity`.

### Task 6: Catálogo — "Centro de optimización"

**Files:**
- Modify: `src/OpTicX.App/Views/CatalogView.xaml`, `src/OpTicX.App/ViewModels/CatalogViewModel.cs`
- Test: `tests/OpTicX.Engine.Tests/App/CatalogViewModelTests.cs` (extend)

**Interfaces:**
- Consumes: Task 1 controls, Task 2 filters.
- Produces:
  - `IReadOnlyList<string> Categories` (the distinct `Tweak.Category` values in catalog order) and `string CategoryFilter` (null = all). The filter predicate also checks the category.
  - `static string CategoryIcon(string category)`: a MDL2 glyph per real category (apps, gaming, input, network, power, privacy, security, services, system), with a default glyph for others.
- Header: `Catalog.Title` (es "Centro de optimización") and `Catalog.Subtitle` (es "Explora, administra y aplica ajustes para mejorar el funcionamiento de Windows").
- Filter chips: Todas, Aplicadas, No aplicadas, Riesgo alto, Revertidas por Windows and Error, plus the category selector and the existing profile selector and search.
- Each row is a card with category icon, name, description, `StatusTag`, `RiskBadge`, apply/revert switch and "Más información". The existing commands, bindings, confirmations and expander content are unchanged.

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public void CategoryFilter_ShowsOnlyThatCategory()
[Fact] public void CategoryAndSearch_Combine()
[Fact] public void Categories_AreDistinctInCatalogOrder()
[Fact] public void CategoryIcon_EveryRealCategoryHasOwnGlyph() // the 9 real ids map to 9 distinct non-default glyphs
```

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~CatalogViewModelTests`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(ui): Centro de optimización with categories, status and risk cards`.

### Task 7: Perfiles — "Perfiles de rendimiento"

**Files:**
- Modify: `src/OpTicX.App/ViewModels/ProfilesViewModel.cs`, `src/OpTicX.App/Views/ProfilesView.xaml`, `src/OpTicX.App/Views/ReviewView.xaml` (restyle only)
- Test: `tests/OpTicX.Engine.Tests/App/ProfilesViewModelTests.cs` (extend)

**Interfaces:**
- Produces:
  - `ProfileCard` gains `string Icon`, `string BenefitsKey` (`Prof.Benefits.<id>`), `int Count` (compatible toggle members via `ProfileMath.Members`) and `bool IsActive` (id == the profile in profile.txt).
  - `string SelectedPreview { get; set; }`.
  - `ProfilePreview Preview` (`class ProfilePreview { IReadOnlyList<TweakRowViewModel> ToApply; IReadOnlyList<TweakRowViewModel> ToRevert; IReadOnlyList<TweakRowViewModel> NotRevertable; }`), recomputed when `SelectedPreview` changes. It uses exactly the same selection as `ReviewViewModel`. Extract that selection into `ProfileMath.Plan(rows, ctx, profile)` and have `ReviewViewModel` call it, so the two cannot drift.
  - `ICommand Activate` (= existing `Choose`, warnings included).
  - `ICommand Customize`: opens the same review with every checkbox shown. It is the existing review; `Customize` only sets `Review.ShowAll = true`. Add that property if the review hides unchanged rows; otherwise it is identical to `Activate`.
- Header: `Profiles.Title` (es "Perfiles de rendimiento") and `Profiles.Subtitle` (es "Adapta Windows a tus necesidades mediante configuraciones predefinidas").
- The 5 real profiles only. New strings `Prof.Benefits.<id>` in es and en, written from each profile's real contents.
- "Qué cambiará" section below the cards.

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public void Preview_MatchesReviewSelection()   // for every ordered pair in the existing 20-pair fixture: Preview(B) from A == ReviewViewModel(B) items
[Fact] public void Card_IsActiveForCurrentProfile()
[Fact] public void Card_CountExcludesNotCompatible()
[Fact] public void Activate_StillShowsWarningForRiskyProfiles() // torneo/hardcore warning path unchanged
```

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter "FullyQualifiedName~ProfilesViewModelTests|FullyQualifiedName~ReviewViewModelTests"`. Expected: FAIL (new tests). The existing review tests must still pass after the extraction.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(ui): Perfiles de rendimiento with preview of changes`.

### Task 8: Energía and Drivers

**Files:**
- Modify: `src/OpTicX.App/Views/PowerView.xaml`, `src/OpTicX.App/ViewModels/PowerViewModel.cs`, `src/OpTicX.App/Views/DriversView.xaml`, `src/OpTicX.App/ViewModels/DriversViewModel.cs`
- Test: `PowerViewModelTests`, `DriversViewModelTests` (extend)

**Interfaces:**
- **Power:**
  - header `Power.Title` (es "Administración de energía") and `Power.Subtitle` (es "Controla el comportamiento energético de Windows y adapta el consumo a tus necesidades");
  - current-plan card;
  - plan cards from the plans the VM already lists;
  - the existing settings list grouped into `IReadOnlyList<PowerGroup> Groups` (`class PowerGroup { string TitleKey; IReadOnlyList<PowerSettingRowViewModel> Rows; }`): sleep, processor, display, saving and other. Map by the settings' existing subgroup GUIDs; unknown → other, never dropped;
  - power-source card (`PowerStatus`);
  - notes card (`PowerNotes`).
- **Drivers:**
  - header `Drivers.Title` (es "Centro de controladores") and `Drivers.Subtitle` (es "Consulta el estado de los controladores de tus dispositivos");
  - `IReadOnlyDictionary<DriverStatus,int> CountsByStatus` for the summary cards (InUse, Windows, OldVersion, Unused);
  - the list grouped by the existing classifier category;
  - "Buscar actualizaciones" as a `PendingCard`;
  - existing backup, clean-up and notes actions kept with their confirmations;
  - no "Abrir ubicación" (`DriverEntry` has no package path).

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public void Groups_CoverEverySettingExactlyOnce()   // sum of group rows == settings count; unknown subgroup lands in "other"
[Fact] public void CountsByStatus_MatchEntries()           // fixture with 2 InUse, 1 Unused -> counts 2/0/0/1
```

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter "FullyQualifiedName~PowerViewModelTests|FullyQualifiedName~DriversViewModelTests"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(ui): Administración de energía and Centro de controladores`.

### Task 9: Overclock and Ratón

**Files:**
- Modify: `src/OpTicX.App/Views/OverclockView.xaml`, `src/OpTicX.App/ViewModels/OverclockViewModel.cs`, `src/OpTicX.App/Views/MouseTestView.xaml`
- Test: `OverclockViewModelTests` (extend)

**Interfaces:**
- Consumes: `LiveReadings` (Task 3).
- **Overclock:**
  - header `Overclock.Title` (es "Control avanzado de hardware") and `Overclock.Subtitle` (es "Consulta las capacidades y el comportamiento de tu hardware");
  - CPU, GPU and RAM panels with static specs (name, cores/threads, GPU name, RAM capacity, modules and speed) and live CPU %, GPU % and available RAM with `Sparkline`;
  - temperature and current clocks as `PendingCard`s;
  - the Afterburner GPU control, BIOS guide and memory checks unchanged in behaviour (warnings, confirmations, battery block), restyled.
  - `OverclockViewModel` gains `LiveReadings Live` (constructor parameter, nullable) and `OnShown()/OnHidden()`, called by `MainViewModel` on navigation and minimise like Home.
- **Ratón:**
  - header `Mouse.Title` (es "Centro de configuración del ratón") and `Mouse.Subtitle` (es "Personaliza la precisión, velocidad y comportamiento de tu dispositivo");
  - a main card with a vector mouse drawing and the existing polling test (same handlers and VM);
  - `PendingCard`s for Velocidad del puntero, Precisión, Desplazamiento and Botones.

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public void Overclock_ShownHidden_StartsAndStopsLive()
[Fact] public void Overclock_NullLive_DoesNotThrow()
[Fact] public void Navigate_AwayFromLiveScreen_StopsSampling() // MainViewModelTests: Home -> Catalog leaves Live stopped
```

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter "FullyQualifiedName~OverclockViewModelTests|FullyQualifiedName~MainViewModelTests"`. Expected: FAIL.
- [ ] **Step 3: Implement.** Home and Overclock share one `LiveReadings` instance owned by `MainViewModel`. It runs while either screen is shown and stops when neither is.
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(ui): Control avanzado de hardware with live panels; Centro del ratón`.

### Task 10: Ajustes

**Files:**
- Modify: `src/OpTicX.App/ViewModels/SettingsViewModel.cs`, `src/OpTicX.App/Views/SettingsView.xaml`, `src/OpTicX.App/ViewModels/MainViewModel.cs` (construction)
- Test: `tests/OpTicX.Engine.Tests/App/SettingsViewModelTests.cs` (new)

**Interfaces:**
- Produces `SettingsViewModel` members:
  - `bool IsAdmin` (constructor `Func<bool>`, production = `WindowsPrincipal.IsInRole(Administrator)`);
  - `int WindowsBuild`;
  - `string DataFolder` (ProgramData\OpTicXoptimizer) and `string UserFolder` (LocalAppData\OpTicXoptimizer);
  - `ICommand RevertAll`: asks `confirm(loc.Text("Settings.RevertAllConfirm"))`, then runs `revertAll()` on the `OperationRunner` and reports through `tell(key)`. Keys: `Settings.RevertAllDone` when it returns 0, `Settings.RevertAllFailed` otherwise. Afterwards `refreshRows()` re-detects the catalog.
- New constructor:

```csharp
SettingsViewModel(Localizer localizer, Action<string> log, Func<bool> isAdmin, int windowsBuild,
                  Func<string, bool> confirm, Func<int> revertAll, Action<string> tell, Action refreshRows, OperationRunner runner)
```

- In production, `revertAll` = `Cli.Run(new[]{"--revert-all"}, ctx, TextWriter.Null)` (the same call as the uninstaller in `App.xaml.cs`).
- Sections:
  - **General:** language, plus `PendingCard`s "Inicio de la aplicación" and "Comportamiento de la ventana".
  - **Apariencia:** dark theme as the only option.
  - **Aplicación:** version, "Acerca de OpTicX", open log, plus a `PendingCard` "Buscar actualizaciones".
  - **Seguridad:** an explanation of the confirmations and risk badges, and a "Revertir todo" `DangerButton`.
  - **Sistema:** admin status, build and data folders.
- Leave a placeholder anchor for "Personalización de Windows" (plan 11) with no visible content.

- [ ] **Step 1: Write failing tests:**

```csharp
[Fact] public async Task RevertAll_Declined_DoesNothing()   // confirm -> false: revertAll never called
[Fact] public async Task RevertAll_Ok_TellsDoneAndRefreshes() // revertAll -> 0: tell("Settings.RevertAllDone"), refreshRows called
[Fact] public async Task RevertAll_Failure_TellsFailed()     // revertAll -> 1 or throws: tell("Settings.RevertAllFailed"), no crash
```

- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~SettingsViewModelTests`. Expected: FAIL.
- [ ] **Step 3: Implement.** Toasts show the `tell` messages.
- [ ] **Step 4: Run** the full suite. Expected: all pass.
- [ ] **Step 5: Commit** `feat(ui): Ajustes by category with revert-all`.

### Task 11: Visual pass, strings parity and docs

**Files:**
- Modify: any view needing layout fixes; `docs/app-smoke-test.md` (new §19); `tests/OpTicX.Engine.Tests/App/LocalizerTests.cs` (extend if parity is not already tested)
- Create: `docs/redesign-screens/` with the screenshots (PNG)

**Steps:**
- [ ] **Step 1:** If missing, add `[Fact] Strings_EsAndEnHaveSameKeys()` and `[Fact] Strings_NoEmptyValues()`. Run them. Expected: PASS after any missing strings are added.
- [ ] **Step 2: Build** `dotnet build src/OpTicX.App -c Release`. Expected: 0 errors, no new warnings.
- [ ] **Step 3: Screenshots.** Open the built app on the dev machine **without applying anything**. Capture the 8 screens at 1920×1080, 1600×900, 1366×768 and 1024×640 (resize the window), into `docs/redesign-screens/<screen>-<w>x<h>.png`. Check for clipping, overlaps, horizontal scrollbars, unreadable contrast and anything showing a made-up number. Fix and re-shoot.
- [ ] **Step 4:** Add §19 to `docs/app-smoke-test.md` for the real PC:
  - live readings on the Athlon (CPU % stays low with Inicio open);
  - sampling stops when changing screens (Task Manager);
  - the window at 1366×768 and at 125 %/150 % scaling;
  - every confirmation still appears;
  - revert-all from Ajustes;
  - recent activity shows the playbook install.
- [ ] **Step 5: Run** `dotnet test tests/OpTicX.Engine.Tests`. Expected: all pass.
- [ ] **Step 6: Commit** `docs(plan9): screenshots, smoke test §19, strings parity`.
