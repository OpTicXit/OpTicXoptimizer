# General system configuration: OpTicX

Mapa completo del sistema OpTicX: qué contiene, cómo está construido, cómo se ve, qué hace y qué parámetros usa. Estado: versión **0.9.7** (19/12/2026).

El detalle de cada opción (qué escribe, beneficio, desventaja, riesgo) está en [FUNCIONES.md](FUNCIONES.md). Este documento es la vista general y el índice de todo lo demás.

---

## 1. Qué es

OpTicX (OpTicXoptimizer) es un optimizador de Windows 10/11 para jugar. Su idea central es que **todo cambio se puede deshacer**:

- guarda el valor original antes de escribir;
- solo escribe cuando el usuario confirma;
- explica cada opción con su beneficio y su desventaja reales.

Se distribuye de dos formas:

- **App de escritorio**, que se instala y se actualiza sola.
- **Playbook para AME Wizard**, que instala la app y aplica un perfil.

| Dato | Valor |
|---|---|
| Plataforma | Windows 10 22H2 (19045) y Windows 11; se ejecuta como administrador |
| Tecnología | C#, WPF, .NET Framework 4.8 |
| Dependencias externas | Solo YamlDotNet 18.1.2 |
| Idiomas | Español, inglés, portugués, francés y alemán; detecta el idioma de Windows |
| Repositorio | Público, OpTicXit/OpTicXoptimizer, licencia en `LICENSE` |
| Web | Carpeta `site/`; Vercel la publica sola desde `main` |

---

## 2. Estructura del repositorio

| Carpeta / archivo | Contenido |
|---|---|
| `OpTicX.sln` | Solución con los 5 proyectos |
| `Directory.Build.props` | Versión común (`<Version>`) y `PathMap`, que evita que la ruta local quede dentro de los binarios |
| `src/OpTicX.App` | App de escritorio (WPF) |
| `src/OpTicX.Engine` | Motor: cambios, copias, hardware, drivers, overclock, herramientas y actualizaciones |
| `src/OpTicX.Cli` | Programa de consola (`Program.cs`) que llama a `Cli.Run` del motor; lo usa el playbook |
| `tests/OpTicX.Engine.Tests` | 73 archivos de pruebas; 1477 pruebas en la 0.9.7 |
| `tools/OpTicX.Build` | Genera los playbooks, los archivos de cada versión, la revisión del catálogo y las imágenes de marca |
| `catalog/` | Un archivo YAML por opción, en 10 categorías (161 archivos) |
| `catalog-notes/` | Contenido de texto en YAML: energía, BIOS, drivers, overclock, programas, playbook e instalación |
| `docs/` | Documentación: funciones, perfiles, pruebas manuales, especificaciones, planes y notas de versión |
| `site/` | Página web: `index.html`, `style.css`, `app.js`, `light.js`, `icons3d.js` (iconos en 3D; se genera desde `src/` con `npm run build`), `catalog.js`, `es.js`, `build.mjs`, `img/`, `vercel.json` |
| `assets/`, `capturas/` | Imágenes de marca y capturas |
| `out/` | Lo que genera el build (no se sube al repositorio) |
| `analisis/` | Análisis locales de packs e ISOs ajenos (no se sube nunca) |

---

## 3. Arquitectura

```
                 ┌────────────────────┐
  Usuario ──────▶│   OpTicX.App (WPF) │  vistas XAML + ViewModels (MVVM)
                 └─────────┬──────────┘
                           │ CliContext (catálogo, copias, registro, ejecutores)
  AME Wizard ──▶ OpTicX.Cli ┤
                           ▼
                 ┌────────────────────┐
                 │   OpTicX.Engine    │  TweakEngine → IChange (un tipo por clase)
                 └─────────┬──────────┘
                           ▼
        Registro · sc.exe · powercfg · bcdedit · netsh · PowerShell · NvAPI · WMI · ETW
```

- **App y consola comparten el motor.** Las dos trabajan con un `CliContext` (catálogo cargado, almacén de copias, registro de actividad y ejecutores de comandos), así que aplicar desde la app y desde el playbook da el mismo resultado.
- **Todo acceso al sistema pasa por interfaces:** `IRegistry`, `ICommandRunner`, `ITaskScheduler`, `IHardwareSource`, `INetworkReader`, `IPinger`, `IPointerSettings`… Las pruebas las sustituyen por versiones falsas y nunca tocan el PC real.
- **La app es MVVM:** una vista `.xaml` y un `ViewModel`. `MainViewModel` es el dueño de la navegación, del estado general (`SystemState`: Stable, Review, Error) y de cada página.

### 3.1 Módulos del motor (`src/OpTicX.Engine`)

| Módulo | Qué contiene |
|---|---|
| `Catalog` | `CatalogLoader` (lee los YAML), `CatalogValidator` (rechaza claves repetidas, campos que faltan, riesgos inválidos) y `TweakDefinition` (esquema) |
| `Changes` | Un tipo de cambio por clase (`IChange`): Registry, Service, Task, Bcd, PowerScheme, PowerSetting, PowerAttribute, Device, PnpDevice, Appx, DefenderExclusion, ReservedStorage, TcpGlobal, Dns, MemoryCompression, PagingFiles, NvidiaSetting, DiscordSetting; los crea `ChangeFactory` |
| `Engine` | `TweakEngine` (detectar, aplicar, revertir), `Compatibility`, `RestorePoint`, `ActivityLog` y `FileLog` |
| `Backup` | `BackupStore`: valores originales por máquina y por usuario |
| `Cli` | `Cli` y `CliContext`: las órdenes de consola |
| `Install` | `Installer`, accesos directos, `StartupTask`, `BootGuard` (arranque y recuperación), `ProfileReapply` y `ProfileSeen` (volver a aplicar y reiniciar tras actualizar) |
| `Update` | `UpdateChecker`, `UpdateManifest`, `UpdateSignature` (firma RSA, clave en `UpdatePublicKey.xml`), `UpdateInstaller`, `SelfUpdate` y `SafeZip` |
| `Power` | Lectura de planes (`PowrProfReader`), notas y recomendaciones de energía, límites y `CpuTuner` |
| `Hardware` | `FirmwareInfo` (BIOS, arranque seguro, ECC, USB-C, AMT, suspensión moderna), `BiosContent` (reglas de estado por ajuste) y `GpuCards` |
| `Overclock` | Análisis de CPU, RAM y GPU, conexión con MSI Afterburner (`Macm`, perfiles, búsqueda por pasos), eventos de estabilidad y modos de pantalla |
| `Drivers` | Leer el almacén de drivers, clasificar, comparar versiones, copiar y limpiar |
| `Analysis` | Análisis del PC bajo carga, con corte por temperatura (CPU 100 °C, GPU 99 °C) |
| `Tools` | Herramientas de las páginas: limpieza, diagnóstico, discos, latencia de drivers, medidor de FPS, gráfica por juego, interrupciones, OBS (registros y ajustes), procesos, arreglos, conjuntos de servicios, memoria en espera, inicio, desinstalador, Hz USB y winget |
| `SystemAccess` | Acceso real al sistema: registro, procesos, TrustedInstaller, Programador de tareas (COM), ETW, contadores, sensores, NvAPI, puertos USB, privilegios y carpeta de datos protegida |
| `Wallpaper` | Fondo de pantalla de OpTicX, con copia del fondo anterior |

### 3.2 Partes de la app (`src/OpTicX.App`)

| Carpeta | Contenido |
|---|---|
| `Views/` | Una vista por página, más `IntroWindow` (bienvenida), `ReviewView` (revisar antes de aplicar), `LoadErrorView` y `ToolPageView` (plantilla común de las páginas de herramientas) |
| `ViewModels/` | Lógica de cada página |
| `Controls/` | Controles propios: `RingGauge`, `Sparkline`, `RiskBadge`, `StatusTag`, `PendingCard`, `ColumnsPanel`, `Rainbow`, `Motion`, `Fx` y avisos (`ToastKind`) |
| `Theme/` | `Colors.xaml` (oscuro), `ColorsLight.xaml` (claro), `Controls.xaml`, `Components.xaml` y `Theme.xaml` |
| `Strings/` | `Strings.es/en/pt/fr/de.xaml`: todos los textos de la interfaz |
| `Fonts/` | Inter, Plus Jakarta Sans y JetBrains Mono, cada una con su licencia |
| `Infrastructure/` | `AppOptions`, `Localizer`, `OperationRunner`, `RelayCommand`, `PowerStatus`, `ProfileNames` y desinstalación |
| `Monitor/`, `Mouse/`, `Network/`, `Profiles/`, `Analysis/` | Lectores y cálculos de esas páginas |

---

## 4. Diseño

### 4.1 Estilo

- **Morado oscuro** por defecto, con **modo claro** y modo «según Windows».
- El **arcoíris** es un borde animado opcional; se activa o desactiva en Ajustes.
- Una página por elemento del menú.

### 4.2 Colores del tema oscuro (`Theme/Colors.xaml`)

| Recurso | Color | Uso |
|---|---|---|
| `BackgroundBrush` | `#07070D` | Fondo de la ventana |
| `SidebarBrush` | `#0A0A14` | Menú lateral |
| `CardBrush` | `#10111D` | Tarjetas |
| `TextBrush` | `#F5F6FF` | Texto principal |
| `TextSecondaryBrush` | `#A3A9C4` | Texto secundario |
| `AccentBrush` | `#B794FF` | Color de acento (morado), estado «Se puede hacer» en BIOS |
| `AccentBackgroundBrush` | `#2E9D5CFF` | Fondo de elementos con acento |
| `WarnBrush` / `WarnBackgroundBrush` | `#FFB020` / `#1FFFB020` | Avisos y riesgo |
| `SwitchOffBrush` | `#191B2B` | Interruptor apagado |
| `OnAccentBrush` | `#F5F6FF` | Texto sobre acento |

El tema claro redefine los mismos nombres en `ColorsLight.xaml`. Las vistas usan siempre estos nombres, nunca colores sueltos.

### 4.3 Tipografía

- **Plus Jakarta Sans:** títulos.
- **Inter:** texto general.
- **JetBrains Mono:** valores técnicos.

### 4.4 Ventana y menú lateral

- Mínimo pensado para 1366×768.
- El menú lateral mide **316 px** de ancho y tiene **dos columnas** de botones (`NavGrid`, una sola columna en modo compacto). Todos los grupos están siempre abiertos, para que se vean todas las páginas.
- Cada grupo lleva una cabecera con su nombre y una línea que se desvanece.
- Las etiquetas van a 12,5 px y ocupan hasta dos líneas.
- La página activa se marca con una barra de 3 px.
- Las insignias («nuevo») van debajo de la etiqueta.

### 4.5 Páginas (27, enum `Page` en `MainViewModel`)

| Grupo del menú | Páginas |
|---|---|
| General | Inicio, Perfiles |
| Optimizar | Catálogo, Energía, Red, Gráfica, Discos, Privacidad, Servicios, Debloat, Programas |
| Juego | Gráfica por juego, Medidor de FPS, Grabar y emitir |
| Hardware | Monitor en vivo, Overclock, Drivers, Interrupciones, Latencia de drivers, Ratón, Hz USB, BIOS |
| Sistema | Limpieza, Arreglos, Diagnóstico, Registro |
| (pie del menú) | Ajustes |

Qué hace cada página: [FUNCIONES.md §7](FUNCIONES.md).

---

## 5. Funciones

### 5.1 Catálogo de opciones

| Categoría (`catalog/`) | Archivos |
|---|---|
| `gaming` | 27 |
| `power` | 15 |
| `input` | 4 |
| `network` | 14 |
| `dns` | 3 |
| `system` | 37 |
| `services` | 4 |
| `privacy` | 22 |
| `apps` | 23 |
| `security` | 12 |

- **Riesgos:** `low`, `medium` y `high`. Las opciones de riesgo alto se aplican de una en una y piden confirmación.
- **Tipo `info`:** opciones que solo explican, sin interruptor.
- **Opciones nuevas:** se añaden solo al catálogo, salvo que el autor apruebe meterlas en un perfil.

### 5.2 Perfiles

Cada perfil incluye todo lo del anterior. El detalle está en [docs/perfiles/](perfiles/) y en [FUNCIONES.md §3](FUNCIONES.md).

| Perfil | Opciones | Confirmación |
|---|---|---|
| Seguro | 12 | Normal; apto para portátiles |
| Competitivo | 42 | Normal |
| Extremo | 48 | Aceptar el riesgo; nunca rompe la Tienda ni Xbox |
| Torneo | 57 | Aceptar el riesgo |
| Hardcore | 60 | Escribir el nombre del perfil |

**Al cambiar de perfil:**

1. Muestra qué se aplica y qué se revierte.
2. Crea un punto de restauración.
3. Escribe solo cuando el usuario confirma.

**Tras una actualización:** si el perfil guardado ganó opciones nuevas, las aplica y reinicia el PC (`shutdown /r /t 10`). Para hacerlo compara la lista guardada en `profile-seen.txt` (formato `perfil=huella|id,id,…`).

### 5.3 Ciclo de un cambio

Lo hace `TweakEngine`:

1. Comprueba si es compatible: compilación de Windows, marca de la gráfica, portátil o sobremesa, RAM y Protección contra alteraciones.
2. Lee el valor actual. Si ya está puesto, no escribe nada.
3. Guarda el original. Solo guarda el primero, así que repetir una opción no lo pisa.
4. Escribe y lo anota en el registro de actividad.
5. Al revertir, vuelve al original guardado o, si no lo hay, al valor de fábrica.

**Estados posibles:** aplicada, no aplicada, parcial, revertida por Windows, no compatible o error.

### 5.4 Resto de funciones

Todas están descritas en [FUNCIONES.md](FUNCIONES.md):

- **Energía:** el plan «OpTicXit Power plan» y 173 ajustes explicados (§5).
- **Servicios:** conjuntos Básico y Avanzado. Los servicios vitales están bloqueados (§6).
- **BIOS:** 36 ajustes explicados y 22 guías (§8). Cada ajuste lleva un estado que se calcula con el hardware: Bien, Revisar, Se puede hacer, No aplica o Desconocido.
- **Programas:** 33 programas, instalados con winget (§9).
- **Arreglos y limpieza** (§10).
- **Overclock:** CPU y RAM se analizan; la GPU se maneja con MSI Afterburner y nunca se sube su límite de temperatura.
- **Drivers:** copia, limpieza y latencia.
- **Hz USB (hidusbf):** hasta 8000 Hz. El driver no se incluye.
- **Monitor en vivo, análisis del PC, medidor de FPS, OBS y Modo Directo.**

---

## 6. Parámetros

### 6.1 Ajustes de la app

Se guardan en `%LOCALAPPDATA%\OpTicXoptimizer\app.txt`, en formato `clave=valor`.

| Clave | Valores | Por defecto |
|---|---|---|
| `theme` | `dark`, `light`, `system` | `dark` |
| `rainbow-off` | `true` / `false` | arcoíris activado |
| `close-to-tray` | `true` / `false` | `false` |
| `remember-window` (+ `window`) | `true` / `false` | `false` |
| `software-drawing` | `true` / `false` (dibujo sin GPU) | `false` |

El idioma elegido se guarda en `language.txt`.

### 6.2 Archivos que guarda en el PC

**En `C:\ProgramData\OpTicXoptimizer`:**

- `backup-machine.json`: valores originales del equipo.
- `profile.txt`, `profile-seen.txt`, `previous.txt` y `reapplied.txt`: perfil y reaplicación.
- `log.txt` y `activity.txt`: registro de lo que se hizo.
- `analysis.json`: análisis del PC.
- `services-preset.txt`: conjunto de servicios aplicado.
- `tuned-power.txt` y `ram-target.txt`: ajuste de energía y overclock.
- `boot-guard.txt`, `bios-done.txt` y `playbook-session.txt`: estado de procesos internos.
- Copias de drivers.

**En `%LOCALAPPDATA%\OpTicXoptimizer`, para cada usuario:**

- `backup-user.json`: valores originales del usuario.
- `app.txt` y `language.txt`: ajustes e idioma.
- Lo que ya se ha visto: `welcome.txt`, `guide-seen.txt`, `news-seen.txt` y `pages-seen.txt`.
- `fps.txt` y `live-session.txt`: datos de FPS y del monitor en vivo.
- La copia del fondo de pantalla anterior.

**Red:** OpTicX no envía datos. Solo se conecta para buscar actualizaciones, hacer ping e instalar programas cuando se le pide.

### 6.3 Esquema de una opción del catálogo (YAML)

```yaml
id: identificador-unico
group: grupo-del-playbook
since: "0.8"                      # versión en que apareció
category: gaming|power|input|network|dns|system|services|privacy|apps|security
profiles: [seguro, competitivo, …] # vacío = solo a mano
risk: low|medium|high
conditions: [amd, nvidia, intel, laptop, desktop, …]
windows: { min: 19045, max: … }
name / does / benefit / tradeoff: { es: "…", en: "…" }
type: info                         # solo en opciones informativas
changes:                           # lista; cada elemento usa UN tipo:
  - registry: { path, name, kind, applied, default }
  - service: { name, applied, default, trustedInstaller }
  - task / bcd / powerScheme / powerSetting / device / pnpDevice / appx
  - defenderExclusion / reservedStorage / tcpipInterface / tcpGlobal
  - mmagent / nvidiaSetting / discordAcceleration / dns
evidence: { status: pending, notes: "" }
sources: ["https://…"]
```

Un ajuste que encaje en estos tipos se añade con un YAML nuevo. Si no encaja, necesita una clase nueva en `Changes/`.

### 6.4 Órdenes de consola (`OpTicX.Cli`)

| Orden | Qué hace |
|---|---|
| `--install` | Copia la app a Archivos de programa, con accesos directos y desinstalador |
| `--begin` | Empieza la sesión del playbook |
| `--prepare --profile <p>` | Crea el punto de restauración y guarda el perfil |
| `--apply-group <g> --profile <p>` | Aplica un grupo del perfil |
| `--want-wallpaper` | Marca el fondo de pantalla para aplicarlo al final |
| `--finish [--lang es\|en]` | Notas finales en el escritorio |
| `--detect` | Estado de cada opción (solo lee) |
| `--revert-all` | Deshace todo lo que cambió OpTicX |
| `--boot-guard` | Menú de arranque estándar y recuperación de Windows activada |
| `--self-update <carpeta> --wait <pid>` | Termina una actualización (no se puede cambiar) |
| `--macm-probe [--write]` | Prueba la conexión con Afterburner |
| `--catalog <carpeta>` | Usa otra carpeta de catálogo |

### 6.5 Actualizaciones

- Consulta la última versión publicada en GitHub (`releases/latest`).
- **`update.json`** tiene los campos `version`, `zip`, `notes {es, en}` y `reapplySince`. Va firmado dos veces: `update.json.sig2` (llave actual, la única que acepta la app desde la 0.9.10) y `update.json.sig` (llave antigua, para la 0.9.9 y anteriores). Las llaves privadas quedan fuera del repositorio. Ver [cambio-de-llaves.md](cambio-de-llaves.md).
- **Archivos de cada versión** (los nombres no cambian): `OpTicX-<ver>.zip`, `update.json`, `update.json.sig`, `update.json.sig2`, `OpTicXoptimizer-ES.apbx` y `OpTicXoptimizer-EN.apbx`.
- Antes de instalar comprueba la firma y la huella del zip. Desde cualquier versión se salta directamente a la última.

### 6.6 Playbook (AME Wizard)

- Hay dos archivos `.apbx`, uno en español y otro en inglés. Se elige el perfil y se pueden desmarcar grupos.
- **Límites de AME Wizard:** 4 opciones de radio, 2 casillas, nombre corto y versión de 3 partes.
- **Orden de instalación:**
  1. Instala la app.
  2. Ejecuta la corrección del arranque.
  3. Crea el punto de restauración.
  4. Aplica cada grupo.
  5. Pone el fondo de pantalla, si se marcó.
  6. Deja unas notas en el escritorio.
- Se instala aunque haya otro playbook puesto. Nunca impide formatear ni arrancar desde un USB, y deja WinRE activado.

---

## 7. Construir, probar y publicar

| Paso | Orden |
|---|---|
| Compilar | `dotnet build -c Release` |
| Pruebas | `dotnet test tests/OpTicX.Engine.Tests` |
| Capturas de la app | `OPTICX_SCREENSHOTS=1` (+ `_QUICK`, `_THEME=dark\|light`, `_LANG=es\|en\|pt\|fr\|de`, `_DIR`) con el filtro `ScreenshotRender` |
| Playbooks | `tools/OpTicX.Build/bin/Release/net48/OpTicX.Build.exe` (sin argumentos) |
| Versión | `OpTicX.Build.exe --release --notes-es "<texto>" --notes-en "<texto>"` |
| Publicar | Borrador en GitHub Releases con los 5 archivos; luego se marca como la última |

**Reglas de las pruebas:** nunca tocan el registro real, el escritorio, Archivos de programa, ProgramData, la red ni el Programador de tareas. Tampoco ejecutan `bcdedit`, `powercfg`, `shutdown`, `winget`, `dism` ni `sfc`.

**Pruebas manuales en un PC real:** están en [app-smoke-test.md](app-smoke-test.md) y [playbook-checklist.md](playbook-checklist.md).

---

## 8. Límites fijos del sistema

OpTicX **nunca** hace lo siguiente (el detalle está en [FUNCIONES.md §12](FUNCIONES.md)):

- Tocar voltajes, escribir en la BIOS o incluir un driver del núcleo.
- Subir el límite de temperatura de la GPU.
- Desactivar IPv6, RSS ni las descargas de trabajo de la tarjeta de red.
- Cambiar la prioridad de `csrss`, bajar `MouseDataQueueSize` ni poner `EnableActiveProbing=0`.
- Saltarse la Protección contra alteraciones.
- Borrar el registro de eventos o el historial de Defender.
- Bloquear formatear o arrancar desde un USB.
- Desactivar el vaciado de la caché de escritura del disco.
- Quitar las protecciones de TCP.
- Apagar la recuperación de la gráfica.
- Ocultar errores de hardware.
- Desactivar servicios vitales.

---

## 9. Documentos relacionados

| Documento | Para qué |
|---|---|
| [FUNCIONES.md](FUNCIONES.md) | Cada opción, página y servicio en detalle |
| [perfiles/](perfiles/) | Un documento por perfil, más energía avanzada |
| [catalogo-revision.md](catalogo-revision.md) | Revisión del catálogo generada por el build |
| [app-smoke-test.md](app-smoke-test.md) | Pruebas manuales por versión |
| [playbook-checklist.md](playbook-checklist.md) | Pruebas del playbook |
| [releases/](releases/) | Notas de cada versión (es/en) |
| [specs/](specs/), [superpowers/](superpowers/) | Diseños y planes |
| [../README.md](../README.md) | Presentación pública |
