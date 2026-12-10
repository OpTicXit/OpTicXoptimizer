# Recuperación otra vez disponible (0.6.4) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (native, one final reviewer). Steps use checkbox (`- [ ]`) syntax.

**Goal:** Recovery in Settings works again after OpTicX (or Atlas), and existing installs get the fix by an automatic profile re-apply plus restart.

**Architecture:** BootGuard gains a third step that un-hides the Recovery page. The app now runs BootGuard on every profile apply. A small engine class `ProfileReapply` decides, on startup, whether an "important" version must re-apply the saved profile, and then the app restarts Windows.

**Tech Stack:** C# net48, WPF MVVM, xUnit.

**Spec:** `docs/specs/2026-12-10-opticx-recuperacion-design.md`

## Global Constraints
- **Tests:** they never touch the real registry or run `reagentc`, `bcdedit` or `shutdown`. Use `FakeRegistry` and `FakeCommandRunner`.
- **Dependencies:** no new NuGet packages.
- **Copy:** es/en texts are the project's own. Nothing from Atlas, which is GPL.
- **Version:** 0.6.4 in `Directory.Build.props`. Releasing is a separate request.
- **Restart:** `shutdown.exe /r /t 5 /c "<text>"`. The marker is written before this runs.

## Review Focus
- **`SettingsPageVisibility` with mixed case and spaces** (`hide: Recovery ;windowsdefender`): only the recovery token goes, and the rest is kept. Test in Task 1.
- **A REG_EXPANDSZ value or an unknown prefix:** leave it untouched, outcome Ok. Test in Task 1.
- **The re-apply throws halfway:** the marker is still written and the restart still runs, so there is no reboot loop. Test in Task 3.
- **No `profile.txt`, or an empty one:** not due. Test in Task 3.
- **The marker holds garbage:** treat it as old, so the re-apply is due. Test in Task 3.

---

### Task 1: BootGuard un-hides Recovery

**Files:**
- Modify: `src/OpTicX.Engine/Install/BootGuard.cs`
- Modify: `src/OpTicX.Engine/Cli/Cli.cs:331` (caller)
- Test: `tests/OpTicX.Engine.Tests/BootGuardTests.cs`

**Interfaces:**
- **Produces:** `BootGuard.Run(ICommandRunner runner, IRegistry registry, Action<string> log)`. The page step's outcome is folded into `Recovery`: Failed if reagentc fails or the page step throws, and `Detail` gets the error.
- **Produces:** `internal static string BootGuard.WithRecoveryVisible(string value)`. It returns the new value, `null` meaning "delete the value", or the same string when there is nothing to change.

- [ ] **Step 1: Failing tests.**
  - `WithRecoveryVisible`:
    - `"hide:windowsdefender;recovery"` → `"hide:windowsdefender"`
    - `"hide:recovery"` → `null`
    - `"hide: Recovery ;windowsdefender"` → `"hide:windowsdefender"`
    - `"showonly:display;sound"` → `"showonly:display;sound;recovery"`
    - `"showonly:recovery"` → unchanged
    - `"other:x"` → unchanged
  - `Run`:
    - with `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer` = `hide:windowsdefender;recovery`, the value afterwards is `hide:windowsdefender`;
    - the same key under HKCU is fixed too;
    - a REG_EXPANDSZ value is untouched;
    - a registry that throws gives `Recovery == Failed` and `reagentc` is still called.
  - Update the existing calls to pass `new FakeRegistry()`.
- [ ] **Step 2:** Run `dotnet test tests/OpTicX.Engine.Tests --filter BootGuard`. It fails, because the overload does not exist.
- [ ] **Step 3: Implement.**
  - Split on `;`, then trim and compare tokens without regard to case.
  - Only `RegistryValueKind.String` is touched.
  - Log `boot-guard | page | Ok/Fixed/Failed`.
  - Cli passes `ctx.Registry`.
- [ ] **Step 4:** Run the filter again. It passes.
- [ ] **Step 5: Commit** `feat(engine): boot guard makes the Recovery page visible again`.

### Task 2: Catalog: Hardcore hides Security only; wu-off warns about Recovery

**Files:**
- Modify: `catalog/security/settings-hide-security.yml`
- Modify: `catalog/system/wu-off.yml`
- Modify: `catalog-notes/playbook.yml:228`
- Modify: `docs/perfiles/5-hardcore.md:31`
- Modify: `docs/catalogo-revision.md:88`

- [ ] **Step 1: `settings-hide-security`.**
  - `applied: 'hide:windowsdefender'`.
  - Name: es «Ocultar Seguridad de Windows en Configuración», en "Hide Windows Security in Settings".
  - `does`/`tradeoff`: no mention of Recovery. Add the sentence: es «Recuperación sigue visible», en "Recovery stays visible".
  - Keep the id and the group, so existing backups still revert.
- [ ] **Step 2: `wu-off` tradeoff.**
  - es: «En Recuperación tampoco funciona "Corregir problemas con Windows Update"».
  - en: "In Recovery, 'Fix problems using Windows Update' doesn't work either".
- [ ] **Step 3:** Update the playbook option text and the two docs to match.
- [ ] **Step 4:** Run `dotnet test tests/OpTicX.Engine.Tests`. It is green, which covers CatalogValidator and the playbook-generator tests.
- [ ] **Step 5: Commit** `fix(catalog): never hide the Recovery page`.

### Task 3: `ProfileReapply` (engine)

**Files:**
- Create: `src/OpTicX.Engine/Install/ProfileReapply.cs`
- Modify: `src/OpTicX.Engine/Cli/Cli.cs`:
  - `CliContext`: add `public string ReapplyFile;`, defaulting to `Path.Combine(DataDir, "reapplied.txt")`.
  - In `Finish`, call `MarkDone` after the notes.
- Test: `tests/OpTicX.Engine.Tests/ProfileReapplyTests.cs`

**Interfaces:**
- **Consumes:** `BootGuard.Run(runner, registry, log)` from Task 1.
- **Produces:**
  - `public static readonly Version RequiredSince = new Version(0, 6, 4);`
  - `public static bool IsDue(string profileFile, string markerFile, Version requiredSince)`: true when the profile file exists and is non-empty, and the marker is missing, unreadable or below `requiredSince`.
  - `public static void MarkDone(string markerFile, Version current)`: writes `current.ToString(3)`.
  - `public static ReapplyResult Run(CliContext ctx, Version current, string restartText)`:
    1. `ctx.Engine.Apply` on every catalog toggle where `ctx.Engine.HasOriginals(t)`, each in its own try;
    2. `BootGuard.Run`;
    3. `MarkDone` in a `finally`;
    4. `ctx.Commands.Run("shutdown.exe", "/r /t 5 /c \"" + restartText + "\"")`.

    It never throws. It appends `ActivityKind.ProfileChange` with the profile id.
  - `public class ReapplyResult { public int Applied; public List<string> Errors = new List<string>(); public bool RestartRequested; }`

- [ ] **Step 1: Failing tests.**
  - `IsDue`:
    - no profile file → false;
    - empty profile file → false;
    - profile with no marker → true;
    - marker `"0.6.3"` → true;
    - marker `"0.6.4"` → false;
    - marker `"x"` → true.
  - `Run_ReappliesOnlyTweaksWithOriginals_RunsGuard_MarksThenRestarts`: uses the existing CLI test context. Assert:
    - the `shutdown.exe` call has args starting `/r /t 5`;
    - `reagentc.exe /enable` is called;
    - the marker reads `0.6.4`.
  - `Run_ApplyThrows_StillMarksAndRestarts`.
  - `Finish_MarksCurrentVersion`.
- [ ] **Step 2:** Run `dotnet test tests/OpTicX.Engine.Tests --filter ProfileReapply`. It fails.
- [ ] **Step 3:** Implement as in Interfaces.
- [ ] **Step 4:** The filter passes, and the full suite is green.
- [ ] **Step 5: Commit** `feat(engine): re-apply the saved profile after an important update`.

### Task 4: App wiring

**Files:**
- Modify: `src/OpTicX.App/ViewModels/ReviewViewModel.cs:115-120`. After writing the profile, run `BootGuard.Run(ctx.Commands, ctx.Registry, log)` and `ProfileReapply.MarkDone(ctx.ReapplyFile, <app version>)`, each in its own try.
- Modify: `src/OpTicX.App/ViewModels/MainViewModel.cs`. Add `public async Task RunImportantUpdateAsync()`:
  - if `IsLoaded && ProfileReapply.IsDue(...)`, show the toast `Reapply.Running`, run `ProfileReapply.Run` on the `OperationRunner`, and pass `Localizer.Text("Reapply.Restart")` as the restart text;
  - inject `Func<CliContext, Version, string, ReapplyResult>` for tests, defaulting to `ProfileReapply.Run`.
- Modify: `src/OpTicX.App/App.xaml.cs:48`. After `vm.OnStartupArgs(e.Args)`, call `await vm.RunImportantUpdateAsync()`, then do the update check only if no restart was requested.
- Modify: `Strings.es.xaml` / `Strings.en.xaml`:
  - `Reapply.Running`: «Aplicando la actualización importante a tu perfil {0}…» / "Applying the important update to your {0} profile…"
  - `Reapply.Restart`: «OpTicX ha aplicado una actualización importante. El equipo se reinicia en 5 segundos.» / "OpTicX applied an important update. The PC restarts in 5 seconds."
- Modify: `Directory.Build.props`. Set the version to 0.6.4.
- Test: `tests/OpTicX.Engine.Tests/App/MainViewModelTests.cs`
- Test: `tests/OpTicX.Engine.Tests/App/ReviewViewModelTests.cs` (or the existing review tests)

- [ ] **Step 1: Failing tests.**
  - `ImportantUpdate_Due_RunsReapplyOnce`: uses the fake ctx with a `profile.txt` and no marker, and the injected run. Assert it is called once.
  - `ImportantUpdate_NotDue_DoesNothing`.
  - `ReviewApply_RunsBootGuard_AndMarksVersion`: the fake commands see `reagentc.exe /enable`, and the marker exists.
- [ ] **Step 2:** Run the tests and check that they fail.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** The full suite is green. Run `dotnet build -c Release` and the playbook build. The `--boot-guard` action is unchanged.
- [ ] **Step 5: Commit** `feat(app): important update re-applies your profile and restarts; profile apply fixes Recovery`.

### Task 5: Smoke-test entries
- [ ] Add to `docs/app-smoke-test.md`, under the boot section:
  1. Set `SettingsPageVisibility=hide:recovery` by hand, apply a profile from the app, and check that Windows Update › Advanced options › Recovery opens.
  2. Update a 0.6.3 install with a profile: it re-applies, restarts once, and on the next launch neither happens again.
- [ ] Commit `docs: smoke tests for Recovery and the important-update restart`.

Final: one reviewer on the whole branch (`feat/recuperacion`), then merge on request.
