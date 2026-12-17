# OpTicX in Rust, piece by piece — design

Status: draft for the author's review (2026-12-16). Nothing is built yet.

## Intent

The author wants OpTicX to **open faster, detect faster and work better**, and to use Rust to **add optimizations that are not practical today**.

What was measured before deciding:

- Most of the ~2 s catalog read is spent starting external programs, not running C#. PowerShell alone costs 0.3–0.5 s per start. The others are powercfg, bcdedit, dism, sc and netsh.
- Nine change types read their state this way: Appx, Bcd, DefenderExclusion, Dns, MemoryCompression, PowerScheme, PowerSetting, ReservedStorage, Service and TcpGlobal.
- WPF and .NET Framework startup costs about 0.5 s. That part is the language's.

So the speed gain comes from **asking Windows directly** instead of through programs. The new-feature gain comes from a **tiny resident process** that can run all the time; keeping the C# app open all the time would cost too much memory.

## Goals

1. Catalog detection in **under 0.5 s** on an idle PC, down from about 2 s. It must give exactly the same results as today.
2. A resident **OpTicX Agent** written in Rust, using **under 5 MB of RAM** at rest, that applies optimizations while a game runs and undoes them when it closes.
3. Over time, the whole engine in Rust (apply, revert, backups, CLI), with the same behavior.
4. Every phase can be published on its own, and each one is measured before and after.

## Non-goals

- The interface stays WPF. Rewriting it (Slint, Tauri) is a separate decision after phase 3, made with measurements in hand.
- No kernel driver of our own; that veto stays. No new vetoed options come in through the agent: IPv6, RSS, offloads, csrss and the rest stay vetoed.
- The catalog YAML is not rewritten. It stays as data that both languages read.

## Anti-goals: a failure even if it "works"

- An installed version, including 0.2.0, cannot update to the new one.
- A user who updates can no longer undo what the C# version applied, because the backup format was broken.
- The AME playbook breaks: `OpTicX.Cli.exe` arguments, exit codes or file names change.
- Rust detection gives a different answer from C# for any option, so a row shows "applied" when it isn't.
- The agent slows the PC, fights the user, or stays running after OpTicX is uninstalled.

## Constraints (copied from the author's standing rules)

- **Updates:** release asset names, the signing key, the `update.json` fields and `--self-update <staging> --wait <pid>` do not change. Self-update replaces the whole install folder, so new files reach users by themselves.
- **Backups:** `backup-machine.json` (ProgramData) and `backup-user.json` (LocalAppData) keep `formatVersion` 1 and the same keys.
- **Tests:** tests never touch the real registry, services, tasks, power plans, BCD, network, desktop, Program Files or ProgramData. Rust follows the same rule: every Windows access sits behind a trait with a fake for tests.
- **Dependencies:** no new NuGet packages. Rust crates kept to a short list the author approves (see Decisions).
- **Privacy and process:** commits use the noreply identity and end with the Co-Authored-By line. Nothing is published without the author's yes for that version.
- **Work style:** no subagents; native execution in one session.

## Approaches considered

| | What | Trade-off | Verdict |
|---|---|---|---|
| A | **Rust piece by piece**: a Rust core DLL and a Rust agent, called from the current WPF app, replacing the engine module by module | Each step ships and is measured. The update, backup and playbook paths are never at risk. Two languages live side by side for a while. | **Chosen by the author** |
| B | Full rewrite in Rust, interface included | Lightest end result, but months with no release, a different look, and all 1453 tests rewritten | Rejected |
| C | No Rust: replace PowerShell in C# | Gives almost the same detection speed, but no lightweight resident process | Rejected |

## How it fits together

```
OpTicXoptimizer.exe (WPF, C#)  ──P/Invoke──►  opticx_core.dll (Rust, C ABI, JSON in/out)
        │                                         ▲
        │ writes agent.json                       │ same crate
        ▼                                         │
OpTicX.Agent.exe (Rust, Windows service) ─────────┘
OpTicX.Cli.exe (C# now; Rust in phase 3, same arguments)
```

- **Core DLL:** `opticx_core.dll` is built for x64 and x86. It lives in `x64\` and `x86\` inside the install folder, and C# loads the one that matches the process. The C ABI takes UTF-8 JSON and returns UTF-8 JSON, plus a function to free the result. A panic is caught at the boundary and returned as an error. **If the DLL is missing or fails, C# uses its current code path.** That fallback stays until phase 3 is done.
- **Agent:** `OpTicX.Agent.exe` is a Windows service running as LocalSystem, off by default. The app installs it only when the user turns on a feature, and removes it on uninstall. Its settings live in `ProgramData\OpTicXoptimizer\agent.json`, written by the app. Before replacing the install folder, self-update stops the service and starts it again afterwards.

## Phases

### Phase 1 — Native detector (release 0.10)

- Rust reads, without starting any program:
  - registry values;
  - service start types;
  - power setting values, with `PowerReadACValueIndex` and `PowerReadDCValueIndex`;
  - scheduled task state, through Task Scheduler COM;
  - Appx packages, through `PackageManager`;
  - Defender preferences, TCP global settings and memory compression, through WMI.
- BCD and reserved storage stay on their current path unless a spike proves a direct read gives the same answer.
- `CatalogViewModel.ReadAll` makes one Rust call with every change it needs. Each change uses the Rust value when one comes back and its own `ReadCurrent` when it doesn't.
- **Acceptance:**
  - A read-only parity run on a real PC gives 0 differences across all catalog rows.
  - `ReadAll` takes under 0.5 s idle and under 1 s with 24 busy threads.
  - Updating from 0.9.5 works.

### Phase 2 — OpTicX Agent (release 0.11)

The agent watches for games, using the same game list the Fps and GameGpu pages use. While a game runs, it can:

- **raise the game's process priority** to High (never Realtime) and give it back when the game closes;
- **request 0.5 ms timer resolution**, while the game runs only;
- **clear the standby memory list** when free RAM drops under a threshold. The `StandbyMemory` code that exists today moves to Rust;
- **lower selected background apps to Below Normal** while the game runs, and give their priority back afterwards. Apps are never closed.

Each feature is a separate switch with honest benefits and drawbacks, following the author's rule for risky options. All of them are off by default.

Acceptance:
- under 5 MB of RAM and about 0 % CPU at rest;
- every change is undone when the game closes or the service stops;
- the agent is removed on uninstall;
- the service is stopped and started again around self-update.

### Phase 3 — Engine in Rust (releases 0.12+)

Apply and revert for each change type move to Rust one type at a time. Each one gets a parity test against the C# version on fakes, and the same backup file format.

The last step replaces `OpTicX.Cli.exe` with a Rust binary that has the same name, arguments and exit codes. It is checked against the playbook's generated `main.yml` calls.

### Phase 4 — Interface decision (no commitment)

Measure WPF startup after phases 1–3. If it is still the main cost, run a separate brainstorm on a Rust interface. It is not part of this plan.

## Decisions the author must make (before phase 1 starts)

1. **Install the Rust toolchain on this PC** (rustup, stable, MSVC target). The Visual Studio 18 C++ tools are already installed. This is a download and needs a yes.
2. **Crates:**
   - phase 1: `windows`, Microsoft's official bindings; `serde` and `serde_json`, the standard JSON crates;
   - phase 2: nothing more, because the service runs on `windows` directly.

   Nothing else without asking.
3. **Agent as a Windows service.** A service starts before login and can clear standby memory without a prompt. The alternative is a task at logon: simpler, but it starts later and needs the user logged in.

## Calls made by Claude (correct any)

- Phase 1 ships alone as 0.10 so the speed gain reaches users early.
- The DLL uses JSON at the boundary instead of C structs: slower by microseconds, but much safer to change.
- The agent features above are a starting list, chosen because they need a process that is always running.

## Left to the builder

- Internal Rust module layout, error types and naming.
- Exact WMI queries per reader, as long as the parity run passes.
- The JSON field names of the request and response, as long as both sides have tests.
