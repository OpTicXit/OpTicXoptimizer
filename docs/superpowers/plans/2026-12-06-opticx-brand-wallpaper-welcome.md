# OpTicX brand, wallpaper and welcome — Implementation Plan (plans 10 + 11)

> Executed natively by Claude (author's choice for plan 12, kept to save tokens); one final review on the most capable model.

**Goal:** the "Cristal X" brand drawn in vectors (isotype, logotype, variants, PNG, ICO, splash), the official wallpaper in 3 sizes, the wallpaper option in the playbook with backup/restore, Ajustes → Personalización de Windows, and the welcome panel.

**Spec:** docs/specs/2026-12-05-opticx-redesign-design.md §4–§6, §8, "Decisiones tras la revisión del constructor".

## Global Constraints
- Colors: facets top `#08C9F5`, right `#168BFF`, bottom `#7655F7`, left `#1F5FE0`; background `#080D1B`, secondary `#0D1630`. Brand gradient cyan → blue → violet, diagonal.
- Letters are own geometric paths, no font. No third-party assets.
- PNG 16, 24, 32, 48, 64, 128, 256, 512 (transparent); ICO 16, 20, 24, 32, 40, 48, 64, 256; flat isotype at ≤ 24 px.
- Wallpaper JPEG q95 at 3840×2160, 2560×1440, 1920×1080; left half and centre dark; no text or logo.
- Wallpaper files, backup, state and `settings.txt` (`keep-wallpaper=1`) live in `%LocalAppData%\OpTicXoptimizer`. Fill mode `WallpaperStyle=10`, `TileWallpaper=0`.
- Tests never change the real wallpaper, registry or desktop.

## Rulings (Claude)
- The playbook choice travels in the existing session file: a `--want-wallpaper` action (option `wallpaper`) appends a `wallpaper` line; `--finish` reads it before deleting the session; `SkipsUnprepared` compares only the first line. Reason: AME has no proven negated `option`, and running `--finish` twice would rewrite the notes.
- The "generated matches committed" test checks sizes, transparency and the ICO directory, not bytes: WPF rendering can differ by a pixel between machines.
- The welcome marker is `welcome.txt` (`key=value` lines) in the per-user folder, written by `--finish`.

## Tasks
1. **Brand vectors** `assets/brand/Brand.xaml` (isotype main/flat/mono, logotype, wallpaper) + `assets/brand/README.md`; App merges it and the sidebar uses the real isotype.
2. **`--render-brand`** in OpTicX.Build (STA, RenderTargetBitmap): PNGs, ICO, wallpapers into `assets/brand/`; committed outputs; test of sizes/alpha/ICO entries. App: `ApplicationIcon`, `SplashScreen`, window icon.
3. **WallpaperStore** (Engine): backup (registry values + copy of `TranscodedWallpaper`, never overwriting a backup with OpTicX's own wallpaper), apply (pick size ≥ primary screen, copy 3 files to the user folder), restore, status, keep-wallpaper; fakes for registry, `SystemParametersInfo` and screen size. Tests per spec §8.
4. **CLI + playbook**: `--want-wallpaper`; `--finish` applies when chosen and not kept, writes notes line and `welcome.txt`; `--revert-all` restores the wallpaper; playbook page with one checkbox (checked) + action; Executables ship the wallpapers; notes text es/en.
5. **App**: Ajustes → Personalización de Windows (preview, status, resolution and size, Apply, Restore, Keep); welcome panel on first open after `--finish` (honest when errors); strings es/en; smoke test §21.
6. Final review, fixes, merge locally.
