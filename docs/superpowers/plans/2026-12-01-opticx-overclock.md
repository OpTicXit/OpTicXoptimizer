# Apartado Overclock (plan 6): plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** una pantalla "Overclock" que detecta procesador, placa, RAM, gráfica y tipo de equipo; explica qué se puede subir; sube la gráfica por pasos a través de MSI Afterburner con prueba de estabilidad; da guías de BIOS para RAM y CPU; y aplica las comprobaciones de memoria de Windows según la RAM.

**Architecture:**
- **Motor** (`src/OpTicX.Engine/Overclock/`):
  - lectura del hardware por WMI detrás de una interfaz, más el análisis de CPU y RAM;
  - contenido (patrones y guías) en `catalog-notes/overclock.yml`;
  - las comprobaciones de memoria como `IChange` nuevos, que reutilizan `TweakEngine.SetValue/RevertValue`, de modo que el valor original queda guardado;
  - la memoria compartida de control de Afterburner (MACM 2.x) detrás de una vista de bytes, para poder probarla sin Afterburner;
  - un "stepper" que decide el siguiente paso y guarda el estado en `%ProgramData%\OpTicXoptimizer`.
- **App:** `OverclockViewModel`/`OverclockView`, con el patrón de Drivers y Energía.

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, WPF, xUnit, YamlDotNet, `System.Management` (WMI, ya referenciado), `System.IO.MemoryMappedFiles` y `System.Diagnostics.Eventing.Reader` (del framework). Sin paquetes nuevos.

**Spec:** `docs/specs/2026-12-01-opticx-overclock-design.md`, que complementa `docs/specs/2026-11-23-opticxoptimizer-design.md`.

**Punto de control obligatorio:** al terminar la Task 4, **el autor** ejecuta la prueba de Afterburner en un PC con Afterburner y una gráfica compatible (spec §5.2: "si falla, se para y se replantea"). El controlador **para y pregunta** antes de la Task 5. Si la prueba falla, las Tasks 5–7 se replantean.

**Fuera de este plan:**
- La aprobación del contenido por el autor (guías y patrones; se genera la revisión).
- La prueba completa en el PC real (spec §6 → `docs/app-smoke-test.md` §16).

## Global Constraints

- net48, `Prefer32Bit` false, sin paquetes NuGet nuevos. `dotnet build OpTicX.sln` con 0 advertencias y todos los tests en verde.
- **Nunca se escriben** campos de voltaje (`*Voltage*`), de ventilador (`*Fan*`), la curva V/F ni `ThermalPrioritize` en la memoria de Afterburner. Solo se escriben `CoreClockBoostCur`, `MemoryClockBoostCur`, `CoreClockCur` y `MemoryClockCur` (solo si la gráfica no tiene "boost"), `PowerLimitCur` y `ThermalLimitCur`. Cada valor queda siempre dentro de [Min, Max] de esa misma entrada.
- No se carga ningún driver del núcleo, no se incluye Afterburner y no se descarga nada. La página oficial se abre en el navegador: `https://www.msi.com/Landing/afterburner/graphics-cards`.
- OpTicX nunca activa "aplicar al iniciar Windows" de Afterburner.
- Pasos iniciales (pendientes de aprobación del autor): núcleo +15 MHz (15000 kHz) y memoria +50 MHz (50000 kHz). En portátil, el núcleo igual (NVIDIA mueve el núcleo en saltos de unos 15 MHz) y la memoria a la mitad (25000 kHz).
- **En portátil:**
  - no se tocan los límites de energía y temperatura;
  - no se sube nada con batería.
- Estado y copias en `%ProgramData%\OpTicXoptimizer`, con `SecureDataDirectory.Ensure` antes de cada acceso.
- Todo texto visible en ES y EN. Cada cambio queda en el registro (`CliContext.Log`).
- Regex en límites de confianza: anclados `\A…\z`, `[0-9]` y `CultureInvariant`.
- La pantalla no entra en la playbook. La única entrada de CLI nueva es la sonda `--macm-probe` (Task 4).

## Review Focus

1. **La memoria MACM no existe, o tiene firma, versión o tamaños que no cuadran:** la sección Gráfica queda en solo lectura con "versión de Afterburner no compatible" y nunca escribe. Test en Task 4.
2. **Afterburner no procesa la orden** (el campo `Command` no vuelve a 0 a tiempo): no se marca el paso como aplicado y se informa. Test en Task 4.
3. **Un valor pedido fuera de [Min, Max]**, o una entrada sin el bit de control: se rechaza sin escribir nada. Test en Task 4.
4. **Reinicio del driver de pantalla o apagado inesperado después de un paso:** al abrir, ese paso queda fallido, se vuelve al último estable y no se proponen más subidas de ese ajuste. Test en Task 5.
5. **Portátil con batería:** no hay botón para subir paso. Si se desenchufa en mitad de la prueba, el paso queda "interrumpido" y no cuenta ni como estable ni como fallido. Test en Task 5.

---

### Task 1: Detección del hardware y análisis

**Files:**
- Create: `src/OpTicX.Engine/Overclock/HardwareInfo.cs`, `src/OpTicX.Engine/Overclock/IHardwareSource.cs`, `src/OpTicX.Engine/Overclock/WmiHardwareSource.cs`, `src/OpTicX.Engine/Overclock/CpuAnalysis.cs`, `src/OpTicX.Engine/Overclock/RamAnalysis.cs`, `src/OpTicX.Engine/Overclock/OverclockContent.cs`
- Test: `tests/OpTicX.Engine.Tests/OverclockAnalysisTests.cs`

**Interfaces:**
- Produces:
  - `class CpuInfo { string Name; string Manufacturer; int Cores; int Threads; }`
  - `class BoardInfo { string Manufacturer; string Product; }`
  - `class RamModule { long CapacityBytes; int SmbiosMemoryType /* 26 DDR4, 34 DDR5, 24 DDR3 */; int FormFactor /* 8 DIMM, 12 SODIMM */; string Manufacturer; string PartNumber; int SpeedMts; int ConfiguredMts; }`
  - `class GpuInfo { string Name; string Vendor /* nvidia|amd|intel|null */; }`
  - `class HardwareInfo { CpuInfo Cpu; BoardInfo Board; List<RamModule> Ram; List<GpuInfo> Gpus; bool IsLaptop; long TotalRamBytes; }`
  - `interface IHardwareSource { HardwareInfo Read(); }`
  - `class WmiHardwareSource : IHardwareSource`: lee `Win32_Processor` (Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors), `Win32_BaseBoard` (Manufacturer, Product), `Win32_PhysicalMemory` (Capacity, SMBIOSMemoryType, FormFactor, Manufacturer, PartNumber, Speed, ConfiguredClockSpeed), `Win32_VideoController` (Name; `Vendor` con `SystemInfo.VendorOf`), `IsLaptop` como `SystemInfo.Detect` y `TotalRamBytes` = suma de capacidades. Cada clase va en su propio try/catch; si falla, la lista queda vacía o el objeto null.
  - `class OverclockContent` (YAML `catalog-notes/overclock.yml`, cargado como `PowerNotes`, nunca lanza excepción), con `static OverclockContent Load(string file)`, `List<string> UnlockedCpuPatterns`, `List<RamPartPattern> RamPartPatterns` (`{ string Brand; string Regex; }`, con un grupo con nombre `mts`), `Dictionary<string, LocalizedText> Guides` y `static OverclockContent Empty`.
  - `enum CpuVerdict { Unlocked, Locked, Unknown }`; `static class CpuAnalysis { static CpuVerdict Analyze(CpuInfo cpu, bool isLaptop, OverclockContent c); static string Platform(CpuInfo cpu) /* "intel" | "amd" | null */; }`
  - `enum RamIssue { BelowRated, BelowPartNumber, MixedModules, SingleChannelDesktop }`; `class RamReport { List<RamIssue> Issues; int? PartNumberMts; int ConfiguredMts; string TypeName /* "DDR4"… */; }`; `static class RamAnalysis { static RamReport Analyze(HardwareInfo hw, OverclockContent c); }`

Reglas (spec §5.1 y §5.4):
- **CPU:** `Unlocked` si `isLaptop` es false y el nombre cumple algún patrón de `UnlockedCpuPatterns`. Si no, `Locked`. `Unknown` si `cpu` es null.
- **RAM:**
  - `BelowRated` si algún módulo tiene `ConfiguredMts < SpeedMts` (y los dos > 0).
  - `BelowPartNumber` si el primer patrón que encaja con `PartNumber` da un `mts` mayor que `ConfiguredMts`.
  - `MixedModules` si hay capacidades o velocidades distintas.
  - `SingleChannelDesktop` si hay un solo módulo y no es portátil.
- Los regex de los patrones se compilan con `IgnoreCase | CultureInvariant`. Un patrón inválido se ignora y no rompe la carga.

- [ ] **Step 1: Write the failing tests** (con `HardwareInfo` construido a mano y un `OverclockContent` en memoria)

```csharp
[Fact] public void Cpu_k_desktop_is_unlocked() { /* "Intel(R) Core(TM) i5-12600K", desktop, patrón "\\b[0-9]{4,5}KS?F?\\b" → Unlocked */ }
[Fact] public void Cpu_athlon_laptop_is_locked() { /* "AMD Athlon Silver 3050U with Radeon Graphics", laptop → Locked */ }
[Fact] public void Ryzen_desktop_unlocked_but_laptop_locked() { }
[Fact] public void Null_cpu_is_unknown() { }
[Fact] public void Ram_below_rated_is_reported() { /* Speed 3200, Configured 2133 → BelowRated */ }
[Fact] public void Ram_part_number_speed_detected() { /* "CMK16GX4M2B3200C16" + patrón Corsair → PartNumberMts 3200, Configured 2133 → BelowPartNumber */ }
[Fact] public void Ram_mixed_and_single_channel() { }
[Fact] public void Athlon_single_sodimm_laptop_has_no_issues() { /* 1 × 4 GB SODIMM DDR4 2400/2400, laptop → Issues vacío */ }
[Fact] public void Content_missing_file_is_empty_and_bad_regex_ignored() { }
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~OverclockAnalysisTests`
Expected: FAIL (tipos inexistentes).

- [ ] **Step 3: Implement the types above** (`WmiHardwareSource` no lleva tests unitarios: se comprueba en el PC real, spec §6).

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~OverclockAnalysisTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/OpTicX.Engine/Overclock tests/OpTicX.Engine.Tests/OverclockAnalysisTests.cs
git commit -m "feat(overclock): hardware detection and CPU/RAM analysis"
```

### Task 2: Contenido (patrones y guías de BIOS) y su revisión

**Files:**
- Create: `catalog-notes/overclock.yml`
- Modify: `tools/OpTicX.Build/CatalogReview.cs`, `tools/OpTicX.Build/Program.cs`
- Regenerate: `docs/catalogo-revision.md`
- Test: `tests/OpTicX.Engine.Tests/RealOverclockContentTests.cs`, `tests/OpTicX.Engine.Tests/CatalogReviewTests.cs`

**Interfaces:**
- Consumes: `OverclockContent` (Task 1).
- Produces: `static string CatalogReview.RenderOverclock(OverclockContent c)`, que genera la sección `## Overclock: patrones y guías` añadida al final de la revisión.

Contenido obligatorio:
- **`unlocked-cpu-patterns`:**
  - Intel K/KF/KS de sobremesa;
  - Intel serie X de sobremesa (p. ej. `i9-10980XE`);
  - AMD Ryzen de sobremesa: modelos sin sufijo de portátil U/H/HS/HX y con sufijo de sobremesa o ninguno (X, X3D, G, GE, sin sufijo).
  
  Anota en un comentario los ejemplos que encajan y los que no.
- **`ram-part-patterns`:** Corsair (`CM…[0-9]{4}C`), G.Skill (`F4-3200…`, `F5-6000…`), Kingston Fury (`KF4[0-9]{2}C` → MT/s a partir de los dígitos), Crucial (`BL…`, `CT…`), TeamGroup, ADATA/XPG. Cada patrón lleva un grupo `mts` que da los MT/s nominales; si el número de pieza codifica la velocidad abreviada, el comentario dice cómo se pasa a MT/s.
- **`guides`** (claves fijas; ES y EN; solo opciones automáticas del fabricante, nunca voltajes manuales):
  - `ram-xmp-<marca>` y `ram-expo-<marca>` para `asus`, `msi`, `gigabyte`, `asrock` y `generic`, con el nombre del menú de cada marca (ASUS: Ai Overclock Tuner → XMP/EXPO o D.O.C.P.; MSI: A-XMP / EXPO; Gigabyte: Extreme Memory Profile (X.M.P.) / EXPO; ASRock: DRAM Profile → XMP/EXPO).
  - `cpu-intel-<marca>`: límites de potencia del fabricante o "Multi-Core Enhancement" según la marca, con el aviso de temperatura.
  - `cpu-amd-<marca>`: Precision Boost Overdrive en modo automático, sin Curve Optimizer manual.
  - `ram-laptop`: en portátil casi nunca existe la opción, y la RAM soldada no se cambia.
  - `cpu-locked`: "Este procesador viene bloqueado de fábrica: no se puede subir. OpTicX ya lo deja en su turbo máximo." (texto del spec §5.3) y su versión EN.
- Reglas de texto del catálogo: corto, concreto, sin cifras inventadas, "depende de la placa" cuando aplique.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Real_content_loads_with_all_guides() { /* 5 marcas × (ram-xmp, ram-expo, cpu-intel, cpu-amd) + ram-laptop + cpu-locked, ES y EN no vacíos */ }
[Fact] public void Real_patterns_compile_and_match_examples() {
    // i5-12600K, i9-13900KS, Ryzen 7 7800X3D, Ryzen 5 5600 → Unlocked (desktop); Ryzen 7 5800H, Athlon Silver 3050U, i5-1135G7 → Locked
    // CMK16GX4M2B3200C16 → 3200; F4-3600C16D-16GTZNC → 3600; KF432C16BB/8 → 3200
}
[Fact] public void RenderOverclock_lists_guides_and_patterns() { }
```

- [ ] **Step 2: Run them to verify they fail** — `dotnet test --filter "FullyQualifiedName~RealOverclockContentTests|FullyQualifiedName~CatalogReviewTests"` → FAIL.

- [ ] **Step 3: Write `catalog-notes/overclock.yml` and `RenderOverclock`; wire it in `Program --review`**

- [ ] **Step 4: Run the tests to verify they pass, then regenerate the review** — PASS; `dotnet run --project tools/OpTicX.Build -- --review` → `docs/catalogo-revision.md` termina con `## Overclock: patrones y guías`.

- [ ] **Step 5: Commit**

```bash
git add catalog-notes/overclock.yml tools/OpTicX.Build docs/catalogo-revision.md tests/OpTicX.Engine.Tests
git commit -m "feat(overclock): CPU/RAM patterns and BIOS guides"
```

### Task 3: Memoria de Windows según la RAM

**Files:**
- Modify: `src/OpTicX.Engine/SystemAccess/SystemInfo.cs` (`TotalRamBytes`), `src/OpTicX.Engine/Engine/Compatibility.cs`, `src/OpTicX.Engine/Catalog/CatalogValidator.cs`
- Create: `src/OpTicX.Engine/Changes/PagingFilesChange.cs`, `src/OpTicX.Engine/Changes/MemoryCompressionChange.cs`, `src/OpTicX.Engine/Overclock/MemoryChecks.cs`, `catalog/system/svchost-split.yml`
- Test: `tests/OpTicX.Engine.Tests/MemoryChecksTests.cs`, `tests/OpTicX.Engine.Tests/CompatibilityTests.cs`, `tests/OpTicX.Engine.Tests/RealCatalogTests.cs` (si cuenta funciones)

**Interfaces:**
- Consumes: `IChange`, `Scope`, `IRegistry`, `ICommandRunner`, `PowerShellCache`, `TweakEngine.SetValue(IChange, string, string)` / `RevertValue(IChange, string)`.
- Produces:
  - `SystemInfo.TotalRamBytes` (`long`). Nuevo parámetro opcional `long totalRamBytes = 0` en los dos constructores. `Detect()` lo lee con P/Invoke a `GlobalMemoryStatusEx` (`ullTotalPhys`).
  - Condición `ram-min-<n>` (n = 1–1024; regex `\Aram-min-([0-9]{1,4})\z`). Se cumple si `Math.Round(TotalRamBytes / 2^30) >= n`, y nunca si `TotalRamBytes` es 0. `CatalogValidator` la acepta con ese regex.
  - `class PagingFilesChange : IChange` (constructor `PagingFilesChange(IRegistry reg)`):
    - clave `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|PagingFiles`, `Scope.Machine`;
    - `ReadCurrent` = líneas del REG_MULTI_SZ unidas con `|` (vacío si no hay valor);
    - `Write` escribe el REG_MULTI_SZ partiendo por `|`;
    - `DefaultValue` = `"?:\pagefile.sys"`.
  - `class MemoryCompressionChange : IChange` (constructor `MemoryCompressionChange(ICommandRunner runner)`):
    - clave `MMAgent|MemoryCompression`, `Scope.Machine`;
    - `ReadCurrent` con PowerShell `(Get-MMAgent).MemoryCompression` da `"True"`/`"False"`, o null si falla;
    - `Write("True")` ejecuta `Enable-MMAgent -MemoryCompression`; `Write("False")` ejecuta `Disable-MMAgent -MemoryCompression`;
    - `DefaultValue` = `"True"`.
  - `enum MemoryCheck { PagingDisabled, PagingFixedSmall, CompressionOff }`; `static class MemoryChecks { static List<MemoryCheck> Find(long totalRamBytes, string pagingFiles, string compression); }`:
    - solo con RAM ≤ 8 GB (`Math.Round(GB) <= 8`);
    - `PagingDisabled` si está vacío;
    - `PagingFixedSmall` si alguna línea `X:\pagefile.sys <min> <max>` tiene `max` > 0 y < 4096;
    - `CompressionOff` si es `"False"`.
  - "Volver a lo de Windows": la app llama a `engine.SetValue(change, change.DefaultValue, "overclock")`, que guarda el original. "Deshacer" llama a `RevertValue`.
- `catalog/system/svchost-split.yml`:
  - `id: svchost-split`, `group: svchost-split`, `category: system`, `profiles: []`, `risk: low`, `conditions: [ram-min-16]`;
  - cambio de registro `HKLM\SYSTEM\CurrentControlSet\Control|SvcHostSplitThresholdInKB`, dword, `applied: 67108864` (64 GB, así agrupa con cualquier RAM hasta 64 GB), `default: 3670016` (0x380000, comprobado en el PC del autor);
  - textos ES/EN honestos: menos procesos `svchost`, algo menos de memoria; pierdes aislamiento (si un servicio falla puede arrastrar a otros de su grupo); beneficio pequeño;
  - fuente: `https://learn.microsoft.com/windows/application-management/svchost-service-refactoring`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void RamMin_condition_rounds_to_gb() { /* 15.9 GB → cumple ram-min-16; 7.8 GB → no cumple ram-min-16; 0 → no cumple */ }
[Fact] public void Validator_accepts_ram_min_and_rejects_bad_forms() { /* "ram-min-16" ok; "ram-min-", "ram-min-x", "ram-min-16\n" → error */ }
[Fact] public void Checks_only_with_8gb_or_less() { /* 16 GB, paging "" → vacío */ }
[Fact] public void Checks_find_disabled_small_and_compression_off() { /* 4 GB: "" → PagingDisabled; "C:\\pagefile.sys 512 1024" → PagingFixedSmall; "?:\\pagefile.sys" → nada; "False" → CompressionOff */ }
[Fact] public void PagingFilesChange_roundtrips_multisz() { /* FakeRegistry, Write("C:\\pagefile.sys 0 0|D:\\pagefile.sys 0 0") → string[] de 2 */ }
[Fact] public void MemoryCompressionChange_runs_enable_and_disable() { /* FakeCommandRunner: Write("True") → Enable-MMAgent -MemoryCompression; ReadCurrent "True\r\n" → "True" */ }
[Fact] public void SetValue_saves_original_and_revert_restores_paging() { /* TweakEngine con FakeRegistry + BackupStore temporal */ }
```

- [ ] **Step 2: Run them to verify they fail** — `dotnet test --filter "FullyQualifiedName~MemoryChecksTests|FullyQualifiedName~CompatibilityTests"` → FAIL.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run the full suite** — `dotnet test` → PASS, incluido `RealCatalogTests` con la función nueva.

- [ ] **Step 5: Commit**

```bash
git add src catalog tests
git commit -m "feat(overclock): RAM-based memory checks and svchost grouping for 16 GB+"
```

### Task 4: Memoria de control de Afterburner (MACM) y sonda

**Files:**
- Create: `src/OpTicX.Engine/Overclock/Macm/MacmLayout.cs`, `src/OpTicX.Engine/Overclock/Macm/IMacmView.cs`, `src/OpTicX.Engine/Overclock/Macm/MappedMacmView.cs`, `src/OpTicX.Engine/Overclock/Macm/MacmClient.cs`
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (`--macm-probe`)
- Test: `tests/OpTicX.Engine.Tests/MacmClientTests.cs`, `tests/OpTicX.Engine.Tests/CliTests.cs`

**Interfaces:**
- Produces:
  - `interface IMacmView : IDisposable { int Length { get; } int ReadInt32(int offset); void WriteInt32(int offset, int value); string ReadAnsi(int offset, int max); }`
  - `class MappedMacmView : IMacmView`: `static MappedMacmView TryOpen()` abre `MemoryMappedFile.OpenExisting("MACMSharedMemory", MemoryMappedFileRights.ReadWrite)`, o null si no existe (Afterburner cerrado).
  - `class GpuControl { string Id; int Value; int Min; int Max; int Default; bool Available; }`
  - `class MacmGpu { int Index; string GpuId; int Flags; GpuControl CoreBoost; GpuControl MemoryBoost; GpuControl CoreClock; GpuControl MemoryClock; GpuControl PowerLimit; GpuControl ThermalLimit; }`. Relojes en kHz, potencia en %, temperatura en °C. `ThermalLimit.Available` solo si la versión es ≥ 2.1.
  - `enum MacmState { NotRunning, Incompatible, Ready }`; `class MacmSnapshot { MacmState State; int Version; List<MacmGpu> Gpus; string Reason; }`
  - `enum MacmApplyResult { Applied, Busy, Timeout, OutOfRange, NotAvailable, Incompatible }`
  - `class MacmClient`, con:
    - constructor `MacmClient(Func<IMacmView> open, Action<string> log, Action<int> sleep = null)`;
    - `MacmSnapshot Read()`;
    - `MacmApplyResult Apply(int gpuIndex, IDictionary<string, int> values, TimeSpan timeout)`. Claves: `"CoreBoost"`, `"MemoryBoost"`, `"CoreClock"`, `"MemoryClock"`, `"PowerLimit"`, `"ThermalLimit"`.

Disposición (de `SDK\Include\MACMSharedMemory.h` de Afterburner; todos los campos son de 4 bytes; el campo i de la entrada está en `4*i`):

- **Cabecera:**

  | Offset | Campo |
  |---|---|
  | 0 | `Signature`: `0x4D41434D` ('MACM'); `0xDEAD` = liberándose |
  | 4 | `Version`: `(major<<16)+minor`, se exige `major == 2` |
  | 8 | `HeaderSize` |
  | 12 | `NumGpuEntries` |
  | 16 | `GpuEntrySize` |
  | 20 | `MasterGpu` |
  | 24 | `Flags` |
  | 28 | `Time` |
  | 32 | `Command`: `FLUSH = 0x00AB0001` |

  `HeaderSize` ≥ 36.
- **Entrada i:** empieza en `HeaderSize + i*GpuEntrySize`. Se exige `GpuEntrySize` ≥ 236 y `NumGpuEntries` entre 1 y 16, y que todo quepa en `Length`.

  | Índice | Campo | Bit de disponibilidad en `Flags` |
  |---|---|---|
  | 0 | `Flags` | — |
  | 1–4 | `CoreClock` Cur/Min/Max/Def | `0x1` |
  | 9–12 | `MemoryClock` Cur/Min/Max/Def | `0x4` |
  | 43–46 | `PowerLimit` Cur/Min/Max/Def | `0x400` |
  | 47–50 | `CoreClockBoost` Cur/Min/Max/Def (con signo) | `0x800` |
  | 51–54 | `MemoryClockBoost` Cur/Min/Max/Def (con signo) | `0x1000` |
  | 55–58 | `ThermalLimit` Cur/Min/Max/Def | `0x2000` |

- **`szGpuId`:** offset de entrada 3500, 260 bytes ANSI, solo si `GpuEntrySize` ≥ 3760. Si no, `GpuId = "GPU" + i`.

Reglas de `Apply`:
1. `Read()` debe dar `Ready`; si no, devuelve `Incompatible`.
2. Si `Command != 0`, devuelve `Busy`.
3. Cada clave tiene que estar `Available`; si no, `NotAvailable`. Cada valor tiene que estar en [Min, Max]; si no, `OutOfRange`. Si cualquiera falla, no se escribe nada.
4. Se escriben solo los campos Cur de las claves pedidas. Después, `Command = FLUSH`.
5. Se espera a que `Command` vuelva a 0, comprobando cada 100 ms (`sleep`) hasta `timeout`. Si no vuelve, devuelve `Timeout`.
6. Se vuelve a leer, se registra el log y devuelve `Applied`.

Sonda `--macm-probe` (para el punto de control):
- **Sin opciones:** imprime `Read()` (estado, versión y, por gráfica, cada control con valor, mín, máx, def y disponible).
- **Con `--write`:** si la gráfica 0 tiene `CoreBoost` disponible, aplica `CoreBoost.Value + 15000` (si cabe en Max), vuelve a leer, imprime, restaura el valor original con `Apply` e imprime otra vez.
- Código de salida: 0 si todo fue bien; 2 si Afterburner no está abierto o es incompatible; 3 si falló la escritura o la restauración.

- [ ] **Step 1: Write the failing tests** (con un `FakeMacmView` sobre un `byte[]` que el test rellena con la disposición de arriba; un `sleep` del test que, en la segunda espera, pone `Command = 0` para simular a Afterburner)

```csharp
[Fact] public void Read_parses_header_and_controls() { /* versión 0x00020003, 1 entrada de 3760 bytes, flags 0x800|0x1000|0x400|0x2000, CoreBoost -200000..+300000 def 0 cur 0, GpuId "VEN_10DE&DEV_25A2" */ }
[Fact] public void Missing_memory_is_not_running() { /* open devuelve null */ }
[Theory] public void Bad_signature_version_or_sizes_are_incompatible() { /* firma 0, 0xDEAD, versión 0x00010000, HeaderSize 20, GpuEntrySize 100, NumGpuEntries 0 y 17, Length corto */ }   // Review Focus 1
[Fact] public void Apply_writes_only_requested_cur_fields_and_flush() { /* CoreBoost 15000: el offset 47*4 cambia, Command = 0x00AB0001 antes de la espera; ningún otro int del buffer cambia */ }
[Fact] public void Apply_out_of_range_or_unavailable_writes_nothing() { /* buffer idéntico al original */ }    // Review Focus 3
[Fact] public void Apply_busy_when_command_pending() { }
[Fact] public void Apply_timeout_when_afterburner_never_clears_command() { }                     // Review Focus 2
[Fact] public void Thermal_limit_unavailable_before_v2_1() { /* versión 0x00020000 → ThermalLimit.Available false aunque el bit esté */ }
[Fact] public void Probe_args_are_accepted() { /* CliTests: "--macm-probe" y "--macm-probe --write" válidos */ }
```

- [ ] **Step 2: Run them to verify they fail** — `dotnet test --filter "FullyQualifiedName~MacmClientTests|FullyQualifiedName~CliTests"` → FAIL.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run the full suite** — `dotnet test` → PASS. `dotnet build OpTicX.sln` → 0 advertencias.

- [ ] **Step 5: Commit**

```bash
git add src/OpTicX.Engine tests/OpTicX.Engine.Tests
git commit -m "feat(overclock): Afterburner control memory client and probe"
```

- [ ] **Step 6: PUNTO DE CONTROL (lo hace el autor; el controlador para y pregunta)**

En un PC con MSI Afterburner instalado y abierto, y una gráfica compatible (el PC de desarrollo tiene una RTX 3050), el autor ejecuta como administrador:
1. `OpTicXoptimizer.exe --macm-probe` → debe mostrar `Ready`, la versión y los controles.
2. `OpTicXoptimizer.exe --macm-probe --write` → el reloj del núcleo en Afterburner sube 15 MHz y luego vuelve; código de salida 0.

Se anota el resultado en `docs/app-smoke-test.md` §16. **Si falla, se para el plan y se replantea la sección Gráfica (spec §5.2).**

### Task 5: Afterburner, estabilidad y pasos de la gráfica

**Files:**
- Create: `src/OpTicX.Engine/Overclock/AfterburnerInstall.cs`, `src/OpTicX.Engine/Overclock/AfterburnerStartup.cs`, `src/OpTicX.Engine/Overclock/StabilityEvents.cs`, `src/OpTicX.Engine/Overclock/GpuStepState.cs`, `src/OpTicX.Engine/Overclock/GpuStepper.cs`
- Test: `tests/OpTicX.Engine.Tests/GpuStepperTests.cs`, `tests/OpTicX.Engine.Tests/AfterburnerTests.cs`

**Interfaces:**
- Consumes: `MacmClient`, `MacmSnapshot`, `MacmGpu`, `MacmApplyResult` (Task 4); `IRegistry`; `SecureDataDirectory.Ensure`.
- Produces:
  - `class AfterburnerInstall { static string FindExe(IRegistry reg, Func<string,bool> fileExists); static bool IsRunning(Func<string, bool> processRunning); }`
    - `FindExe` busca en las claves Uninstall de `HKLM\SOFTWARE\WOW6432Node\…` y `HKLM\SOFTWARE\…` una entrada cuyo `DisplayName` empiece por `MSI Afterburner`, y toma `InstallLocation\MSIAfterburner.exe`.
    - Si no la encuentra, prueba `%ProgramFiles(x86)%\MSI Afterburner\MSIAfterburner.exe`.
    - Devuelve null si el archivo no existe.
  - `enum StartupApply { Off, On, Unknown }`; `static class AfterburnerStartup { static StartupApply Read(string installDir, Func<string, string[]> listFiles, Func<string, string> readText); }`:
    - lee `installDir\Profiles\VEN_*.cfg`;
    - `On` si algún archivo tiene una sección `[Startup]` con al menos una línea `clave=valor` con valor no vacío;
    - `Off` si hay archivos y ninguno la tiene;
    - `Unknown` si no hay archivos o hay error. (Por verificar en el PC real, spec §6.)
  - `interface IStabilityEvents { bool CrashSince(DateTime utc); }`; `class EventLogStability : IStabilityEvents` consulta el log `System` con `EventLogReader` y la consulta XPath `*[System[((Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41)) and TimeCreated[@SystemTime>='<utc ISO>']]]`. Si hay error, devuelve false y lo registra.
  - `enum StepKind { Limits, CoreClock, MemoryClock }`; `enum StepStatus { Testing, Stable, Failed, Interrupted }`
  - `class GpuStep { StepKind Kind; Dictionary<string,int> Values; StepStatus Status; DateTime AppliedUtc; }`
  - `class GpuStepState { string GpuId; Dictionary<string,int> Originals; List<GpuStep> Steps; bool CoreDone; bool MemoryDone; }`. Se persiste en `%ProgramData%\OpTicXoptimizer\overclock-state.yml` con una lista por gráfica.
  - `class GpuStepper`, con:
    - constructor `GpuStepper(MacmClient macm, IStabilityEvents events, string stateFile, Action<string> log, Func<DateTime> utcNow, Action<string> ensureDir = null)`;
    - `GpuStepState State(string gpuId)`;
    - `StepProposal Next(MacmGpu gpu, bool isLaptop, bool onBattery)` (null si no hay más);
    - `MacmApplyResult ApplyNext(MacmGpu gpu, bool isLaptop, bool onBattery, StartupApply startup)`;
    - `void MarkStable(string gpuId)`, `MacmApplyResult MarkFailed(MacmGpu gpu)`, `void MarkInterrupted(string gpuId)`;
    - `void CheckCrashes(IEnumerable<MacmGpu> gpus)` (se llama al abrir la pantalla);
    - `MacmApplyResult RestoreMine(MacmGpu gpu)`, `MacmApplyResult RestoreFactory(MacmGpu gpu)`.
  - `class StepProposal { StepKind Kind; Dictionary<string,int> Values; }`

Reglas (spec §5.2):
- **`Next`:**
  - devuelve null si `isLaptop && onBattery`, o si hay un paso en `Testing`;
  - **en sobremesa**, el primer paso es `Limits` (PowerLimit y ThermalLimit a su Max, solo los disponibles y si Max > Cur); si no hay nada que subir, se salta;
  - **en portátil**, nunca hay `Limits`;
  - después vienen los pasos `CoreClock` hasta `CoreDone` y luego los de `MemoryClock` hasta `MemoryDone`;
  - el paso es de 15000 kHz en el núcleo y 50000 kHz en la memoria (15000 y 25000 en portátil) sobre el valor actual;
  - se usa `CoreBoost`/`MemoryBoost` si está disponible; si no, `CoreClock`/`MemoryClock` absolutos;
  - si el siguiente valor pasaría de Max, ese ajuste queda `Done` y no se propone.
- **`ApplyNext`:**
  - antes del primer paso de una gráfica, guarda en `Originals` los Cur de todos los controles disponibles;
  - si `startup == On`, no aplica nada: devuelve `NotAvailable` y registra "desactiva aplicar al iniciar en Afterburner";
  - aplica con `macm.Apply` (timeout de 5 s);
  - solo con `Applied` añade el paso en `Testing` con `AppliedUtc = utcNow()`;
  - guarda el estado.
- **`MarkFailed`:** el paso pasa a `Failed`, el ajuste de ese paso queda `Done` y se vuelve a los valores del último paso `Stable`, o a `Originals` si no hay ninguno.
- **`MarkInterrupted`:** el paso pasa a `Interrupted` y se vuelve como en `MarkFailed`, pero el ajuste **no** queda `Done`.
- **`CheckCrashes`:** para cada paso en `Testing`, si `events.CrashSince(AppliedUtc)` es true, se hace lo mismo que `MarkFailed` y se registra.
- **`RestoreMine`** aplica `Originals`. **`RestoreFactory`** aplica los Def. Las dos dejan los pasos en el historial.
- Nunca se escriben valores fuera de [Min, Max]; eso ya lo garantiza `MacmClient`.

- [ ] **Step 1: Write the failing tests** (`MacmClient` sobre el `FakeMacmView` de la Task 4, `IStabilityEvents` falso y carpeta temporal)

```csharp
[Fact] public void Desktop_first_step_raises_limits_to_max() { }
[Fact] public void Laptop_never_touches_limits_and_steps_core_by_15000() { /* CoreBoost +15000: same core step as a desktop (final-review ruling 9) */ }
[Fact] public void No_step_on_battery_or_while_testing() { }                                         // Review Focus 5
[Fact] public void Unplug_mid_test_marks_interrupted_and_restores_without_done() { }               // Review Focus 5
[Fact] public void Startup_on_blocks_steps() { }
[Fact] public void Originals_saved_once_and_restore_mine_uses_them() { }
[Fact] public void Failed_step_reverts_to_last_stable_and_stops_that_setting() { }
[Fact] public void Crash_since_step_marks_failed_on_open() { }                                      // Review Focus 4
[Fact] public void Uses_absolute_clock_when_boost_unavailable() { }
[Fact] public void Setting_done_when_next_step_exceeds_max() { }
[Fact] public void State_survives_reload_from_file() { }
[Fact] public void Startup_reader_on_off_unknown() { /* [Startup] con CoreClkBoost=… → On; sin sección → Off; sin archivos → Unknown */ }
[Fact] public void FindExe_uses_uninstall_then_default_path() { }
```

- [ ] **Step 2: Run them to verify they fail** — `dotnet test --filter "FullyQualifiedName~GpuStepperTests|FullyQualifiedName~AfterburnerTests"` → FAIL.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run the full suite** — `dotnet test` → PASS.

- [ ] **Step 5: Commit**

```bash
git add src/OpTicX.Engine tests/OpTicX.Engine.Tests
git commit -m "feat(overclock): GPU stepping with stability checks via Afterburner"
```

### Task 6: ViewModel de la pantalla Overclock

**Files:**
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (`CliContext`: `Hardware`, `OverclockContent`, `Macm`, `GpuStepper`, con un `WithOverclock(...)` como `WithDrivers`), `src/OpTicX.App/ViewModels/MainViewModel.cs` (`Page.Overclock` entre `Drivers` y `Mouse`; la página solo se construye si `Hardware` y `OverclockContent` no son null), `src/OpTicX.App/Strings/Strings.es.xaml`, `Strings.en.xaml`
- Create: `src/OpTicX.App/ViewModels/OverclockViewModel.cs`, `src/OpTicX.App/ViewModels/GpuControlRowViewModel.cs`
- Test: `tests/OpTicX.Engine.Tests/App/OverclockViewModelTests.cs`, `tests/OpTicX.Engine.Tests/App/MainViewModelTests.cs`

**Interfaces:**
- Consumes: Tasks 1–5. También `TweakEngine` y `PagingFilesChange`/`MemoryCompressionChange` (Task 3), `PowerSchemeChange.ActiveGuid` y `PowerSchemeChange.OpticxGuid`, `OperationRunner`, `Localizer`, `RelayCommand`.
- Produces: `class OverclockViewModel`, con:
  - constructor `OverclockViewModel(CliContext ctx, OperationRunner runner, Localizer loc, Func<string,bool> confirm, Func<bool> onBattery, Action<string> openUrl, Action<string> startProcess)`;
  - propiedades `SummaryLine`, `IsAnalyzing`, `LoadError`, `CpuText`, `CpuGuide`, `TurboText`, `RamText`, `RamIssues` (lista de textos), `RamGuide`, `MemoryChecks` (lista de textos), `GpuState` (`NotInstalled` | `NotRunning` | `Incompatible` | `Ready`), `GpuRows` (`ObservableCollection<GpuControlRowViewModel>`: nombre, valor, fábrica, máximo, "no disponible"), `StepText`, `StartupWarning` y `Summary`;
  - comandos `Refresh`, `OpenAfterburnerPage`, `StartAfterburner`, `ApplyMemoryFixes`, `UndoMemoryFixes`, `StepUp`, `MarkStable`, `MarkFailed`, `RestoreMine`, `RestoreFactory` y `OpenPower`.

Comportamiento:
- **Al abrir:** analiza en segundo plano, con `IsAnalyzing` y el texto "Analizando tu PC…", y llama a `GpuStepper.CheckCrashes`.
- **Gráfica:** `StepUp` solo se puede usar si `GpuState == Ready`, hay propuesta (`Next`) y no hay batería.
  - El primer `StepUp` de cada gráfica pide `confirm(Overclock.ConfirmFirst)`. Si `confirm` es null o la respuesta es no, no hace nada.
  - Si la batería pasa a `true` con un paso en `Testing`, se llama a `MarkInterrupted` al refrescar.
- **Memoria:** `ApplyMemoryFixes` llama a `ctx.Engine.SetValue(change, change.DefaultValue, "overclock")` por cada comprobación encontrada; `UndoMemoryFixes` llama a `RevertValue`. Los dos pasan por el runner. Los avisos de compresión y paginación dicen que el cambio se nota tras reiniciar.
- **CPU:**
  - `TurboText` dice si el plan OpTicX está activo, y `OpenPower` navega a Energía;
  - si el procesador está desbloqueado, `CpuGuide` usa la guía `cpu-<plataforma>-<marca de placa>` (o `generic`);
  - si está bloqueado, usa `cpu-locked`.
- **RAM:** `RamGuide` es `ram-laptop` en portátil; en sobremesa, `ram-xmp-<marca>` (Intel) o `ram-expo-<marca>` (AMD).
- **Aviso de SysMain** (spec §5.4, fila 3): con RAM ≤ 8 GB, si la función `sysmain-off` del catálogo está aplicada (`ctx.Engine.Detect`), `RamIssues` incluye `Overclock.SysMainLowRam`: "Con poca RAM y disco duro, tener SysMain desactivado puede hacer que las apps tarden más en abrir."
- **Batería:** el `onBattery` por defecto (lo pasa `MainViewModel`) usa P/Invoke a `GetSystemPowerStatus`; `ACLineStatus == 0` significa batería.
- **Textos nuevos (ES/EN):** con prefijo `Overclock.*` y `Nav.Overclock`. Escribe el ES siguiendo el esbozo de spec §5.5 y los textos de §5.2–§5.4, y el EN equivalente; deben estar en los dos archivos.

- [ ] **Step 1: Write the failing tests** (`IHardwareSource` falso, `MacmClient` sobre `FakeMacmView`, `TweakEngine` con fakes, runner síncrono)

```csharp
[Fact] public void Athlon_shows_locked_cpu_no_bios_ram_guide_and_gpu_unavailable() { }
[Fact] public void Desktop_k_cpu_shows_vendor_guide() { }
[Fact] public void StepUp_asks_once_and_does_nothing_on_no() { }
[Fact] public void StepUp_disabled_on_battery() { }
[Fact] public void Memory_fix_saves_original_and_undo_restores() { }
[Fact] public void SysMain_off_with_4gb_shows_warning() { }
[Fact] public void Afterburner_not_installed_opens_official_page() { /* openUrl recibe la URL de Global Constraints */ }
[Fact] public void Navigate_overclock_builds_page() { }
```

- [ ] **Step 2: Run them to verify they fail** → FAIL.
- [ ] **Step 3: Implement**
- [ ] **Step 4: Run the full suite** → PASS.
- [ ] **Step 5: Commit** — `git commit -m "feat(app): overclock page view model"`

### Task 7: Vista, menú y documentación

**Files:**
- Create: `src/OpTicX.App/Views/OverclockView.xaml`, `src/OpTicX.App/Views/OverclockView.xaml.cs`
- Modify: `src/OpTicX.App/MainWindow.xaml` (DataTemplate y botón entre Drivers y Ratón), `docs/app-smoke-test.md` (§16 Overclock), `README.md`, `README.en.md`, `docs/specs/2026-11-23-opticxoptimizer-design.md` (§5.6: viñeta "Overclock" con enlace al spec)

**Interfaces:**
- Consumes: `OverclockViewModel` y `GpuControlRowViewModel` (Task 6).

Contenido:
- **Vista** según el esbozo de spec §5.5, con los estilos de `DriversView.xaml`/`PowerView.xaml`:
  - arriba, `SummaryLine`;
  - tarjetas Gráfica, Procesador y RAM;
  - `LoadError` en una tarjeta de aviso que se oculta si está vacía;
  - `StartupWarning` visible cuando hay texto.
- **Accesibilidad:** `AutomationProperties.Name` en cada botón.
- **§16 de la guía de pruebas:**
  - el resultado del punto de control de la Task 4;
  - los siete puntos de spec §6;
  - "subir un paso, jugar, Estable";
  - "subir un paso, forzar un reinicio y comprobar que al abrir queda Fallido";
  - "portátil: desenchufar durante la prueba y comprobar que queda Interrumpido".

- [ ] **Step 1: Create the view and the menu entry**
- [ ] **Step 2: Build and test** — `dotnet build OpTicX.sln` → 0 advertencias. `dotnet test` → PASS. Todas las claves `Overclock.*` usadas existen en ES y EN.
- [ ] **Step 3: Write the docs**
- [ ] **Step 4: Commit** — `git commit -m "feat(app): overclock page view, menu entry and docs"`
