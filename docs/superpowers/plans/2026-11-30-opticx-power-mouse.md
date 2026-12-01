# Energía avanzada, probador de ratón y cambios por dispositivo (plan 2b) — plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** dar al motor los tipos de cambio "por dispositivo" y "visibilidad de ajustes de energía", y a la app las pantallas "Energía avanzada" y "Probador de ratón".

**Architecture:**
- **Motor:** dos tipos de cambio nuevos.
  - Se expanden en `ChangeFactory` en un `IChange` por dispositivo o por ajuste, así que detectar, aplicar, revertir y las copias funcionan sin tocar `TweakEngine`.
  - Para los cambios sueltos de la pantalla de energía, `TweakEngine` gana una API de "un solo cambio" que usa las mismas copias y el mismo log.
  - La lectura de los ajustes de energía va detrás de una interfaz, implementada con la API de `powrprof.dll`.
- **App:** dos páginas nuevas en la barra lateral.
  - Toda escritura pasa por `OperationRunner` y por el motor.
  - El probador de ratón solo lee (Raw Input).

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, WPF, xUnit, YamlDotNet (ya presente). Sin paquetes nuevos.

**Spec:**
- `docs/specs/2026-11-23-opticxoptimizer-design.md`: 5.2 (tipos de cambio "por dispositivo" y "atributo de ajuste de energía"), 5.4 (periféricos a 8000 Hz) y 5.6 (Energía avanzada, Probador de ratón).
- Detalle en `docs/perfiles/energia-avanzada.md` y `docs/perfiles/4-torneo.md`.

**Fuera de este plan:**
- **Las entradas del catálogo que usan estos tipos van al plan 4**, con fuentes y aprobación del autor (spec 5.8):
  - mostrar ocultos y ajustes de energía seleccionados en Competitivo;
  - ahorro de energía USB, CPU sin reposo y MSI/afinidad xHCI en Torneo.
- **Aviso para el plan 4:** la regla del validador "un perfil no puede cambiar de plan de energía y a la vez tocar ajustes de energía" choca con "plan de alto rendimiento" (Seguro) más ajustes de energía (Competitivo). El plan 4 decide cómo resolverlo.

## Global Constraints

- **Plataforma:** net48, WPF, sin paquetes NuGet nuevos. Build `dotnet build OpTicX.sln` con 0 advertencias.
- **Escrituras:** la app nunca escribe en el sistema directamente, solo a través del motor (`TweakEngine`). Todas las operaciones del motor de la app pasan por el único `OperationRunner`.
- **Copias:** antes de cambiar un valor se guarda el original con `BackupStore.SaveIfAbsent`. Los cambios de equipo van con `Scope.Machine`.
- **Formato de los valores:**
  - Los valores de los cambios son cadenas canónicas (R1): decimal invariante sin signo, `<absent>` = no existe.
  - Valores binarios: hex en minúsculas sin separadores, p. ej. `04`.
- **Interfaz:**
  - Paleta solo con recursos de `Theme.xaml`.
  - Todo texto de interfaz en `Strings.es.xaml` y `Strings.en.xaml`, con las mismas claves.
  - Accesibilidad: `AutomationProperties.Name` en todo control interactivo, uso con teclado.
- **Pruebas:** nunca ejecutan la app ni tocan el sistema real. Usan `FakeRegistry`, `FakeCommandRunner`, `FakeChange`, falsos de las interfaces nuevas y carpetas temporales. Las clases que llaman a Win32 (`PowrProfReader`, el gancho Raw Input) no tienen pruebas unitarias y se comprueban en la VM (Task 7).
- **Formato de las claves de copia:**
  - por dispositivo: `device:<ruta de instancia>\<subclave>\<nombre>`;
  - visibilidad: `power-attr:<subgrupo>:<ajuste>`;
  - valores de energía (existente): `power-setting:<subgrupo>:<ajuste>:<ac|dc>`.

  Los GUID van en minúsculas.
- **Ruta de los ajustes de energía:** `HKLM\SYSTEM\CurrentControlSet\Control\Power\PowerSettings\<subgrupo>\<ajuste>`, valor `Attributes`. El bit `0x1` significa oculto.

## Review Focus

1. **Ningún dispositivo coincide** (p. ej. un PC sin controlador xHCI): la función sale "No compatible", nunca "Aplicada" (prueba en Task 1 y Task 2).
2. **Un dispositivo se conecta después de aplicar:** la función sale "Parcial", no "Aplicada". Revertir no toca el dispositivo nuevo (prueba en Task 2).
3. **`Attributes` con otros bits puestos** (p. ej. `3`): mostrar u ocultar solo cambia el bit `0x1`, y revertir deja exactamente el valor original (prueba en Task 3).
4. **Cambio suelto desde la pantalla de energía sobre un ajuste que un perfil ya cambió:** las dos rutas comparten la clave de copia. "Restablecer" y revertir el perfil no pisan el original con un valor intermedio (prueba en Task 1).
5. **El lector de energía falla** (API que devuelve error en un ajuste): la pantalla muestra el resto y no se cierra (prueba en Task 5).

---

### Task 1: Motor — enumerar subclaves, cero cambios, API de un solo cambio y claves de copia

**Files:**
- Modify: `src/OpTicX.Engine/SystemAccess/IRegistry.cs`, `WindowsRegistry.cs`
- Modify: `src/OpTicX.Engine/Engine/TweakEngine.cs`
- Modify: `src/OpTicX.Engine/Backup/BackupStore.cs`
- Modify: `tests/OpTicX.Engine.Tests/Fakes/FakeRegistry.cs`
- Test: `tests/OpTicX.Engine.Tests/TweakEngineTests.cs`, `BackupStoreTests.cs`, `WindowsRegistryTests.cs`

**Interfaces:**
- Produces:
  - `IReadOnlyList<string> IRegistry.GetSubKeyNames(string fullPath)`: nombres de las subclaves directas; lista vacía si la clave no existe. `FakeRegistry` lo deriva de las rutas que ya tiene en `Values`, más un `HashSet<string> Keys` para claves sin valores.
  - `TweakEngine.Detect`: una función `toggle` cuya lista de cambios resueltos está vacía devuelve `NotCompatible`, y `Apply` la salta (como la incompatible).
  - `void TweakEngine.SetValue(IChange c, string value, string source)`:
    - guarda el original con `SaveIfAbsent` si el valor actual es distinto;
    - escribe y registra `set | <source> | <key> | <antes> -> <después>`.
  - `bool TweakEngine.RevertValue(IChange c, string source)`:
    - si hay copia, escribe el original, borra la copia, registra `revert | …` y devuelve true;
    - si no hay copia, devuelve false sin escribir.
  - `void TweakEngine.ResetValue(IChange c, string windowsDefault, string source)`: escribe el valor de Windows, borra la copia y registra `restore-defaults | …`.
  - `IReadOnlyList<string> BackupStore.Keys(Scope scope, string prefix)`: claves guardadas que empiezan por `prefix` (ordinal).

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `Detect_ToggleWithNoChanges_NotCompatible`, `Apply_ToggleWithNoChanges_SkipsAndReturnsFalse`.
  - `SetValue_SavesOriginalOnce_ThenWrites`: valor `"7"` → `SetValue("1")` → `SetValue("2")` → copia `"7"`, valor `"2"`.
  - `RevertValue_RestoresOriginal_RemovesBackup`; `RevertValue_NoBackup_ReturnsFalse_NoWrite`.
  - `ResetValue_WritesDefault_RemovesBackup`.
  - `SetValue_SharesBackupWithTweak` (Review Focus 4): una función con un `FakeChange` de clave `k` aplica de `"7"` a `"0"`, luego `SetValue` del mismo `k` a `"5"`, luego `Revert` de la función → valor `"7"`.
  - `Keys_FiltersByPrefix` (con `device:a`, `device:b` y `power-attr:x` → prefijo `device:` da 2).
  - `GetSubKeyNames_MissingKey_Empty` (`WindowsRegistryTests`, sobre `HKCU\Software\OpTicX-test-<guid>`, de solo lectura).
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "NoChanges|SetValue|RevertValue|ResetValue|Keys_|GetSubKeyNames"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar. `WindowsRegistry` usa `RegistryView.Registry64`, como el resto.
- [ ] **Step 4:** Suite completa y build. Esperado: PASS, 0 advertencias.
- [ ] **Step 5:** Commit: `feat(engine): subkey enumeration, single-change API, backup key listing`

---

### Task 2: Motor — tipo de cambio "por dispositivo"

**Files:**
- Create: `src/OpTicX.Engine/Changes/DeviceChange.cs`
- Modify: `src/OpTicX.Engine/Catalog/TweakDefinition.cs` (`DeviceSpec`, `ChangeSpec.Device`)
- Modify: `src/OpTicX.Engine/Changes/ChangeFactory.cs`, `src/OpTicX.Engine/Catalog/CatalogValidator.cs`
- Test: `tests/OpTicX.Engine.Tests/DeviceChangeTests.cs`, `CatalogValidatorTests.cs`

**Interfaces:**
- Consumes: `IRegistry.GetSubKeyNames` (Task 1).
- Produces:
  - **`class DeviceSpec`**, en YAML `device:`:
    - `string Enumerator` (`USB`, `HID`, `PCI`…, subclave de `HKLM\SYSTEM\CurrentControlSet\Enum`);
    - `List<string> Services`: el valor `Service` de la instancia, sin distinguir mayúsculas;
    - `string Subkey` (p. ej. `Device Parameters`, `Device Parameters\Interrupt Management\MessageSignaledInterruptProperties`);
    - `string Name`;
    - `string Kind` (`dword` | `binary`);
    - `string Applied`, `string Default`.
  - **Expansión en `ChangeFactory.Create`:** un `DeviceChange` por cada instancia `Enum\<Enumerator>\<dispositivo>\<instancia>` cuyo `Service` está en `Services`. Las instancias van ordenadas por ruta.
  - **`DeviceChange : IChange`:**
    - `Key = "device:" + <ruta de instancia sin "HKLM\SYSTEM\CurrentControlSet\Enum\"> + "\" + Subkey + "\" + Name`;
    - `Scope.Machine`, `TargetExists() = true`.
    - Leer y escribir es como `RegistryChange` con ese tipo. `binary` lee `byte[]` y lo devuelve en hex minúsculas, y escribe con `RegistryValueKind.Binary`.
  - **Validador:**
    - `Enumerator` y cada `Services` son tokens;
    - `Subkey` y `Name` no están vacíos;
    - `Kind` es `dword` o `binary`;
    - los valores son `<absent>`, o decimal canónico (`dword`), o hex en minúsculas de longitud par (`binary`);
    - clave de unicidad `device:<Enumerator>:<Subkey>\<Name>` entre funciones;
    - la regla "un cambio tiene exactamente un tipo" cuenta también `Device` (y `PowerAttributes` en la Task 3).

- [ ] **Step 1: Escribir las pruebas que fallan** (con `FakeRegistry`; tres instancias: dos `HidUsb` y una `usbhub` bajo `Enum\USB`):
  - `Expand_MatchesServicesCaseInsensitive_OneChangePerInstance` (`Services: [hidusb]` → 2 cambios, claves exactas).
  - `NoMatchingDevice_NoChanges_TweakNotCompatible` (Review Focus 1, con `TweakEngine` real).
  - `Apply_WritesEach_Revert_RestoresEachOriginal` (uno con `0`, otro sin valor → revertir deja `0` y `<absent>`).
  - `DeviceAddedAfterApply_Partial_RevertLeavesNewDeviceUntouched` (Review Focus 2).
  - `Binary_ReadsLowerHex_WritesBytes` (`04` ↔ `new byte[]{4}`).
  - En el validador: `Device_BadKind`, `Device_BadBinaryValue` (`"4"`, `"0G"`), `Device_DuplicateAcrossTweaks`.
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "DeviceChange|Device_"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `DeviceSpec`, `DeviceChange`, la expansión y las reglas del validador.
- [ ] **Step 4:** Suite completa y build. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): per-device registry change type`

---

### Task 3: Motor — visibilidad de los ajustes de energía

**Files:**
- Create: `src/OpTicX.Engine/Changes/PowerAttributeChange.cs`
- Modify: `TweakDefinition.cs` (`PowerAttributesSpec`, `ChangeSpec.PowerAttributes`), `ChangeFactory.cs`, `CatalogValidator.cs`
- Test: `tests/OpTicX.Engine.Tests/PowerAttributeChangeTests.cs`, `CatalogValidatorTests.cs`

**Interfaces:**
- Consumes: `IRegistry.GetSubKeyNames` (Task 1).
- Produces:
  - **`class PowerAttributeChange : IChange`**, con ctor `(string subgroup, string setting, IRegistry reg)`:
    - `Key = "power-attr:" + subgroup + ":" + setting` (minúsculas);
    - `Scope.Machine`;
    - `AppliedValue = "0"` (visible), `DefaultValue = Values.Absent`.
    - `ReadCurrent()` devuelve `"1"` si `Attributes & 1`; `"0"` si no, o si no hay valor `Attributes`.
    - `Write("0")` limpia el bit `0x1` y `Write("1")` lo pone, conservando los demás bits.
    - `Write(Values.Absent)` no hace nada: el valor de fábrica de la visibilidad no se conoce, así que "Valor de Windows" la deja como está.
    - Si falta `Attributes` y hay que escribir `"1"`, se crea con `1`.
  - **`class PowerAttributesSpec`**, en YAML `power-attributes: { applied: visible }`: única forma válida, `applied` debe ser `visible`.
  - **Expansión:** un `PowerAttributeChange` por cada clave `PowerSettings\<subgrupo>\<ajuste>`, es decir, solo profundidad 2 (los hijos `DefaultPowerSchemeValues` y `PossibleValues` están en profundidad 3 y no cuentan).
  - **Validador:** clave de unicidad `power-attributes`, una sola función puede usarla.

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `Expand_OneChangePerSettingAtDepthTwo`.
  - `Hidden_ReadsOne_ShowClearsOnlyBitOne_RevertRestoresExactValue`: `Attributes = 3` → aplicar → `2` → revertir la función → `3` (Review Focus 3).
  - `MissingAttributes_ReadsZero`.
  - `AbsentDefault_WriteIsNoOp` (`ResetValue` con `Values.Absent` no cambia el registro).
  - `Tweak_AllVisible_Applied; OneHidden_Partial`, con `TweakEngine` real.
  - En el validador: `PowerAttributes_AppliedMustBeVisible`.
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "PowerAttribute"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Suite completa y build. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): power setting visibility change type`

---

### Task 4: Motor — lector de ajustes de energía y notas de OpTicX

**Files:**
- Create: `src/OpTicX.Engine/Power/PowerSettingInfo.cs`, `IPowerSettingsReader.cs`, `PowrProfReader.cs`
- Create: `src/OpTicX.Engine/Power/PowerNotes.cs`, `catalog-notes/power-notes.yml` (fuera de `catalog/`, porque el cargador trata cada YAML de `catalog/` como función), copiado a la salida de la app como `catalog-notes\power-notes.yml`
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (`CliContext`), `src/OpTicX.App/OpTicX.App.csproj`
- Test: `tests/OpTicX.Engine.Tests/PowerNotesTests.cs`

**Interfaces:**
- Produces:
  - **`class PowerSettingInfo`**:
    - `string SubgroupGuid, SubgroupName, SettingGuid, Name, Description`;
    - `bool Hidden`;
    - `uint Ac, Dc, AcDefault, DcDefault`;
    - `IReadOnlyList<PowerOption> Options` (lista de valores posibles; vacía si es un rango);
    - `uint? Min, Max, Increment`; `string Units`.
  - **`class PowerOption`**: `uint Value`; `string Name`.
  - **`interface IPowerSettingsReader`**: `IReadOnlyList<PowerSettingInfo> ReadAll(out IReadOnlyList<string> errors)`. Lee el plan activo y nunca escribe.
  - **`PowrProfReader : IPowerSettingsReader`:** P/Invoke a `powrprof.dll`.
    - Funciones: `PowerGetActiveScheme`, `PowerEnumerate` (`ACCESS_SUBGROUP` = 17, `ACCESS_INDIVIDUAL_SETTING` = 18), `PowerReadFriendlyName`, `PowerReadDescription`, `PowerReadACValueIndex`/`DCValueIndex`, `PowerReadACDefaultIndex`/`DCDefaultIndex`, `PowerReadPossibleValue` + `PowerReadPossibleFriendlyName`, `PowerReadValueMin`/`Max`/`Increment`/`UnitsSpecifier`, `PowerReadSettingAttributes`.
    - Los nombres y descripciones salen en el idioma de Windows.
    - Un ajuste que falla se omite y su error va a `errors`; los demás siguen.
  - **`PowerNotes`:**
    - `static PowerNotes Load(string file)`;
    - `bool TryGet(string settingGuid, out PowerNote note)`;
    - `PowerNote { LocalizedText Text; string Recommended; string Risk }`.
    - Si el archivo falta o no es válido → notas vacías, sin excepción.
  - **`CliContext`:** campos nuevos, llenos en `CreateDefault` con las mismas instancias que usa la `ChangeFactory`:
    - `IPowerSettingsReader PowerSettings`;
    - `PowerNotes PowerNotes`;
    - `IRegistry Registry` y `ICommandRunner Commands`, para construir `PowerAttributeChange` y `PowerSettingChange` sueltos.
- **Contenido de `power-notes.yml`:** las 8 filas de la tabla "Ajustes que configuran los perfiles" de `docs/perfiles/energia-avanzada.md`.
  - Clave: el GUID del ajuste (CPMINCORES `0cc5b647-c1df-4637-891a-dec35c318583`, PERFBOOSTMODE `be337238-0d82-4146-a960-4f3749d470c7`, PERFEPP `36687f9e-e3a5-4dbf-b1dc-15eb381c6863`, suspensión selectiva USB `48e6b7a6-50f5-4782-a5d4-53bb8f07e226`, tiempo del concentrador USB `0853a681-27c8-4100-a2fd-82013e970683`, USB 3 LPM `d4e98f31-5ffe-4ce1-be31-1b38b384c009`, ASPM `ee12f906-d277-404b-b6da-e5fa1a576df5`, IDLEDISABLE `5d76a2ca-e8c0-402f-a133-2158492d58ad`).
  - Texto ES/EN: qué hace para juegos y qué pierdes, tal como lo dicen las fichas.
  - `recommended` y `risk` (`low`/`medium`/`high`) de la tabla.

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `PowerNotes_LoadsRepoFile_HasEightEntries_WithEsAndEn`, sobre el archivo real del repo.
  - `PowerNotes_MissingFile_Empty`, `PowerNotes_InvalidYaml_Empty`.
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "PowerNotes"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `PowerNotes`, los modelos, la interfaz y `PowrProfReader`. Las cadenas de `PowerRead*` vienen en un búfer UTF-16: pedir primero el tamaño con un búfer nulo. `CliContext` con los campos nuevos. `.csproj` de la app copia `catalog-notes\**` a la salida.
- [ ] **Step 4:** Suite completa y build. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(engine): power settings reader and OpTicX power notes`

---

### Task 5: App — pantalla "Energía avanzada"

**Files:**
- Create: `src/OpTicX.App/ViewModels/PowerViewModel.cs`, `PowerSettingRowViewModel.cs`; `src/OpTicX.App/Views/PowerView.xaml(.cs)`
- Modify: `ViewModels/MainViewModel.cs` (`Page.Power`), `MainWindow.xaml` (entrada lateral), `Strings/*.xaml`
- Test: `tests/OpTicX.Engine.Tests/App/PowerViewModelTests.cs`

**Interfaces:**
- Consumes:
  - `IPowerSettingsReader`, `PowerNotes`, `CliContext.Registry/Commands/Engine/Log` (Task 4);
  - `TweakEngine.SetValue/RevertValue/ResetValue`, `BackupStore.Keys` (Task 1);
  - `PowerAttributeChange` (Task 3);
  - `PowerSettingChange` existente (con `PowerSettingSpec { Subgroup, Setting, Mode = "ac"|"dc" }`);
  - `OperationRunner`, `Localizer`.
- Produces:
  - **`class PowerViewModel : ObservableObject`**, ctor `(IPowerSettingsReader reader, PowerNotes notes, CliContext ctx, OperationRunner runner, Localizer loc)`:
    - `ICollectionView Rows`, agrupada por `SubgroupName`;
    - `string Search` (nombre o descripción, sin distinguir mayúsculas);
    - `bool ShowHidden` (por defecto `true`) y `bool OnlyOpTicX`;
    - `IReadOnlyList<string> Errors` (los del lector);
    - `ICommand Reload`, `ICommand RestoreAll`.
  - **`class PowerSettingRowViewModel : ObservableObject`**:
    - `PowerSettingInfo Info`;
    - `string NoteText` (la nota en el idioma de la app, o el texto "Sin nota de OpTicX: cámbialo bajo tu responsabilidad");
    - `bool HasNote`, `string Risk`;
    - `uint Ac, Dc` (editables);
    - `IReadOnlyList<PowerOption> Options`, `bool IsRange`;
    - `bool Hidden`;
    - `ICommand ResetAc, ResetDc` (a `AcDefault`/`DcDefault` con `ResetValue`), `ICommand ToggleHidden`;
    - `bool HasError`, `string ErrorMessage`.
  - **Reglas:**
    - Cambiar `Ac`/`Dc` llama a `engine.SetValue(new PowerSettingChange(…), value, "power-screen")` dentro de `runner.RunAsync`.
    - `ToggleHidden` hace lo mismo con `PowerAttributeChange` (`"1"`/`"0"`).
    - Al acabar, se relee esa fila.
    - Un error queda en la fila (`HasError`) y el resto sigue.
    - `RestoreAll` llama a `RevertValue` en cada clave de `BackupStore.Keys(Machine, "power-setting:")` y `"power-attr:"` que tenga formato válido, y luego `Reload`.
    - Si el lector devuelve errores, se muestran arriba en color de aviso (Review Focus 5).
- **Vista:**
  - Arriba: buscador, "Mostrar ocultos", "Solo los que usa OpTicX" y "Restaurar todo".
  - Grupos plegables. Cada fila tiene:
    - nombre;
    - "Enchufado" y "Batería": `ComboBox` con las opciones, o `TextBox` numérico con el mínimo, el máximo y las unidades;
    - descripción de Windows;
    - nota de OpTicX con su riesgo;
    - "Por defecto: …";
    - "Restablecer";
    - "Ocultar de nuevo" o "Mostrar".
  - Boceto en `docs/perfiles/energia-avanzada.md`.
- **Barra lateral:** entrada "Energía" / "Power" (`Nav.Power`).

- [ ] **Step 1: Escribir las pruebas que fallan** (lector falso con 3 ajustes en 2 subgrupos, uno oculto y uno con nota; `FakeCommandRunner` para powercfg; `FakeRegistry` para `Attributes`; runner en línea):
  - `Rows_GroupedBySubgroup`, `Search_FiltersByNameOrDescription`, `OnlyOpTicX_ShowsNotedOnly`, `HideHidden_FiltersHidden`.
  - `ChangeAc_CallsPowercfgSetAcValueIndex_AndSavesOriginal`: comprueba la llamada exacta `/setacvalueindex SCHEME_CURRENT <sub> <set> <v>` y la copia `power-setting:<sub>:<set>:ac`.
  - `ResetAc_WritesDefault_RemovesBackup`.
  - `ToggleHidden_ClearsBit_AndSavesOriginal`.
  - `RestoreAll_RevertsEverySavedPowerKey`.
  - `ChangeFails_RowError_OthersUnaffected`.
  - `ReaderErrors_ShownAndRowsStillListed` (Review Focus 5).
  - `NoteText_FollowsLanguage`.
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "Power"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar los view-models, la vista, la entrada lateral y las cadenas.
- [ ] **Step 4:** Suite completa y build. Esperado: PASS, 0 advertencias.
- [ ] **Step 5:** Commit: `feat(app): advanced power settings page`

---

### Task 6: App — "Probador de ratón"

**Files:**
- Create: `src/OpTicX.App/Mouse/PollingStats.cs`, `src/OpTicX.App/Mouse/RawMouseHook.cs`; `src/OpTicX.App/ViewModels/MouseTestViewModel.cs`; `src/OpTicX.App/Views/MouseTestView.xaml(.cs)`
- Modify: `MainViewModel.cs` (`Page.Mouse`), `MainWindow.xaml`, `Strings/*.xaml`
- Test: `tests/OpTicX.Engine.Tests/App/PollingStatsTests.cs`, `MouseTestViewModelTests.cs`

**Interfaces:**
- Produces:
  - **`class PollingStats`**:
    - `void Add(long timestampTicks)`, con ticks de `Stopwatch.Frequency`;
    - `void Reset()`;
    - `double Hz`: eventos del último segundo de la ventana deslizante;
    - `double PeakHz`;
    - `double JitterMicroseconds`: desviación estándar de los intervalos del último segundo;
    - `int Samples`.
    - Un silencio de más de 100 ms entre eventos corta la ventana, para que parar el ratón no baje la media.
  - **`class RawMouseHook : IDisposable`**, ctor `(Window window, Action<long> onEvent)`:
    - `RegisterRawInputDevices` (página 1, uso 2, `RIDEV_INPUTSINK`) sobre el `HwndSource` de la ventana;
    - por cada `WM_INPUT` (0x00FF) de tipo ratón con movimiento, llama a `onEvent(Stopwatch.GetTimestamp())`;
    - `Dispose` quita el registro (`RIDEV_REMOVE`).
    - Solo lee, nunca escribe en el sistema.
  - **`class MouseTestViewModel : ObservableObject`**:
    - `PollingStats Stats`;
    - `string HzText`, `string JitterText`;
    - `bool IsRunning`; `ICommand Start, Stop`;
    - `void OnEvent(long ticks)`;
    - `string Verdict`. Por encima de 6000 Hz: "Tu ratón llega a ~8000 Hz". Entre 1500 y 6000: "Llega a ~X Hz: comprueba el software del fabricante y el puerto". Por debajo: "~1000 Hz o menos".
    - La pantalla se refresca 4 veces por segundo con un temporizador de la vista, no por evento.
  - **Vista:** botón "Empezar a medir", área donde mover el ratón, cifras grandes de Hz, pico y variación, el veredicto, y los consejos físicos de `docs/perfiles/4-torneo.md` (puerto trasero, sin hub, receptor cerca, bajar a 4000 Hz si un juego da tirones), todos en las cadenas.
  - **Barra lateral:** "Ratón" / "Mouse" (`Nav.Mouse`).

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `Hz_8000EventsInOneSecond_About8000` (±1 %).
  - `Hz_1000Events_About1000`.
  - `Jitter_EvenSpacing_NearZero`; `Jitter_AlternatingSpacing_Positive`.
  - `PauseOver100ms_StartsNewWindow`.
  - `Peak_KeepsMax`, `Reset_Clears`.
  - `Verdict_Thresholds` en ES y EN.
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "PollingStats|MouseTest"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar. `RawMouseHook` se crea en el code-behind de `MouseTestView` al pulsar "Empezar" y se libera al parar o al salir de la página.
- [ ] **Step 4:** Suite completa y build. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(app): mouse polling rate tester`

---

### Task 7: Lista de pruebas en VM y revisión visual

**Files:**
- Modify: `docs/app-smoke-test.md` (secciones nuevas al final)
- Modify: las vistas de las Tasks 5 y 6, si la revisión encuentra algo

- [ ] **Step 1:** Revisar `PowerView.xaml` y `MouseTestView.xaml` con las mismas reglas que la Task 6 del plan 2: solo recursos del tema, `AutomationProperties.Name`, orden de tabulación y textos solo de las cadenas. Corregir lo que falte.
- [ ] **Step 2:** Añadir a `docs/app-smoke-test.md` en español, con resultado esperado y con las etiquetas exactas de `Strings.es.xaml`:
  - **Energía avanzada:**
    - aparecen ajustes ocultos con nombre y descripción de Windows;
    - cambiar "Suspensión selectiva USB" (enchufado) y comprobarlo con `powercfg /q`;
    - "Restablecer";
    - ocultar y volver a mostrar un ajuste y comprobarlo en Opciones de energía del Panel de control;
    - "Restaurar todo" deja todo como antes;
    - el registro tiene líneas `set | power-screen | …`.
  - **Probador de ratón:** con un ratón de 1000 Hz marca ~1000; con uno de 4000/8000 Hz marca cerca de su valor; al parar el ratón las cifras no se hunden.
  - **Comprobar en VM los valores de fábrica** (lista para el plan 4): `AcDefault` de los 8 ajustes de `power-notes.yml` en Intel, AMD y un procesador híbrido.
- [ ] **Step 3:** `dotnet build OpTicX.sln` (0 advertencias) y suite completa. Esperado: PASS.
- [ ] **Step 4:** Commit: `chore(app): power and mouse pages pass, VM checklist`
