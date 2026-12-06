# OpTicX updates, desktop shortcut and public repo — Implementation Plan (plan 12)

> **For agentic workers:** executed natively by Claude (author's choice), one final whole-branch review on the most capable model. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Users get a desktop shortcut, a signed in-app updater from GitHub Releases, and an "update the PC" review after updating; the repo goes public with a clean history.

**Architecture:** Engine gets `OpTicX.Engine.Update` (manifest, signature, safe unzip, checker, self-update swap). The CLI gets `--self-update`. The App gets an update button, a silent check, a Home banner and reuses the existing profile review for "Actualizar el equipo". tools/OpTicX.Build gets `--make-update-key` and `--release`.

**Tech Stack:** C# net48, WPF MVVM, xUnit. Framework-only additions: `System.IO.Compression`, `System.IO.Compression.FileSystem` (framework references, not NuGet), `DataContractJsonSerializer` (already referenced via System.Runtime.Serialization), `RSACryptoServiceProvider`.

**Spec:** docs/specs/2026-12-06-opticx-update-design.md

## Global Constraints

- Version `0.2.0` in Directory.Build.props. Release tag `v0.2.0`.
- Release assets: `OpTicX-<version>.zip`, `update.json`, `update.json.sig` (+ the two `.apbx`).
- `update.json` = `{ "version", "zip", "sha256", "notes": { "es", "en" } }`; sha256 lowercase hex; sig = Base64 RSA-SHA256 (PKCS#1 v1.5) over the exact bytes of update.json.
- RSA 3072; two public keys (primary + spare) embedded as resource `UpdatePublicKey.xml`; either one verifies.
- Private keys `update-private.xml`, `update-private-spare.xml` in `%USERPROFILE%\.opticx\`; never overwritten; never in the repo (`.gitignore`: `*.private.xml`, `update-private*.xml`).
- API: `https://api.github.com/repos/OpTicXit/OpTicXoptimizer/releases/latest`, `User-Agent: OpTicX`, TLS 1.2, timeout 15 s, no user data.
- Downloads to `%ProgramData%\OpTicXoptimizer\updates\<version>\`, staging in `...\staging\`.
- `--self-update <staging> --wait <pid>`: waits ≤ 60 s for no OpTicXoptimizer.exe / other OpTicX.Cli.exe running from the install dir; rename to `OpTicXoptimizer.old`; `Installer.Install(staging)`; relaunch with `--after-update`; on failure restore `.old` and relaunch old.
- Desktop: `OpTicX.lnk` in CommonDesktopDirectory.
- Nothing installs or applies without a button press. Tests never touch network, Program Files, real ProgramData, registry or desktop. No new NuGet packages. es/en text is the project's own. No personal data in committed files.

## Review Focus

1. Manifest signed but zip swapped → sha mismatch must reject before extracting.
2. Release missing one of the three assets → "no update", not an error.
3. Tag like `v0.2` or `beta` → System.Version parse failure → no update, no crash.
4. Self-update when the app is still running after 60 s → nothing touched, old relaunched.
5. Silent check with no network → nothing shown, no exception reaches the UI thread.

---

### Task 1: Version 0.2.0 + desktop shortcut

**Files:** Modify `Directory.Build.props`, `src/OpTicX.Engine/Install/Installer.cs`, `.gitignore`; Test `tests/OpTicX.Engine.Tests/InstallerTests.cs` (existing).

- [ ] Test `Install_CreatesDesktopShortcut` / `Uninstall_DeletesDesktopShortcut`: fake IShortcuts records `<desktopDir>\OpTicX.lnk` created/deleted.
- [ ] Add `desktopDir` ctor parameter after `startMenuDir`; `CreateDefault` passes `CommonDesktopDirectory`; update existing callers/tests.
- [ ] Version 0.2.0; `.gitignore` adds `*.private.xml`, `update-private*.xml`.
- [ ] `dotnet test tests/OpTicX.Engine.Tests` green; commit.

### Task 2: Manifest, signature, safe unzip

**Files:** Create `src/OpTicX.Engine/Update/UpdateManifest.cs`, `UpdateSignature.cs`, `SafeZip.cs`; csproj framework refs; Test `tests/OpTicX.Engine.Tests/UpdateSignatureTests.cs`.

**Produces:**
- `UpdateManifest { string Version, Zip, Sha256; Dictionary<string,string> Notes; static UpdateManifest Parse(byte[] json); byte[] ToJson() }`
- `UpdateSignature { static string Sign(byte[] data, string privateXml); static bool Verify(byte[] data, string sigBase64, IEnumerable<string> publicXmls); static (string priv, string pub) NewKey(); static IReadOnlyList<string> EmbeddedPublicKeys() }` — Verify returns false on malformed Base64.
- `SafeZip.Extract(string zip, string destDir)` throws `InvalidDataException` on rooted names or any segment `..`; `static string Sha256(string file)`.

- [ ] Tests: valid sign/verify; one byte changed in data → false; in sig → false; other key → false; spare key verifies; zip with `../x` and `C:\x` entries throws and writes nothing outside dest; parse round-trip.
- [ ] Implement; embedded resource placeholder `UpdatePublicKey.xml` = `<keys/>` (real keys in Task 7). Format: `<keys><RSAKeyValue>…</RSAKeyValue><RSAKeyValue>…</RSAKeyValue></keys>`.
- [ ] Tests green; commit.

### Task 3: Checker

**Files:** Create `src/OpTicX.Engine/Update/UpdateChecker.cs` (+ `IUpdateSource`, `GitHubUpdateSource`, `ReleaseInfo`); Test `UpdateCheckerTests.cs`.

**Produces:** `ReleaseInfo { string Tag; Dictionary<string,string> Assets /*name→url*/ }`; `IUpdateSource { ReleaseInfo Latest(); byte[] Download(string url); }`; `UpdateChecker(IUpdateSource, Version current)`; `AvailableUpdate Check()` → null or `{ Version Version, string ZipUrl, ManifestUrl, SigUrl }`.

- [ ] Tests: newer with 3 assets → update; equal/older → null; `beta`/empty tag → null; missing sig asset → null; source throws → exception propagates (caller decides silence).
- [ ] GitHubUpdateSource with HttpWebRequest per Global Constraints, JSON via DataContractJsonSerializer (`tag_name`, `assets[].name`, `assets[].browser_download_url`). Not unit-tested (network).
- [ ] Green; commit.

### Task 4: Download/verify/stage and self-update swap

**Files:** Create `src/OpTicX.Engine/Update/UpdateInstaller.cs`, `SelfUpdate.cs`; Modify `src/OpTicX.Engine/Cli/Cli.cs` (`--self-update` before the catalog check, validated as `--self-update <dir> --wait <int>`); Test `UpdateInstallerTests.cs`, `SelfUpdateTests.cs`.

**Produces:**
- `UpdateInstaller(IUpdateSource, string updatesRoot, IEnumerable<string> publicKeys)`; `string Stage(AvailableUpdate u)` → staging dir; throws `UpdateRejectedException(reason)` with reason `"signature"`, `"hash"`, `"version"`, `"zip"`; deletes the version folder on rejection.
- `SelfUpdate(string installDir, Func<string, Installer-like Action>, Func<bool> appRunning, Action<string,string> launch, Action<int> sleepMs)`; `int Run(string staging, int pid)`: 0 ok, 1 restored, 2 aborted (still running).
- [ ] Tests: good stage; tampered manifest/sig/zip/version mismatch each rejected and folder deleted; SelfUpdate success (old removed, launch new with `--after-update`), install throws → `.old` restored + launch old, appRunning stays true → 2, nothing renamed.
- [ ] Green; commit.

### Task 5: Build tool `--make-update-key` and `--release`

**Files:** Modify `tools/OpTicX.Build/Program.cs`; Create `tools/OpTicX.Build/Release.cs`.

- [ ] `--make-update-key [folder]` (default `%USERPROFILE%\.opticx`): refuses if either private file exists; writes both privates and `src/OpTicX.Engine/Update/UpdatePublicKey.xml` with both public keys.
- [ ] `--release --key <private.xml> [--notes-es t --notes-en t]`: requires prior `dotnet build -c Release`; builds the Executables layout (shared helper with playbook path) into `out/release/app`, zips to `out/release/OpTicX-<ver>.zip`, writes `update.json` + `.sig`; verifies its own signature with the embedded keys before finishing (fails if the build lacks the key).
- [ ] Unit-free (thin over Task 2); smoke by running in Task 7. Commit.

### Task 6: App UI

**Files:** Modify `MainViewModel.cs`, `MainWindow.xaml` (sidebar footer), `SettingsViewModel.cs`/`SettingsView.xaml` (Aplicación), `HomeViewModel.cs`/`HomeView.xaml` (banner), `App.xaml.cs` (`--after-update`), `Strings.es.xaml`, `Strings.en.xaml`; Test `MainViewModelTests.cs`.

- [ ] MainViewModel gets optional `Func<UpdateChecker> checkerFactory`, `Action<AvailableUpdate> startInstall`. Properties `Update` (AvailableUpdate or null), `UpdateStatus` text, commands `CheckUpdates`, `InstallUpdate` (CanExecute: Update != null && !runner.IsBusy). `NotificationCount` adds 1 when Update != null.
- [ ] Silent check: after load, `Task.Delay(3000)` then check on a worker thread, exceptions swallowed; button check shows "Ya tienes la última versión" / error text.
- [ ] Install: Stage on worker; rejection → toast with reason text; success → copy CLI+DLLs to temp, launch `--self-update <staging> --wait <pid>` elevated-inherited, Shutdown.
- [ ] `--after-update`: navigate to Profiles and `OpenReviewFor(installed profile from profile.txt)`; no profile → toast "No hay nada que actualizar en el equipo". Ruling: reuse the profile review as-is (spec §5).
- [ ] Home banner bound to `Update`: "Hay una versión nueva ({0}) · Instalar ahora".
- [ ] Tests (fake checker): newer → Update set & count +1; checker throws silently → Update null, no exception; InstallUpdate disabled while busy. Strings parity test green. Commit.

### Task 7: Key, docs, public repo, Release

- [ ] Run `--make-update-key`; rebuild Release; run `--release` (verifies signature); build playbook.
- [ ] `LICENSE` (all rights reserved, own text), README line, smoke test §20.
- [ ] Checks: `git log --all -- analisis` empty; history grep for the real email, the Windows username, `C:\\Users\\` in blobs and messages → clean or fixed.
- [ ] Final review (opus) + fixes; merge to main.
- [ ] **Stop: ask the author** before rewrite+force push+public.
- [ ] Rewrite author/committer to noreply on all refs; force push; `gh repo edit --visibility public`; `gh release create v0.2.0` with assets.
