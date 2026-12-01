# OpTicXoptimizer menu (plan 2 de 4) — plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** construir la app WPF "OpTicXoptimizer menu": catálogo con detección de estado, aplicar/revertir/restaurar por función, cambio de perfil con pantalla de revisión, en español e inglés, con el estilo "oscuro gaming" aprobado.

**Architecture:**
- Un nuevo proyecto WPF `src/OpTicX.App` (net48) reutiliza el motor tal cual a través de `CliContext.CreateDefault(catalogDir)`. No llama a `Cli.Run`: el playbook sigue usando `OpTicX.Cli.exe`.
- MVVM sin frameworks: view-models con `INotifyPropertyChanged`, `RelayCommand` propio. Los view-models no tocan WPF y se prueban con xUnit sobre un `TweakEngine` construido con `FakeChange`.
- Todas las operaciones del motor pasan por un único `OperationRunner`: van fuera del hilo de la interfaz y de una en una.

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, WPF (SDK-style con `<UseWPF>true</UseWPF>`), xUnit (proyecto de pruebas existente). Sin dependencias nuevas. Iconos con la fuente del sistema "Segoe MDL2 Assets".

**Spec:** `docs/specs/2026-11-23-opticxoptimizer-design.md` (sección 5.6; perfiles en 5.4; revertir en 5.3). Maquetas aprobadas: estilo A "oscuro gaming" (colores en Global Constraints).

**Revisión 30/11/2026:** cinco perfiles (`torneo` y `hardcore` añadidos, spec 5.4), avisos de Torneo y Hardcore, confirmación escrita de Hardcore y funciones `opt-in` (desmarcadas por defecto en la revisión).

**Fuera de este plan:**
- flujos guiados de Defender (Protección contra alteraciones) y niveles de Windows Update: plan 4, cuando entren en el catálogo;
- Energía avanzada, probador de ratón y los tipos de cambio "por dispositivo" y "atributo de energía" (spec 5.2 y 5.6): plan propio (2b), después de este;
- ofrecer revertir al desinstalar y avisar de versiones nuevas: plan 3 (playbook/instalador);
- ejecutar la app de verdad: prueba manual en VM con `docs/app-smoke-test.md`.

## Global Constraints

- Target `net48`, `<UseWPF>true</UseWPF>`, `<Prefer32Bit>false</Prefer32Bit>`, manifiesto `requireAdministrator`. Nombre del ejecutable: `OpTicXoptimizer.exe`. Título de ventana: `OpTicXoptimizer menu`.
- El catálogo se carga desde la carpeta `catalog` junto al exe.
- Sin paquetes NuGet nuevos.
- La app nunca escribe en el sistema directamente: solo `TweakEngine.Apply/Revert/RestoreDefaults` y `CliContext.CreateRestorePoint`.
- Paleta (exacta):
  - fondo `#0F1115`, barra lateral `#0B0D10`, tarjetas `#171A21`;
  - texto `#E6E9EF`, texto secundario `#8B93A3`;
  - acento `#22D3EE` sobre fondo de acento `#0E3A44`;
  - aviso `#FBBF24` sobre fondo de aviso `#3A2E0E`;
  - interruptor apagado `#2A2F3A`;
  - texto sobre botón de acento `#0F1115`.
- Idiomas:
  - textos de la interfaz en `Strings.es.xaml` y `Strings.en.xaml`; los textos de cada función salen del catálogo (`Name/Does/Tradeoff` `.Es/.En`).
  - Idioma por defecto: español si `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es"`, si no inglés.
  - La elección se guarda en `%LOCALAPPDATA%\OpTicXoptimizer\language.txt` (`es` o `en`).
- Ids de perfil, en este orden: `seguro`, `competitivo`, `extremo`, `torneo`, `hardcore`.
  - Etiquetas ES: "Seguro/Competitivo/Extremo/Torneo/Hardcore".
  - Etiquetas EN: "Safe/Competitive/Extreme/Tournament/Hardcore".
  - La app toma la lista de `CatalogValidator.KnownProfiles`; no la repite.
- Las pruebas nunca lanzan la app ni ejecutan el motor contra el sistema real: siempre `FakeChange` y carpetas temporales.
- Accesibilidad: todo control interactivo tiene `AutomationProperties.Name` y se puede usar con teclado (Tab/Espacio/Enter).

## Review Focus

1. **Catálogo inválido o carpeta `catalog` ausente:** la app no aplica nada y muestra el error con la lista de problemas, en lugar de cerrarse (prueba en Task 2).
2. **Una función falla al aplicar o revertir** (por ejemplo copia corrupta o servicio protegido): las demás siguen, la fila muestra el error y el resumen lo cuenta (pruebas en Tasks 3 y 5).
3. **Doble clic o clics rápidos mientras una operación corre:** nunca dos operaciones del motor a la vez (prueba en Task 3).
4. **Windows revirtió una función que habíamos aplicado** (no aplicada, pero con copia guardada): se ve como "Revertida por Windows", no como "No aplicada" (pruebas en Tasks 1 y 3).
5. **Perfiles con aviso (Extremo, Torneo, Hardcore):** nunca se llega a la revisión sin confirmar antes el aviso de seguridad. En Hardcore, el botón de confirmar no funciona hasta escribir el nombre del perfil (pruebas en Task 5).

---

### Task 1: Motor — originales guardados, cinco perfiles y funciones opt-in

**Files:**
- Modify: `src/OpTicX.Engine/Engine/TweakEngine.cs`, `src/OpTicX.Engine/Catalog/CatalogValidator.cs`, `src/OpTicX.Engine/Catalog/TweakDefinition.cs`
- Modify (añadir `torneo, hardcore` a `profiles`): `catalog/gaming/gamedvr-off.yml`, `catalog/network/network-throttling-off.yml`, `catalog/services/print-spooler-off.yml`, `tests/OpTicX.Engine.Tests/Fixtures/catalog-basic/game-dvr.yml`
- Test: `tests/OpTicX.Engine.Tests/TweakEngineTests.cs`, `CatalogValidatorTests.cs`, `CatalogLoaderTests.cs` (y las listas de perfiles de `CliTests.cs` si dejan de validar)

**Interfaces:**
- Produces:
  - `public bool HasOriginals(TweakDefinition t)` en `TweakEngine`. Devuelve true si algún cambio de `t` (resuelto con el mismo `resolveChanges`) tiene entrada en el `BackupStore` para su `Scope` y `Key`. No lee ni escribe el sistema más allá de `resolveChanges`.
  - `CatalogValidator.KnownProfiles = { "seguro", "competitivo", "extremo", "torneo", "hardcore" }`. El orden es la escalera.
  - Regla acumulativa generalizada: si una función está en el perfil de posición *i*, debe estar en todos los de posición > *i*. Si no, el error es `"profiles not cumulative"`.
  - Riesgo alto: solo si la función no está en `seguro` ni en `competitivo` (mismo mensaje `"high risk outside extremo"`). Torneo y Hardcore no añaden niveles de riesgo: "muy alto" de las fichas se escribe `high`.
  - `TweakDefinition.OptIn` (`bool`, YAML `opt-in`, por defecto `false`): la función pertenece al perfil, pero sale **desmarcada** en la revisión (spec 5.4: CPU sin reposo, interrupciones USB, y los ajustes "Rendimiento: ninguno" de Hardcore).

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - En `TweakEngineTests`:
    - `HasOriginals_AfterApply_True`: valor `"7"`, applied `"0"`, `Apply` → `HasOriginals == true`.
    - `HasOriginals_Untouched_False`.
    - `HasOriginals_AfterRevert_False`.
    - `HasOriginals_WindowsReverted_TrueAndNotApplied`: tras `Apply`, el fake vuelve a `"7"` → `Detect == NotApplied` y `HasOriginals == true` (Review Focus 4).
  - En `CatalogValidatorTests`:
    - el `Valid()` por defecto pasa a los cinco perfiles;
    - `ExtremoWithoutTorneoNotCumulative` (`{extremo}`) y `TorneoWithoutHardcoreNotCumulative` (`{torneo}`) → `"profiles not cumulative"`;
    - `HardcoreOnly_HighRisk_Ok` (`{hardcore}`, `high`) y `TorneoAndHardcore_HighRisk_Ok` → sin errores.
  - En `CatalogLoaderTests`:
    - la expectativa de perfiles del fixture pasa a los cinco;
    - `OptIn_DefaultsFalse` y `OptIn_LoadsTrue`, este con un YAML temporal con `opt-in: true`.
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "HasOriginals|Cumulative|HighRisk|OptIn"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `HasOriginals`, la lista de cinco perfiles, la regla generalizada y `OptIn`. Actualizar los tres YAML de `catalog/` y el fixture.
- [ ] **Step 4:** Volver a ejecutar las pruebas y luego la suite completa. Esperado: PASS, incluido `RealCatalogTests`, que valida el `catalog/` real.
- [ ] **Step 5:** Commit: `feat(engine): HasOriginals, five profiles and opt-in tweaks`

---

### Task 2: Proyecto WPF, tema, idiomas y ventana principal

**Files:**
- Create: `src/OpTicX.App/OpTicX.App.csproj` (WinExe, net48, `UseWPF`, `AssemblyName` OpTicXoptimizer, `app.manifest` requireAdministrator, referencia a OpTicX.Engine; copia `..\..\catalog\**` a `catalog\` en la salida). Añadirlo a `OpTicX.sln`.
- Create: `src/OpTicX.App/App.xaml(.cs)`, `src/OpTicX.App/MainWindow.xaml(.cs)`
- Create: `src/OpTicX.App/Theme/Theme.xaml`: colores de Global Constraints como `SolidColorBrush`, más estilos de botón de acento, botón secundario, interruptor (`CheckBox` con plantilla de interruptor 30×16), etiqueta tipo píldora, tarjeta, fila de menú lateral.
- Create: `src/OpTicX.App/Strings/Strings.es.xaml`, `Strings.en.xaml` (`ResourceDictionary` de `sys:String` con las mismas claves; todas las cadenas de la interfaz salen de aquí con `DynamicResource`).
- Create: `src/OpTicX.App/Infrastructure/ObservableObject.cs`, `RelayCommand.cs`, `Localizer.cs`
- Create: `src/OpTicX.App/ViewModels/MainViewModel.cs`, `SettingsViewModel.cs`; `src/OpTicX.App/Views/SettingsView.xaml`, `LoadErrorView.xaml`
- Modify: `tests/OpTicX.Engine.Tests/OpTicX.Engine.Tests.csproj` (referencia a `OpTicX.App`)
- Test: `tests/OpTicX.Engine.Tests/App/LocalizerTests.cs`, `tests/OpTicX.Engine.Tests/App/MainViewModelTests.cs`

**Interfaces:**
- Produces:
  - `abstract class ObservableObject : INotifyPropertyChanged`, con `protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = null)`.
  - `class RelayCommand : ICommand`, con ctor `(Action<object> execute, Func<object,bool> canExecute = null)` y `void RaiseCanExecuteChanged()`.
  - `class Localizer : ObservableObject`, con ctor `(string settingsFile, CultureInfo uiCulture)`:
    - `string Language { get; set; }` (`"es"|"en"`): al cambiarlo se guarda en el archivo y se dispara `LanguageChanged`;
    - `event EventHandler LanguageChanged`;
    - `string Pick(LocalizedText t)` devuelve `t.Es` o `t.En`, y si falta usa el otro idioma.
    - El cambio de diccionario WPF (`Strings.xx.xaml`) lo hace `App.xaml.cs` al recibir `LanguageChanged`; `Localizer` no toca WPF.
  - `enum Page { Home, Catalog, Profiles, Settings }`
  - `class MainViewModel : ObservableObject`, con ctor `(Func<CliContext> loadContext, Localizer localizer)`:
    - `Page CurrentPage`, `ICommand Navigate` (parámetro `Page`);
    - `bool IsLoaded`, `IReadOnlyList<string> LoadErrors`;
    - `CliContext Context`, `Localizer Localizer`.
    - Carga: llama a `loadContext()` y luego a `CatalogValidator.Validate(ctx.Catalog)`. Una excepción o una lista no vacía (incluido el catálogo con 0 tweaks) → `IsLoaded = false` y `LoadErrors` con los mensajes.
  - `class SettingsViewModel`: `Localizer`, `string Version` (versión del ensamblado), `ICommand OpenLog` (abre `%ProgramData%\OpTicXoptimizer\log.txt` con la app por defecto si existe).
- Producción: `App.xaml.cs` crea `new MainViewModel(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")), new Localizer(<ruta language.txt>, CultureInfo.CurrentUICulture))`.
- Ventana: barra lateral de 120 px con "OpTicX" en acento y 4 entradas (Inicio, Catálogo, Perfiles, Ajustes), entrada activa sobre fondo de acento; a la derecha, la página actual (un `ContentControl` con `DataTemplate` por view-model). Si `!IsLoaded`, se muestra `LoadErrorView` (título "No se pudo cargar el catálogo", lista de errores) y las entradas quedan sin efecto.

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `Localizer_DefaultsToSpanishForEsCulture` (`es-CO` → `"es"`), `Localizer_DefaultsToEnglishOtherwise` (`fr-FR` → `"en"`).
  - `Localizer_PersistsChoice`: poner `"en"`, crear un Localizer nuevo con el mismo archivo y `es-ES` → `"en"`.
  - `Localizer_Pick_FallsBackToOtherLanguage`: `{Es=null, En="x"}` con `"es"` → `"x"`.
  - `Main_InvalidCatalog_NotLoadedWithErrors`: el contexto lleva un tweak sin `Name.Es` → `IsLoaded == false` y `LoadErrors` no vacío (Review Focus 1).
  - `Main_LoaderThrows_NotLoaded`: `loadContext` lanza `DirectoryNotFoundException("catalog")` → `IsLoaded == false` y `LoadErrors[0]` contiene `"catalog"`.
  - `Main_Navigate_ChangesPage`.
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "Localizer|Main_"`. Esperado: FAIL.
- [ ] **Step 3:** Crear el proyecto, el tema, las cadenas, la infraestructura, los view-models, `MainWindow`, `SettingsView` y `LoadErrorView`.
- [ ] **Step 4:** `dotnet build OpTicX.sln` (0 advertencias) y suite completa. Esperado: PASS. No ejecutar la app.
- [ ] **Step 5:** Commit: `feat(app): WPF shell, dark theme, ES/EN strings`

---

### Task 3: Catálogo — filas, estados y acciones

**Files:**
- Create: `src/OpTicX.App/Infrastructure/OperationRunner.cs`
- Create: `src/OpTicX.App/ViewModels/TweakRowViewModel.cs`, `CatalogViewModel.cs`; `src/OpTicX.App/Views/CatalogView.xaml(.cs)`
- Test: `tests/OpTicX.Engine.Tests/App/CatalogViewModelTests.cs`, `tests/OpTicX.Engine.Tests/App/OperationRunnerTests.cs`

**Interfaces:**
- Consumes: `TweakEngine.Detect/Apply/Revert/RestoreDefaults/HasOriginals` (Task 1), `Localizer.Pick` (Task 2), `CliContext`.
- Produces:
  - `class OperationRunner : ObservableObject`:
    - `bool IsBusy`;
    - `Task RunAsync(Action work)`: ejecuta en `Task.Run` y no permite dos a la vez; si ya hay una en curso, devuelve inmediatamente sin ejecutar.
    - Las excepciones se propagan al que espera la `Task`.
    - Ctor `(Func<Action, Task> scheduler = null)`, para que las pruebas puedan ejecutar en línea.
  - `enum RowStatus { Applied, NotApplied, Partial, RevertedByWindows, NotCompatible, Error }`
  - `class TweakRowViewModel : ObservableObject`:
    - `TweakDefinition Tweak`;
    - `string Name, Does, Tradeoff, Category, Risk` (textos según el idioma, que se refrescan con `LanguageChanged`);
    - `RowStatus Status`, `string ErrorMessage`, `string IncompatibleReason`;
    - `bool IsOn` (true si Applied o Partial), `bool IsExpanded`;
    - `ICommand Toggle, Revert, RestoreDefaults, OpenSource`;
    - `void Refresh()`.
    - Estado: `NotCompatible` si `Detect == NotCompatible`; `RevertedByWindows` si `Detect` es `NotApplied` o `Partial` y `HasOriginals`; si no, lo que diga `Detect`.
    - `Toggle`: si está encendida, `Revert`; si no, `Apply`. Va por `OperationRunner`, después llama a `Refresh()`, y una excepción → `Status = Error` con `ErrorMessage` y escritura en `ctx.Log`.
    - Las funciones `type: action` no muestran interruptor.
  - `class CatalogViewModel : ObservableObject`:
    - `ObservableCollection<TweakRowViewModel> Rows`;
    - `ICollectionView View`, agrupada por `Category` y ordenada por `Name`;
    - `string Search` (filtra por nombre o descripción, sin distinguir mayúsculas);
    - `CatalogFilter Filter` (`All|Applied|HighRisk`);
    - `ICommand RefreshAll`.
- Vista (según la maqueta): barra con buscador, filtros en píldoras y conmutador ES|EN.
  - Grupos con encabezado "<Categoría> · N".
  - Cada fila muestra nombre, estado en píldora, "Riesgo bajo/medio/alto" e interruptor.
  - Al expandir: "Qué hace" / "Qué pierdes" (el segundo en color de aviso) y los botones "Revertir a tu valor original", "Valor de Windows" y "Fuente".
  - Píldoras de estado: Aplicada (acento), Revertida por Windows (aviso), No compatible (texto secundario, con el motivo), Error (aviso, con el mensaje).

- [ ] **Step 1: Escribir las pruebas que fallan** (motor con `FakeChange`, `OperationRunner` en línea):
  - `Row_Untouched_NotApplied`, `Row_AfterToggle_Applied`, `Row_ToggleTwice_RevertsToOriginal` (el valor del fake vuelve a `"7"`).
  - `Row_WindowsReverted_ShowsRevertedByWindows` (Review Focus 4).
  - `Row_Incompatible_NotCompatibleAndToggleDoesNothing`.
  - `Row_ApplyThrows_StatusErrorWithMessage_OtherRowsUnaffected` (Review Focus 2).
  - `Row_RestoreDefaults_WritesDefault`.
  - `Row_LanguageChange_UpdatesTexts`.
  - `Catalog_Search_FiltersCaseInsensitive`, `Catalog_FilterApplied_OnlyApplied`, `Catalog_FilterHighRisk`.
  - `Runner_SecondCallWhileBusy_IsIgnored`: con un scheduler que no termina la primera tarea, la segunda acción no se ejecuta (Review Focus 3).
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "Row_|Catalog_|Runner_"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar `OperationRunner`, los view-models y `CatalogView`.
- [ ] **Step 4:** Build sin advertencias y suite completa. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(app): catalog page with live status and per-tweak actions`

---

### Task 4: Inicio — perfil actual y contadores

**Files:**
- Create: `src/OpTicX.App/ViewModels/HomeViewModel.cs`, `src/OpTicX.App/Profiles/ProfileMath.cs`; `src/OpTicX.App/Views/HomeView.xaml(.cs)`
- Test: `tests/OpTicX.Engine.Tests/App/HomeViewModelTests.cs`, `tests/OpTicX.Engine.Tests/App/ProfileMathTests.cs`

**Interfaces:**
- Consumes: `CatalogViewModel.Rows` (Task 3), `CliContext.ProfileFile`.
- Produces:
  - `static class ProfileMath`:
    - `IEnumerable<TweakRowViewModel> Members(IEnumerable<TweakRowViewModel> rows, string profile)`: funciones `toggle` compatibles cuyo `Profiles` contiene el perfil.
    - `bool IsCustomized(IEnumerable<TweakRowViewModel> rows, string profile)`: true si algún miembro **no opt-in** no está en `Applied`, o si alguna función toggle compatible que no es miembro está en `Applied` o `Partial`. Un miembro opt-in no cuenta en ninguno de los dos sentidos: aplicado o no, el perfil no sale "personalizado".
  - `class HomeViewModel : ObservableObject`:
    - `string ProfileId` (contenido de `ProfileFile`, o null si no existe), `string ProfileLabel`;
    - `int AppliedCount, NotAppliedCount, RevertedByWindowsCount`;
    - `ICommand ChangeProfile` (navega a Perfiles);
    - `void Refresh()`.
    - `ProfileLabel`: nombre localizado del perfil, más " (personalizado)" / " (customized)" si `IsCustomized`; si no hay perfil, "Ninguno"/"None".
- Vista (según la maqueta): "Perfil actual" + etiqueta, botón de acento "Cambiar perfil" y tres tarjetas de contadores (Aplicadas en acento, No aplicadas en secundario, Revertidas por Windows en aviso).

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `Members_OnlyCompatibleTogglesInProfile`.
  - `Customized_FalseWhenExactlyProfileApplied`, `Customized_TrueWhenMemberNotApplied`, `Customized_TrueWhenExtraApplied`.
  - `Customized_FalseWhenOptInMemberNotApplied` y `Customized_FalseWhenOptInMemberApplied`.
  - `Home_Counts`.
  - `Home_NoProfileFile_LabelNone`.
  - `Home_Label_ProfileCustomized_ES` (`"Competitivo (personalizado)"`) y `_EN` (`"Competitive (customized)"`).
  - `Home_Label_Torneo_EN` (`"Tournament"`).
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "Members_|Customized_|Home_"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Build sin advertencias y suite completa. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(app): home page with current profile and counters`

---

### Task 5: Perfiles — avisos (Extremo, Torneo, Hardcore), revisión y aplicar

**Files:**
- Create: `src/OpTicX.App/ViewModels/ProfilesViewModel.cs`, `ReviewViewModel.cs`, `ReviewItemViewModel.cs`; `src/OpTicX.App/Views/ProfilesView.xaml(.cs)`, `ReviewView.xaml(.cs)`
- Test: `tests/OpTicX.Engine.Tests/App/ProfilesViewModelTests.cs`, `tests/OpTicX.Engine.Tests/App/ReviewViewModelTests.cs`

**Interfaces:**
- Consumes: `ProfileMath` (Task 4), `TweakRowViewModel` (Task 3), `OperationRunner`, `CliContext.CreateRestorePoint/ProfileFile/EnsureDataDir/Log`, `Compatibility.NeedsLaptopWarning(t, ctx.System)`.
- Produces:
  - `class ProfilesViewModel : ObservableObject`:
    - `ICommand Choose` (parámetro: id de perfil);
    - `string WarningProfile` (id del perfil cuyo aviso se muestra, o null), `bool ShowWarning`, `ICommand ConfirmWarning`, `ICommand CancelWarning`;
    - `string ConfirmText` (lo que escribe el usuario) y `bool NeedsTypedConfirmation` (true solo con `hardcore`);
    - `ReviewViewModel Review` (null hasta que hay revisión).
    - Elegir `extremo`, `torneo` o `hardcore` muestra primero su aviso. La revisión se crea solo después de `ConfirmWarning` (Review Focus 5).
    - Con `hardcore`, `ConfirmWarning.CanExecute` es false hasta que `ConfirmText`, sin espacios alrededor y sin distinguir mayúsculas, sea igual a "Hardcore".
  - `class ReviewItemViewModel : ObservableObject`: `TweakRowViewModel Row`, `bool IsChecked` (inicial `!Row.Tweak.OptIn` para aplicar; `true` para revertir), `bool IsRevert`, `string Warning` (el `Tradeoff`, más el aviso de portátil si corresponde).
  - `class ReviewViewModel : ObservableObject`, con ctor `(string profile, IEnumerable<TweakRowViewModel> rows, CliContext ctx, OperationRunner runner)`:
    - `ICollectionView Items` (agrupados por `Category`);
    - `int ToApplyCount, ToRevertCount, CheckedCount, TotalCount`;
    - `ICommand Apply`, `ICommand Cancel`;
    - `ReviewResult Result`.
    - Contenido: aplicar = miembros del perfil que no están en `Applied`; revertir = funciones toggle compatibles en `Applied` o `Partial` que no son miembros.
  - `class ReviewResult { int Applied; int Reverted; List<string> Errors; bool RestorePointCreated; }`
  - `Apply`, todo dentro de un único `runner.RunAsync`:
    1. `ctx.CreateRestorePoint("OpTicXoptimizer", log)`, una vez.
    2. Para cada elemento marcado, `Revert` o `Apply`, con try/catch por elemento: los errores se acumulan y el resto continúa (Review Focus 2).
    3. Escribir el id del perfil en `ProfileFile` (antes `ctx.EnsureDataDir`).
    4. Refrescar las filas.
- Vistas:
  - **ProfilesView:** cinco tarjetas (Seguro/Competitivo/Extremo/Torneo/Hardcore), cada una con una línea de descripción de la spec (sección 5.4). Las de Torneo y Hardcore incluyen la pregunta para elegir entre ellas: ES "¿Necesitas la Tienda, Game Pass o actualizar Windows? Elige Torneo." y "Sin Tienda ni actualizaciones: solo benchmarks, LAN u offline." / EN "Need the Store, Game Pass or Windows updates? Pick Tournament." y "No Store, no updates: benchmarks, LAN or offline only."
  - **Avisos:** tarjeta en color de aviso con los botones "Entiendo el riesgo" y "Cancelar". Textos:
    - **Extremo:** "Desactiva mitigaciones de CPU y el aislamiento del núcleo. El PC queda más expuesto a ataques conocidos y algunos anticheats pueden dejar de funcionar." / EN equivalente.
    - **Torneo:** "Desactiva Defender, SmartScreen, los avisos de UAC y las actualizaciones automáticas. El PC queda sin antivirus. Para desactivar Defender, apaga antes a mano la Protección contra alteraciones en Seguridad de Windows; si no, se omite." / EN "Turns off Defender, SmartScreen, UAC prompts and automatic updates. The PC is left without an antivirus. To turn off Defender, first switch off Tamper Protection yourself in Windows Security; otherwise it is skipped."
    - **Hardcore:** "Desactiva UAC por completo y Windows Update. La Tienda, la app Xbox y Game Pass pueden dejar de funcionar. No uses este PC para navegar ni para tu banco. Escribe Hardcore para confirmar." / EN "Turns off UAC completely and Windows Update. The Store, the Xbox app and Game Pass may stop working. Do not use this PC for browsing or banking. Type Hardcore to confirm." Lleva un cuadro de texto enlazado a `ConfirmText`.
  - **ReviewView** (según la maqueta):
    - "Cambiar a / Perfil <x>", y "Se aplican N · se revierten M";
    - grupos plegables con casillas, cada una con su aviso en color de aviso;
    - al pie, "Se crea un punto de restauración y se guardan tus valores", "Cancelar" y el botón de acento "Aplicar {CheckedCount} de {TotalCount}" (EN "Apply {0} of {1}");
    - al terminar, resumen con aplicadas, revertidas y la lista de errores.

- [ ] **Step 1: Escribir las pruebas que fallan:**
  - `Choose_Competitivo_OpensReviewDirectly`.
  - `Choose_Extremo_ShowsWarningFirst`, `ConfirmWarning_OpensReview`, `CancelWarning_NoReview` (Review Focus 5).
  - `Choose_Torneo_ShowsWarningFirst`.
  - `Choose_Hardcore_ConfirmDisabledUntilNameTyped`: con `""` y `"hard"`, `CanExecute == false`; con `" hardcore "`, `true` (Review Focus 5).
  - `Review_OptInItem_UncheckedByDefault` y `Review_OptInItem_CanBeChecked_ThenApplied`.
  - `Review_Lists_ToApplyAndToRevert` (con los conteos exactos).
  - `Review_Unchecked_NotApplied`.
  - `Review_Apply_CreatesRestorePointOnce_WritesProfileFile`.
  - `Review_Apply_OneFails_OthersContinue_ErrorListed` (Review Focus 2).
  - `Review_RestorePointFails_StillApplies_ResultSaysNoRestorePoint`.
  - `Review_LaptopWarning_AppendedForLaptopWarnTweakOnLaptop`.
  - `Review_ButtonText_ES` (`"Aplicar 31 de 32"` con 32 elementos y 1 desmarcado).
- [ ] **Step 2:** `dotnet test tests/OpTicX.Engine.Tests --filter "Choose_|ConfirmWarning_|CancelWarning_|Review_"`. Esperado: FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** Build sin advertencias y suite completa. Esperado: PASS.
- [ ] **Step 5:** Commit: `feat(app): profiles with warnings, review and apply`

---

### Task 6: Revisión visual y de accesibilidad (sin ejecutar la app)

**Files:**
- Modify: las vistas XAML de las Tasks 2–5 según lo que encuentre la revisión.
- Create: `docs/app-smoke-test.md`

**Interfaces:**
- Consumes: todas las vistas.

- [ ] **Step 1:** Revisar cada vista contra la paleta y las maquetas aprobadas:
  - solo colores del tema (nada de colores escritos a mano en las vistas);
  - `AutomationProperties.Name` en todo control interactivo;
  - orden de tabulación lógico;
  - textos siempre vía `DynamicResource` o view-model (ninguna cadena visible escrita a mano en XAML).

  Corregir lo que falte.
- [ ] **Step 2:** Escribir `docs/app-smoke-test.md`: la lista de comprobaciones manuales para la VM, en orden:
  1. abrir (pide permisos de administrador);
  2. catálogo inválido;
  3. cambiar de idioma;
  4. aplicar, revertir y restaurar una función;
  5. cambiar de perfil con una función desmarcada;
  6. avisos de Extremo y Torneo; en Hardcore, que no se puede confirmar sin escribir el nombre; una función opt-in sale desmarcada;
  7. revertido por Windows (forzar el valor a mano en regedit);
  8. teclado sin ratón.
- [ ] **Step 3:** `dotnet build OpTicX.sln` (0 advertencias) y suite completa. Esperado: PASS.
- [ ] **Step 4:** Commit: `chore(app): theme and accessibility pass, VM smoke checklist`
