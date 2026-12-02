# Ideas de Atlas en el catálogo (plan 7) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add 9 Atlas-derived settings to the profile catalog and 3 app-only high-risk functions (two device-disable groups and full Defender removal), all reversible, written with our own code and texts.

**Architecture:** Most settings are plain registry/task changes the engine already supports and ship as catalog YAML. Three need new engine pieces: an `only-if-present` flag on `device:`, a `reserved-storage` change (dism), a `pnp-device` change (pnputil disable/enable by hardware id), and a TrustedInstaller service runner with `trusted-installer: true` on `service:`.

**Tech Stack:** C# net48, xUnit, YamlDotNet; catalog YAML; tools/OpTicX.Build playbook + review generation.

**Spec:** docs/specs/2026-12-02-opticx-atlas-ideas-design.md (and main spec docs/specs/2026-11-23-opticxoptimizer-design.md §5.4, amended here).

## Global Constraints

- Atlas is GPL-3: reuse ideas and registry/command values, never its scripts or texts. Our code and our es/en texts only.
- Every change reversible: the engine saves the original before writing (TweakEngine/BackupStore). Catalog tweaks carry `applied`/`default`; device/pnp changes restore the exact instances touched.
- Supported Windows builds 19045+. `windows-ai-off` is 26100+ only.
- Catalog tweak text (name/does/tradeoff) lives in the tweak YAML as `{ es, en }`; no XAML needed for catalog tweaks.
- Profile tweaks need a group entry in `catalog-notes/playbook.yml` (`page` + `text`) so the playbook generator places them.
- App-only functions use `profiles: []` (like `svchost-split`), never appear in the playbook, only in the app.
- Defender work never bypasses Tamper Protection: `defender-remove` keeps condition `tamper-off` (skipped while Tamper Protection is on).
- `build` + full test suite stay at 0 warnings / all green; `dotnet run --project tools/OpTicX.Build -c Release` regenerates `out/` and `docs/catalogo-revision.md`.

## Review Focus

- A profile tweak that groups several scheduled tasks where one task is absent on a build → the engine's Detect marks the whole tweak NotCompatible and skips it; the tweak should still apply the tasks that exist (Task 3 test).
- `defender-remove` reverted when one Defender service's saved original is gone (e.g. Windows re-created it) → RestoreMine must not throw for the whole function (Task 7 test).
- A `pnp-device` whose hardware id matches no instance on this PC → the app-only function shows NotCompatible, never an error (Task 6 test).
- `only-if-present` NIC values absent on an adapter → the extra values are dropped for that adapter, not written as new values (Task 4 test).
- `reserved-storage-off` on a PC where reserved storage is already disabled, or dism returns 3010 (reboot) → reported Applied, not failed (Task 5 test).

---

### Task 1: Commit the pending AME Wizard playbook fixes

The working tree holds four already-tested fixes (2 profile radio pages, checkbox page capacity, short `<Name>`, 3-part `<Version>`). They start the branch so plan 7 builds on a clean tree.

**Files:** none new — commit existing changes in `tools/OpTicX.Build/PlaybookGenerator.cs`, `Program.cs`, `tests/OpTicX.Engine.Tests/PlaybookGeneratorTests.cs`, `catalog-notes/playbook.yml`, `docs/specs/2026-11-23-opticxoptimizer-design.md`.

- [ ] **Step 1: Create the branch** `git checkout -b feat/atlas-ideas`
- [ ] **Step 2: Run the suite** `dotnet test OpTicX.sln -c Release` — Expected: 788 pass.
- [ ] **Step 3: Commit** `git add -A && git commit` with message "fix(playbook): split profiles across two radio pages, cap checkbox pages, short Name, 3-part Version for AME Wizard 0.8.4".

---

### Task 2: Five registry-only profile tweaks

Plain `registry:` changes; no engine change. Exact paths/names/values are in the design doc table.

**Files:**
- Create: `catalog/system/fth-off.yml` (Competitivo), `catalog/system/ntfs-8dot3-off.yml` (Competitivo), `catalog/power/maintenance-wake-off.yml` (Seguro), `catalog/system/delivery-optimization-off.yml` (Competitivo), `catalog/privacy/windows-ai-off.yml` (Competitivo, `windows: { min: 26100 }`).
- Modify: `catalog-notes/playbook.yml` — one group each (`page: review` for all five; the Seguro/Competitivo split is by the tweak's `profiles`).
- Test: `tests/OpTicX.Engine.Tests/CatalogValidatorTests.cs` (the suite already loads the whole `catalog/` and validates it).

**Interfaces:**
- Consumes: existing `RegistrySpec` (`path`, `name`, `kind: dword`, `applied`, `default`).
- Produces: five new tweak ids used by the playbook generator and the app.

Values (from the design doc):
- `fth-off`: `HKLM\SOFTWARE\Microsoft\FTH` `Enabled` dword applied `0` default `1`.
- `ntfs-8dot3-off`: `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem` `NtfsDisable8dot3NameCreation` dword applied `1` default `2`.
- `maintenance-wake-off`: `HKLM\SOFTWARE\Policies\Microsoft\Windows\Task Scheduler\Maintenance` `WakeUp` dword applied `0` default `<absent>`.
- `delivery-optimization-off`: `HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization` `DODownloadMode` dword applied `0` default `<absent>`.
- `windows-ai-off`: `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsAI` `DisableAIDataAnalysis` dword `1`/`<absent>` and `AllowRecallEnablement` dword `0`/`<absent>`, plus `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsAI` `DisableClickToDo` dword `1`/`<absent>`.

- [ ] **Step 1: Write the catalog YAML** for the five tweaks, each with `id`, `group`, `category`, `profiles`, `risk: low`, `windows`, `name`/`does`/`tradeoff` ({es,en}), `type: toggle`, `changes`, `evidence: { status: pending, notes: "" }`, `sources`.
- [ ] **Step 2: Add the five group texts** to `catalog-notes/playbook.yml` (`page`, `text` {es,en}), matching the existing structure.
- [ ] **Step 3: Run the catalog validator test** `dotnet test --filter CatalogValidator` — Expected: PASS (catalog valid, no duplicate groups/keys).
- [ ] **Step 4: Run the playbook generator test** `dotnet test --filter PlaybookGenerator` — Expected: PASS (new groups land on their profile pages).
- [ ] **Step 5: Commit** "feat(catalog): FTH, 8.3 names, no-wake maintenance, Delivery Optimization and Windows AI off".

---

### Task 3: Scheduled-task and event-channel tweaks

`sleep-study-off` and `telemetry-tasks-off` use `task:` plus (sleep-study) `registry:` on event-log channels. A missing task must not void the whole tweak.

**Files:**
- Create: `catalog/privacy/sleep-study-off.yml`, `catalog/privacy/telemetry-tasks-off.yml` (both Competitivo).
- Modify: `src/OpTicX.Engine/Changes/TaskChange.cs` — add `optional` so an absent task is dropped (not NotCompatible); `src/OpTicX.Engine/Catalog/TweakDefinition.cs` `TaskSpec` gains `bool Optional`; `src/OpTicX.Engine/Changes/ChangeFactory.cs` drops an optional task change when `IsEnabled` is null.
- Modify: `catalog-notes/playbook.yml` (two groups, `page: review`).
- Test: `tests/OpTicX.Engine.Tests/ChangeFactoryTests.cs` or `TaskChangeTests.cs`.

**Interfaces:**
- Consumes: `TaskSpec` (`path`, `applied: disabled`, `default: enabled`), `RegistrySpec`.
- Produces: `TaskSpec.Optional`; `ChangeFactory` skips an optional absent task.

- [ ] **Step 1: Write the failing test** `ChangeFactory_DropsAbsentOptionalTask`: a tweak with two optional tasks where one is absent resolves to one task change, not NotCompatible.

```csharp
[Fact]
public void ChangeFactory_DropsAbsentOptionalTask()
{
    // sched reports task A enabled, task B null (absent)
    var changes = factory.Resolve(tweakWithOptionalTasks("A","B"));
    Assert.Single(changes.OfType<TaskChange>());
}
```

- [ ] **Step 2: Run it** — Expected: FAIL (both tasks resolved, or an exception).
- [ ] **Step 3: Add `Optional` to `TaskSpec`** and, in `ChangeFactory`, skip an optional task whose `_sched.IsEnabled(path)` is null before adding the `TaskChange`.
- [ ] **Step 4: Run it** — Expected: PASS.
- [ ] **Step 5: Write the two tweak YAML and their groups.** `telemetry-tasks-off`: tasks `\Microsoft\Windows\Customer Experience Improvement Program\Consolidator`, `...\UsbCeip`, `\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector`, `\Microsoft\Windows\Autochk\Proxy`, all `optional: true`, `applied: disabled`, `default: enabled`. `sleep-study-off`: task `\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem` (`optional: true`) plus registry `Enabled=0`/`1` dword under `HKLM\SYSTEM\CurrentControlSet\Services\EventLog` channels for SleepStudy, Kernel-Processor-Power and UserModePowerService diagnostic logs (see design doc).
- [ ] **Step 6: Run `dotnet test --filter "CatalogValidator|PlaybookGenerator"`** — Expected: PASS.
- [ ] **Step 7: Commit** "feat(catalog): optional scheduled tasks; Sleep Study and telemetry tasks off".

---

### Task 4: Extend NIC power saving (only-if-present driver values)

`nic-power-off` gains five adapter driver-key values that are written only where they already exist.

**Files:**
- Modify: `src/OpTicX.Engine/Catalog/TweakDefinition.cs` `DeviceSpec` gains `bool OnlyIfPresent`; `src/OpTicX.Engine/Changes/ChangeFactory.cs` `ExpandDevice` drops an instance's change when `OnlyIfPresent` and the value is absent.
- Modify: `catalog/network/nic-power-off.yml` — add five `device:` changes (target driver, class `{4d36e972-e325-11ce-bfc1-08002be10318}`, `only-if-present: true`): `AutoDisableGigabit`, `ApCompatMode`, `SipsEnabled`, `ReduceSpeedOnPowerDown`, `DMACoalescing`, each dword applied `0` default `<absent>`.
- Test: `tests/OpTicX.Engine.Tests/ChangeFactoryTests.cs`.

**Interfaces:**
- Consumes: existing `ExpandDevice` (`Enum\...`, target driver).
- Produces: `DeviceSpec.OnlyIfPresent`; an expansion that omits absent values.

- [ ] **Step 1: Write the failing test** `ExpandDevice_OnlyIfPresent_SkipsAbsentValue`: with a net adapter whose driver key lacks `DMACoalescing`, no change is produced for that value; one whose key has it gets a change.
- [ ] **Step 2: Run it** — Expected: FAIL.
- [ ] **Step 3: Implement** — in `ExpandDevice`, when `d.OnlyIfPresent` and `_reg.GetValue(target, d.Name) == null`, skip that instance's change.
- [ ] **Step 4: Run it** — Expected: PASS.
- [ ] **Step 5: Add the five device changes** to `nic-power-off.yml`; update its `does`/`tradeoff` text to mention adapter power-saving properties.
- [ ] **Step 6: Run `dotnet test --filter "CatalogValidator|ChangeFactory"`** — Expected: PASS.
- [ ] **Step 7: Commit** "feat(catalog): nic-power-off also zeroes adapter power-saving driver values when present".

---

### Task 5: Reserved storage off (dism change)

New `reserved-storage` change kind and the Torneo tweak.

**Files:**
- Create: `src/OpTicX.Engine/Changes/ReservedStorageChange.cs`, `catalog/system/reserved-storage-off.yml` (Torneo), `tests/OpTicX.Engine.Tests/ReservedStorageChangeTests.cs`.
- Modify: `TweakDefinition.cs` (`ReservedStorageSpec`, `ChangeSpec.ReservedStorage`), `ChangeFactory.cs` (wire it), `CatalogValidator.cs` (validate the new kind: `applied` ∈ {disabled}, `default` ∈ {enabled}).

**Interfaces:**
- Consumes: `ICommandRunner`.
- Produces: `class ReservedStorageChange : IChange` — `Key => "reserved-storage"`, `Scope.Machine`, `AppliedValue => "disabled"`, `DefaultValue => "enabled"`, `TargetExists()` true, `ReadCurrent()` parses `dism /Online /Get-ReservedStorageState`, `Write(value)` runs `dism /Online /Set-ReservedStorageState /State:<Disabled|Enabled>` accepting exit codes 0 and 3010.

- [ ] **Step 1: Write the failing test** `ReservedStorage_ReadsAndWrites`: a fake runner returning "Reserved storage state: 1 (Enabled)" → `ReadCurrent()=="enabled"`; `Write("disabled")` calls dism with `/State:Disabled`; exit 3010 is treated as success.
- [ ] **Step 2: Run it** — Expected: FAIL.
- [ ] **Step 3: Implement `ReservedStorageChange`** parsing the dism output and mapping values; treat exit 0 and 3010 as ok, throw otherwise.
- [ ] **Step 4: Run it** — Expected: PASS.
- [ ] **Step 5: Wire the spec** in `TweakDefinition`, `ChangeFactory`, `CatalogValidator`; write `reserved-storage-off.yml` (Torneo, `risk: medium`, `type: toggle`) and its playbook group (`page: torneo`).
- [ ] **Step 6: Run `dotnet test --filter "CatalogValidator|ReservedStorage"`** — Expected: PASS.
- [ ] **Step 7: Commit** "feat(engine): reserved-storage change; reserved-storage-off for Torneo".

---

### Task 6: Disable unused devices (pnp-device change) — app-only

New `pnp-device` change (pnputil disable/enable by hardware id) and the two app-only functions.

**Files:**
- Create: `src/OpTicX.Engine/Changes/PnpDeviceChange.cs`, `catalog/system/devices-unused-off.yml`, `catalog/system/devices-timers-off.yml` (both `profiles: []`, `risk: high`, `conditions: [laptop-warn]`), `tests/OpTicX.Engine.Tests/PnpDeviceChangeTests.cs`.
- Modify: `TweakDefinition.cs` (`PnpDeviceSpec { List<string> HardwareIds; }`, `ChangeSpec.PnpDevice`), `ChangeFactory.cs` (`ExpandPnpDevice`: enumerate `Enum`, read each instance's `HardwareID` multi-string, match any substring in `HardwareIds`, one `PnpDeviceChange` per matching present instance), `CatalogValidator.cs`.

**Interfaces:**
- Consumes: `IRegistry` (ConfigFlags + HardwareID), `ICommandRunner` (pnputil).
- Produces: `class PnpDeviceChange : IChange` — `Key => "pnp:" + instanceId`, `AppliedValue => "disabled"`, `DefaultValue => "enabled"`, `ReadCurrent()` reads `Enum\<instance>\ConfigFlags` bit `0x1` (CONFIGFLAG_DISABLED) → `"disabled"`/`"enabled"`, `Write("disabled")` runs `pnputil /disable-device "<instanceId>"`, `Write("enabled")` runs `/enable-device`, each accepting exit 0 and 3010.

Hardware ids (from the design doc): unused = `ROOT\KDNIC`, `ROOT\CompositeBus`, `ACPI\PNP0800`, `PCI\...CC_0C05`, `PCI\...CC_0780`, `PCI\...CC_0580`, `PCI\...CC_0500`, `PCI\...CC_1180`; timers = `ACPI\PNP0103`, `ACPI\PNP0100`, `ACPI\PNP0B00`, `ACPI\PNP0200`, `ACPI\PNP0C04`.

- [ ] **Step 1: Write the failing test** `PnpDevice_DisableEnableByConfigFlags`: fake registry with ConfigFlags 0 → `ReadCurrent()=="enabled"`; `Write("disabled")` runs pnputil `/disable-device` with the instance id; ConfigFlags bit 0 set → `"disabled"`. And `ExpandPnpDevice_NoMatch_Empty`: no instance matches → zero changes (so Detect = NotCompatible, no error).
- [ ] **Step 2: Run them** — Expected: FAIL.
- [ ] **Step 3: Implement `PnpDeviceChange` and `ExpandPnpDevice`.**
- [ ] **Step 4: Run them** — Expected: PASS.
- [ ] **Step 5: Write the two tweak YAML** (`type: toggle`, es/en name/does/tradeoff that warn these are for unused hardware and reversible) and validate.
- [ ] **Step 6: Run `dotnet test --filter "CatalogValidator|PnpDevice"`** — Expected: PASS.
- [ ] **Step 7: Commit** "feat(engine): pnp-device change; app-only devices-unused-off and devices-timers-off".

---

### Task 7: Full Defender removal (TrustedInstaller services) — app-only

New TrustedInstaller runner, `trusted-installer` on `service:`, and the `defender-remove` app-only function.

**Files:**
- Create: `src/OpTicX.Engine/SystemAccess/TrustedInstallerRunner.cs` (`ICommandRunner` that starts the TrustedInstaller service and runs the child as TrustedInstaller), `catalog/security/defender-remove.yml` (`profiles: []`, `risk: high`, `conditions: [tamper-off]`), `tests/OpTicX.Engine.Tests/DefenderRemoveTests.cs`.
- Modify: `TweakDefinition.cs` `ServiceSpec` gains `bool TrustedInstaller`; `ChangeFactory.cs` passes the TrustedInstaller runner to a `ServiceChange` when `spec.TrustedInstaller`; `ServiceChange` unchanged otherwise. Main spec §5.4 line "Los servicios de Defender no se tocan" → amended (see Task 8).

**Interfaces:**
- Consumes: existing `ServiceChange`, `CliContext` (to construct the TrustedInstaller runner once).
- Produces: `ServiceSpec.TrustedInstaller`; a runner that elevates to TrustedInstaller for the named services only.

`defender-remove` changes: the `defender-realtime-off` policy registry values, plus `service:` `WinDefend`, `WdNisSvc`, `WdNisDrv`, `WdFilter`, `WdBoot`, `Sense`, each `trusted-installer: true`, `applied: disabled`, `default: auto` (WdBoot/WdFilter `default: boot`/`system` per their real defaults — read from a clean PC in the smoke test; use the service's documented default).

- [ ] **Step 1: Write the failing test** `DefenderRemove_UsesTrustedInstallerForServices`: the factory builds the Defender service changes with the TrustedInstaller runner, and the registry changes with the normal one; with Tamper Protection on, Detect is NotCompatible (condition `tamper-off`).
- [ ] **Step 2: Run it** — Expected: FAIL.
- [ ] **Step 3: Implement** `ServiceSpec.TrustedInstaller`, the factory wiring, and `TrustedInstallerRunner` (start `TrustedInstaller` service, create the process under its token; this mirrors Atlas/AME and is used only for catalog service names).
- [ ] **Step 4: Run it** — Expected: PASS.
- [ ] **Step 5: Write `defender-remove.yml`** with the policy values and the six services; es/en text stating it needs Tamper Protection off by hand, is reversible, and needs a restart.
- [ ] **Step 6: Reversal test** `DefenderRemove_RevertSurvivesMissingServiceOriginal`: RevertSaved skips a service whose saved original is gone without throwing (already the engine's per-change behavior — assert it for this tweak).
- [ ] **Step 7: Run `dotnet test --filter "CatalogValidator|DefenderRemove"`** — Expected: PASS.
- [ ] **Step 8: Commit** "feat(engine): TrustedInstaller service runner; app-only defender-remove".

---

### Task 8: App wiring, docs, regeneration

Surface the app-only functions where the app lists them, update the spec and smoke test, regenerate review and playbook.

**Files:**
- Modify: whichever view/VM lists app-only functions (as `svchost-split` is listed today) so `devices-unused-off`, `devices-timers-off`, `defender-remove` appear; `docs/specs/2026-11-23-opticxoptimizer-design.md` §5.4 Defender line; `docs/app-smoke-test.md` (new §: the three app-only functions and reserved storage, with the real-PC checks — Defender default service start types, device hardware ids present, dism reboot code); regenerate `docs/catalogo-revision.md` and `out/` via the build tool.
- Test: existing app VM tests for the function list; the smoke test is a manual checklist.

- [ ] **Step 1: Find how app-only functions reach the UI** (grep `svchost-split`) and add the three new ids the same way; if they are data-driven from the catalog, confirm no code change is needed and note it.
- [ ] **Step 2: Amend main spec §5.4** — "solo los toca `defender-remove`, una función de la app que el usuario elige a mano; no se usan trucos para saltarse la Protección contra alteraciones".
- [ ] **Step 3: Add the smoke-test section** for the four high-risk items with their real-PC checks.
- [ ] **Step 4: Regenerate** `dotnet build OpTicX.sln -c Release && dotnet run --project tools/OpTicX.Build -c Release` — Expected: `docs/catalogo-revision.md`, `out/playbook-es`, `out/playbook-en`, `.apbx` rebuilt, no errors.
- [ ] **Step 5: Full suite** `dotnet test OpTicX.sln -c Release` — Expected: all green, 0 warnings.
- [ ] **Step 6: Commit** "feat(app): list new app-only functions; docs and catalog review regenerated".
