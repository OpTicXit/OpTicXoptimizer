# Hardware: Monitor en vivo y BIOS — plan

> Ejecución: nativa, con un revisor final.

**Objetivo:** llenar las dos páginas «Próximamente» de Hardware:
- **Monitor en vivo:** sensores con gráficas de 5 minutos.
- **BIOS:** datos de la placa, ajustes que importan con su estado y «Reiniciar en la BIOS».

**Arquitectura:**
- **Monitor:** comparte el `LiveReadings` único de `MainViewModel`, con el historial subido a 300 muestras. El paso de muestras a series es una función pura.
- **BIOS:**
  - lee el firmware detrás de `IFirmwareSource`;
  - el contenido viene de `catalog-notes/bios.yml`;
  - el estado de cada ajuste lo calcula una función pura a partir de `FirmwareInfo` y `RamReport`.

**Tecnología:** C# net48, WPF MVVM y xUnit.
- Tests: `dotnet test tests/OpTicX.Engine.Tests`
- Capturas: `OPTICX_SCREENSHOTS=1 dotnet test --filter ScreenshotRender`

**Spec:** docs/specs/2026-12-07-opticx-hardware-design.md

## Restricciones globales
- Sin paquetes NuGet nuevos.
- Textos es/en propios, con las mismas claves.
- Los tests no leen WMI ni el registro real, ni ejecutan `shutdown.exe`.
- Reinicio: `shutdown.exe /r /fw /t 5`, siempre detrás de `confirm` y solo si el modo es UEFI.
- Arranque seguro: `HKLM\SYSTEM\CurrentControlSet\Control\SecureBoot\State`, valor `UEFISecureBootEnabled`: 1 activado, 0 desactivado, ausente desconocido.
- Modo de arranque: `HKLM\SYSTEM\CurrentControlSet\Control`, valor `PEFirmwareType`: 2 UEFI, 1 heredado, otro desconocido.
- Historial: `LiveReadings.MaxHistory = 300`. Home y Overclock pintan las 60 últimas.

## Foco de la revisión
- **PC sin sensores de GPU ni de temperatura:** el Monitor muestra «—» con su motivo, sin gráficas vacías que parezcan un 0 real.
- **Dos GPU (integrada y dedicada):** una sección por GPU y ninguna mezcla de series entre ellas.
- **Salir del Monitor a otra página que no sea Home ni Overclock:** `LiveReadings` se para.
- **Modo heredado o `PEFirmwareType` ilegible:** «Reiniciar en la BIOS» desactivado, y ningún comando se ejecuta aunque se invoque.
- **`Win32_BIOS` con fecha vacía o con formato raro:** la fecha sale «—» y el ajuste «Actualizar la BIOS» como «No se puede saber», sin excepción.

### Task 1: Motor — firmware y contenido de BIOS
**Archivos:**
- `src/OpTicX.Engine/Hardware/FirmwareInfo.cs`: `FirmwareInfo`, `IFirmwareSource` y `WindowsFirmwareSource`.
- `src/OpTicX.Engine/Hardware/BiosContent.cs`.
- `catalog-notes/bios.yml`.
- Tests: `tests/OpTicX.Engine.Tests/BiosTests.cs`.

**Interfaces que produce:**
- `class FirmwareInfo { string BoardMaker, BoardModel, BiosMaker, BiosVersion; DateTime? BiosDate; bool? Uefi; bool? SecureBoot; bool? Virtualization; }`, donde `null` = desconocido.
- `interface IFirmwareSource { FirmwareInfo Read(); }`.
- `WindowsFirmwareSource(IRegistry reg)`:
  - placa: `Win32_BaseBoard`;
  - BIOS: `Win32_BIOS` (`Manufacturer`, `SMBIOSBIOSVersion`, `ReleaseDate`);
  - virtualización: `Win32_Processor.VirtualizationFirmwareEnabled`;
  - arranque seguro y modo: los dos valores del registro de las restricciones globales.
  - Cada lectura falla por separado y deja `null`.
- `static DateTime? FirmwareInfo.ParseWmiDate(string s)`: lee los 8 primeros dígitos (`yyyyMMdd`); con cualquier otra cosa, `null`.
- `enum BiosState { Good, Check, Unknown }`.
- `class BiosItem { string Id; LocalizedText Name, What, Advice, Where; }`.
- `class BiosContent { List<BiosItem> Items; static BiosContent Load(string file); static BiosContent Empty; }`.
- `static BiosState BiosRules.StateOf(string id, FirmwareInfo fw, RamReport ram, DateTime today)`:
  - `xmp-expo`: `Check` si `ram.Issues` contiene `BelowRated` o `BelowPartNumber`; `Good` si `ram` no es null; si no, `Unknown`.
  - `secure-boot`: true → `Good`, false → `Check`, null → `Unknown`.
  - `uefi`: igual que `secure-boot`.
  - `virtualization`: igual que `secure-boot`.
  - `bios-update`: `BiosDate` null → `Unknown`; más de 2 años antes de `today` → `Check`; si no, `Good`.
  - cualquier otro id (`resizable-bar`): `Unknown`.

**`bios.yml`:** 6 ítems, en este orden: `xmp-expo`, `secure-boot`, `uefi`, `virtualization`, `resizable-bar`, `bios-update`. Cada ítem lleva `name`, `what`, `advice` y `where`, todos con `es` y `en`. Textos propios y breves.

**Pasos:**
1. Escribir los tests:
   - `Firmware_ParseWmiDate`: `"20240315000000.000000+000"` → 2024-03-15; `""`, `null` y `"abc"` → null.
   - `Bios_StateOf_Rules`: un caso por cada regla de arriba, incluido `bios-update` justo en los 2 años y pasado de ellos.
   - `BiosContent_Real_LoadsSixItems_WithEsAndEn`: carga el `catalog-notes/bios.yml` real y comprueba los ids en orden y que ningún texto es/en esté vacío.
   - `WindowsFirmwareSource_ReadsRegistryFlags`: con `FakeRegistry`, comprueba los casos 1/0/ausente y 2/1/otro. Las consultas WMI se envuelven en `try` para que el test no dependa de ellas; solo se comprueban los valores del registro.
2. Ejecutar los tests: deben fallar porque las clases no existen.
3. Implementar las clases. `BiosContent.Load` usa YamlDotNet con kebab-case, como `OverclockContent.Load`.
4. Ejecutar los tests: deben pasar. Hacer commit `feat(engine): firmware info, BIOS content and state rules`.

### Task 2: Historial de 5 minutos y series del Monitor
**Archivos:**
- `LiveReadings.cs`: `MaxHistory` pasa a 300.
- `HomeViewModel.cs` y `OverclockViewModel.cs`: en `ApplySample`, `var h = Live.History` pasa a ser las 60 últimas (`Tail(h, 60)`).
- Nuevo `src/OpTicX.App/Monitor/MonitorSeries.cs`.
- Tests: `tests/OpTicX.Engine.Tests/App/MonitorSeriesTests.cs`.

**Interfaces que produce:**
- `class Metric { string Value; string Peak; IReadOnlyList<double> Points; }`. `Value` y `Peak` valen `"—"` si no hay datos y `Points` va de 0 a 1.
- `class GpuMetrics { string Name; Metric Load, Temp, Hotspot, Core, Mem, Power, Fan; string Vram; }`.
- `class DiskMetrics { string Name; string Temp; string Wear; }`.
- `class MonitorFrame { Metric CpuLoad, CpuMhz, CpuTemp, Ram; string RamText; List<GpuMetrics> Gpus; List<DiskMetrics> Disks; }`.
- `static MonitorFrame MonitorSeries.Build(IReadOnlyList<LiveSample> history, long totalRam)`:
  - % y °C se normalizan entre 0 y 100;
  - MHz y W, entre 0 y el máximo de la ventana;
  - las GPU se emparejan por `Name` en cada muestra;
  - si no hay sensores de GPU, `Gpus` lleva una sola entrada con `Name = null` y solo `Load`, que sale de `LiveSample.Gpu`;
  - `Ram` vale `1 - libre/total`, o `"—"` si `totalRam <= 0`.

**Pasos:**
1. Escribir los tests:
   - `Series_EmptyHistory_AllDashes`.
   - `Series_PeakIsMaxOfWindow`: CPU °C con 50, 70 y 60 → Value `"60 °C"`, Peak `"70 °C"` y Points `[0.5, 0.7, 0.6]`.
   - `Series_TwoGpus_KeptApartByName`.
   - `Series_NoGpuSensors_FallsBackToCounterLoad`.
   - `Series_MissingSamplesSkipped`: una muestra sin `CpuTempC` no añade un punto 0.
   - `LiveReadings_KeepsThreeHundred`: con un temporizador falso y 310 ticks, el historial queda en 300.
2. Ejecutar los tests: deben fallar.
3. Implementar los cambios y `Tail`.
4. Ejecutar todos los tests (Home y Overclock tienen que seguir en verde). Hacer commit `feat(monitor): five-minute history and monitor series`.

### Task 3: Página Monitor en vivo
**Archivos:**
- `ViewModels/MonitorViewModel.cs`.
- `Views/MonitorView.xaml` y `.cs`.
- `MainViewModel` (rama de `CurrentContent` y `UpdateLive`).
- `MainWindow.xaml` (DataTemplate y fila del menú con el estilo NavRow).
- `SoonViewModel` (quitar Monitor).
- Strings es/en: añadir las claves `Monitor.*` y quitar las `Soon.Monitor.*`.

**Interfaces:**
- **Usa:** `MonitorSeries.Build` (Task 2) y los textos `Live.*` existentes para los motivos.
- **Produce:**
  - `MonitorViewModel(LiveReadings live, Func<long> totalRam, Localizer loc)`, con `Frame` (`MonitorFrame`), `OnShown()` y `OnHidden()`;
  - `Sampled` llega al hilo de la UI por el `SynchronizationContext`, igual que en `OverclockViewModel`.
- **`UpdateLive`:** `wanted` incluye `Page.Monitor` y llama a `(content as MonitorViewModel)?.OnShown()`.
- **`totalRam`:** sale de `Context.System.TotalRamBytes`.
- **Vista:**
  - encabezado y rejilla de 2×2 con `Card`;
  - cada métrica en una línea con el nombre, `Value` en grande, «máx. {Peak}» y un `Sparkline` de 32 px;
  - motivos de las lecturas que faltan: `SensorLines` sigue sirviendo los textos (`Live.NoCpuTemp`, `Live.NoGpuSensors` y `Live.NoDiskSensors`), que se muestran cuando la métrica está en `"—"`.

**Pasos:**
1. Escribir los tests:
   - `Main_MonitorPage_IsNotSoon`.
   - `Main_LeavingMonitor_StopsLive`: con la fábrica de `LiveReadings` y un temporizador falso, al ir a Monitor `IsRunning` es true y al ir a Red es false.
   - `Monitor_Sample_UpdatesFrame`.
2. Ejecutar los tests: deben fallar.
3. Implementar la página.
4. Ejecutar los tests. Añadir la captura «monitor» a ScreenshotRender, con un `LiveReadings` con historial falso, 2 GPU y 1 disco. Hacer commit `feat(monitor): Live monitor page`.

### Task 4: Página BIOS
**Archivos:**
- `ViewModels/BiosViewModel.cs`.
- `Views/BiosView.xaml` y `.cs`.
- `MainViewModel` (la rama `Page.Bios` y la propiedad reemplazable `FirmwareSource`, que por defecto es `new WindowsFirmwareSource(new WindowsRegistry())`).
- `MainWindow.xaml`.
- `SoonViewModel`.
- Strings es/en: añadir las claves `Bios.*` y quitar las `Soon.Bios.*`.

**Interfaces:**
- **Usa:**
  - de Task 1: `IFirmwareSource`, `BiosContent`, `BiosRules.StateOf`;
  - `RamAnalysis.Analyze(hw, overclockContent)` con `IHardwareSource`, como hace Overclock;
  - `ICommandRunner` (`Context.Commands`).
- **Produce:**
  - `BiosViewModel(IFirmwareSource fw, IHardwareSource hw, OverclockContent oc, BiosContent content, ICommandRunner commands, Func<string,bool> confirm, Action openOverclock, Localizer loc, Action<string> toast, Func<DateTime> today)`;
  - propiedades `Info` (`FirmwareInfo`), `Items` (`BiosItemRow { Name, What, Advice, Where, State, StateText, HasGuide }`), `IsLoading` y `LoadTask`;
  - comandos `RebootToFirmware` (`CanExecute` = `Info?.Uefi == true`), `OpenGuide` (llama a `openOverclock`) y `Refresh`.
- **Contenido:** campo nuevo `CliContext.BiosContent`, que se carga en el mismo sitio y de la misma forma que `OverclockContent`. Si falta el archivo, `BiosContent.Empty`.
- **La lectura** va en `Task.Run`, igual que en `NetworkViewModel`.
- **`RebootToFirmware`:**
  1. `confirm(loc.Text("Bios.Reboot.Confirm"))`; si no confirma, no se hace nada;
  2. se ejecuta `commands.Run("shutdown.exe", "/r /fw /t 5")`;
  3. si `ExitCode != 0`, un toast `Bios.Reboot.Failed` con la salida.
- **Vista:**
  - tarjeta «Tu placa»: filas de etiqueta y valor, «—» si falta un valor, y «Reiniciar en la BIOS» a la derecha del título;
  - tarjeta «Ajustes que importan»: una fila por ítem con nombre, `StatusTag` (Bien / Revisar / No se puede saber), qué hace, consejo y «Dónde está». El ítem `xmp-expo` lleva el botón «Ver guía».

**Pasos:**
1. Escribir los tests:
   - `Bios_Reboot_Confirmed_RunsShutdownFw`: comprueba el comando exacto.
   - `Bios_Reboot_Declined_RunsNothing`.
   - `Bios_Reboot_LegacyOrUnknown_CannotExecute_AndRunsNothing`: `Uefi` false o null, `CanExecute` false, y `Execute` forzado no ejecuta nada.
   - `Bios_Reboot_Fails_ShowsToast`.
   - `Bios_Items_StatesFromFirmware`: con un firmware falso con arranque seguro desactivado, la fila `secure-boot` sale como `Check`.
   - `Main_BiosPage_IsNotSoon`.
2. Ejecutar los tests: deben fallar.
3. Implementar la página.
4. Ejecutar los tests. Añadir la captura «bios» con un firmware falso. Hacer commit `feat(bios): BIOS page with board info, settings that matter and reboot to firmware`.

### Task 5: Capturas, revisor final y commit
1. Ejecutar todos los tests y las capturas «monitor» y «bios». Hacer commit solo de esas dos capturas y restaurar las demás con `git checkout docs/redesign-screens`.
2. Buscar con grep que no queden claves `Soon.Monitor` ni `Soon.Bios` en Strings.
3. Un revisor final, con el modelo más capaz y con el foco de la revisión de arriba. Arreglar lo que encuentre y hacer commit.
