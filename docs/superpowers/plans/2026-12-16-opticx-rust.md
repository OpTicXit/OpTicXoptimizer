# OpTicX Rust Implementation Plan

> Native execution in one session, no subagents (author's rule). One commit per task, tests green at each commit.
> Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Faster detection through a Rust core DLL (phase 1), a resident Rust agent for in-game optimizations (phase 2), then the engine and CLI in Rust (phase 3), without breaking updates, backups or the playbook.

**Architecture:**
- `rust/` is a Cargo workspace with two crates. `opticx-core` builds as both a `cdylib` (`opticx_core.dll`, a C ABI with JSON in and out) and an `rlib`. `opticx-agent` is a Windows service binary.
- C# loads the DLL through `RustCore` and falls back to its current code when the DLL is missing or fails.
- Phase 1 is planned to the step. Phases 2 and 3 are planned to the task: their details depend on what phase 1 measures. Before each of them starts, its tasks are expanded in this file.

**Tech Stack:**
- Rust stable on the MSVC targets `x86_64-pc-windows-msvc` and `i686-pc-windows-msvc`;
- crates `windows`, `serde` and `serde_json` only;
- C# net48 with P/Invoke;
- xUnit (existing) and `cargo test`.

**Spec:** `docs/superpowers/specs/2026-12-16-opticx-rust-design.md`

## Global Constraints

- Release asset names, signing key, `update.json` fields and `--self-update <staging> --wait <pid>` stay exactly as they are.
- `backup-machine.json` and `backup-user.json` keep `formatVersion` 1 and the same entry keys.
- `OpTicX.Cli.exe`, its arguments and its exit codes stay exactly as they are; the playbook's `main.yml` calls them.
- Tests never touch the real registry, services, tasks, power plans, BCD, network, desktop, Program Files or ProgramData. Every Rust reader sits behind a trait with a fake.
- No new NuGet packages. Rust crates: only `windows`, `serde` and `serde_json`, unless the author approves another.
- Any Rust failure (missing DLL, panic, timeout, error) makes C# use its current path. The user never sees a difference except speed.
- The Rust toolchain is installed only after the author says yes (decision 1 in the spec).
- Commits use the repo's noreply identity and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **A value Rust formats differently from C#.** Examples: a DWORD that is negative as Int32, a missing value against an empty string, the case of an enum such as `Automatic` against `auto`. The row must show the same state as today. The parity task covers this with a table of tricky values.
2. **A 32-bit Windows, or ARM64 running x64 emulation.** The right DLL must load, or the fallback must take over silently.
3. **A stripped Windows such as miniOS, with no WMI provider for Defender, MMAgent or TCP.** Each item must come back as an error that triggers the C# path for that item only, not a failed batch.
4. **Rust detection hanging**, for example a WMI call stuck on a broken service. The C# call must time out (2 s) and fall back; the app must never freeze.
5. **Updating from 0.9.5 or older to the release with the DLL**, and later from a release with the agent running. The install folder swap must not fail on a locked file.

---

## Phase 1 — Native detector (release 0.10)

### Task 1: Toolchain and workspace

Requires the author's yes for installing rustup.

**Files:**
- Create: `rust/Cargo.toml` (workspace), `rust/rust-toolchain.toml`
- Create: `rust/opticx-core/Cargo.toml`, `rust/opticx-core/src/lib.rs`
- Modify: `.gitignore` (add `rust/target/`)

**Interfaces:**
- Produces: `opticx_core.dll` for x64 and x86.
- Produces: `extern "C" fn opticx_version() -> *const c_char`, a static UTF-8 string such as `"0.10.0"`.

- [ ] **Step 1:** Install rustup with the stable toolchain and add the target `i686-pc-windows-msvc`. Pin the version in `rust-toolchain.toml`.
- [ ] **Step 2:** Write `#[test] fn version_is_semver()`, which asserts that `opticx_version()` parses as `MAJOR.MINOR.PATCH`.
- [ ] **Step 3:** Run `cargo test -p opticx-core`. Expected: FAIL, the function is not defined.
- [ ] **Step 4:** Implement `opticx_version` in `src/lib.rs`, with `crate-type = ["cdylib", "rlib"]`.
- [ ] **Step 5:** Run `cargo test` and `cargo build --release --target x86_64-pc-windows-msvc` and `--target i686-pc-windows-msvc`. Expected: PASS, and both DLLs exist.
- [ ] **Step 6:** Commit `build: Rust workspace with the opticx-core DLL`.

### Task 2: The JSON boundary

**Files:**
- Create: `rust/opticx-core/src/ffi.rs`, `rust/opticx-core/src/request.rs`
- Test: `rust/opticx-core/tests/ffi.rs`

**Interfaces:**
- Produces: `extern "C" fn opticx_detect(request: *const c_char) -> *mut c_char` and `extern "C" fn opticx_free(p: *mut c_char)`.
- Request: `{"items":[{"key":"<IChange.Key>","kind":"registry|service|power|task|appx|defender|tcp|mmagent", ...params}]}`.
- Response: `{"values":{"<key>":{"exists":true,"value":"<string or null>"}},"errors":{"<key>":"<message>"}}`.

- [ ] **Step 1:** Write tests for the error cases:
  - `unknown_kind_is_an_error_for_that_item_only`: two items, one with `kind: "nope"`. One value and one error come back.
  - `bad_json_returns_a_top_level_error`: the response is `{"error": ...}` and nothing crashes.
  - `a_panicking_reader_becomes_an_error`: a test reader that panics comes back as an error entry, and the process lives.
- [ ] **Step 2:** Run them. Expected: FAIL.
- [ ] **Step 3:** Implement the module:
  - `Reader` trait: `fn read(&self, item: &Item) -> Result<Read, String>`.
  - Dispatch by `kind`, with `std::panic::catch_unwind` around each item.
  - Results serialized with `serde_json` and returned as a `CString` that `opticx_free` releases.
- [ ] **Step 4:** Run the tests. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 3: C# bridge with fallback

**Files:**
- Create: `src/OpTicX.Engine/SystemAccess/RustCore.cs`
- Modify: `src/OpTicX.Engine/Engine/TweakEngine.cs`, so `Detect` consults known values first.
- Test: `tests/OpTicX.Engine.Tests/RustCoreTests.cs`

**Interfaces:**
- Produces: `public sealed class RustCore` with:
  - `static RustCore Load(string installDir)`, which returns null when the DLL for `IntPtr.Size` is missing or fails to load;
  - `IReadOnlyDictionary<string, KnownValue> Detect(IReadOnlyList<RustItem> items, TimeSpan timeout)`, which returns an empty result on timeout or error.
- Produces: `public class KnownValue { public bool Exists; public string Value; }` and `public class RustItem { public string Key, Kind; public Dictionary<string,string> Params; }`.
- Produces: `TweakEngine.Known` (`IReadOnlyDictionary<string, KnownValue>`, null by default). `Detect` uses it for a change whose `Key` it contains; otherwise it calls `TargetExists` and `ReadCurrent` as today.

- [ ] **Step 1:** Write the tests:
  - `Load_WithoutTheDll_ReturnsNull`;
  - `Detect_UsesKnownValues_AndReadsTheRest`, with a fake change whose `ReadCurrent` counts calls;
  - `Detect_EmptyKnown_IsTheOldBehavior`.
- [ ] **Step 2:** Run them. Expected: FAIL.
- [ ] **Step 3:** Implement the bridge:
  - `LoadLibrary` on `x64\opticx_core.dll` or `x86\opticx_core.dll`, then `GetProcAddress` with delegates;
  - the call runs on a worker thread with `Wait(timeout)`; a call that hangs is abandoned and the fallback runs;
  - the response is parsed with `DataContractJsonSerializer`, which is already used by `BackupStore`.
- [ ] **Step 4:** Run the tests. Expected: PASS. Run the full suite. Expected: 1453+ pass.
- [ ] **Step 5:** Commit.

### Task 4: Describe each change for Rust

**Files:**
- Create: `src/OpTicX.Engine/Changes/RustDescribe.cs`
- Test: `tests/OpTicX.Engine.Tests/RustDescribeTests.cs`

**Interfaces:**
- Consumes: the concrete change classes (`RegistryChange`, `ServiceChange`, `PowerSettingChange`, `TaskChange`, `AppxChange`, `DefenderExclusionChange`, `TcpGlobalChange`, `MemoryCompressionChange`).
- Produces: `static RustItem RustDescribe.Of(IChange c)`. It returns null for kinds Rust does not read in phase 1: BCD, reserved storage, NVIDIA, devices, DNS and Discord.

- [ ] **Step 1:** Write a test per supported kind, asserting the exact `Kind` and `Params`. For example, a power setting gives the scheme GUID already resolved by C#, plus the subgroup, setting and `ac`/`dc` mode. Add one test asserting null for a `BcdChange`.
- [ ] **Step 2:** Run them. Expected: FAIL.
- [ ] **Step 3:** Implement with a `switch` on type, reading the fields each change already holds.
- [ ] **Step 4:** Run them. Expected: PASS.
- [ ] **Step 5:** Commit.

### Tasks 5–10: One Rust reader per kind

These are six tasks, one commit each. Each task:

- adds `rust/opticx-core/src/readers/<kind>.rs`;
- tests with a fake of the Windows call behind a small trait;
- formats the value **exactly as the C# `ReadCurrent` of that change does**. Read the C# class first and copy its formatting rules into the Rust tests as cases.

| Task | Kind | How it reads | Formatting cases to pin (from the C# class) |
|---|---|---|---|
| 5 | registry | `RegGetValueW`, 64-bit view | dword as unsigned decimal; qword; sz; missing value → `Values.Absent`; missing key → `exists: false` |
| 6 | service | registry `Services\<name>\Start` + `DelayedAutostart` | `auto`, `delayed-auto`, `manual`, `disabled`, `boot`, `system`; missing service → `exists: false` |
| 7 | power | `PowerReadACValueIndex` / `PowerReadDCValueIndex` | decimal string; scheme GUID missing → `exists: false` |
| 8 | task | Task Scheduler COM `ITaskService::GetFolder` / `GetTask` → `Enabled` | `enabled` / `disabled`; missing → `exists: false` |
| 9 | appx | WinRT `PackageManager::FindPackagesForUser("")` once per batch | present or absent by package name, same rule as `AppxChange` (current user, then all users) |
| 10 | defender, tcp, mmagent | WMI: `root\Microsoft\Windows\Defender` `MSFT_MpPreference`; `root\StandardCimv2` `MSFT_NetTCPSetting` and `MSFT_NetOffloadGlobalSetting`; MMAgent through the same CIM class `Get-MMAgent` uses (spike first, then pin it) | the strings the C# parsers produce today; provider missing → error, so C# takes over |

Every task uses the same steps:

- [ ] Write the formatting tests from the table.
- [ ] Run them. Expected: FAIL.
- [ ] Implement the reader.
- [ ] Run them. Expected: PASS.
- [ ] Commit.

### Task 11: Use it in ReadAll

**Files:**
- Modify: `src/OpTicX.App/ViewModels/CatalogViewModel.cs` (`ReadAll`) and `src/OpTicX.App/App.xaml.cs` (load `RustCore` once).
- Test: `tests/OpTicX.Engine.Tests/App/CatalogViewModelTests.cs`

**Interfaces:**
- Consumes: `RustCore.Detect`, `RustDescribe.Of`, `TweakEngine.Known`.

- [ ] **Step 1:** Write the tests:
  - `ReadAll_AsksRustOnce_AndOnlyReadsUnsupportedKindsInCSharp`, with a fake core returning values for half the changes;
  - `ReadAll_RustFails_GivesTheSameRowsAsToday`.
- [ ] **Step 2:** Run them. Expected: FAIL.
- [ ] **Step 3:** Implement: collect the items of every catalog change, make one `Detect` call (timeout 2 s), set `Engine.Known`, run the existing parallel read, and clear `Known` afterwards. A later `Refresh` must read live values.
- [ ] **Step 4:** Run them. Expected: PASS, and the full suite passes.
- [ ] **Step 5:** Commit.

### Task 12: Parity and speed on a real PC (read-only)

**Files:**
- Create: scratch harness only (in the session scratchpad, not committed), reusing the read-only Guard runner from the 0.9.3 startup work.

- [ ] **Step 1:** Run every catalog change through C# `ReadCurrent` and through Rust on this PC, without elevation. Then do it again elevated only if the author agrees.
- [ ] **Step 2:** Expected: 0 differences. Every difference becomes a formatting test in the task that owns the reader, and the fix comes before going on.
- [ ] **Step 3:** Measure `ReadAll`, idle and with 24 busy threads. Expected: under 0.5 s and under 1 s.
- [ ] **Step 4:** Write the numbers in the task's commit message.

### Task 13: Build, package and update path

**Files:**
- Modify: `tools/OpTicX.Build/Program.cs` (`BuildAppLayout`), which runs `cargo build --release` for both targets and copies `x64\opticx_core.dll` and `x86\opticx_core.dll`.
- Modify: `docs/app-smoke-test.md` (new section), `docs/FUNCIONES.md` (how detection works).

- [ ] **Step 1:** Build the release layout and check that both DLLs are inside the zip and both `.apbx`.
- [ ] **Step 2:** In a scratch folder, update from the real 0.9.5 binaries to the new zip with `--self-update`, the same way 0.2.0–0.7.0 were checked before. Expected: the new folder has the DLLs, and the app opens and reads through Rust (log line `core | rust <version>`).
- [ ] **Step 3:** Delete the DLLs from a copy of the layout. Expected: the app works through the C# path (log line `core | fallback`).
- [ ] **Step 4:** Commit. Release 0.10 only after the author's yes.

---

## Phase 2 — OpTicX Agent (release 0.11)

Before starting, these tasks are expanded to step level, using the phase 1 measurements.

| Task | What | Done when |
|---|---|---|
| 14 | `rust/opticx-agent`: a Windows service skeleton on the `windows` crate: start, stop, a 1 s poll loop, logging to `ProgramData\OpTicXoptimizer\agent.log`. It reads `agent.json`. | `cargo test` passes on the config parser with fakes; the service starts and stops in a VM or test PC |
| 15 | Game detection, from the same list the FPS and GameGpu pages use, with process snapshots | tests on a fake process list: start, stay, exit |
| 16 | Feature: game priority High while it runs, restored on exit | restored on game exit, on service stop and after a crash of the agent (state file) |
| 17 | Feature: 0.5 ms timer resolution while a game runs | released on exit; nothing changes when no game runs |
| 18 | Feature: clear standby memory under a RAM threshold, moved from `Tools/StandbyMemory.cs` | at most once per 60 s; never when no game runs |
| 19 | Feature: chosen background apps at Below Normal during the game | each one restored to its own previous priority |
| 20 | App side: an "Agent" section on the Home or Game page with one switch per feature, benefits and drawbacks, install and remove of the service, and the uninstall flow removing it | the toggle installs and removes; uninstall leaves no service |
| 21 | Self-update stops the service before the folder swap and starts it after | the update from 0.10 to 0.11 with the agent running passes on a test PC |
| 22 | Measure: RAM under 5 MB and CPU about 0 % at rest over 10 min | numbers in the commit |

## Phase 3 — Engine in Rust (releases 0.12+)

These tasks are expanded one change type at a time. Each one is a release-sized step.

| Task | What | Done when |
|---|---|---|
| 23 | Backup store in Rust: reads and writes `formatVersion` 1 byte-compatible with `BackupStore.cs` | a round trip of files written by C# gives the same entries; C# reads files written by Rust |
| 24+ | Apply and revert per change type (registry first, then service, power, task, appx, …), each behind the same fallback | a parity test on fakes shows the same writes and backups as C# for apply, revert and restore-defaults |
| last | `OpTicX.Cli.exe` in Rust, with the same arguments and exit codes | every call in the generated `main.yml` gives the same exit code and log lines against fakes; the playbook installs on a test PC |

## Phase 4 — Interface decision

This is not a task: measure WPF startup after phase 3 and bring the numbers to the author.
