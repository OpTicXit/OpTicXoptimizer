# Playbook final (plan 8) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The playbook always leaves the PC able to boot a USB installer, installs over other playbooks, writes desktop install notes from the real state, and the app switches profiles reliably.

**Architecture:** Two engine classes in `src/OpTicX.Engine/Install/` (`BootGuard`, `InstallNotes`) driven by two CLI actions (`--boot-guard`, `--finish --lang`), which the playbook generator wires in. Note copy lives in a new `catalog-notes/install-notes.yml`. The app's `ReviewViewModel` reuses `InstallNotes` after a profile change.

**Tech Stack:** C# net48, WPF MVVM, xUnit, YamlDotNet (HyphenatedNamingConvention).

**Spec:** `docs/specs/2026-12-02-opticx-playbook-final-design.md`

## Global Constraints
- The boot guard is NOT a catalog tweak, saves no original, and nothing reverts it (`--revert-all`, uninstall, profile change).
- The boot guard never stops the install: in the playbook, its non-zero exit codes are logged (`{'!0': log}`).
- `bootmenupolicy` absent = `standard` = Ok. Only `legacy` is rewritten to `standard`. `reagentc /enable` is judged by exit code only.
- Fast Startup is never touched. `playbook.conf` keeps no `<Overhaul>`.
- Notes come from `TweakEngine.Detect` (real state), never from the theoretical profile.
- Notes file: `Notas de OpTicX.txt` (es) / `OpTicX notes.txt` (en), on the desktop of the user running the CLI (`runas: currentUserElevated`), UTF-8 with BOM, overwritten each time; the other language's file is deleted.
- Only the playbook creates the RunOnce entry `HKCU\Software\Microsoft\Windows\CurrentVersion\RunOnce` → `OpTicXNotes` = `notepad.exe "<path>"`.
- "No saved original" means `TweakEngine.HasOriginals` is false, for every change type.
- All es/en copy is the project's own; nothing from Atlas (GPL-3). Works on Spanish and English Windows, build 19045+.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus
1. The notes file is open in Notepad or the desktop is not writable → `--finish` logs the error and returns 1, the install continues (generator uses `{'!0': log}`), no exception escapes. Test in Task 3.
2. A clean Windows whose `bcdedit /enum {current}` has no `bootmenupolicy` line → Menu = Ok and **no** `bcdedit /set` call. Test in Task 1.
3. `bootmenupolicy    Legacy` (capitalised, as Windows prints it) → Menu = Fixed. Test in Task 1.
4. `profile.txt` missing at `--finish` (the prepare step failed) → notes say "unknown profile" and still list applied functions; no crash. Test in Task 2.
5. A function whose `Detect` throws → it appears under "skipped" with the error text and the rest of the notes still render. Test in Task 2.

---

### Task 1: Boot guard (engine + `--boot-guard`)

**Files:**
- Create: `src/OpTicX.Engine/Install/BootGuard.cs`
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (`CliContext`: new field `BootGuardFile`; `CreateDefault`; `ValidateArgs`; dispatch)
- Test: `tests/OpTicX.Engine.Tests/BootGuardTests.cs`, `tests/OpTicX.Engine.Tests/CliTests.cs`

**Interfaces:**
- Consumes: `BcdChange(BcdSpec, ICommandRunner)` with `ReadCurrent()` / `Write(string)` (existing; `ReadCurrent` returns the lowercase value, or the private marker `<absent>` when the element is missing).
- Produces:
  ```csharp
  namespace OpTicX.Engine.Install {
    public enum BootOutcome { Ok, Fixed, Failed }
    public class BootGuardResult {
      public BootOutcome Menu; public BootOutcome Recovery; public string Detail; // Detail: error text, "" when none
      public void Save(string file);               // key=value lines: menu=, recovery=, detail=
      public static BootGuardResult Load(string file); // null when missing or unreadable
    }
    public static class BootGuard { public static BootGuardResult Run(ICommandRunner runner, Action<string> log); }
  }
  // CliContext: public string BootGuardFile;  (CreateDefault: Path.Combine(DataDir, "boot-guard.txt"))
  ```

- [ ] **Step 1: Write the failing tests** in `BootGuardTests.cs`, using `FakeCommandRunner` scripted for `bcdedit.exe /enum {current}` and `reagentc.exe /enable`:
  - `NoBootMenuPolicyLine_IsOk_AndNeverWrites`: enum output without `bootmenupolicy` → `Menu == Ok`; no call whose args start with `/set`.
  - `LegacyCapitalised_IsFixed`: output line `bootmenupolicy          Legacy` → `Menu == Fixed`; one call `bcdedit.exe /set {current} bootmenupolicy standard`.
  - `Standard_IsOk`: `bootmenupolicy Standard` → `Ok`, no `/set`.
  - `BcdeditFails_IsFailed_AndRecoveryStillRuns`: enum exit 1 → `Menu == Failed`, `Detail` non-empty, `reagentc.exe /enable` still called.
  - `ReagentcExit0_IsOk` / `ReagentcExit2_IsFailed`.
  - `SaveLoad_RoundTrips` and `Load_MissingFile_ReturnsNull`.
- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~BootGuardTests` → FAIL (types missing).
- [ ] **Step 3: Implement `BootGuard.Run`**: read via `new BcdChange(new BcdSpec { Element = "bootmenupolicy" }, runner).ReadCurrent()`; only `"legacy"` triggers `Write("standard")`; any exception → `Failed` + message in `Detail`; then run `reagentc.exe /enable` (exit 0 → Ok, else Failed, append exit code to `Detail`). Never throws. Log one line per outcome.
- [ ] **Step 4: Run** the filter again → PASS.
- [ ] **Step 5: CLI test** in `CliTests.cs`: `BootGuard_WritesResultFile_AndReturns0` (file at `ctx.BootGuardFile` loads with the outcomes); `BootGuard_Failure_Returns1` (Failed outcome → exit 1, file still written). `ValidateArgs(new[]{"--boot-guard"})` is true; `--boot-guard --profile x` is false.
- [ ] **Step 6: Implement** the `--boot-guard` case in `Cli.cs`: `BootGuard.Run(ctx.Commands, ctx.Log)`, save to `ctx.BootGuardFile` (`EnsureDataDir` first), return 1 if either outcome is Failed, else 0. It runs before the catalog check only if that is simpler. Otherwise it stays after it, like the other actions.
- [ ] **Step 7: Run** the full suite `dotnet test tests/OpTicX.Engine.Tests` → all PASS.
- [ ] **Step 8: Commit** `feat(engine): boot guard restores the standard boot menu and WinRE`.

### Task 2: Install notes (copy + renderer)

**Files:**
- Create: `catalog-notes/install-notes.yml`, `src/OpTicX.Engine/Install/InstallNotes.cs`
- Test: `tests/OpTicX.Engine.Tests/InstallNotesTests.cs`, `tests/OpTicX.Engine.Tests/RealCatalogTests.cs`

**Interfaces:**
- Consumes: `BootGuardResult` (Task 1), `TweakEngine.Detect`, `TweakDefinition` (`Id`, `Category`, `Profiles`, `Name`, `Does`, `Tradeoff`, `Conditions`, `Changes[].Appx`), `SystemInfo.Build`, `SystemInfo.TamperProtectionOn`.
- Produces:
  ```csharp
  namespace OpTicX.Engine.Install {
    public class InstallNotesText {            // YAML keys are kebab-case of these names
      public LocalizedText FileName, Title, ProfileLabel, DateLabel, WindowsLabel, UnknownProfile;
      public LocalizedText Applied, AppsRemoved, OtherActive, Skipped, Boot, Undo, Reboot; // section titles
      public LocalizedText NotCompatible, Tamper, NotApplied, Partial, Error;              // skip reasons
      public LocalizedText MenuOk, MenuFixed, MenuFailed, RecoveryOk, RecoveryFailed;
      public LocalizedText UndoText, BeforeOpticxText, RebootText;
      public Dictionary<string, LocalizedText> Profiles;    // seguro, competitivo, extremo, torneo, hardcore
      public Dictionary<string, LocalizedText> Categories;  // apps, gaming, input, network, power, privacy, security, services, system
      public static InstallNotesText Load(string file);      // throws InvalidDataException naming the file on bad YAML
    }
    public static class InstallNotes {
      public static string Render(Catalog.Catalog catalog, TweakEngine engine, SystemInfo sys, string profile, string lang,
                                  BootGuardResult boot, DateTime now, InstallNotesText text);
      public static string Write(string desktopDir, string lang, string content, InstallNotesText text); // returns full path
    }
  }
  ```
  (Properties, not fields, if YamlDotNet needs them; same names.)

- [ ] **Step 1: Write `catalog-notes/install-notes.yml`** with every key above in es and en, in the project's own words. `before-opticx-text` says that reverting returns the PC to its state before OpTicX: if another playbook was installed earlier, its changes stay. `undo-text` points to the app's Catalog and Profiles pages.
- [ ] **Step 2: Write the failing tests** in `InstallNotesTests.cs` with a small in-memory catalog and `FakeChange`-backed engine (same pattern as `TweakEngineTests`):
  - `Applied_ListsNameDoesTradeoff_GroupedByCategory`: an applied `gaming` function appears under the gaming category title with its `does` and `tradeoff` text.
  - `AppxFunctions_GoToAppsRemoved_NotCategoryList`.
  - `NotCompatible_WithTamperCondition_ShowsTamperReason`: `conditions: [tamper-off]`, `TamperProtectionOn = true`, Detect `NotCompatible` → tamper reason.
  - `DetectThrows_ListedUnderSkippedWithError_RestRenders` (Review Focus 5).
  - `NullProfile_SaysUnknownProfile_AndListsAppliedToggles` (Review Focus 4): profile null or empty → `UnknownProfile` text; applied toggles go under `OtherActive`.
  - `AppliedOutsideProfile_ListedUnderOtherActive`.
  - `BootNull_OmitsBootSection`; `BootFixed_ShowsMenuFixed`.
  - `Render_English_UsesEnglishCopy`.
  - `Write_UsesBomAndLanguageFileName_DeletesOtherLanguageFile` (temp dir: pre-create the en file, write es, assert the en file is gone and the es file starts with EF BB BF).
- [ ] **Step 3: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~InstallNotesTests` → FAIL.
- [ ] **Step 4: Implement.** Section order: header (title, profile, date `yyyy-MM-dd HH:mm`, Windows build) → Applied (by category in the `Categories` dictionary order, appx excluded; Partial counts as applied with the `Partial` reason appended) → AppsRemoved → OtherActive (applied toggles outside the profile) → Skipped (profile members not applied, with reason: tamper if `tamper-off` and tamper on, else NotCompatible; NotApplied; Error + message) → Boot (only when `boot != null`) → Undo (`UndoText` + `BeforeOpticxText`) → Reboot. Only `type: toggle` functions. Plain text, `\r\n` line ends.
- [ ] **Step 5: Run** the filter → PASS.
- [ ] **Step 6: Real-copy test** in `RealCatalogTests.cs`: `InstallNotesText_RealFile_HasEsAndEnForEveryKey_AllProfilesAndCategories`. It loads `catalog-notes/install-notes.yml` and checks that every `LocalizedText` has non-empty es and en. The 5 profile ids are present, and every `Category` used in `catalog/` has an entry.
- [ ] **Step 7: Run** the full suite → PASS.
- [ ] **Step 8: Commit** `feat(engine): install notes rendered from the real state`.

### Task 3: CLI `--finish --lang` and playbook wiring

**Files:**
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (`CliContext`: `DesktopDir`, `NotesText`; `CreateDefault`; `ValidateArgs`; `--finish`)
- Modify: `tools/OpTicX.Build/PlaybookGenerator.cs:162-175`
- Test: `tests/OpTicX.Engine.Tests/CliTests.cs`, `tests/OpTicX.Engine.Tests/PlaybookGeneratorTests.cs`

**Interfaces:**
- Consumes: `BootGuardResult.Load`, `InstallNotes.Render/Write`, `InstallNotesText.Load` (Tasks 1-2); `IRegistry.SetValue(fullPath, name, value, RegistryValueKind)`.
- Produces: `CliContext.DesktopDir` (`Environment.GetFolderPath(SpecialFolder.Desktop)` in `CreateDefault`), `CliContext.NotesText` (`InstallNotesText.Load(notesDir/install-notes.yml)`). Task 4 uses both.

- [ ] **Step 1: Write the failing CLI tests**:
  - `Finish_WritesNotesToDesktop_AndRunOnce`: temp `DesktopDir`, `profile.txt` = `competitivo`, boot file present → `Notas de OpTicX.txt` exists; `FakeRegistry` has `HKCU\Software\Microsoft\Windows\CurrentVersion\RunOnce` `OpTicXNotes` = `notepad.exe "<that path>"`; boot file and session file deleted; exit 0.
  - `Finish_LangEn_WritesEnglishFile`.
  - `Finish_NoLang_UsesUiCultureFallback` (es when `CurrentUICulture` is Spanish, else en; the same rule as `Localizer`).
  - `Finish_DesktopLocked_Returns1_AndStillDeletesSession` (Review Focus 1: hold the file open with `FileShare.None`).
  - `ValidateArgs`: `--finish`, `--finish --lang es`, `--finish --lang en` are valid; `--finish --lang fr` is not.
- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~CliTests` → new tests FAIL.
- [ ] **Step 3: Implement** `--finish`: delete the session file first (existing behaviour), then render with `File.Exists(ProfileFile) ? ReadAllText.Trim() : null`, `BootGuardResult.Load(BootGuardFile)`, `DateTime.Now`. Write, set RunOnce, delete the boot file. Any notes or registry error → `Report` + return 1. `--begin` keeps its current behaviour.
- [ ] **Step 4: Run** → PASS.
- [ ] **Step 5: Generator test** in `PlaybookGeneratorTests.cs`: the action list contains `--boot-guard` right after `--begin`, with `handleExitCodes: {'!0': log}` and no `option:`; the last action is `--finish --lang <lang>` with `{'!0': log}`, for both `es` and `en`; and `playbook.conf` has no `Overhaul` element. Update the existing assertion `Assert.Equal("--finish", args.Last())`.
- [ ] **Step 6: Implement** in `PlaybookGenerator.Generate`: insert `Run("--boot-guard", exitCodes: "{'!0': log}")` after `Run("--begin")`; replace `Run("--finish")` with `Run("--finish --lang " + lang, exitCodes: "{'!0': log}")`.
- [ ] **Step 7: Run** the full suite → PASS. (`install-notes.yml` ships on its own: `OpTicX.App.csproj` copies `catalog-notes\**\*` and `Installer` copies the whole folder.)
- [ ] **Step 8: Commit** `feat(cli): --finish writes desktop install notes; playbook runs the boot guard`.

### Task 4: Reliable profile change in the app

**Files:**
- Modify: `src/OpTicX.App/ViewModels/ReviewViewModel.cs`, `src/OpTicX.App/Views/ReviewView.xaml`, `src/OpTicX.App/Strings/Strings.es.xaml`, `src/OpTicX.App/Strings/Strings.en.xaml`
- Test: `tests/OpTicX.Engine.Tests/App/ReviewViewModelTests.cs`

**Interfaces:**
- Consumes: `InstallNotes.Render/Write`, `CliContext.DesktopDir`, `CliContext.NotesText` (Tasks 2-3), `Localizer.Language`.
- Produces: `ReviewViewModel.NotRevertable` (`IReadOnlyList<string>`, function names in the current language); new optional ctor parameter `Action<string> openFile = null` (default: `Process.Start` with `UseShellExecute = true`, errors swallowed and logged).

- [ ] **Step 1: Write the failing tests** in `ReviewViewModelTests.cs`:
  - `NonMemberAppliedWithoutOriginal_ListedInNotRevertable_NotAnItem`.
  - `AfterApply_WritesNotesInAppLanguage_AndOpensThem`: temp `DesktopDir`, `loc.Language = "en"` → `OpTicX notes.txt` written, `openFile` called with its path. No RunOnce value is set.
  - `AfterApply_NotesFailure_AddsError_ResultStillShown`.
  - `AppxRevertWithoutCopy_ErrorShowsStoreMessagePerApp`: the change throws the `AppxChange` "reinstala la app desde Microsoft Store" message → `Result.Errors` holds `<id>: <message>`.
  - `SwitchMatrix_AllOrderedPairsOfFiveProfiles` (`[Theory]` over the 20 pairs): one function per ladder rank, cumulative profiles like the real catalog. Start from nothing, apply every member of A with the engine, open the review for B and apply all items. Then every member of B is `Applied` and no function outside B is `Applied`.
- [ ] **Step 2: Run** `dotnet test tests/OpTicX.Engine.Tests --filter FullyQualifiedName~ReviewViewModelTests` → FAIL.
- [ ] **Step 3: Implement**: compute `NotRevertable` next to the existing revert list (same filter, but `!Saved(r)`). After the apply loop, render notes with the profile, `loc?.Language ?? "es"` and `boot: null`, write them to `ctx.DesktopDir` and call `openFile`. Errors go into `res.Errors`, prefixed `notes: `. Fix whatever the matrix test exposes in the shared code, not in the test.
- [ ] **Step 4: View + strings**: in `ReviewView.xaml`, an informational list under the items when `NotRevertable` is non-empty (`Rev.NotRevertable`: es "No se pueden revertir automáticamente (no hay valor original guardado):", en "Can't be reverted automatically (no saved original):"). In the result card, always show `Rev.Reboot` (es "Reinicia el PC para que todos los cambios surtan efecto.", en "Restart the PC so every change takes effect.") and `Rev.NotesWritten` (es "Las notas de OpTicX en tu escritorio se han actualizado.", en "The OpTicX notes on your desktop were updated.").
- [ ] **Step 5: Run** the full suite → PASS; build the app `dotnet build src/OpTicX.App -c Release` → 0 warnings.
- [ ] **Step 6: Commit** `feat(app): profile change lists non-revertible functions, rewrites desktop notes`.

### Task 5: Docs, author review and playbook rebuild

**Files:**
- Modify: `tools/OpTicX.Build/CatalogReview.cs`, `tools/OpTicX.Build/Program.cs:39`, `docs/catalogo-revision.md` (regenerated), `docs/app-smoke-test.md` (new §18), `docs/playbook-checklist.md`, `docs/perfiles/README.md`
- Test: `tests/OpTicX.Engine.Tests/CatalogReviewTests.cs`

- [ ] **Step 1: Failing test** `RenderInstallNotes_ListsEveryKeyInSpanish` in `CatalogReviewTests.cs`.
- [ ] **Step 2: Implement** `CatalogReview.RenderInstallNotes(InstallNotesText text)` (ES only, like `RenderDriverNotes`) and append it in `Program.cs` under `--review`.
- [ ] **Step 3: Regenerate** `dotnet run --project tools/OpTicX.Build -c Release -- --review` → `docs/catalogo-revision.md` updated, `.apbx` rebuilt without errors.
- [ ] **Step 4: Docs**:
  - `app-smoke-test.md` §18 "Playbook final (plan 8)": the four real-PC checks from the spec's "Pruebas en el PC real" section, plus "notes open once after the reboot and not on the second logon".
  - `playbook-checklist.md`: under "Instalación y desinstalación", the boot guard runs on every install and a failure doesn't stop it.
  - `perfiles/README.md`: a short section "Si ya tenías otra playbook": OpTicX installs on top, fixes the boot menu, and reverting returns the PC to its state before OpTicX. Also a line "Streaming y edición en el mismo PC → Competitivo (desmarca Clipchamp si lo usas)".
- [ ] **Step 5: Run** the full suite → PASS.
- [ ] **Step 6: Commit** `docs(plan8): install-notes review, smoke test §18, playbook-over-playbook guide`.
