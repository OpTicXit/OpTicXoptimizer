<div align="center">

# ⚡ OpTicXoptimizer

**Windows gaming optimization that is transparent and 100% reversible.**

Every change tells you what it does and what you give up. Every change can be undone to the value you had.
Nothing leaves your PC less secure without warning you. **It is free**: no payments, no subscription, no account.

![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)
![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)
![AME Wizard](https://img.shields.io/badge/install-AME%20Wizard-ff6b35)
![Status](https://img.shields.io/badge/status-in%20development-yellow)
![Tests](https://img.shields.io/badge/tests-1528%20passing-brightgreen)
![Languages](https://img.shields.io/badge/languages-ES%20%7C%20EN-blue)

[Español](README.md) · **English**

</div>

---

## What is it?

OpTicXoptimizer has two parts:

1. **An AME Wizard playbook**, like AtlasOS or ReviOS. It applies one of five profiles: **Safe**, **Competitive**, **Extreme**, **Tournament** or **Hardcore**.
2. **OpTicXoptimizer menu**, an app that stays installed. It shows the **full catalog** of optimizations, **detects which ones are applied** and lets you apply or revert each one at any time. It also has screens for **advanced power settings**, the **mouse tester**, **drivers** (see them and delete old ones no device uses, with a backup) and **overclock** (CPU and RAM guides, memory tweaks and step-by-step GPU raising with MSI Afterburner). Every Catalog entry says what you gain and what you lose.

   It also analyzes your PC to work out its power limits, and has pages for **privacy**, **services**, **debloat**, **programs** (with winget), **cleanup**, **repairs**, **diagnostics** and a **log** to undo each change. The **Graphics** page shows only the settings for your card; the **FPS meter** and **driver latency** tell you whether a change helped. **USB Hz** raises how often controllers, mice and keyboards are read, with a third-party driver OpTicX downloads from its author's page.

## Why it is different

| | Typical tweak packs | OpTicXoptimizer |
|---|---|---|
| Explains each change | Rarely | ✅ What it does and what you lose, in Spanish and English |
| Revert | To a made-up "default", or not at all | ✅ To the **exact value you had before** |
| Detects what is applied | ❌ | ✅ Real state of every function |
| Security (Defender, mitigations, VBS) | Turned off silently | ✅ Never without your explicit consent |
| Asks you to disable your antivirus to install | Common | ✅ Not needed |
| Irreversible changes (removing components) | Frequent | ✅ None; only the cleanup deletes files, and it asks first |

## Profiles

| Profile | For | Includes |
|---|---|---|
| 🟢 **Safe** | Everyone | Tweaks that take nothing away: Game DVR, MMCSS, network throttling, HAGS, power plan… |
| 🟡 **Competitive** | Players who want more | Safe + services a gaming PC doesn't use, USB/CPU/network power saving… |
| 🟠 **Extreme** | Those who accept the risk | Competitive + CPU mitigations and core isolation, with a dedicated warning |
| 🔴 **Tournament** | A PC dedicated to gaming | Extreme + no SmartScreen or UAC prompts, manual updates, ready for 8000 Hz peripherals. Defender, the Store and Game Pass keep working |
| ☠️ **Hardcore** | Benchmarks, LAN, offline | Tournament + settings that add no speed (hide Windows Security, unticked). Defender, the Store and Game Pass keep working |

Before anything is applied you see **the grouped list of changes with their warnings**, and you can untick what you don't want.
No profile turns Defender off: **Extreme** only adds exclusions for game folders. No profile breaks the Store, the Xbox app, Game Pass or anticheats: core isolation comes unticked because some anticheats require it. Windows Update goes manual in Tournament. Pausing it from the app with any profile is planned. Each comes with its own warning, and everything can be reverted from the app.

## How it works

```mermaid
flowchart LR
    A[catalog/*.yml<br/>one function per file] --> B[Validator]
    B --> C[Engine]
    C -->|saves the original value| D[(Backups)]
    C --> E[Registry · Services · Tasks<br/>bcdedit · Power]
    F[AME playbook] -->|OpTicX.Cli| C
    G[OpTicXoptimizer menu] --> C
```

- **Catalog:** each optimization is a YAML file with ES/EN texts, risk level, applied value, **Windows factory default** and sources.
- **Engine:** detects, applies and reverts. It saves the previous value before changing anything and never writes before that backup is saved.
- **Self-protection:** always calls Windows executables by full path and from protected folders, protects its data folder against non-admin users, and validates the catalog before touching anything.

## Project status

- [x] Design and analysis of existing packs
- [x] **Engine** (detect / apply / revert, backups, command line)
- [ ] **OpTicXoptimizer menu** app (WPF, Spanish/English)
- [ ] AME Wizard **playbook** (ES and EN) + virtual machine testing
- [ ] **Full catalog** with measured values
- [ ] Landing page

## Build and test

Requirements: Windows 10/11, [.NET SDK](https://dotnet.microsoft.com/download) 8 or later (to build) and .NET Framework 4.8 (included with Windows).

```powershell
dotnet build OpTicX.sln
dotnet test tests/OpTicX.Engine.Tests
```

The tests **do not modify your system**: they use in-memory fakes and temporary folders.

> ⚠️ `OpTicX.Cli.exe` requires administrator rights and **does change the system**. Only try it in a virtual machine.

```powershell
OpTicX.Cli.exe --catalog .\catalog --detect
OpTicX.Cli.exe --begin
OpTicX.Cli.exe --catalog .\catalog --prepare --profile competitivo
OpTicX.Cli.exe --catalog .\catalog --apply-group network --profile competitivo
OpTicX.Cli.exe --finish
OpTicX.Cli.exe --catalog .\catalog --revert-all
```

- `--install` copies the app to `C:\Program Files\OpTicXoptimizer` and registers it in Installed apps (used by the playbook).
- `--begin` and `--finish` open and close a playbook session. `--prepare` stores the chosen profile in it.
- `--apply-group` without a `--prepare` of the same profile in the session changes nothing: it prints `skip` and exits with `0`.

Exit codes: `0` ok · `1` some functions failed · `2` usage error · `3` invalid catalog or unexpected error.

## Build the playbook

```powershell
dotnet build OpTicX.sln -c Release
dotnet run --project tools/OpTicX.Build -c Release
```

Output goes to `out/` (`playbook-es/`, `playbook-en/` and, if 7-Zip is installed, `OpTicXoptimizer-ES.apbx` and `-EN.apbx`). Creating the `.apbx` needs 7-Zip; the password `malte` is AME's public one. The `.apbx` is not signed.

## Layout

```
catalog/                 one optimization per YAML file
src/OpTicX.Engine/       engine: catalog, changes, backups, compatibility, CLI
src/OpTicX.Cli/          executable called by the playbook
tests/                   automated tests (xUnit)
docs/                    design and build plan
```

## Disclaimer

OpTicXoptimizer changes Windows settings. It creates a restore point and saves your original values before every change, but use it at your own risk and, while it is in development, **only on test machines**.

## License

All rights reserved. You may read the code, but not copy, modify or redistribute it without the author's written permission. See [LICENSE](LICENSE).

The Inter, JetBrains Mono and Plus Jakarta Sans fonts belong to their authors and are included under the SIL Open Font License 1.1 (see [the licence texts](src/OpTicX.App/Fonts)).

The landscape wallpapers are CC0 (public domain) photographs, and the fantasy and anime paintings are by David Revoy ([peppercarrot.com](https://www.peppercarrot.com), CC BY 4.0, one of them CC BY-SA 4.0). The details are in [CREDITS.txt](assets/wallpapers/CREDITS.txt).

## Updates

The app looks for new versions in this repository's Releases when it opens and with the "Check for updates" button. It only installs packages signed with the OpTicX key.
