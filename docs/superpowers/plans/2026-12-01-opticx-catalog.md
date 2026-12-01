# Catálogo completo de los cinco perfiles (plan 4): plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** que el catálogo contenga todas las funciones de las fichas de `docs/perfiles/`, con sus textos ES/EN, valores y fuentes. Con eso, el playbook aplica de verdad Seguro, Competitivo, Extremo, Torneo y Hardcore.

**Architecture:**
- **Motor:** cuatro ampliaciones pequeñas que el catálogo necesita.
  - Un plan de energía propio de OpTicX.
  - No dejar copias huérfanas cuando falla una escritura.
  - La condición "Protección contra alteraciones apagada".
  - Dispositivos por clase.
  - Dos tipos de cambio nuevos: apps preinstaladas (`appx`) y exclusiones de Defender.
- **Catálogo:**
  - un YAML por función en `catalog/<categoría>/`;
  - un grupo por fila de las fichas;
  - el texto de cada grupo en `catalog-notes/playbook.yml`.
- **App:**
  - aviso antes de activar una función de riesgo alto desde el catálogo;
  - etiqueta "Se omite" cuando falta la condición de Defender.
- **Herramienta de build:** genera `docs/catalogo-revision.md`, la lista que el autor aprueba antes de publicar (spec 5.8).

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, WPF, xUnit, YamlDotNet. Sin paquetes nuevos.

**Spec:**
- `docs/specs/2026-11-23-opticxoptimizer-design.md`: 5.2, 5.3, 5.4, 5.8 y 5.9.
- Las fichas de `docs/perfiles/` (1 a 5 y `energia-avanzada.md`) fijan qué hace cada grupo, qué se pierde, el riesgo y los valores.

**Decisiones de este plan** (cambian o concretan el spec; el autor las revisa con el plan):

1. **Plan de energía propio.** Seguro ya no activa "Alto rendimiento" tal cual:
   - crea, si no existe, el plan **"OpTicX Alto rendimiento"** (GUID fijo, copia de Alto rendimiento o, si no existe, de Equilibrado) y lo activa;
   - todos los ajustes de energía del catálogo se escriben en **ese** plan, nunca en los del usuario;
   - así desaparece el conflicto del validador (plan de Seguro frente a ajustes de Competitivo) y las copias no se mezclan con las de la pantalla Energía avanzada.
2. **Defender en Torneo:**
   - se apagan la protección en tiempo real y el envío de muestras **con directivas**, que Windows respeta si la Protección contra alteraciones está apagada;
   - **los servicios de Defender no se tocan**: Windows los protege incluso como administrador, y otros playbooks reinician en modo seguro para tocarlos;
   - el resultado para el jugador es el mismo: Defender deja de escanear.
   - Si la protección sigue encendida, el grupo se omite.
3. **Windows Update en Hardcore:**
   - se desactivan `wuauserv` y `UsoSvc` y se pausa hasta 2099;
   - **`WaaSMedicSvc` no se toca**: Windows lo protege igual que a Defender. Si reactiva el servicio, la app lo muestra como "Revertido por Windows".

**Fuera de este plan:**
- La aprobación de los textos por el autor (spec 5.8). Este plan genera el documento para hacerla y no bloquea el merge.
- La medición con benchmarks (`evidence: pending` en todas).
- Probar en el PC real del autor (4 GB, AMD Athlon Silver, probablemente portátil): se hace con el playbook terminado, usando `docs/playbook-checklist.md`.
- Que la desinstalación muestre progreso al revertir (en memoria para más adelante).

## Global Constraints

- **Plataforma:**
  - net48 con `Prefer32Bit` false;
  - sin paquetes NuGet nuevos;
  - `dotnet build OpTicX.sln` con 0 advertencias.
- **Formato de cada función** (spec 5.2), igual que `catalog/gaming/gamedvr-off.yml`:
  - `id`, `group`, `category`, `profiles`, `risk`, `windows`, `name`, `does`, `tradeoff` (ES/EN), `type: toggle`, `changes`, `evidence: { status: pending }` y `sources`, con al menos una URL;
  - `opt-in` y `conditions` cuando la ficha lo pide.
- **Perfiles acumulativos:** una función de Competitivo lleva `[competitivo, extremo, torneo, hardcore]`.
- **`default`:**
  - el valor de fábrica de Windows, `'<absent>'` si el valor no existe;
  - si no hay fuente oficial, se usa el valor más común en una instalación limpia de Windows 11 y `evidence.notes` dice "valor por defecto por verificar en el PC de prueba".
- **Riesgo:** el de la ficha, en minúsculas (`low`, `medium`, `high`; "muy alto" pasa a `high`). Riesgo alto solo desde Extremo; el validador ya lo exige.
- **Avisos y opciones:**
  - `laptop-warn` en todo lo que la ficha marca "Aviso en portátiles";
  - `desktop-only` en lo que dice "en portátiles, no disponible";
  - `opt-in: true` en lo que dice "Desmarcado por defecto".
- **Ajustes de energía:**
  - solo el valor enchufado (`mode: ac`) y siempre `scheme: opticx`;
  - los GUID salen de `catalog-notes/power-notes.yml` y del subgrupo que `PowrProfReader` ya lista.
- **"Lo que ningún perfil hace"** (`docs/perfiles/README.md`) nunca aparece en el catálogo. Lo comprueba `RealCatalogTests`.
- **Textos:**
  - `does` y `tradeoff` siguen la ficha y nunca prometen más que ella (nada de "retraso nulo" ni FPS concretos);
  - cada grupo nuevo tiene su texto corto en `catalog-notes/playbook.yml`, que `PlaybookGenerator.Validate` exige;
  - grupos de riesgo alto en la página de aviso de su perfil (`extremo`, `torneo` o `hardcore`), nunca en `review`.
- **Pruebas:**
  - nunca tocan el sistema real: `FakeRegistry`, `FakeCommandRunner`, falsos y carpetas temporales;
  - `RealCatalogTests` y `RealPlaybookText_ValidatesAgainstRealCatalog` pasan con el catálogo real.
- **Commits:** terminan con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Revertir después de cambiar de plan de energía a mano:** los ajustes vuelven a su valor en el plan OpTicX y el plan del usuario no se toca. Prueba `PowerSetting_OpticxScheme_WritesByGuid` en Task 1.
2. **Una escritura falla a mitad de una función** (clave protegida o servicio que no deja cambiarse): no queda una copia que haga mostrar "Revertido por Windows". Prueba `Apply_FailedWrite_LeavesNoBackup` en Task 2.
3. **Protección contra alteraciones encendida, o la clave no se puede leer:** el grupo Defender se omite sin error y el resto del perfil se aplica. Pruebas `TamperOff_UnreadableMeansOn` y `Compatibility_TamperOff` en Task 2.
4. **Una app preinstalada ya desinstalada o inexistente en esa edición:** no da error. Revertir solo reinstala si el paquete sigue en el sistema; si no, lo dice. Pruebas en Task 3.
5. **Portátil (como el PC de prueba):**
   - nada de `desktop-only` se aplica;
   - los ajustes de energía solo cambian el valor enchufado;
   - las funciones `laptop-warn` avisan.

   Prueba `RealCatalog_LaptopRules` en Task 4.

---

### Task 1: Plan de energía "OpTicX Alto rendimiento"

**Files:**
- Modify: `src/OpTicX.Engine/Catalog/TweakDefinition.cs` (`PowerSettingSpec.Scheme`)
- Modify: `src/OpTicX.Engine/Changes/PowerSchemeChange.cs`, `PowerSettingChange.cs`
- Modify: `src/OpTicX.Engine/Catalog/CatalogValidator.cs`
- Modify: `src/OpTicX.Engine/Power/PowerBackupKeys.cs` (`Saved` ignora las claves con plan)
- Test: `tests/OpTicX.Engine.Tests/PowerChangeTests.cs`, `CatalogValidatorTests.cs`, `PowerBackupKeysTests.cs`

**Interfaces:**
- `PowerSchemeSpec.Applied` admite el alias `opticx`.
  - **Aplicar:**
    - si `powercfg /list` no contiene el GUID `5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1`, ejecuta `powercfg /duplicatescheme 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c 5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b1`; si falla porque no existe Alto rendimiento, repite con Equilibrado (`381b4222-f694-41f0-9685-ff5bb260df2e`);
    - después, `powercfg /changename 5f1d6b3e-… "OpTicX Alto rendimiento"` y `/setactive`.
  - **Revertir:** vuelve a activar el plan guardado, como ahora. El plan OpTicX no se borra.
- `PowerSettingSpec.Scheme`: `null`, que significa el plan activo (la pantalla Energía avanzada), o `opticx`.
  - Con `opticx`, todos los `powercfg` usan el GUID fijo en lugar de `SCHEME_CURRENT`, y antes de escribir se asegura que el plan existe (misma lógica, sin activarlo).
  - La clave de copia es `power-setting:opticx:<sub>:<set>:<mode>`.
  - Leer **no crea nada**: si el plan OpTicX no existe, devuelve el `default` del spec, así que la función sale "no aplicada" sin error.
- `PowerBackupKeys.Saved` devuelve solo las claves de 4 partes. Las de 5 las revierten las funciones del catálogo.
- Validador:
  - quita la regla "plan de energía y ajustes de energía en el mismo perfil";
  - añade: en el catálogo, todo `power-setting` debe llevar `scheme: opticx` y `mode: ac`;
  - `SchemeAliases` incluye `opticx`.

- [ ] **Step 1: Write the failing tests:**
  - `PowerScheme_Opticx_DuplicatesWhenMissing`: `FakeCommandRunner` sin el GUID en `/list` recibe `/duplicatescheme 8c5e7fda… 5f1d6b3e…`, luego `/changename` y luego `/setactive 5f1d6b3e…`.
  - `PowerScheme_Opticx_FallsBackToBalanced`: si el primer `/duplicatescheme` sale con código distinto de 0, se usa `381b4222…`.
  - `PowerSetting_OpticxScheme_WritesByGuid`:
    - escribe con `/setacvalueindex 5f1d6b3e-… <sub> <set> 100`, nunca con `SCHEME_CURRENT`;
    - la clave es `power-setting:opticx:…`.
  - `PowerSetting_OpticxMissing_ReadsDefaultWithoutCreating`: sin el GUID en `/list`, leer devuelve el `default` y no se ejecuta `/duplicatescheme`.
  - `Validator_PowerSettingNeedsOpticxAc` y `Validator_SchemeAndSettingsTogetherNowOk`.
  - `PowerBackupKeys_SavedSkipsSchemeKeys`.
- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~Power|FullyQualifiedName~CatalogValidator"`. Expected: FAIL.
- [ ] **Step 3:** implementa.
- [ ] **Step 4:** `dotnet test`. Expected: todo PASS.
- [ ] **Step 5: Commit** `feat(power): OpTicX power scheme; catalog power settings target it`.

### Task 2: Motor: escrituras fallidas, Protección contra alteraciones y dispositivos por clase

**Files:**
- Modify: `src/OpTicX.Engine/Engine/TweakEngine.cs`, `src/OpTicX.Engine/Backup/BackupStore.cs` (si hace falta un `Remove` que ya existe)
- Modify: `src/OpTicX.Engine/SystemAccess/SystemInfo.cs`, `src/OpTicX.Engine/Engine/Compatibility.cs`, `CatalogValidator.cs`
- Modify: `src/OpTicX.Engine/Catalog/TweakDefinition.cs` (`DeviceSpec.ClassGuid`, `DeviceSpec.Target`), `src/OpTicX.Engine/Changes/DeviceChange.cs` / `ChangeFactory.cs`
- Test: `TweakEngineTests.cs`, `CompatibilityTests.cs`, `DeviceChangeTests.cs`, `ChangeFactoryTests.cs`

**Interfaces:**
- **`TweakEngine.Apply`:** si `Write` lanza, borra la copia que guardó **en esta misma llamada** (solo si no existía antes) y relanza. Una copia anterior nunca se borra.
- **Protección contra alteraciones:**
  - `SystemInfo.TamperProtectionOn` (bool) lee `HKLM\SOFTWARE\Microsoft\Windows Defender\Features`, `TamperProtection`, DWORD;
  - 4 o 0 significa apagada; cualquier otro valor, o no poder leerla, significa encendida;
  - el constructor de pruebas gana el parámetro con valor por defecto `true`.
- **Condición nueva `tamper-off`:** no compatible si `TamperProtectionOn`. El validador la admite.
- **`DeviceSpec`:**
  - `ClassGuid` (string, opcional) filtra las instancias por su valor `ClassGUID`, sin distinguir mayúsculas, en lugar de por `Services`; el validador exige uno de los dos;
  - `Target`: `instance` (por defecto, como ahora) o `driver`;
  - con `driver`, el cambio se escribe en `HKLM\SYSTEM\CurrentControlSet\Control\Class\<valor Driver de la instancia>`, y `Subkey` es relativo a esa clave;
  - las instancias sin `Driver` se saltan, como las ilegibles.

- [ ] **Step 1: Write the failing tests:**
  - `Apply_FailedWrite_LeavesNoBackup`: un `FakeChange` que lanza en `Write` no deja la clave en `BackupStore`, y `Detect` no da "Revertido por Windows".
  - `Apply_FailedWrite_KeepsOlderBackup`: una copia anterior sigue tras el fallo.
  - `TamperOff_UnreadableMeansOn`: falla la lectura del registro.
  - `Compatibility_TamperOff`: con 5, no compatible; con 4, compatible.
  - `Device_ClassGuidFilter_DriverTarget`: un `FakeRegistry` con dos instancias PCI, una de clase de red (`{4d36e972-e325-11ce-bfc1-08002be10318}`, con `Driver` = `{4d36e972…}\0001`) y otra de otra clase. Sale un solo cambio, en `HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e972…}\0001`, valor `PnPCapabilities`.
  - `Validator_DeviceNeedsServicesOrClass`.
- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~TweakEngine|FullyQualifiedName~Compatibility|FullyQualifiedName~Device|FullyQualifiedName~CatalogValidator"`. Expected: FAIL.
- [ ] **Step 3:** implementa. `SystemInfo.Detect` lee la clave con la vista de 64 bits, como lee el número de build.
- [ ] **Step 4:** `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(engine): roll back backup on failed write; tamper-off condition; device class targets`.

### Task 3: Tipos de cambio `appx` y `defender-exclusion`

**Files:**
- Create: `src/OpTicX.Engine/Changes/AppxChange.cs`, `src/OpTicX.Engine/Changes/DefenderExclusionChange.cs`
- Modify: `TweakDefinition.cs` (`AppxSpec { Package }`, `DefenderExclusionSpec { Path }`), `ChangeSpec`, `ChangeFactory.cs`, `CatalogValidator.cs`
- Test: `tests/OpTicX.Engine.Tests/AppxChangeTests.cs`, `DefenderExclusionChangeTests.cs`

**Interfaces:**
Ambos ejecutan `powershell.exe -NoProfile -NonInteractive -Command "<script>"` con `ICommandRunner`.
- El nombre de paquete o la ruta se validan antes de llegar al script:
  - paquete: `^[A-Za-z0-9.]+$`;
  - ruta: absoluta, sin comillas, `;`, `` ` ``, `$` ni saltos de línea;
  - si no cumplen, `ArgumentException`.

**`AppxChange`** (scope `User`; clave `appx:<Package>`):
- **Valores:** `present` / `absent`. Aplicado = `absent`. El `default` del catálogo es `present`.
- **Leer:** `Get-AppxPackage -Name '<pkg>' | Select -First 1 -Expand PackageFullName`. Sin salida = `absent`.
- **Escribir `absent`:** `Get-AppxPackage -Name '<pkg>' | Remove-AppxPackage`. Solo el usuario actual; nunca `-AllUsers` ni se quita del aprovisionamiento.
- **Escribir `present`:**
  - `Get-AppxPackage -AllUsers -Name '<pkg>' | Select -First 1 | % { Add-AppxPackage -DisableDevelopmentMode -Register "$($_.InstallLocation)\AppxManifest.xml" }`;
  - si no queda copia en el sistema, lanza `InvalidOperationException` con el texto "reinstala la app desde Microsoft Store".
- **`TargetExists`:** siempre true. Un paquete que no existe se lee como `absent`, así que ya cuenta como aplicado y no da error.

**`DefenderExclusionChange`** (scope `Machine`; clave `defender-exclusion:<ruta en minúsculas>`):
- **Valores:** `present` / `absent`. Aplicado = `present`. El `default` es `absent`.
- **Leer:** `(Get-MpPreference).ExclusionPath -contains '<ruta>'`. `True` = `present`.
- **Escribir:** `Add-MpPreference -ExclusionPath '<ruta>'` o `Remove-MpPreference -ExclusionPath '<ruta>'`.
- Si PowerShell devuelve un código distinto de 0, lanza con su salida.

- [ ] **Step 1: Write the failing tests** (con `FakeCommandRunner`):
  - `Appx_ReadAbsentWhenNoOutput`.
  - `Appx_RemoveUsesCurrentUserOnly`: el script no contiene `-AllUsers` en la escritura de `absent`.
  - `Appx_RestoreRegistersStagedCopy`.
  - `Appx_RestoreWithoutCopyThrowsStoreHint`.
  - `Appx_RejectsBadPackageName`: con `a';rm x`.
  - `DefenderExclusion_ReadsAndWrites`.
  - `DefenderExclusion_RejectsQuote`.
  - `Validator_AppxAndExclusionSpecs`: aceptan `present` / `absent` y nada más.
- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~Appx|FullyQualifiedName~DefenderExclusion|FullyQualifiedName~CatalogValidator"`. Expected: FAIL.
- [ ] **Step 3:** implementa.
- [ ] **Step 4:** `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(engine): appx and Defender exclusion change types`.

### Task 4: Catálogo de Seguro y Competitivo

**Files:**
- Create: los YAML de abajo en `catalog/<categoría>/`
- Modify: `catalog/gaming/gamedvr-off.yml` (añade los cambios de la ficha que faltan)
- Modify: `catalog-notes/playbook.yml` (un texto por grupo nuevo)
- Modify: `tests/OpTicX.Engine.Tests/RealCatalogTests.cs`

**Grupos y cambios.** Todas las rutas de registro llevan `HKLM\` o `HKCU\`. Los valores DWORD van en decimal; `<a>` = `<absent>`.

| Grupo (página) | Id de función | Perfiles desde | Cambios: ruta \| nombre \| tipo \| aplicado \| por defecto | Riesgo y opciones |
|---|---|---|---|---|
| `gaming-capture` (review) | `gamedvr-off` | seguro | `HKCU\System\GameConfigStore` \| GameDVR_Enabled \| dword \| 0 \| 1; `HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR` \| AppCaptureEnabled \| dword \| 0 \| `<a>`; `HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR` \| AllowGameDVR \| dword \| 0 \| `<a>` | low |
| `fso` (review) | `fso-off` | seguro | `HKCU\System\GameConfigStore`: GameDVR_FSEBehaviorMode 2, GameDVR_HonorUserFSEBehaviorMode 1, GameDVR_DXGIHonorFSEWindowsCompatible 1, GameDVR_FSEBehavior 2 (dword; defectos `<a>`) | low |
| `mpo` (review) | `mpo-off` | seguro | `HKLM\SOFTWARE\Microsoft\Windows\Dwm` \| OverlayTestMode \| dword \| 5 \| `<a>` | low, laptop-warn |
| `mmcss-games` (review) | `mmcss-games` | seguro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games`: `GPU Priority` dword 8 / 8; Priority dword 6 / 2; `Scheduling Category` string High / Medium; `SFIO Priority` string High / Normal | low |
| `network` (review) | `network-throttling-off` | seguro | ya existe | low |
| `system-responsiveness` (review) | `system-responsiveness` | seguro | `…\Multimedia\SystemProfile` \| SystemResponsiveness \| dword \| 10 \| 20 | low |
| `hags` (review) | `hags-on` | seguro | `HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers` \| HwSchMode \| dword \| 2 \| `<a>`; `windows.min` 19045 | low |
| `power-plan` (review) | `opticx-power-plan` | seguro | `power-scheme: { applied: opticx, default: balanced }` | low, laptop-warn |
| `background-apps` (review) | `background-apps-off` | seguro | `HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications` \| GlobalUserDisabled \| dword \| 1 \| `<a>`; `HKLM\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy` \| LetAppsRunInBackground \| dword \| 2 \| `<a>` | low |
| `telemetry-basic` (review) | `telemetry-basic` | seguro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection` \| AllowTelemetry \| dword \| 1 \| `<a>` | low |
| `ads` (review) | `ads-suggestions-off` | seguro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager`: ContentDeliveryAllowed, OemPreInstalledAppsEnabled, PreInstalledAppsEnabled, PreInstalledAppsEverEnabled, SilentInstalledAppsEnabled, SoftLandingEnabled, SystemPaneSuggestionsEnabled, RotatingLockScreenEnabled, RotatingLockScreenOverlayEnabled, SubscribedContent-310093Enabled, -338387Enabled, -338388Enabled, -338389Enabled, -338393Enabled, -353694Enabled, -353696Enabled (dword 0 / 1); `HKCU\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo` \| Enabled \| dword \| 0 \| 1; `HKLM\SOFTWARE\Policies\Microsoft\Windows\CloudContent` \| DisableWindowsConsumerFeatures \| dword \| 1 \| `<a>` | low |
| `services-print` (review) | `print-spooler-off` | competitivo | ya existe | low (la ficha dice "Bajo"; hoy es `medium`, se corrige) |
| `services-unused` (review) | `services-unused-off` | competitivo | servicios a `disabled`: Fax (manual), MapsBroker (delayed-auto), RetailDemo (manual), dmwappushservice (manual), WerSvc (manual) | low |
| `telemetry-full` (review) | `diagtrack-off` | competitivo | servicio DiagTrack disabled / auto; `HKLM\SYSTEM\CurrentControlSet\Control\WMI\Autologger\AutoLogger-Diagtrack-Listener` \| Start \| dword \| 0 \| 1 | low |
| `cpu-power` (review) | `cpu-parking-off` | competitivo | power-setting opticx/ac CPMINCORES (subgrupo de procesador `54533251-82be-4824-96c1-47b60b740d00`) 100 | medium, laptop-warn |
| `usb-pcie-power` (review) | `usb-pcie-power-off` | competitivo | power-setting opticx/ac: suspensión selectiva USB 0, tiempo de espera del concentrador 0, USB 3 link 0, ASPM de PCIe 0 (GUID de `power-notes.yml`) | low, laptop-warn |
| `network-power` (review) | `nic-power-off` | competitivo | `device: { class-guid: '{4d36e972-e325-11ce-bfc1-08002be10318}', enumerator: PCI, target: driver, name: PnPCapabilities, kind: dword, applied: '24', default: '<absent>' }` | low, laptop-warn |
| `cpu-boost` (review) | `cpu-boost-epp` | competitivo | power-setting opticx/ac: PERFBOOSTMODE 2 (agresivo), PERFEPP 0 | low, laptop-warn |
| `foreground-priority` (review) | `win32-priority` | competitivo | `HKLM\SYSTEM\CurrentControlSet\Control\PriorityControl` \| Win32PrioritySeparation \| dword \| 38 \| 2 | low |
| `timer-resolution` (review) | `global-timer-resolution` | competitivo | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\kernel` \| GlobalTimerResolutionRequests \| dword \| 1 \| `<a>`; `windows.min` 22000 | low |
| `power-hidden` (review) | `power-hidden-visible` | competitivo | `power-attributes: { applied: visible }` | low |
| `hibernation` (review) | `hibernation-off` | competitivo | `HKLM\SYSTEM\CurrentControlSet\Control\Power` \| HibernateEnabled \| dword \| 0 \| 1 | low, laptop-warn |
| `mouse-accel` (review) | `mouse-accel-off` | competitivo | `HKCU\Control Panel\Mouse`: MouseSpeed string 0 / 1; MouseThreshold1 string 0 / 6; MouseThreshold2 string 0 / 10 | low |
| `ntfs-last-access` (review) | `ntfs-last-access-off` | competitivo | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem` \| NtfsDisableLastAccessUpdate \| dword \| 2147483649 \| 2147483650 | low |
| `copilot-cortana` (review) | `copilot-cortana-off` | competitivo | `HKCU\Software\Policies\Microsoft\Windows\WindowsCopilot` \| TurnOffWindowsCopilot \| dword \| 1 \| `<a>`; `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Chat` \| ChatIcon \| dword \| 3 \| `<a>`; `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search` \| AllowCortana \| dword \| 0 \| `<a>`; `HKCU\Software\Policies\Microsoft\Windows\Explorer` \| DisableSearchBoxSuggestions \| dword \| 1 \| `<a>` | low |
| `apps-preinstalled` (review) | una función por app: `appx-clipchamp` (Clipchamp.Clipchamp), `appx-news` (Microsoft.BingNews), `appx-weather` (Microsoft.BingWeather), `appx-solitaire` (Microsoft.MicrosoftSolitaireCollection), `appx-tips` (Microsoft.Getstarted), `appx-feedback` (Microsoft.WindowsFeedbackHub), `appx-maps` (Microsoft.WindowsMaps), `appx-todo` (Microsoft.Todos), `appx-teams` (MSTeams), `appx-family` (MicrosoftCorporationII.MicrosoftFamily) | competitivo | `appx: { package: <nombre>, applied: absent, default: present }` | low |

- **Regla de los ajustes de energía:** el valor `default` de cada `power-setting` es el `recommended`/defecto que ya documenta `power-notes.yml` cuando lo da. Si no lo da, el defecto de Equilibrado según Microsoft Learn ("Processor power management options" y "USB/PCI Express power settings"), con la URL en `sources`.

- [ ] **Step 1: Write the failing tests** en `RealCatalogTests.cs`:
  - `RealCatalog_ProfilesMatchSheets`: cada grupo de la tabla existe y su primer perfil es el indicado.
  - `RealCatalog_NeverList`: ningún cambio toca `useplatformtick`, `EnableActiveProbing`, `DisabledComponents`, `LargeSystemCache`, `MouseDataQueueSize` ni la prioridad de `csrss`, y no hay `appx` de Microsoft Store, Xbox, Gaming Services, Photos, Calculator, Notepad, Paint, Terminal ni Snipping Tool.
  - `RealCatalog_LaptopRules`: todo `power-setting` es `ac`; las funciones de la tabla con laptop-warn lo llevan.
  - `RealCatalog_EverySourceIsUrl`.
- [ ] **Step 2:** `dotnet test --filter FullyQualifiedName~RealCatalog`. Expected: FAIL.
- [ ] **Step 3:**
  - escribe los YAML y los textos de grupo en `playbook.yml`;
  - los `does` y `tradeoff` salen de las columnas "Qué hace" y "Qué pierdes" de las fichas, en frases completas ES/EN;
  - los textos de grupo siguen el formato "Nombre: qué pierdes".
- [ ] **Step 4:** `dotnet test` (incluye `RealPlaybookText_ValidatesAgainstRealCatalog`). Expected: PASS.
- [ ] **Step 5: Commit** `feat(catalog): Safe and Competitive profiles`.

### Task 5: Catálogo de Extremo y Torneo (con periféricos a 8000 Hz)

**Files:**
- Create: los YAML de abajo
- Modify: `catalog-notes/playbook.yml`, `tests/OpTicX.Engine.Tests/RealCatalogTests.cs`

| Grupo (página) | Id | Desde | Cambios | Riesgo y opciones |
|---|---|---|---|---|
| `cpu-mitigations` (extremo) | `cpu-mitigations-off` | extremo | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management`: FeatureSettingsOverride dword 3 / `<a>`; FeatureSettingsOverrideMask dword 3 / `<a>` | high |
| `vbs-hvci` (extremo) | `vbs-hvci-off` | extremo | `HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard` \| EnableVirtualizationBasedSecurity \| dword \| 0 \| `<a>`; `HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity` \| Enabled \| dword \| 0 \| `<a>` | high |
| `defender-exclusions` (extremo) | `defender-game-exclusions` | extremo | `defender-exclusion` para `C:\Program Files (x86)\Steam`, `C:\Program Files\Epic Games`, `C:\Program Files\EA Games`, `C:\Program Files (x86)\Ubisoft`, `C:\Program Files (x86)\Battle.net`, `C:\XboxGames` | medium |
| `search-index` (review) | `wsearch-off` | extremo | servicio WSearch disabled / delayed-auto | medium |
| `sysmain` (review) | `sysmain-off` | extremo | servicio SysMain disabled / auto. El `tradeoff` dice que en discos duros y con poca RAM las apps tardan más en abrir. | medium |
| `fast-shutdown` (review) | `fast-shutdown` | extremo | `HKCU\Control Panel\Desktop`: AutoEndTasks string 1 / `<a>`; HungAppTimeout string 1000 / `<a>`; WaitToKillAppTimeout string 2000 / `<a>` | medium |
| `defender` (torneo) | `defender-realtime-off` | torneo | `conditions: [tamper-off]`. `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection`: DisableRealtimeMonitoring, DisableBehaviorMonitoring, DisableOnAccessProtection, DisableScanOnRealtimeEnable, DisableIOAVProtection (dword 1 / `<a>`); `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Spynet`: SpynetReporting dword 0 / `<a>`, SubmitSamplesConsent dword 2 / `<a>` | high |
| `smartscreen` (torneo) | `smartscreen-off` | torneo | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System` \| EnableSmartScreen \| dword \| 0 \| `<a>`; `HKLM\SOFTWARE\Policies\Microsoft\Edge` \| SmartScreenEnabled \| dword \| 0 \| `<a>`; `HKCU\Software\Microsoft\Windows\CurrentVersion\AppHost` \| EnableWebContentEvaluation \| dword \| 0 \| `<a>` | high |
| `uac-silent` (torneo) | `uac-no-prompt` | torneo | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System`: ConsentPromptBehaviorAdmin dword 0 / 5; PromptOnSecureDesktop dword 0 / 1 | high |
| `wu-manual` (torneo) | `wu-manual` | torneo | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU` \| NoAutoUpdate \| dword \| 1 \| `<a>`; `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate` \| ExcludeWUDriversInQualityUpdate \| dword \| 1 \| `<a>`. El `tradeoff` avisa de que en Windows Home puede no respetarse. | high |
| `hypervisor` (torneo) | `hypervisor-off` | torneo | `bcd: { element: hypervisorlaunchtype, applied: 'off', default: <lo que BcdChange lee en una instalación limpia; ver BcdChangeTests> }` | medium |
| `usb-device-power` (review) | `usb-device-power-off` | torneo | `device`, enumerator USB, servicios `HidUsb`, `usbhub`, `USBHUB3`, subkey `Device Parameters`: EnhancedPowerManagementEnabled dword 0 / 1; AllowIdleIrpInD3 dword 0 / 1; SelectiveSuspendEnabled dword 0 / 1 (las instancias con otro tipo se saltan, como ya hace `DeviceChange`) | low, laptop-warn |
| `cpu-idle` (torneo) | `cpu-idle-off` | torneo | power-setting opticx/ac IDLEDISABLE 1, defecto 0 | medium, `opt-in`, `desktop-only` |
| `usb-interrupts` (torneo) | `xhci-msi-affinity` | torneo | `device`, enumerator PCI, servicio `USBXHCI`, subkey `Device Parameters\Interrupt Management\MessageSignaledInterruptProperties`: MSISupported dword 1 / `<a>`; subkey `Device Parameters\Interrupt Management\Affinity Policy`: DevicePolicy dword 4 / `<a>`; AssignmentSetOverride binary `02` / `<a>` (núcleo 1) | high, `opt-in` |

- La línea superior de la página de Torneo en `playbook.yml` ya pide apagar la Protección contra alteraciones a mano. Con este grupo, el texto de `defender` dice que **se omite si sigue encendida**.

- [ ] **Step 1: Write the failing tests** en `RealCatalogTests.cs`:
  - `RealCatalog_ExtremeTorneoGroups`: grupos y primer perfil como en la tabla.
  - `RealCatalog_DefenderNeedsTamperOff`.
  - `RealCatalog_OptInDesktopOnly`: `cpu-idle-off` es opt-in y desktop-only; `xhci-msi-affinity` es opt-in.
  - `RealCatalog_HighRiskOnWarningPages`: todo grupo `high` tiene página `extremo`, `torneo` o `hardcore` en `playbook.yml`.
- [ ] **Step 2:** `dotnet test --filter FullyQualifiedName~RealCatalog`. Expected: FAIL.
- [ ] **Step 3:** escribe los YAML y los textos de grupo. Los `tradeoff` de VBS y mitigaciones nombran los anticheats (Vanguard, FACEIT) que pueden exigirlos.
- [ ] **Step 4:** `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(catalog): Extreme and Tournament profiles, 8000 Hz peripherals`.

### Task 6: Hardcore, interruptores solo de la app y documento de revisión

**Files:**
- Create: los YAML de abajo
- Modify: `catalog-notes/playbook.yml`, `RealCatalogTests.cs`
- Create: `tools/OpTicX.Build/CatalogReview.cs`; modify `tools/OpTicX.Build/Program.cs` (`--review`)
- Create (generado y versionado): `docs/catalogo-revision.md`
- Test: `tests/OpTicX.Engine.Tests/CatalogReviewTests.cs`

| Grupo (página) | Id | Desde | Cambios | Riesgo y opciones |
|---|---|---|---|---|
| `uac-off` (hardcore) | `uac-off` | hardcore | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System` \| EnableLUA \| dword \| 0 \| 1 | high |
| `wu-off` (hardcore) | `wu-off` | hardcore | servicios wuauserv disabled / manual, UsoSvc disabled / delayed-auto; `HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings`: PauseUpdatesExpiryTime, PauseFeatureUpdatesEndTime, PauseQualityUpdatesEndTime (string `2099-12-31T00:00:00Z` / `<a>`) | high |
| `settings-pages` (hardcore) | `settings-hide-security` | hardcore | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer` \| SettingsPageVisibility \| string \| `hide:windowsdefender;recovery` \| `<a>` | high, `opt-in` |
| `optical-fs` (hardcore) | `cdfs-udfs-off` | hardcore | servicios cdfs y udfs disabled; el defecto, el `Start` de una instalación limpia, con nota "por verificar" | medium, `opt-in` |
| — (sin perfil) | `wifi-off` | `profiles: []` | servicio WlanSvc disabled / auto | medium |
| — (sin perfil) | `bluetooth-off` | `profiles: []` | servicio bthserv disabled / manual | medium |

- **Funciones sin perfil:**
  - `PlaybookGenerator.Validate` no les pide grupo en `playbook.yml` (si hoy lo pide, ajusta la regla: solo grupos con al menos una función en algún perfil);
  - el validador del catálogo ya acepta `profiles: []` (compruébalo con una prueba).
- **`--review`** escribe `docs/catalogo-revision.md`:
  - una tabla por perfil, con grupo, función, riesgo, opciones, nombre, qué hace y qué pierdes (ES), en el orden de la escalera;
  - una sección "Solo en la app";
  - al final, la lista de fuentes por función;
  - es el documento que el autor aprueba (spec 5.8).

- [ ] **Step 1: Write the failing tests:**
  - `RealCatalog_HardcoreGroups`.
  - `RealCatalog_AppOnlyHasNoProfiles`.
  - `CatalogReview_ListsEveryTweakOnce`: con un catálogo en memoria de 3 funciones, cada `id` aparece una sola vez en su perfil más bajo, y las funciones sin perfil van en "Solo en la app".
  - `CatalogReview_EscapesPipes`: un texto con `|` no rompe la tabla.
- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~RealCatalog|FullyQualifiedName~CatalogReview"`. Expected: FAIL.
- [ ] **Step 3:** implementa y genera el documento con `dotnet run --project tools/OpTicX.Build -c Release -- --review`.
- [ ] **Step 4:** `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(catalog): Hardcore, app-only switches and the catalog review document`.

### Task 7: App: aviso de riesgo alto y "Se omite"

**Files:**
- Modify: `src/OpTicX.App/ViewModels/TweakRowViewModel.cs`, `CatalogViewModel.cs` (o donde se activa el interruptor)
- Modify: `src/OpTicX.App/Strings/Strings.es.xaml`, `Strings.en.xaml`
- Test: `tests/OpTicX.Engine.Tests/App/CatalogViewModelTests.cs`

**Interfaces:**
- **Aviso de riesgo alto:**
  - al **activar** desde el catálogo una función `risk: high`, el view-model pide confirmación con un `Func<string, bool> confirm`, el mismo patrón que ya usa la confirmación de "Restaurar todo" en `PowerViewModel`;
  - el mensaje es `Catalog.HighRiskConfirm`, con `{0}` = nombre y `{1}` = `tradeoff`;
  - si se cancela, el interruptor vuelve a su estado sin llamar al motor;
  - desactivar (revertir) no pide nada.
- **"Se omite":**
  - una fila `NotCompatible` cuya función tiene la condición `tamper-off` muestra `Catalog.SkippedTamper` ("Se omite: apaga a mano la Protección contra alteraciones para aplicarlo") en lugar de "No compatible".
- **Textos:**
  - `Catalog.HighRiskConfirm`: "{0}\n\nQué pierdes: {1}\n\n¿Aplicarlo?";
  - EN equivalente.

- [ ] **Step 1: Write the failing tests:**
  - `HighRiskToggle_AsksAndCancelKeepsOff`.
  - `HighRiskToggle_ConfirmApplies`.
  - `LowRiskToggle_NoPrompt`.
  - `RevertHighRisk_NoPrompt`.
  - `TamperSkipped_ShowsSkippedLabel`.
- [ ] **Step 2:** `dotnet test --filter FullyQualifiedName~CatalogViewModel`. Expected: FAIL.
- [ ] **Step 3:** implementa. En la app real, `confirm` es un `MessageBox` Sí/No; se conecta donde hoy se crea el view-model.
- [ ] **Step 4:** `dotnet build` (0 advertencias) y `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(app): confirm high-risk switches; show tamper-skipped functions`.
