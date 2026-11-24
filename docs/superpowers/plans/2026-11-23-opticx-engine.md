# OpTicXoptimizer: motor y catálogo (plan 1 de 4) — plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** construir el motor que detecta, aplica y revierte cada función del catálogo guardando el valor original, más la línea de comandos que usará el playbook.

**Architecture:**
- El catálogo son archivos YAML (uno por función), cargados con YamlDotNet a un modelo en C#.
- Cada cambio atómico (registro, servicio, tarea, bcdedit, energía) implementa `IChange` con `ReadCurrent()` y `Write()` sobre valores normalizados como texto.
- `TweakEngine` aplica las reglas de detectar/aplicar/revertir y las copias. `Cli.Run` expone el motor al playbook.
- El acceso al sistema va detrás de interfaces pequeñas (`IRegistry`, `ICommandRunner`, `ITaskScheduler`) para poder probar con dobles.

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, SDK-style csproj con `dotnet` 10, xUnit 2.9 + xunit.runner.visualstudio 2.8, YamlDotNet (MIT). JSON de copias con `DataContractJsonSerializer` (incluido en el framework).

**Spec:** `docs/specs/2026-11-23-opticxoptimizer-design.md`

**Plan completo (4 planes, uno por subsistema):**
1. **Este:** motor + modelo del catálogo + CLI + 3 funciones reales de ejemplo.
2. App WPF "OpTicXoptimizer menu". Requiere maquetas aprobadas por el autor.
3. Herramienta de build + playbook AME (ES/EN) + prueba en VM.
4. Catálogo v1 completo (investigación, valores de fábrica, textos ES/EN, aprobación del autor, sección 5.8 del spec). Aquí entran los tipos de cambio que hoy no hacen falta: `netsh`, Appx y energía de la tarjeta de red. Se añaden cuando una función del catálogo los necesite.

## Global Constraints

- Target: `net48`. Nada que exija instalar runtimes en el PC del usuario.
- Solo dependencias con licencia MIT/BSD/Apache. Prohibido copiar código de Atlas, Optimizer (hellzerg) o privacy.sexy.
- Valores de registro: siempre con `RegistryView.Registry64`.
- Cambios `HKCU`: solo el usuario que ejecuta el proceso.
- Copias: `%ProgramData%\OpTicXoptimizer\backup-machine.json` (HKLM, servicios, tareas, bcdedit, energía) y `%LOCALAPPDATA%\OpTicXoptimizer\backup-user.json` (HKCU). Formato `{"formatVersion":1,"entries":{...}}`.
- Log: `%ProgramData%\OpTicXoptimizer\log.txt`, una línea por cambio: `yyyy-MM-dd HH:mm:ss | <acción> | <tweakId> | <clave> | <antes> -> <después>`.
- Valor especial "no existe": la cadena exacta `<absent>`.
- Perfiles válidos: `seguro`, `competitivo`, `extremo`. Riesgos: `low`, `medium`, `high`. Tipos: `toggle`, `action`.
- Cada cambio del catálogo lleva `applied` y `default` (valor de fábrica de Windows) obligatorios.
- Builds soportadas por el playbook: 19045, 22631, 26100, 26200, 26300 (el motor solo respeta `windows.min`/`windows.max` de cada función).
- Ningún paso de este plan desactiva Defender ni Windows Update.

## Review Focus

1. **Proceso de 32 bits o "Prefer 32-bit":** las lecturas y escrituras de HKLM no deben caer en `WOW6432Node`. Se espera que `WindowsRegistry` use siempre la vista de 64 bits (prueba en Task 3).
2. **Windows en español:** `bcdedit` y `powercfg` imprimen textos traducidos. Se espera que los parsers funcionen con salida en español (fixtures en español en Tasks 8 y 9).
3. **Tweak ya aplicado antes del primer contacto** (usuario que viene de Atlas o Hone): se espera que Apply no guarde copia y que Revert escriba el `default` (prueba en Task 5).
4. **Copia corrupta o corte a mitad de escritura:** se espera que el motor no la sobrescriba ni pierda los originales. Escritura atómica y excepción `BackupCorruptException` si no se puede leer (pruebas en Task 4).
5. **Servicio o tarea que no existe en esta edición de Windows** (por ejemplo, Fax en algunas ediciones): se espera que el tweak salga `NotCompatible` y que Apply no falle (pruebas en Tasks 6 y 7).

---

### Task 1: Solución, repositorio y carga del catálogo

**Files:**
- Create: `.gitignore` (bin/, obj/, *.user, .vs/)
- Create: `OpTicX.sln`
- Create: `src/OpTicX.Engine/OpTicX.Engine.csproj` (net48, `PackageReference` YamlDotNet, `Reference` System.Management, System.Runtime.Serialization)
- Create: `src/OpTicX.Engine/Catalog/TweakDefinition.cs`
- Create: `src/OpTicX.Engine/Catalog/CatalogLoader.cs`
- Create: `tests/OpTicX.Engine.Tests/OpTicX.Engine.Tests.csproj` (net48, xunit, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk; fixtures copiadas a la salida)
- Create: `tests/OpTicX.Engine.Tests/Fixtures/catalog-basic/game-dvr.yml`
- Test: `tests/OpTicX.Engine.Tests/CatalogLoaderTests.cs`

**Interfaces:**
- Produces:
  - `class TweakDefinition { string Id; string Group; string Category; List<string> Profiles; string Risk; BuildRange Windows; List<string> Conditions; LocalizedText Name, Does, Tradeoff; string Type; List<ChangeSpec> Changes; Evidence Evidence; List<string> Sources; }`
  - `class LocalizedText { string Es; string En; }`, `class BuildRange { int? Min; int? Max; }`, `class Evidence { string Status; string Notes; }`
  - `class ChangeSpec { RegistrySpec Registry; ServiceSpec Service; TaskSpec Task; BcdSpec Bcd; PowerSchemeSpec PowerScheme; PowerSettingSpec PowerSetting; }`: exactamente uno no nulo.
  - `RegistrySpec { string Path; string Name; string Kind; string Applied; string Default; }`, con `Kind` ∈ `dword|qword|string`.
  - `ServiceSpec { string Name; string Applied; string Default; }`, con valores ∈ `disabled|manual|auto|delayed-auto|boot|system`.
  - `TaskSpec { string Path; string Applied; string Default; }`, con valores ∈ `enabled|disabled`.
  - `BcdSpec { string Element; string Applied; string Default; }`
  - `PowerSchemeSpec { string Applied; string Default; }` (alias `balanced|high-performance|power-saver` o GUID)
  - `PowerSettingSpec { string Subgroup; string Setting; string Mode; string Applied; string Default; }`, con `Mode` ∈ `ac|dc`.
  - `class Catalog { List<TweakDefinition> Tweaks; }`
  - `static Catalog CatalogLoader.LoadFromDirectory(string dir)` (todos los `*.yml` recursivos) y `static Catalog CatalogLoader.LoadFromYaml(IEnumerable<string> yamlDocs)`.
- Las claves YAML usan guiones (`power-scheme`, `power-setting`). Se mapean con la convención `HyphenatedNamingConvention` de YamlDotNet.

- [ ] **Step 1:** `git init` en la raíz del proyecto. Crear `.gitignore` y la solución (`dotnet new sln -n OpTicX`). Los dos csproj se escriben a mano en estilo SDK con `<TargetFramework>net48</TargetFramework>` (las plantillas de `dotnet new` no ofrecen net48), y se añaden con `dotnet sln add`. Ejecutar `dotnet build OpTicX.sln`. Esperado: compila sin errores.
- [ ] **Step 2: Escribir el fixture** `game-dvr.yml`:

```yaml
id: gamedvr-off
group: gaming-capture
category: gaming
profiles: [seguro, competitivo, extremo]
risk: low
windows: { min: 19045 }
name:     { es: "Desactivar Game DVR", en: "Disable Game DVR" }
does:     { es: "Desactiva la grabación en segundo plano.", en: "Turns off background recording." }
tradeoff: { es: "No podrás grabar clips con Win+Alt+G.", en: "You can't record clips with Win+Alt+G." }
type: toggle
changes:
  - registry: { path: 'HKCU\System\GameConfigStore', name: GameDVR_Enabled, kind: dword, applied: '0', default: '1' }
  - service: { name: BcastDVRUserService, applied: disabled, default: manual }
evidence: { status: pending, notes: "" }
sources: ["https://learn.microsoft.com/"]
```

- [ ] **Step 3: Escribir la prueba que falla.** `CatalogLoaderTests.LoadsAllFields`: carga `Fixtures/catalog-basic`. Afirma:
  - `Tweaks.Count == 1`;
  - `Id == "gamedvr-off"`, `Profiles` == `["seguro","competitivo","extremo"]`, `Windows.Min == 19045`, `Windows.Max == null`;
  - `Name.Es == "Desactivar Game DVR"`;
  - `Changes[0].Registry.Name == "GameDVR_Enabled"`, `Changes[0].Registry.Applied == "0"`;
  - `Changes[1].Service.Default == "manual"`, `Changes[1].Registry == null`.
- [ ] **Step 4:** `dotnet test --filter CatalogLoaderTests`. Esperado: FAIL (tipos no definidos).
- [ ] **Step 5:** Implementar el modelo y `CatalogLoader` con `DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance)`. Un documento YAML = un `TweakDefinition`.
- [ ] **Step 6:** `dotnet test --filter CatalogLoaderTests`. Esperado: PASS.
- [ ] **Step 7:** Commit: `git add -A && git commit -m "feat(engine): catalog model and YAML loader"`

---

### Task 2: Validador del catálogo

**Files:**
- Create: `src/OpTicX.Engine/Catalog/CatalogValidator.cs`
- Test: `tests/OpTicX.Engine.Tests/CatalogValidatorTests.cs`

**Interfaces:**
- Consumes: `Catalog`, `TweakDefinition` (Task 1).
- Produces: `static IReadOnlyList<string> CatalogValidator.Validate(Catalog catalog)`. Lista vacía = válido. Cada error empieza con el `Id` del tweak.

Reglas (una prueba por regla, construyendo `TweakDefinition` en código a partir de un tweak válido y rompiendo un campo):
- [ ] **Step 1: Escribir las pruebas que fallan** (`ValidCatalog_HasNoErrors` + una por regla):
  1. `Id` duplicado → error que contiene `"duplicate id"`.
  2. Falta `Name.Es`, `Name.En`, `Does.Es` o `Does.En` → error `"missing text"`.
  3. `Risk` ≠ `low` y sin `Tradeoff.Es`/`Tradeoff.En` → error `"missing tradeoff"`.
  4. Perfil fuera de `seguro|competitivo|extremo` → `"unknown profile"`.
  5. Perfiles no monótonos: `seguro` sin `competitivo` y `extremo`, o `competitivo` sin `extremo` → `"profiles not cumulative"`.
  6. `Risk == "high"` en `seguro` o `competitivo` → `"high risk outside extremo"`.
  7. `Type == "toggle"` sin cambios → `"no changes"`.
  8. `ChangeSpec` con 0 o más de 1 tipo → `"exactly one change type"`.
  9. Cambio sin `Applied` o sin `Default` → `"missing applied/default"`.
  10. `Registry.Path` que no empieza por `HKLM\` o `HKCU\` → `"bad registry hive"`; `Kind` fuera de `dword|qword|string` → `"bad registry kind"`.
  11. `Group` vacío → `"missing group"`.
- [ ] **Step 2:** `dotnet test --filter CatalogValidatorTests`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `Validate`.
- [ ] **Step 4:** `dotnet test --filter CatalogValidatorTests`. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): catalog validator`

---

### Task 3: Registro y `RegistryChange`

**Files:**
- Create: `src/OpTicX.Engine/Changes/IChange.cs`
- Create: `src/OpTicX.Engine/SystemAccess/IRegistry.cs`, `src/OpTicX.Engine/SystemAccess/WindowsRegistry.cs`
- Create: `src/OpTicX.Engine/Changes/RegistryChange.cs`
- Create: `tests/OpTicX.Engine.Tests/Fakes/FakeRegistry.cs`
- Test: `tests/OpTicX.Engine.Tests/RegistryChangeTests.cs`, `tests/OpTicX.Engine.Tests/WindowsRegistryTests.cs`

**Interfaces:**
- Produces:
  - `enum Scope { Machine, User }`
  - `static class Values { public const string Absent = "<absent>"; }`
  - `interface IChange { string Key { get; } Scope Scope { get; } string AppliedValue { get; } string DefaultValue { get; } bool TargetExists(); string ReadCurrent(); void Write(string value); }`. `Write(Values.Absent)` borra o deja sin valor.
  - `interface IRegistry { object GetValue(string fullPath, string name); void SetValue(string fullPath, string name, object value, RegistryValueKind kind); void DeleteValue(string fullPath, string name); }`. `fullPath` empieza por `HKLM\` o `HKCU\`; `GetValue` devuelve `null` si no existe.
  - `class WindowsRegistry : IRegistry`: abre `RegistryKey.OpenBaseKey(hive, RegistryView.Registry64)` y crea subclaves al escribir.
  - `class RegistryChange : IChange` con ctor `(RegistrySpec spec, IRegistry registry)`.
    - `Key = "registry:" + Path + "\\" + Name`.
    - `Scope` = User si `HKCU\`, si no Machine.
    - `TargetExists()` siempre `true`.
    - `ReadCurrent()`: dword/qword → decimal invariante; string → tal cual; `null` → `<absent>`.

- [ ] **Step 1: Escribir las pruebas que fallan** (con `FakeRegistry`, un diccionario en memoria):
  - `ReadCurrent_Dword_ReturnsDecimalString`: valor `0` → `"0"`.
  - `ReadCurrent_Missing_ReturnsAbsent` → `"<absent>"`.
  - `Write_Dword_StoresInt`: `Write("10")` → el fake guarda `int 10` con `RegistryValueKind.DWord`.
  - `Write_Absent_DeletesValue`.
  - `Scope_HKCU_IsUser`, `Key_Format` == `registry:HKCU\System\GameConfigStore\GameDVR_Enabled`.
  - `WindowsRegistryTests.RoundTrip_UsesTestKey`: escribe, lee y borra `HKCU\Software\OpTicXTests\Probe` (dword 5). Limpia la clave al final.
  - `WindowsRegistryTests.Uses64BitView`: escribe en `HKCU\Software\OpTicXTests` y verifica que no aparece en `HKCU\Software\WOW6432Node\OpTicXTests` (Review Focus 1).
- [ ] **Step 2:** `dotnet test --filter "RegistryChangeTests|WindowsRegistryTests"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `IChange`, `Values`, `Scope`, `IRegistry`, `WindowsRegistry`, `RegistryChange` y `FakeRegistry`. En el csproj del motor: `<Prefer32Bit>false</Prefer32Bit>`.
- [ ] **Step 4:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): registry change`

---

### Task 4: Copias de valores originales (`BackupStore`)

**Files:**
- Create: `src/OpTicX.Engine/Backup/BackupStore.cs`
- Test: `tests/OpTicX.Engine.Tests/BackupStoreTests.cs`

**Interfaces:**
- Consumes: `Scope` (Task 3).
- Produces:
  - `class BackupStore` con ctor `(string machineFile, string userFile)` y `static BackupStore CreateDefault()` (rutas de Global Constraints).
  - `bool TryGet(Scope scope, string key, out string value)`
  - `void SaveIfAbsent(Scope scope, string key, string value)`: no sobrescribe una entrada existente.
  - `void Remove(Scope scope, string key)`
  - `class BackupCorruptException : Exception`
  - Formato en disco: `{"formatVersion":1,"entries":{"<key>":"<value>"}}` vía `DataContractJsonSerializer` con `UseSimpleDictionaryFormat = true`. Escritura atómica: temporal en la misma carpeta + `File.Replace` (o `File.Move` si no existe).

- [ ] **Step 1: Escribir las pruebas que fallan** (archivos en una carpeta temporal por prueba):
  - `SaveIfAbsent_ThenTryGet_ReturnsValue`.
  - `SaveIfAbsent_DoesNotOverwrite`: guardar `"1"` y luego `"0"` → `TryGet` devuelve `"1"`.
  - `Scopes_AreSeparateFiles`: guardar en User no aparece en Machine; el archivo de usuario existe y el de máquina no.
  - `Persists_AcrossInstances`.
  - `File_HasFormatVersion1`: el JSON contiene `"formatVersion":1`.
  - `CorruptFile_ThrowsAndKeepsFile`: el archivo contiene `{not json`; `TryGet` lanza `BackupCorruptException`, y tras el intento el archivo sigue con `{not json` (Review Focus 4).
  - `Remove_DeletesEntry`.
- [ ] **Step 2:** `dotnet test --filter BackupStoreTests`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `BackupStore`. Crea las carpetas si no existen.
- [ ] **Step 4:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): backup store`

---

### Task 5: `TweakEngine`: detectar, aplicar, revertir

**Files:**
- Create: `src/OpTicX.Engine/Engine/TweakEngine.cs`
- Create: `tests/OpTicX.Engine.Tests/Fakes/FakeChange.cs`
- Test: `tests/OpTicX.Engine.Tests/TweakEngineTests.cs`

**Interfaces:**
- Consumes: `IChange`, `Values`, `Scope` (Task 3), `BackupStore` (Task 4), `TweakDefinition` (Task 1).
- Produces:
  - `enum TweakState { Applied, NotApplied, Partial, NotCompatible }`
  - `class TweakEngine` con ctor `(BackupStore backup, Func<TweakDefinition, IReadOnlyList<IChange>> resolveChanges, Func<TweakDefinition, bool> isCompatible, Action<string> log)`
  - `TweakState Detect(TweakDefinition t)`
  - `void Apply(TweakDefinition t)`
  - `void Revert(TweakDefinition t)`
  - `void RestoreDefaults(TweakDefinition t)`

Reglas (del spec, sección 5.3):
- **Detect:** si `!isCompatible(t)` o algún cambio tiene `TargetExists() == false` → `NotCompatible`. Si todos `ReadCurrent()==AppliedValue` → `Applied`. Si ninguno → `NotApplied`. Si no → `Partial`.
- **Apply:** si `Detect` es `NotCompatible`, no hace nada. Por cada cambio con `current != applied`: `backup.SaveIfAbsent(scope, key, current)` y luego `Write(applied)`. Si `current == applied`, no guarda copia. Registra en el log cada escritura.
- **Revert:** por cada cambio con `current == applied`: si hay copia, `Write(copia)` y `Remove`; si no, `Write(DefaultValue)`. Si `current != applied`: no escribe y elimina la copia que hubiera.
- **RestoreDefaults:** `Write(DefaultValue)` en todos y `Remove` de las copias.

- [ ] **Step 1: Escribir las pruebas que fallan** (`FakeChange` con valor en memoria y `TargetExists` configurable):
  - `Detect_AllApplied_IsApplied`, `Detect_NoneApplied_IsNotApplied`, `Detect_Mixed_IsPartial`.
  - `Detect_Incompatible_IsNotCompatible` (`isCompatible` devuelve false).
  - `Detect_MissingTarget_IsNotCompatible`.
  - `Apply_SavesOriginal_ThenWrites`: valor `"7"`, applied `"0"` → copia `"7"`, valor `"0"`.
  - `Apply_ThenRevert_RestoresOriginal`: queda `"7"` y la copia se borra.
  - `Apply_AlreadyApplied_NoBackup_RevertWritesDefault`: valor inicial `"0"` = applied, default `"1"`. Tras Apply no hay copia, y tras Revert el valor es `"1"` (Review Focus 3).
  - `Apply_Twice_KeepsFirstOriginal`: original `"7"`, Apply, alguien cambia a `"3"`, Apply de nuevo, Revert → `"7"`.
  - `Revert_NotApplied_DoesNotWrite`: valor `"5"` (≠ applied) → sigue `"5"`.
  - `RestoreDefaults_WritesDefaultAndClearsBackup`.
  - `Apply_Incompatible_DoesNothing`.
  - `Apply_Logs_EachWrite`: el log recibe una línea que contiene la clave, `"7 -> 0"` y el id.
- [ ] **Step 2:** `dotnet test --filter TweakEngineTests`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `TweakEngine` y `TweakState`.
- [ ] **Step 4:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): detect/apply/revert rules`

---

### Task 6: `ServiceChange`

**Files:**
- Create: `src/OpTicX.Engine/SystemAccess/ICommandRunner.cs`, `src/OpTicX.Engine/SystemAccess/ProcessRunner.cs`
- Create: `src/OpTicX.Engine/Changes/ServiceChange.cs`
- Create: `tests/OpTicX.Engine.Tests/Fakes/FakeCommandRunner.cs`
- Test: `tests/OpTicX.Engine.Tests/ServiceChangeTests.cs`

**Interfaces:**
- Consumes: `IChange`, `IRegistry` (Task 3), `ServiceSpec` (Task 1).
- Produces:
  - `class CommandResult { int ExitCode; string Output; }`
  - `interface ICommandRunner { CommandResult Run(string exe, string args); }`
  - `class ProcessRunner : ICommandRunner`: sin ventana, captura stdout+stderr.
  - `class ServiceChange : IChange` con ctor `(ServiceSpec spec, IRegistry registry, ICommandRunner runner)`.
    - `Key = "service:" + Name`, `Scope = Machine`.
    - `TargetExists()`: existe `HKLM\SYSTEM\CurrentControlSet\Services\<Name>` (valor `Start` no nulo).
    - `ReadCurrent()`: `Start` 0→`boot`, 1→`system`, 2→`auto` (o `delayed-auto` si `DelayedAutostart`=1), 3→`manual`, 4→`disabled`.
    - `Write(v)`: `sc.exe config "<Name>" start= <x>`, con `manual`→`demand` y el resto igual. Si `ExitCode != 0`, lanza `InvalidOperationException` con la salida.

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `Read_Start4_IsDisabled`, `Read_Start2_Delayed_IsDelayedAuto`, `Read_Start3_IsManual`.
  - `Write_Manual_UsesDemand`: el runner recibe `("sc.exe", "config \"Spooler\" start= demand")`.
  - `Write_Failure_Throws`.
  - `TargetExists_MissingService_False` → y con `TweakEngine` + este cambio, `Detect` = `NotCompatible` y `Apply` no llama al runner (Review Focus 5).
- [ ] **Step 2:** `dotnet test --filter ServiceChangeTests`. Esperado: FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): service change`

---

### Task 7: `TaskChange` (tareas programadas)

**Files:**
- Create: `src/OpTicX.Engine/SystemAccess/ITaskScheduler.cs`, `src/OpTicX.Engine/SystemAccess/ComTaskScheduler.cs`
- Create: `src/OpTicX.Engine/Changes/TaskChange.cs`
- Test: `tests/OpTicX.Engine.Tests/TaskChangeTests.cs`, `tests/OpTicX.Engine.Tests/ComTaskSchedulerTests.cs`

**Interfaces:**
- Consumes: `IChange` (Task 3), `TaskSpec` (Task 1).
- Produces:
  - `interface ITaskScheduler { bool? IsEnabled(string path); void SetEnabled(string path, bool enabled); }`. `null` = la tarea no existe.
  - `class ComTaskScheduler : ITaskScheduler`: COM `Schedule.Service` vía `Type.GetTypeFromProgID` + `dynamic`. `GetFolder` + `GetTask`. Sin `schtasks.exe`, para no depender del idioma.
  - `class TaskChange : IChange` con ctor `(TaskSpec spec, ITaskScheduler scheduler)`. `Key = "task:" + Path`, `Scope = Machine`, `TargetExists = IsEnabled(path) != null`, valores `enabled|disabled`.

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `TaskChange_ReadsDisabled`, `TaskChange_WriteEnabled_CallsSetEnabledTrue`, `TaskChange_Missing_TargetExistsFalse` (Review Focus 5).
  - `ComTaskSchedulerTests.ReadsKnownTask`: `IsEnabled(@"\Microsoft\Windows\Defrag\ScheduledDefrag")` no es `null`. Solo lectura.
  - `ComTaskSchedulerTests.MissingTask_ReturnsNull`: `IsEnabled(@"\OpTicX\DoesNotExist")` → `null`.
- [ ] **Step 2:** `dotnet test --filter "TaskChangeTests|ComTaskSchedulerTests"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): scheduled task change`

---

### Task 8: `BcdChange`

**Files:**
- Create: `src/OpTicX.Engine/Changes/BcdChange.cs`
- Create: `tests/OpTicX.Engine.Tests/Fixtures/bcdedit-es.txt`, `tests/OpTicX.Engine.Tests/Fixtures/bcdedit-en.txt`
- Test: `tests/OpTicX.Engine.Tests/BcdChangeTests.cs`

**Interfaces:**
- Consumes: `IChange` (Task 3), `ICommandRunner` (Task 6), `BcdSpec` (Task 1).
- Produces: `class BcdChange : IChange` con ctor `(BcdSpec spec, ICommandRunner runner)`.
  - `Key = "bcd:" + Element`, `Scope = Machine`, `TargetExists = true`.
  - `ReadCurrent()`: `bcdedit /enum {current}`. Busca la línea cuyo primer token es el elemento (case-insensitive) y devuelve el resto, recortado y en minúsculas. Normaliza `yes|sí|si` → `yes` y `no` → `no`. Si no está, devuelve `<absent>`.
  - `Write(v)`: `<absent>` → `bcdedit /deletevalue {current} <el>`; si no, `bcdedit /set {current} <el> <v>`. Lanza si `ExitCode != 0`.

- [ ] **Step 1: Capturar los fixtures.** En una consola de administrador de este PC: `bcdedit /enum {current} > bcdedit-es.txt` (Windows en español). Añadir a mano la línea `disabledynamictick      Sí`. `bcdedit-en.txt`: misma estructura con cabeceras en inglés y `disabledynamictick      Yes`.
- [ ] **Step 2: Escribir las pruebas que fallan:**
  - `Read_Spanish_Yes`: fixture ES → `"yes"` (Review Focus 2).
  - `Read_English_Yes` → `"yes"`.
  - `Read_Missing_Absent`: elemento `useplatformtick` → `"<absent>"`.
  - `Write_Absent_Deletes`: args `"/deletevalue {current} disabledynamictick"`.
  - `Write_Value_Sets`: args `"/set {current} disabledynamictick yes"`.
- [ ] **Step 3:** `dotnet test --filter BcdChangeTests`. Esperado: FAIL.
- [ ] **Step 4:** Implementar.
- [ ] **Step 5:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 6:** Commit: `feat(engine): bcdedit change`

---

### Task 9: Cambios de energía (`PowerSchemeChange`, `PowerSettingChange`)

**Files:**
- Create: `src/OpTicX.Engine/Changes/PowerSchemeChange.cs`, `src/OpTicX.Engine/Changes/PowerSettingChange.cs`
- Create: `tests/OpTicX.Engine.Tests/Fixtures/powercfg-getactive-es.txt`, `powercfg-query-es.txt`, `powercfg-list-es.txt`
- Test: `tests/OpTicX.Engine.Tests/PowerChangeTests.cs`

**Interfaces:**
- Consumes: `IChange` (Task 3), `ICommandRunner` (Task 6), `PowerSchemeSpec`, `PowerSettingSpec` (Task 1).
- Produces:
  - `class PowerSchemeChange : IChange` con ctor `(PowerSchemeSpec spec, ICommandRunner runner)`.
    - `Key = "power-scheme"`, `Scope = Machine`.
    - `AppliedValue`/`DefaultValue` se resuelven a GUID en minúsculas: `balanced`=`381b4222-f694-41f0-9685-ff5bb260df2e`, `high-performance`=`8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c`, `power-saver`=`a1841308-3541-4fab-bc81-f71556f20b4a`.
    - `ReadCurrent()`: primer GUID de `powercfg /getactivescheme` (regex de GUID, sin depender del idioma).
    - `Write(guid)`: si el GUID no aparece en `powercfg /list`, primero `powercfg /duplicatescheme <guid> <guid>`; después `powercfg /setactive <guid>`.
  - `class PowerSettingChange : IChange` con ctor `(PowerSettingSpec spec, ICommandRunner runner)`.
    - `Key = "power-setting:<Subgroup>:<Setting>:<Mode>"`, `Scope = Machine`.
    - `ReadCurrent()`: `powercfg /query SCHEME_CURRENT <Subgroup> <Setting>`. Toma los **dos últimos** valores `0x[0-9a-fA-F]{8}` de la salida (CA y luego CC) y devuelve el de `Mode` en decimal.
    - `Write(v)`: `powercfg /setacvalueindex SCHEME_CURRENT <Sub> <Set> <v>` (o `setdcvalueindex`) y después `powercfg /setactive SCHEME_CURRENT`.

- [ ] **Step 1:** Capturar los fixtures en este PC (`powercfg /getactivescheme`, `/list`, `/query SCHEME_CURRENT SUB_PCIEXPRESS ASPM`). Salida en español.
- [ ] **Step 2: Escribir las pruebas que fallan:**
  - `Scheme_Read_ParsesGuid_Spanish` (Review Focus 2).
  - `Scheme_Alias_ResolvesHighPerformance`.
  - `Scheme_Write_MissingScheme_DuplicatesFirst`: el fake de `/list` no contiene `8c5e7fda…` → los comandos en orden son `/duplicatescheme 8c5e… 8c5e…` y `/setactive 8c5e…`.
  - `Scheme_Write_ExistingScheme_OnlySetActive`.
  - `Setting_Read_Ac_TakesSecondToLast`: fixture con mínimo/máximo/incremento en `0x…` → el valor de CA correcto.
  - `Setting_Write_Dc_UsesSetDcValueIndex_ThenSetActive`.
- [ ] **Step 3:** `dotnet test --filter PowerChangeTests`. Esperado: FAIL.
- [ ] **Step 4:** Implementar.
- [ ] **Step 5:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 6:** Commit: `feat(engine): power scheme and power setting changes`

---

### Task 10: Compatibilidad (`SystemInfo`) y fábrica de cambios

**Files:**
- Create: `src/OpTicX.Engine/SystemAccess/SystemInfo.cs`
- Create: `src/OpTicX.Engine/Engine/Compatibility.cs`
- Create: `src/OpTicX.Engine/Changes/ChangeFactory.cs`
- Test: `tests/OpTicX.Engine.Tests/CompatibilityTests.cs`, `tests/OpTicX.Engine.Tests/ChangeFactoryTests.cs`

**Interfaces:**
- Consumes: todos los `*Change` y specs (Tasks 1, 3, 6–9).
- Produces:
  - `class SystemInfo { int Build; bool IsLaptop; List<string> GpuVendors; static SystemInfo Detect(); }`
    - `Build`: `CurrentBuildNumber` de `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion`.
    - `IsLaptop`: hay batería en WMI `Win32_Battery`.
    - `GpuVendors`: `nvidia|amd|intel` a partir de `Win32_VideoController.Name` (contiene NVIDIA / AMD o Radeon / Intel).
  - `static bool Compatibility.IsCompatible(TweakDefinition t, SystemInfo s)`:
    - build dentro de `[Min, Max]`;
    - `desktop-only` → false en portátil;
    - `nvidia`/`amd`/`intel` → requiere ese vendor;
    - `laptop-warn` no afecta.
  - `static bool Compatibility.NeedsLaptopWarning(TweakDefinition t, SystemInfo s)`: tiene `laptop-warn` y es portátil.
  - `class ChangeFactory` con ctor `(IRegistry, ICommandRunner, ITaskScheduler)` y método `IReadOnlyList<IChange> Create(TweakDefinition t)`.

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `BuildBelowMin_Incompatible` (Min 22631, Build 19045).
  - `BuildAboveMax_Incompatible`.
  - `DesktopOnly_OnLaptop_Incompatible`.
  - `Nvidia_WithoutNvidia_Incompatible`.
  - `LaptopWarn_StillCompatible_AndNeedsWarning`.
  - `ChangeFactory_CreatesOnePerSpec_WithRightTypes`: el tweak del fixture de Task 1 → `[RegistryChange, ServiceChange]`.
- [ ] **Step 2:** `dotnet test --filter "CompatibilityTests|ChangeFactoryTests"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): compatibility rules and change factory`

---

### Task 11: CLI, punto de restauración y log

**Files:**
- Create: `src/OpTicX.Engine/Engine/RestorePoint.cs`
- Create: `src/OpTicX.Engine/Engine/FileLog.cs`
- Create: `src/OpTicX.Engine/Cli/Cli.cs`
- Create: `src/OpTicX.Cli/OpTicX.Cli.csproj` (exe de consola net48, `Prefer32Bit` false, manifiesto `requireAdministrator`) y `src/OpTicX.Cli/Program.cs`: `return Cli.Run(args, CliContext.CreateDefault(<carpeta catalog junto al exe o pasada con --catalog>), Console.Out);`. Herramienta de desarrollo para la prueba en VM. En el plan 2, la app WPF hará la misma llamada cuando reciba argumentos.
- Test: `tests/OpTicX.Engine.Tests/CliTests.cs`

**Interfaces:**
- Consumes: `CatalogLoader`, `TweakEngine`, `ChangeFactory`, `Compatibility`, `SystemInfo`, `BackupStore`.
- Produces:
  - `static bool RestorePoint.TryCreate(string description, Action<string> log)`: WMI `root\default:SystemRestore.CreateRestorePoint(description, 12, 100)`. Devuelve false y registra el motivo si falla. Nunca lanza.
  - `class FileLog { FileLog(string path); void Write(string line); }`: añade `yyyy-MM-dd HH:mm:ss | ` delante.
  - `class CliContext { Catalog Catalog; TweakEngine Engine; SystemInfo System; Func<string, Action<string>, bool> CreateRestorePoint; string ProfileFile; }`
  - `static int Cli.Run(string[] args, CliContext ctx, TextWriter output)`. Comandos:
    - `--prepare --profile <p>`: llama a `CreateRestorePoint("OpTicXoptimizer")` y escribe `<p>` en `ProfileFile`. Exit 0 aunque el punto de restauración falle.
    - `--apply-group <group> --profile <p>`: `Apply` de cada tweak `toggle` con `Group==group` y `Profiles` que contiene `p`. Exit 0 si todo bien; 1 si alguno lanzó (sigue con los demás e imprime `ERROR <id>: <mensaje>`).
    - `--detect`: imprime `<id>\t<estado>` por tweak, ordenado por id. Exit 0.
    - `--revert-all`: `Revert` de todos los tweaks `toggle`. Exit 0/1 como arriba.
    - `--catalog <dir>` es opcional, puede ir delante de cualquier comando y solo lo usa `Program.cs`. `Cli.Run` lo ignora.
    - Cualquier otra cosa: imprime el uso. Exit 2.
  - `static CliContext CliContext.CreateDefault(string catalogDir)`: cablea las implementaciones reales; `ProfileFile` = `%ProgramData%\OpTicXoptimizer\profile.txt`.

- [ ] **Step 1: Escribir las pruebas que fallan** (contexto con `FakeChange` vía `resolveChanges`, catálogo de 3 tweaks en código):
  - `ApplyGroup_OnlyAppliesMatchingGroupAndProfile`.
  - `ApplyGroup_OneThrows_ContinuesAndReturns1`.
  - `Prepare_RestorePointFails_StillReturns0_AndWritesProfile`.
  - `Detect_PrintsIdTabState_Sorted`: salida exacta `"a-id\tApplied\r\nb-id\tNotApplied\r\n..."`.
  - `UnknownArgs_Returns2`.
- [ ] **Step 2:** `dotnet test --filter CliTests`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `RestorePoint`, `FileLog`, `CliContext`, `Cli`.
- [ ] **Step 4:** Volver a ejecutar las pruebas. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): command line, restore point and file log`

---

### Task 12: Tres funciones reales en `catalog/` + validación de todo el catálogo

**Files:**
- Create: `catalog/gaming/gamedvr-off.yml` (como el fixture de Task 1, con fuentes reales)
- Create: `catalog/network/network-throttling-off.yml`: `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile`, `NetworkThrottlingIndex`, dword, applied `4294967295`, default `10`; perfiles `[seguro, competitivo, extremo]`; risk `low`.
- Create: `catalog/services/print-spooler-off.yml`: servicio `Spooler`, applied `disabled`, default `auto`; grupo `services-print`; perfiles `[competitivo, extremo]`; risk `medium`; tradeoff ES "No podrás imprimir ni usar 'Imprimir a PDF'." / EN "You won't be able to print or use 'Print to PDF'."
- Test: `tests/OpTicX.Engine.Tests/RealCatalogTests.cs`

**Interfaces:**
- Consumes: `CatalogLoader.LoadFromDirectory`, `CatalogValidator.Validate`.

- [ ] **Step 1: Escribir la prueba que falla:** `RealCatalog_LoadsAndIsValid`. Carga `catalog/` (ruta resuelta subiendo desde el directorio de la prueba hasta encontrar `OpTicX.sln`). Afirma que `Validate` devuelve una lista vacía y que hay 3 tweaks.
- [ ] **Step 2:** `dotnet test --filter RealCatalogTests`. Esperado: FAIL (no hay archivos).
- [ ] **Step 3:** Escribir los 3 YAML con textos ES/EN y `sources` (documentación de Microsoft).
- [ ] **Step 4:** `dotnet test`. Esperado: TODAS las pruebas pasan.
- [ ] **Step 5: Prueba manual en VM, no en el PC del autor.** Copiar a la VM la salida de `OpTicX.Cli` y la carpeta `catalog/`. Consola de administrador, `OpTicX.Cli.exe --catalog .\catalog <comando>`. Secuencia y resultados esperados:
  1. `--detect` → los 3 en `NotApplied`.
  2. `--prepare --profile competitivo`.
  3. `--apply-group gaming-capture --profile competitivo`, y lo mismo con `network` y `services-print`.
  4. `--detect` → los 3 en `Applied`.
  5. `--revert-all`.
  6. `--detect` → los 3 en `NotApplied`.

  Además, `backup-machine.json` y `backup-user.json` quedan sin entradas, y `log.txt` muestra cada cambio.
- [ ] **Step 6:** Commit: `feat(catalog): first three real tweaks`
