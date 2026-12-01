# Playbook de AME, instalación y desinstalación (plan 3): plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** generar desde `catalog/` los dos playbooks de AME Wizard (`OpTicXoptimizer-ES.apbx` y `-EN.apbx`). Cada uno instala la app, aplica el perfil elegido con el motor y deja una desinstalación que ofrece revertirlo todo.

**Architecture:**
- **Motor:**
  - La CLI gana `--install`, `--begin` y `--finish`.
  - `--apply-group` solo actúa si `--prepare` preparó ese mismo perfil en esta ejecución (archivo de sesión). Así no importa qué hace AME con las casillas de páginas que se saltan.
  - `--revert-all` también devuelve las copias de la pantalla Energía avanzada.
  - Un `Installer` copia la app a `Program Files`, crea el acceso directo y la entrada de "Desinstalar programas", y la borra al desinstalar.
- **App:** `OpTicXoptimizer.exe --uninstall` pregunta si revertir todo y desinstala.
- **Herramienta de build** (`tools/OpTicX.Build`, consola net48):
  - lee el catálogo y los textos del playbook (`catalog-notes/playbook.yml`);
  - valida que encajan;
  - genera `playbook.conf` y `Configuration/main.yml` por idioma;
  - copia los binarios a `Executables/` y empaqueta con 7-Zip si está instalado.

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, WPF, xUnit, YamlDotNet (ya presente). Sin paquetes nuevos.

**Spec:** `docs/specs/2026-11-23-opticxoptimizer-design.md`: 3 (`playbook.conf`, builds), 5.1 (build desde el catálogo), 5.3 (desinstalar ofrece revertir todo), 5.5 (pantallas y cómo llegan las elecciones al motor), 5.7 (actualizar conserva las copias) y 6 (dos playbooks por idioma).

**Documentación de AME consultada (01/12/2026, docs.amelabs.net):**
- Raíz `<Playbook>`. Obligatorios: `Name`, `Username`, `UniqueId`, `ShortDescription`, `Title`, `Description`, `Details` y `Version`.
- `<FeaturePages>` con `<RadioPage DefaultOption="…">` / `<CheckboxPage>`, atributos `Description` y `DependsOn` (nombre de una opción de una página anterior), hijos `<TopLine Text/>`, `<BottomLine Text Link/>` y `<Options>`.
- `<RadioOption><Text/><Name/></RadioOption>` y `<CheckboxOption IsChecked="false"><Text/><Name/></CheckboxOption>` (`IsChecked` vale `true` por defecto).
- Entrada: `Configuration/main.yml` (`title:` y `actions:`).
- `!run`: `exe`, `args`, `exeDir`, `runas` (`currentUser`, `currentUserElevated`, `system`, `trustedInstaller`, por defecto TI), `wait`, `handleExitCodes`. El filtro `option:` admite un nombre, con `!` para negarlo.
- `.apbx` = 7z con contraseña `malte`, con los archivos en la raíz.
- **No documentado:** máximo de opciones por página, si cuentan las casillas de una página saltada, `!writeStatus` frente a `!status`, y la localización. Por eso: sesión en el motor, como mucho 6 opciones por página y dos playbooks.

**Fuera de este plan:**
- **El catálogo completo, con sus grupos y textos, es el plan 4.** Aquí `playbook.yml` solo trae los textos de perfiles y páginas, más los 3 grupos actuales (`gaming-capture`, `network`, `services-print`).
- **Spec 5.7, "no volver a aplicar lo que el usuario revirtió a propósito":** se ocupa de él la primera versión de actualización. En la primera instalación no hay nada que respetar.
- **Probar en un PC real:** el autor lo hará cuando el playbook esté listo, en su PC de 4 GB y AMD Athlon Silver. Este plan deja una lista de comprobación (Task 5).
- **La firma digital** (spec 3).

## Global Constraints

- **Plataforma:**
  - net48 con `Prefer32Bit` false en todos los proyectos;
  - sin paquetes NuGet nuevos;
  - `dotnet build OpTicX.sln` con 0 advertencias.
- **`playbook.conf`:**
  - `SupportedBuilds` 19045, 22631, 26100, 26200, 26300;
  - `Requirements` solo `NoPendingUpdates` y `PluggedIn`;
  - nunca `DefenderToggled`, `DefenderDisabled`, `NoAntivirus` ni `PasswordSet`;
  - sin `Overhaul`.
- **Ejecución en AME:**
  - todo `!run` lleva `runas: currentUserElevated` y `exeDir: true`;
  - `exe` es `OpTicX.Cli.exe`, ejecutado desde `Executables/`, la misma copia que se instala;
  - con TrustedInstaller, los archivos de `Program Files` quedarían con TI como propietario y los cambios `HKCU` irían al perfil equivocado (spec 5.5).
- **Nombres de opción en AME:**
  - perfiles: `profile-seguro`, `profile-competitivo`, `profile-extremo`, `profile-torneo`, `profile-hardcore`;
  - grupos: `<prefijo>-<grupo>`, con los prefijos `seg`, `comp`, `ext`, `tor` y `hc`;
  - confirmación de Hardcore: `hc-confirm`.
- **Copias y datos:**
  - la instalación y la desinstalación nunca borran `%ProgramData%\OpTicXoptimizer` ni `%LOCALAPPDATA%\OpTicXoptimizer` (copias, log, perfil);
  - reinstalar conserva las copias (spec 5.7).
- **Borrado de carpetas:** solo `Installer.TargetDir`, y solo si contiene `OpTicXoptimizer.exe`. Nunca una ruta que venga de fuera.
- **Textos:**
  - todo texto visible del playbook sale de `catalog-notes/playbook.yml` (ES/EN);
  - los de la app, de `Strings.es.xaml` y `Strings.en.xaml`, con las mismas claves.
- **Pruebas:**
  - nunca tocan el sistema real: `FakeRegistry`, `FakeCommandRunner`, falsos de las interfaces nuevas y carpetas temporales;
  - `ShellShortcuts` (COM) y el borrado diferido con `cmd.exe` no tienen prueba unitaria y entran en la lista de Task 5.
- **Commits:** terminan con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Una página saltada cuenta sus casillas como marcadas, o hay una sesión vieja de otra ejecución:** solo se aplica el perfil elegido en esta ejecución. Las pruebas `ApplyGroup_SkipsWhenProfileNotPrepared` y `Begin_ClearsStaleSession` están en Task 1.
2. **Se elige Hardcore pero no se marca la confirmación:** no se aplica nada de Hardcore. El `--prepare` de Hardcore va condicionado a `hc-confirm`; lo prueba `Generate_HardcorePrepareNeedsConfirm` en Task 4.
3. **Desinstalar con una ruta rara:** nunca se borra una carpeta que no sea la de la app. Prueba `Uninstall_RefusesDirectoryWithoutApp` en Task 2.
4. **Reinstalar una versión nueva:** los YAML de funciones retiradas no se quedan en `catalog/` (el cargador los leería). Prueba `Install_ReplacesCatalogFolders` en Task 2.
5. **Textos en español con `&`, `<`, comillas o tildes:** `playbook.conf` sigue siendo XML válido y `main.yml` YAML válido, en UTF-8. Prueba `Generate_EscapesXmlAndYaml` en Task 4.

---

### Task 1: CLI: sesión del playbook y revertir también Energía avanzada

**Files:**
- Modify: `src/OpTicX.Engine/Cli/Cli.cs`
- Create: `src/OpTicX.Engine/Power/PowerBackupKeys.cs`
- Modify: `src/OpTicX.App/ViewModels/PowerViewModel.cs` (`ChangeFor` y `SavedPowerKeys` pasan a usar `PowerBackupKeys`)
- Test: `tests/OpTicX.Engine.Tests/CliTests.cs`, `tests/OpTicX.Engine.Tests/PowerBackupKeysTests.cs`

**Interfaces:**
- Produces:
  - `CliContext.SessionFile` (string): en `CreateDefault`, `%ProgramData%\OpTicXoptimizer\playbook-session.txt`.
  - `PowerBackupKeys`:
    - `static IReadOnlyList<string> Saved(TweakEngine engine)`: las claves `power-setting:` y `power-attr:` de `Scope.Machine`;
    - `static IChange ChangeFor(string key, ICommandRunner commands, IRegistry registry)`: es el `ChangeFor` actual de `PowerViewModel`, movido sin cambios; devuelve null si la clave no tiene la forma esperada.
  - CLI:
    - `--begin`: borra `SessionFile` si existe.
    - `--prepare --profile P`: hace lo de ahora y además escribe P en `SessionFile`.
    - `--apply-group G --profile P`: si el contenido de `SessionFile` (sin espacios) no es P, escribe `skip | group G | profile P not prepared` y devuelve 0.
    - `--finish`: borra `SessionFile`.
    - `--revert-all`: revierte las funciones del catálogo como ahora, y después cada clave de `PowerBackupKeys.Saved` con `Engine.RevertValue(change, "revert-all")`. Un fallo suma 1 al código de salida y queda en el log, sin parar el resto.
- `Usage` lista los comandos nuevos. `ValidateArgs` acepta `--begin`, `--finish` e `--install` sin `--profile`.

- [ ] **Step 1: Write the failing tests** en `CliTests.cs`. Usan el mismo montaje de contexto falso que las pruebas actuales, con `SessionFile` en una carpeta temporal:
  - `ApplyGroup_SkipsWhenProfileNotPrepared`:
    - sin sesión, `--apply-group network --profile seguro` devuelve 0, escribe `skip | group network | profile seguro not prepared` y no llama a `Apply`;
    - con la sesión en `competitivo`, `--profile seguro` también se salta.
  - `ApplyGroup_AppliesAfterPrepareSameProfile`: `--prepare --profile seguro` y después `--apply-group network --profile seguro` aplican la función.
  - `Begin_ClearsStaleSession`: con la sesión en `hardcore`, `--begin` hace que `--apply-group … --profile hardcore` se salte.
  - `Finish_DeletesSession`.
  - `RevertAll_AlsoRevertsPowerScreenBackups`: hay una copia `power-setting:<guid>:<guid>:ac` guardada con `SetValue`; tras `--revert-all`, `FakeCommandRunner` recibe el `powercfg` que restaura el original y la clave desaparece de `SavedKeys`.
  - `PowerBackupKeysTests.ChangeFor_RejectsMalformedKeys`: con `power-setting:x:y:ac`, `power-attr:1:2` y `other:…`, devuelve null.
- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~CliTests|FullyQualifiedName~PowerBackupKeys"`. Expected: FAIL.
- [ ] **Step 3:** implementa en `Cli.cs` y en `PowerBackupKeys.cs`, y cambia `PowerViewModel` para usar `PowerBackupKeys`. Su comportamiento no cambia.
- [ ] **Step 4:** `dotnet test`. Expected: todo PASS, incluidas las pruebas actuales de `PowerViewModelTests`.
- [ ] **Step 5: Commit** `feat(cli): playbook session gating; revert-all includes power screen backups`.

### Task 2: Instalador en el motor y `--install`

**Files:**
- Create: `src/OpTicX.Engine/Install/Installer.cs`, `src/OpTicX.Engine/Install/IShortcuts.cs`, `src/OpTicX.Engine/Install/ShellShortcuts.cs`
- Modify: `src/OpTicX.Engine/SystemAccess/IRegistry.cs`, `WindowsRegistry.cs`, `tests/OpTicX.Engine.Tests/Fakes/FakeRegistry.cs` (añade `DeleteKey`)
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (`--install`), `CliContext` (`Installer`)
- Create: `Directory.Build.props` en la raíz, con `<Version>0.1.0</Version>`, la única fuente de la versión
- Test: `tests/OpTicX.Engine.Tests/InstallerTests.cs`

**Interfaces:**
- `IRegistry.DeleteKey(string fullPath)`: borra la clave y sus subclaves. No hace nada si no existe.
- `IShortcuts`:
  - `void Create(string lnkPath, string targetExe, string description)`;
  - `void Delete(string lnkPath)`, que no hace nada si no existe.
- `ShellShortcuts : IShortcuts`: usa `IShellLinkW` + `IPersistFile` por COM (CLSID `00021401-0000-0000-C000-000000000046`).
- `Installer`:
  - Constructor `Installer(IRegistry registry, IShortcuts shortcuts, string targetDir, string startMenuDir, Action<string> scheduleDelete)`.
  - `static Installer CreateDefault()`. Destino: `%ProgramFiles%\OpTicXoptimizer`. Acceso directo: `CommonPrograms\OpTicXoptimizer menu.lnk`. `scheduleDelete` lanza oculto `cmd.exe /c ping -n 4 127.0.0.1 >nul & rmdir /s /q "<dir>"`.
  - `const string UninstallKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\OpTicXoptimizer"`.
  - `string TargetDir { get; }`.
  - `void Install(string sourceDir)`:
    - borra `TargetDir\catalog` y `TargetDir\catalog-notes` si existen;
    - copia `sourceDir` entero, con subcarpetas y sobrescribiendo;
    - crea el acceso directo a `OpTicXoptimizer.exe`;
    - escribe `UninstallKey`: `DisplayName` "OpTicXoptimizer menu", `DisplayVersion` (la `FileVersion` de `OpTicXoptimizer.exe`), `Publisher` "OpTicX", `InstallLocation`, `DisplayIcon` (`<exe>,0`), `UninstallString` `"<TargetDir>\OpTicXoptimizer.exe" --uninstall`, y los DWORD `NoModify`=1 y `NoRepair`=1.
    - Si `sourceDir` es el propio `TargetDir`, no copia nada y solo reescribe el acceso directo y la clave.
  - `void Uninstall()`:
    - si `TargetDir` no contiene `OpTicXoptimizer.exe`, lanza `InvalidOperationException` sin tocar nada;
    - si lo contiene, borra el acceso directo y `UninstallKey`, y llama a `scheduleDelete(TargetDir)`.
- CLI `--install`:
  - `ctx.Installer.Install(AppDomain.CurrentDomain.BaseDirectory)`;
  - si hay excepción (por ejemplo, un archivo bloqueado porque la app está abierta), la reporta y devuelve 1;
  - si va bien, devuelve 0.

- [ ] **Step 1: Write the failing tests** (`InstallerTests`, con carpetas temporales para el origen, el destino y el menú Inicio, y falsos de `IShortcuts` y `scheduleDelete`):
  - `Install_CopiesTreeAndRegisters`: el origen tiene `OpTicXoptimizer.exe` (un archivo cualquiera), `catalog/a.yml` y `catalog-notes/p.yml`. Tras instalar, el destino los tiene, el falso registró un acceso directo a `<destino>\OpTicXoptimizer.exe` y `FakeRegistry` tiene `UninstallString` igual a `"<destino>\OpTicXoptimizer.exe" --uninstall` y `NoModify`=1.
  - `Install_ReplacesCatalogFolders`: el destino ya tiene `catalog/old.yml`; tras instalar, `old.yml` ya no existe y `a.yml` sí.
  - `Install_KeepsOtherFiles`: un archivo del destino fuera de `catalog*` sigue ahí (no se borra la carpeta entera).
  - `Uninstall_RefusesDirectoryWithoutApp`: con el destino sin `OpTicXoptimizer.exe`, lanza la excepción, no llama a `scheduleDelete` y la clave sigue.
  - `Uninstall_RemovesShortcutKeyAndSchedulesDelete`.
  - `CliTests.Install_ReportsFailureWithExit1`: un `Installer` cuyo destino es un archivo, no una carpeta, devuelve 1 y escribe `ERROR:`.
- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~Installer|FullyQualifiedName~CliTests"`. Expected: FAIL.
- [ ] **Step 3:** implementa. `WindowsRegistry.DeleteKey` usa `DeleteSubKeyTree(path, throwOnMissingSubKey: false)` con la vista de 64 bits, como el resto de la clase.
- [ ] **Step 4:** `dotnet build OpTicX.sln` (0 advertencias) y `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(engine): installer, uninstall entry and --install`.

### Task 3: Desinstalar desde la app

**Files:**
- Create: `src/OpTicX.App/Infrastructure/UninstallFlow.cs`
- Modify: `src/OpTicX.App/App.xaml.cs` (si `e.Args` contiene `--uninstall`, ejecuta el flujo y cierra sin abrir `MainWindow`)
- Modify: `src/OpTicX.App/Strings/Strings.es.xaml`, `Strings.en.xaml`
- Test: `tests/OpTicX.Engine.Tests/App/UninstallFlowTests.cs`

**Interfaces:**
- `enum UninstallChoice { RevertAndUninstall, UninstallOnly, Cancel }`.
- `static class UninstallFlow`:
  - `bool Run(Func<UninstallChoice> ask, Func<int> revertAll, Action uninstall, Action<string> tell)`;
  - devuelve true si se desinstaló;
  - `tell` recibe la clave de texto: `Uninstall.RevertFailed`, `Uninstall.Done` o `Uninstall.Error`.
- En `App.xaml.cs`:
  - `ask` es un `MessageBox` Sí/No/Cancelar con `Uninstall.Ask`;
  - `revertAll` = `Cli.Run(new[] { "--revert-all" }, CliContext.CreateDefault(<BaseDirectory>\catalog), TextWriter.Null)`;
  - `uninstall` = `Installer.CreateDefault().Uninstall()`.
- Textos (ES):
  - `Uninstall.Ask`: "¿Revertir todos los cambios de OpTicXoptimizer antes de desinstalar? Sí: revertir y desinstalar. No: desinstalar y dejar los cambios. Cancelar: no hacer nada."
  - `Uninstall.RevertFailed`: "Algunos cambios no se pudieron revertir. El detalle está en %ProgramData%\OpTicXoptimizer\log.txt."
  - `Uninstall.Done`: "OpTicXoptimizer menu se ha desinstalado. Reinicia el PC para terminar de revertir los cambios que lo necesitan."
  - `Uninstall.Error`: "No se pudo desinstalar. El detalle está en el log."
  - EN: los mismos textos en inglés.

- [ ] **Step 1: Write the failing tests:**
  - `Cancel_DoesNothing`: ni `revertAll` ni `uninstall` se llaman.
  - `Revert_RunsBeforeUninstall`: el orden es `revertAll`, luego `uninstall`, y `tell("Uninstall.Done")`.
  - `RevertFailure_StillUninstallsAndTells`: si `revertAll` devuelve 1, `tell` recibe `RevertFailed` y luego `Done`.
  - `UninstallOnly_SkipsRevert`.
  - `UninstallThrows_TellsErrorReturnsFalse`.
- [ ] **Step 2:** `dotnet test --filter FullyQualifiedName~UninstallFlow`. Expected: FAIL.
- [ ] **Step 3:** implementa `UninstallFlow`, la rama de `App.xaml.cs` y los textos. Si hay una excepción, se escribe en el log (`error | uninstall | …`) cuando hay contexto.
- [ ] **Step 4:** `dotnet build` (0 advertencias) y `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(app): uninstall offers to revert everything`.

### Task 4: Generador del playbook

**Files:**
- Create: `tools/OpTicX.Build/OpTicX.Build.csproj` (Exe, net48, referencia a `OpTicX.Engine`; añádelo a `OpTicX.sln`)
- Create: `tools/OpTicX.Build/PlaybookText.cs`, `tools/OpTicX.Build/PlaybookGenerator.cs`
- Create: `catalog-notes/playbook.yml` (formato abajo; textos reales ES/EN para los 5 perfiles, las páginas y los 3 grupos actuales)
- Modify: `tests/OpTicX.Engine.Tests/OpTicX.Engine.Tests.csproj` (referencia a `OpTicX.Build`)
- Test: `tests/OpTicX.Engine.Tests/PlaybookGeneratorTests.cs`

**Formato de `catalog-notes/playbook.yml`** (YamlDotNet con `HyphenatedNamingConvention`, como el resto):

```yaml
unique-id: <un GUID v4 fijo, el mismo en ES y EN>
username: OpTicX
title:             { es: "...", en: "..." }
short-description: { es: "...", en: "..." }
description:       { es: "...", en: "..." }
details:           { es: "...", en: "..." }
profile-page: { description: { es, en } }
profiles:                     # texto de cada RadioOption (nombre + una línea)
  seguro: { es, en }
  ...                         # los 5
pages:
  review:   { description: { es, en } }
  extremo:  { description: { es, en }, top-line: { es, en } }
  torneo:   { description: { es, en }, top-line: { es, en }, bottom-line: { es, en }, link: "windowsdefender://threatsettings" }
  hardcore: { description: { es, en }, top-line: { es, en } }
  hardcore-confirm: { description: { es, en }, top-line: { es, en }, option: { es, en } }
groups:
  services-print: { page: review, text: { es: "Servicios de impresión: no podrás imprimir", en: "..." } }
```

- En `torneo`, la línea de arriba explica cómo apagar a mano la Protección contra alteraciones. La de abajo enlaza con la página de Seguridad de Windows.
- `page` admite `review`, `extremo`, `torneo` o `hardcore`.
- Las descripciones de Torneo y Hardcore responden a la pregunta "¿Necesitas la Tienda, Game Pass o actualizar Windows?" (spec 5.5).

**Interfaces:**
- `PlaybookText.Load(string path)` devuelve `PlaybookText`. Las propiedades reflejan el YAML. Los textos usan el `LocalizedText` del motor, con un método `Get(LocalizedText t, string lang)`.
- `PlaybookGenerator`:
  - `const int MaxOptionsPerPage = 6`.
  - `static IReadOnlyList<string> Validate(Catalog catalog, PlaybookText text)` devuelve errores:
    - todo grupo de una función `toggle` tiene entrada en `groups`, y toda entrada en `groups` se usa;
    - todas las funciones de un grupo tienen el mismo `OptIn`;
    - un grupo con `page` P no contiene funciones de perfiles anteriores a P (`review` admite cualquiera);
    - una función con `risk: high` no está en un grupo `review`;
    - los 5 perfiles tienen texto;
    - ningún texto ES/EN de `profiles`, `groups` ni `description` está vacío.
  - `static GeneratedPlaybook Generate(Catalog catalog, PlaybookText text, string lang, string version)`, donde `GeneratedPlaybook { string Conf; string MainYml; }`. Genera:
    - **`playbook.conf`**:
      - XML UTF-8 con `XDocument` (escapa solo);
      - `Name` "OpTicXoptimizer", más los campos obligatorios y los de Global Constraints;
      - páginas en este orden:
        1. `RadioPage` de perfiles, con `DefaultOption="profile-seguro"`.
        2. Por cada perfil P, en el orden de la escalera:
           - las páginas `review` con sus grupos;
           - después, cada página de aviso K de rango ≤ P (`extremo`, `torneo`, `hardcore`) con los grupos de K que tienen funciones en P;
           - todas con `DependsOn="profile-P"`, partidas en trozos de `MaxOptionsPerPage`, y sin páginas vacías;
           - casilla `<prefijo P>-<grupo>` con `IsChecked` = `!OptIn`;
           - si P es Hardcore, al final la página `hardcore-confirm`, con una casilla `hc-confirm` y `IsChecked="false"`.
    - **`main.yml`**, con las acciones en este orden:
      1. `!writeStatus` y `--install`, con `handleExitCodes` `{'!0': halt}`;
      2. `--begin`;
      3. por cada perfil, `--prepare --profile P` con `option: profile-P`; en Hardcore, con `option: hc-confirm`;
      4. por cada perfil y cada grupo con funciones en ese perfil, `--apply-group G --profile P` con `option: <prefijo>-G` y `handleExitCodes` `{'1': log}`;
      5. `--finish`.

      Los valores se escriben entre comillas simples, doblando las comillas internas.

- [ ] **Step 1: Write the failing tests.** Usan un catálogo en memoria y un `PlaybookText` de prueba:
  - `Validate_FlagsMissingGroupText`, `Validate_FlagsMixedOptIn`, `Validate_FlagsHighRiskInReview`, `Validate_FlagsGroupBelowItsPage`.
  - `Generate_ConfHasRequiredFieldsAndBuilds`: el XML se carga con `XDocument.Parse`. Tiene `UniqueId`, `Version` = el argumento, los 5 `SupportedBuilds` y solo esos 2 `Requirements`, y no tiene `DefenderToggled`.
  - `Generate_PagesDependOnProfile`: la casilla `comp-services-print` está en una página con `DependsOn="profile-competitivo"`. No hay ninguna `seg-services-print`, porque el grupo no está en Seguro.
  - `Generate_SplitsPagesAtMax`: con 7 grupos `review` en Seguro salen 2 páginas `review`, de 6 y 1 casillas.
  - `Generate_OptInUnchecked`: un grupo con `OptIn` produce `IsChecked="false"`.
  - `Generate_HardcorePrepareNeedsConfirm`: en `main.yml`, la línea de `--prepare --profile hardcore` lleva `option: 'hc-confirm'` y la página de confirmación tiene `IsChecked="false"`.
  - `Generate_AllRunsElevatedFromExecutables`: todo `!run` tiene `runas: currentUserElevated` y `exeDir: true`. Se comprueba cargando `main.yml` con YamlDotNet, aceptando las etiquetas `!run`, `!writeStatus`, etc.
  - `Generate_EscapesXmlAndYaml`: con textos `Tom & "Jerry" <x> l'été ñá`, el XML y el YAML cargan y devuelven el texto exacto.
  - `RealPlaybookText_ValidatesAgainstRealCatalog`: el `catalog/` y el `catalog-notes/playbook.yml` reales no dan errores de `Validate`, y cada `description` de página mide 85 caracteres o menos (recomendación de AME).
- [ ] **Step 2:** `dotnet test --filter FullyQualifiedName~PlaybookGenerator`. Expected: FAIL.
- [ ] **Step 3:** implementa `PlaybookText`, `PlaybookGenerator` y `catalog-notes/playbook.yml`.
- [ ] **Step 4:** `dotnet build OpTicX.sln` (0 advertencias) y `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(build): playbook generator from the catalog`.

### Task 5: Montar y empaquetar los `.apbx`, documentación

**Files:**
- Create: `tools/OpTicX.Build/Program.cs`
- Modify: `.gitignore` (añade `out/`)
- Modify: `README.md`, `README.en.md` (sección "Construir el playbook" / "Build the playbook")
- Create: `docs/playbook-checklist.md`
- Modify: `docs/specs/2026-11-23-opticxoptimizer-design.md` §5.5 (sesión del motor, confirmación de Hardcore con `hc-confirm`, todo como `currentUserElevated`) y §6 (lo no documentado por AME pasa a la lista de comprobación)

**Interfaces:**
- `Program.Main(string[] args)`. Uso: `dotnet run --project tools/OpTicX.Build -c Release -- [--config Release] [--out out]`.
  1. Busca la raíz del repo subiendo hasta encontrar `OpTicX.sln`.
  2. Carga `catalog/` con `CatalogLoader` y lo valida con `CatalogValidator` y `PlaybookGenerator.Validate`. Si hay errores, los imprime y devuelve 3.
  3. Exige `src/OpTicX.App/bin/<config>/net48/OpTicXoptimizer.exe` y `src/OpTicX.Cli/bin/<config>/net48/OpTicX.Cli.exe`. Si faltan, imprime "Ejecuta antes: dotnet build OpTicX.sln -c Release" y devuelve 2.
  4. Toma la versión de la `FileVersion` de `OpTicXoptimizer.exe`.
  5. Por cada idioma (`es`, `en`):
     - borra y crea `out/playbook-<lang>/`;
     - escribe `playbook.conf` y `Configuration/main.yml` en UTF-8 sin BOM;
     - copia en `Executables/` todo el directorio de salida de la app (que ya trae `catalog/` y `catalog-notes/`) y luego `OpTicX.Cli.exe` y `OpTicX.Cli.exe.config`;
     - omite los `.pdb`.
  6. Busca `7z.exe` en el PATH, en `%ProgramFiles%\7-Zip\` o como `NanaZip`.
     - Si lo encuentra, ejecuta `7z a -t7z -pmalte out\OpTicXoptimizer-<LANG>.apbx .\*` con el directorio de trabajo en `out/playbook-<lang>/`.
     - Si no, avisa: "Instala 7-Zip para crear el .apbx; las carpetas están en out/". Devuelve 0.
- **`docs/playbook-checklist.md`**, para el PC real del autor y en ES:
  - el playbook carga en AME y las páginas se ven;
  - cuántas casillas caben por página;
  - si cuentan las casillas de páginas saltadas (el log del motor debe mostrar `skip … not prepared` para los otros perfiles);
  - `!writeStatus` se acepta;
  - el enlace `windowsdefender://` abre la página;
  - acceso directo, entrada en "Desinstalar programas" y desinstalar con Sí, No y Cancelar;
  - la carpeta desaparece tras desinstalar y `%ProgramData%\OpTicXoptimizer` sigue;
  - los cambios `HKCU` llegan al usuario correcto;
  - reinstalar conserva las copias;
  - los puntos abiertos de `docs/app-smoke-test.md`.

- [ ] **Step 1:** implementa `Program.cs`. Es pegamento sobre lo que ya está probado (Task 4); no lleva prueba unitaria.
- [ ] **Step 2:** `dotnet build OpTicX.sln -c Release` y después `dotnet run --project tools/OpTicX.Build -c Release`. Expected:
  - `out/playbook-es/` y `out/playbook-en/`, cada uno con `playbook.conf`, `Configuration/main.yml` y `Executables/` (con `OpTicXoptimizer.exe`, `OpTicX.Cli.exe`, `catalog/` y `catalog-notes/playbook.yml`);
  - sin 7-Zip, el aviso y código 0.
- [ ] **Step 3:** comprueba a mano `out/playbook-es/playbook.conf`: carga como XML, tiene las 5 opciones de perfil y las tildes se ven bien.
- [ ] **Step 4:** escribe la documentación y los cambios del spec. `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat(build): assemble and pack ES/EN playbooks; checklist and docs`.
