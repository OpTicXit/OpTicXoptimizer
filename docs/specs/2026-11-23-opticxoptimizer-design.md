# OpTicXoptimizer: documento de diseño

Fecha: 23/11/2026 · Estado: aprobado · Revisión 30/11/2026: cinco perfiles (Torneo y Hardcore), periféricos a 8000 Hz y Energía avanzada. Aprobada por el autor; el detalle de cada perfil está en `docs/perfiles/`.

## 1. Qué es y por qué

OpTicXoptimizer es un optimizador de Windows para gaming. Tiene dos partes:

1. **Un playbook de AME Wizard** (como AtlasOS o ReviOS). Aplica un perfil de optimización elegido por el usuario: Seguro, Competitivo, Extremo, Torneo o Hardcore.
2. **Una app, "OpTicXoptimizer menu"**, que el playbook deja instalada. Contiene el **catálogo completo** de funciones, **detecta cuáles están aplicadas** y permite aplicar o revertir cada una, o cambiar de perfil.

**Por qué:** el autor quiere un producto propio, promocionado con una web, que esté a la altura de Hone, WinUtil, Atlas y ReviOS o los supere.

Analizamos 6 packs/herramientas existentes (informes en `analisis/`). El hueco que vimos: todos aplican tweaks copiados entre sí, sin explicar qué hacen, con valores contradictorios, reverts rotos y cambios que bajan la seguridad sin avisar. **La diferencia de OpTicXoptimizer es la transparencia y la reversibilidad:**
- cada cambio explica qué hace y qué se pierde;
- todo se puede revertir al valor original del usuario;
- nada peligroso se aplica sin aviso.

**Modelo de negocio:** gratis al principio. Si tiene éxito, podría pasar a ser de pago.

## 2. Objetivos, no-objetivos y anti-objetivos

**Objetivos**
- Compatible con Windows 10 22H2 y Windows 11 (23H2, 24H2, 25H2 y la build 26300 del autor).
- Cinco perfiles en escalera (cada uno contiene al anterior), con revisión agrupada y casillas antes de aplicar.
- App bilingüe (español / inglés) con el catálogo completo, detección del estado real y aplicar/revertir por función.
- Revertir siempre deja el **valor original** que tenía el usuario.

**No-objetivos (por ahora)**
- Licencias, pagos, cuentas de usuario.
- La web de promoción: es un proyecto aparte, se diseña después.
- ISO modificada de Windows.
- Medir los tweaks con benchmarks. Es una fase posterior, pero el catálogo deja sitio para guardar la evidencia.

**Anti-objetivos (aunque "funcione", sería un fracaso)**
- Romper el PC del usuario, o que un cambio solo se pueda deshacer reinstalando Windows.
- Desactivar Defender, Windows Update o protecciones de seguridad sin que el usuario lo elija a sabiendas. Solo Torneo y Hardcore los tocan, con página de aviso propia, y Hardcore además con doble confirmación.
- Romper anticheats, Game Pass, mandos Xbox, impresión, Wi-Fi o Bluetooth sin avisar antes. Torneo deja la Tienda y Game Pass funcionando; Hardcore avisa de que pueden fallar.
- Pedir al usuario que desactive el antivirus para instalar. Torneo y Hardcore piden apagar a mano la Protección contra alteraciones, pero solo para desactivar Defender. Si no lo hace, todo lo demás se instala y aplica igual.
- Incluir código copiado de proyectos GPL/AGPL (Atlas, Optimizer de hellzerg, privacy.sexy). Impediría que el producto sea cerrado o de pago.
- Llevar dentro ejecutables de terceros sin verificar.

## 3. Restricciones

- **Instalación mediante AME Wizard** (decisión del autor). El playbook se distribuye como `.apbx`, un ZIP cifrado con la contraseña pública de AME, así que cualquiera puede abrirlo.
- **`playbook.conf`:**
  - **sin** los requisitos `DefenderToggled`, `DefenderDisabled` ni `NoAntivirus`;
  - **sin** `PasswordSet`, que convierte las cuentas Microsoft en locales;
  - `Overhaul` = false.

  Requisitos permitidos: `Internet` (si hace falta descargar algo), `NoPendingUpdates` y `PluggedIn`.
- **`SupportedBuilds`:** 19045, 22631, 26100, 26200, 26300. Cada build nueva de Windows exige actualizar la lista.
- **La app:** C# + **.NET Framework 4.8 + WPF**, un solo `.exe`. .NET Framework 4.8 viene de serie en Windows 10 22H2 y en Windows 11, así que no hay que instalar nada.
- **Sin dependencias de terceros dentro del producto**, salvo librerías con licencia permisiva (MIT/BSD/Apache).
- **Todo reimplementado desde cero.** Los packs analizados solo sirven como referencia de qué existe.
- **Firma digital:** al principio sin firma (SmartScreen avisará). Hay que estar preparados para firmar con un certificado de firma de código cuando el autor lo compre.

## 4. Enfoques considerados

**Cómo se instala**

| Opción | Pros | Contras | Decisión |
|---|---|---|---|
| Playbook de AME Wizard | Formato conocido por la comunidad (Atlas, ReviOS); el usuario lo espera | Pantallas de AME limitadas; depende de una herramienta de terceros | **Elegida por el autor** |
| Instalador propio (Inno Setup) | Control total, puede ir firmado | No es "un playbook como Atlas" | Descartada |

**Dónde se revisan y personalizan los cambios**

| Opción | Pros | Contras | Decisión |
|---|---|---|---|
| **Mixto:** en AME, perfil + grupos con casillas y avisos cortos; en la app, el detalle completo por función | Sigue siendo un playbook de verdad; el usuario ve los avisos antes de aplicar | Dos sitios con textos que mantener | **Elegida** |
| Todo en AME | Todo en un sitio | Muchas pantallas, poco espacio para explicar | Descartada |
| Todo en la app (AME solo la instala) | Máximo control | El playbook ya no aplica nada por sí mismo | Descartada |

**Tecnología de la app**

| Opción | Pros | Contras | Decisión |
|---|---|---|---|
| **.NET Framework 4.8 + WPF** | Ya instalado en Windows 10 y 11; pocos MB; APIs nativas (menos avisos del antivirus) | WPF necesita trabajo de diseño para verse moderno | **Elegida** |
| .NET 8 + WinUI 3 | Aspecto moderno | 60–150 MB o instalar .NET aparte; peor compatibilidad con Windows 10 | Descartada |
| Tauri + PowerShell | Interfaz web fácil de hacer bonita | Scripts de PowerShell (antivirus, lentitud), suma Rust | Descartada |

**Perfiles por encima de Extremo** (revisión del 30/11/2026)

| Opción | Pros | Contras | Decisión |
|---|---|---|---|
| **Dos perfiles más en la escalera** (Torneo y Hardcore, cada uno contiene al anterior) | Se elige de una vez; encaja en la página de perfiles de AME y en el validador actual | Más páginas de aviso que mantener | **Elegida por el autor** |
| Extremo + casillas extra de "seguridad" | Menos perfiles | El autor quiere perfiles que se elijan de una vez; mezcla niveles de riesgo en una sola pantalla | Descartada |

## 5. Diseño

### 5.1 Componentes

```
catalog/                  ← fuente única de verdad (un archivo por función)
  power/high-performance-plan.yml
  services/print-spooler.yml
  ...
tools/build               ← genera el playbook y el catálogo de la app a partir de catalog/
app/                      ← OpTicXoptimizer menu (C#/WPF) + motor
playbook/                 ← playbook.conf, pantallas, tareas (generado en parte)
```

- **Catálogo (fuente única):** cada función se define una sola vez. La herramienta de build genera:
  - los datos embebidos en la app;
  - las pantallas y opciones del playbook.

  Lección del pack de 28 tweaks, cuyo "aplicar todo" contradecía a los tweaks individuales.
- **Motor (dentro de la app):** sabe hacer tres cosas con cada función: **detectar**, **aplicar** (guardando antes el valor original) y **revertir**.
- **Playbook:** muestra las pantallas, instala la app y la ejecuta en modo línea de comandos para aplicar el perfil.

**Decisión mía: el motor de la app es el que aplica, no las acciones YAML de AME.** Ejemplo de llamada:

```
OpTicXmenu.exe --apply-profile competitivo --exclude services-print,security-mitigations
```

Motivo: guardar el valor original antes de cambiar algo no se puede hacer con las acciones YAML de AME. Con un solo motor, lo que aplica el playbook y lo que detecta o revierte la app es exactamente lo mismo.

Contrapartida: el playbook es menos "legible" que los YAML de Atlas. Se compensa publicando el catálogo legible (los YAML de `catalog/`).

### 5.2 Formato de cada función del catálogo

Campos (ejemplo ilustrativo):

```yaml
id: services-print-spooler
group: services-print            # grupo que se muestra como casilla en AME
category: services               # categoría en la app
profiles: [competitivo, extremo, torneo, hardcore] # perfiles que la incluyen (acumulativos)
opt-in: false                    # true: en el perfil, pero desmarcada por defecto en la revisión
risk: medium                     # low | medium | high
windows: { min: 19045 }          # versiones donde aplica (min/max build)
conditions: [desktop-only]       # opcional: desktop-only, nvidia, amd, intel, laptop-warn…
name:     { es: "Desactivar el servicio de impresión", en: "Disable print spooler service" }
does:     { es: "…", en: "…" }   # qué hace
tradeoff: { es: "No podrás imprimir ni usar 'Imprimir a PDF'.", en: "…" }  # qué pierdes (aviso)
type: toggle                     # toggle (detectable) | action (ejecutar, p. ej. limpiezas)
changes:                         # lista de cambios atómicos
  - service: { name: Spooler, startup: disabled }
evidence: { status: pending, notes: "" }  # para la fase de medición
sources: ["https://learn.microsoft.com/…"]
```

**Tipos de cambio atómico que soporta el motor (v1):**
- valor de registro (HKLM/HKCU), incluido borrar un valor;
- tipo de inicio de un servicio;
- tarea programada (activar/desactivar);
- `bcdedit` (set/deletevalue);
- configuración de energía (`powercfg`: plan y valores);
- comando `netsh` / ajuste TCP;
- app preinstalada (Appx) para el usuario actual;
- **por dispositivo** *(revisión 30/11)*: valor de registro bajo `Enum\…\Device Parameters` en cada dispositivo de una clase. Por ejemplo, el ahorro de energía de cada dispositivo USB/HID, o el modo MSI y la afinidad del controlador USB (xHCI). Las claves cambian en cada PC, así que el motor recorre los dispositivos al detectar, aplicar y revertir, y guarda el valor original de cada uno;
- **atributo de ajuste de energía** *(revisión 30/11)*: mostrar u ocultar los ajustes de energía ocultos (`Attributes` en `Control\Power\PowerSettings`). Recorre todos los ajustes y guarda el original de cada uno.

**Estados que detecta la app para cada función `toggle`:**
- **Aplicado:** todos los cambios coinciden.
- **No aplicado:** ninguno coincide.
- **Parcial / revertido por Windows:** algunos sí y otros no, por ejemplo tras una actualización.
- **No compatible:** con esta versión de Windows o este hardware.

Las funciones `action` (limpiezas) no tienen estado: son un botón "Ejecutar".

### 5.3 Valores originales y revertir

- Antes de aplicar cualquier cambio, el motor guarda el valor anterior, incluido "no existía", en un archivo de copia.
- **Revertir** restaura ese valor guardado.
- **Caso especial: el tweak ya estaba aplicado antes de que OpTicXoptimizer lo tocara** (habitual en usuarios que vienen de Atlas, ReviOS o Hone). El motor no guarda copia de un valor que ya era el "aplicado". En ese caso, *Revertir* pone el **valor de fábrica de Windows**, porque revertir debe deshacer el tweak, no dejarlo como estaba. *(Decisión mía.)*
- Por eso **cada función del catálogo lleva su valor de fábrica de Windows**, incluido "el valor no existe", con fuente. Si cambia según la build, se indica por rango de builds. Además, la app tiene un botón "Restaurar valores de Windows" por función.
- **Cuentas de usuario** *(decisión mía)*:
  - Los cambios `HKCU` y Appx se aplican **solo al usuario que ejecuta el playbook o la app**, no a otras cuentas ni al perfil por defecto.
  - La copia se guarda en dos archivos: `%ProgramData%\OpTicXoptimizer\backup-machine.json` para los cambios de equipo (HKLM, servicios, bcdedit, energía) y `%LOCALAPPDATA%\OpTicXoptimizer\backup-user.json` para los del usuario.
  - Si otro administrador abre la app, ve el estado de sus propios ajustes de usuario.
- **Antes de aplicar un perfil** desde el playbook o desde la app, se intenta crear un punto de restauración de Windows.
  - Si no se puede (Protección del sistema apagada, o ya hay uno de las últimas 24 h), **se continúa** y se registra en el log. La app muestra el aviso, y la reversión se apoya en las copias propias.
  - No se activa la Protección del sistema sin avisar. *(Decisión mía.)*
- Al **desinstalar** la app se ofrece revertir todo.

### 5.4 Perfiles (el contenido exacto sale del catálogo)

Cinco perfiles en escalera: cada uno incluye todo lo del anterior. El detalle de cada grupo (qué hace, qué pierdes, riesgo y origen) está en las fichas de `docs/perfiles/`. Esas fichas son la referencia para escribir el catálogo.

| Id | Nombre ES / EN | Incluye | No toca |
|---|---|---|---|
| `seguro` | Seguro / Safe | Game DVR/captura, MPO/FSO, MMCSS (tarea "Games"), NetworkThrottlingIndex, SystemResponsiveness, HAGS (si la GPU lo soporta), plan de energía de alto rendimiento, apps en segundo plano, telemetría básica, anuncios y sugerencias | Seguridad, servicios, nada que quite funciones |
| `competitivo` | Competitivo / Competitive | Seguro + servicios innecesarios para gaming (impresión, fax, mapas…), telemetría completa, ahorro de energía de CPU/USB/red, Win32PrioritySeparation, resolución del temporizador, hibernación, ratón 1:1, último acceso NTFS, Copilot/Chat/Cortana, apps preinstaladas, **opciones de energía ocultas visibles y ajustes de energía seleccionados** (ver `docs/perfiles/energia-avanzada.md`) | Seguridad |
| `extremo` | Extremo / Extreme | Competitivo + mitigaciones de CPU y VBS/HVCI desactivados, exclusiones de Defender para carpetas de juegos, indexación de búsqueda, SysMain, cierre rápido al apagar. Pantalla de aviso propia | Defender (solo exclusiones), SmartScreen, UAC, Windows Update |
| `torneo` | Torneo / Tournament | Extremo + Defender desactivado, SmartScreen desactivado, UAC sin avisos (`EnableLUA` sigue en 1), Windows Update manual y sin drivers, hipervisor desactivado, **periféricos a 8000 Hz** (ahorro de energía de cada dispositivo USB, CPU sin reposo profundo desmarcado por defecto, interrupciones del controlador USB desmarcado por defecto). Pantalla de aviso propia | UAC completo, servicios de Windows Update, páginas de Configuración, Tienda y Game Pass, lectura de CD/DVD |
| `hardcore` | Hardcore / Hardcore | Torneo + UAC completo desactivado (`EnableLUA=0`), servicios de Windows Update desactivados con pausa hasta 2099, y **desmarcados por defecto** (etiqueta "Rendimiento: ninguno"): ocultar Seguridad y Recuperación en Configuración (`cdfs`/`udfs` se quitó: Windows ya los trae desactivados). Pantalla de aviso propia y doble confirmación | Lo de "Nunca en el catálogo" |

**Qué separa Torneo de Hardcore:**
- **Torneo** quita lo que consume recursos, pero deja el PC entero: la Tienda, la app Xbox y Game Pass funcionan, y Windows se puede actualizar a mano.
- **Hardcore** quita también lo que no da rendimiento o rompe cosas, y avisa de que la Tienda y Game Pass pueden fallar.
- **Ambos se revierten desde la app**, pero muchos de sus cambios (Defender, VBS, mitigaciones, hipervisor, UAC) necesitan reiniciar.

**Defender en Torneo y Hardcore:**
- Solo se desactiva si el usuario ha apagado **a mano** la Protección contra alteraciones. El playbook y la app lo explican y abren la página correcta de Seguridad de Windows.
- Con la protección apagada, el perfil (Torneo/Hardcore) pone solo directivas (tiempo real, supervisión de comportamiento, análisis de descargas, nube y envío de muestras) con `defender-realtime-off`. Los servicios de Defender solo los toca `defender-remove`, una función de la app (ningún perfil la aplica) que el usuario elige a mano: desactiva WinDefend, WdNisSvc, WdNisDrv, WdFilter, WdBoot y Sense ejecutando `sc.exe` como TrustedInstaller (la protección contra alteraciones debe estar apagada a mano; con ella encendida se omite). Es reversible desde la app y pide reiniciar. No se usan trucos para saltarse la Protección contra alteraciones. *(Revisión 02/12.)*
- Si la protección sigue encendida, el grupo Defender se salta, queda en el log y la app lo muestra. El resto del perfil se aplica.
- No se usan trucos para saltarse la Protección contra alteraciones.
- Si Windows lo reactiva tras una actualización, la app lo muestra como "revertido por Windows".

**Windows Update, por niveles:**
- **Todos los perfiles:** la app ofrece pausar las actualizaciones con el mecanismo oficial (hasta 5 semanas) y quitar la pausa.
- **Torneo:** directiva `NoAutoUpdate=1` y `ExcludeWUDriversInQualityUpdate=1`. En Windows Home estas directivas pueden no respetarse, y la app debe avisarlo.
- **Hardcore:** servicios `wuauserv` y `UsoSvc` desactivados, y pausa hasta 2099. `WaaSMedicSvc` está protegido y no se toca, así que Windows puede reactivar los servicios (la app lo muestra como "revertido por Windows").

**Periféricos a 8000 Hz (Torneo):**
- Los Hz los elige el periférico en el software del fabricante. El perfil solo hace que el PC los aguante sin tirones.
- Los textos no prometen "retraso nulo": la ganancia de 1000 a 8000 Hz es menor de 1 ms, sobre todo en uniformidad del movimiento.
- `MouseDataQueueSize` sigue en "Nunca".

**Fuera de todos los perfiles** (solo en la app):
- **Wi-Fi y Bluetooth:** interruptores **solo en la app**. No están en ningún perfil ni en las pantallas de AME.

**Nunca en el catálogo** (según los análisis):
- desactivar todos los servicios;
- borrar registros de eventos o el historial de Defender;
- `useplatformtick`, `EnableActiveProbing=0`, `DisabledComponents=255` (IPv6), `LargeSystemCache`, `MouseDataQueueSize` bajo, prioridad de `csrss`;
- borrar binarios del sistema o cambiar dueños y permisos de carpetas de Windows;
- desactivar RSS/offloads de red;
- desbloqueos de firmware de GPU (como gpu-unlock), aplicaciones UEFI propias, y cualquier cambio que exija desactivar Secure Boot. Rompen los anticheats que lo exigen (Vanguard, FACEIT, Javelin, Ricochet), pueden hacer que BitLocker pida la clave de recuperación y no se pueden revertir con las copias del motor. Ver `analisis/gpu-unlock.md`. *(Revisión 30/11.)*

**En portátiles:** los perfiles avisan antes de aplicar las funciones con `laptop-warn` (ahorro de energía).

### 5.5 Pantallas del playbook (AME Wizard)

1. **Perfil** (`RadioPage`): Seguro / Competitivo / Extremo / "Torneo o Hardcore", con una línea de descripción cada uno. AME Wizard 0.8.4 no acepta más de 4 opciones por página, así que "Torneo o Hardcore" (`profile-max`) lleva a una segunda `RadioPage` con Torneo / Hardcore. Las `CheckboxPage` llevan como máximo 4 casillas, una menos por cada `TopLine` o `BottomLine` (con las dos, 2). *(Revisión 02/12.)*
   - Las descripciones de Torneo y Hardcore responden a la pregunta "¿Este PC necesita la Tienda o Game Pass, o actualizarse alguna vez?": sí → Torneo; no → Hardcore.
2. **Revisión por grupos** (`CheckboxPage`, una o varias): una casilla por grupo del perfil elegido, marcada por defecto, con el aviso corto. Por ejemplo:
   - "Servicios de impresión: no podrás imprimir";
   - "Ahorro de energía USB: en portátil gasta más batería".

   Las páginas que solo aplican a un perfil usan `DependsOn` con la opción de ese perfil.
3. **Páginas de aviso propias**, con casillas desmarcables:
   - **Extremo:** mitigaciones y VBS.
   - **Torneo:** Defender, SmartScreen, UAC sin avisos, Windows Update manual y hipervisor. Incluye las instrucciones para apagar la Protección contra alteraciones.
   - **Hardcore:** UAC completo, Windows Update desactivado y los ajustes "Rendimiento: ninguno" (desmarcados por defecto). Después, una página más de confirmación ("¿Seguro?").
4. **Instalación:** copia la app a `C:\Program Files\OpTicXoptimizer\`, crea el acceso "OpTicXoptimizer menu" en el menú Inicio y la entrada en "Desinstalar programas", y ejecuta el motor con el perfil y las exclusiones.

Las funciones excluidas quedan disponibles en la app.

**Cómo llegan las elecciones al motor** (comprobado en la documentación de AME):
- AME **no** sustituye opciones dentro de los argumentos.
- Lo que permite es condicionar cada acción con `option: "<nombre>"`, o con `option: "!<nombre>"` para "si NO se eligió".

Por eso la herramienta de build genera:

1. Un `!run` que prepara: punto de restauración y copia de valores originales.
2. **Un `!run` por cada casilla de grupo**, condicionado a esa casilla. Por ejemplo, `args: "--apply-group services-print"` con `option: "comp-services-print"`.

Como `option` admite un solo nombre, las casillas llevan nombres únicos por perfil (`seg-…`, `comp-…`, `ext-…`, `tor-…`, `hc-…`), y cada página de casillas usa `DependsOn` con su perfil.

**Sesión del motor:** el playbook la controla con `--begin`, `--prepare`, `--apply-group` y `--finish`.
- `--apply-group` se salta (`skip`) los grupos de perfiles que no se prepararon.
- En Hardcore, `--prepare` se condiciona a la casilla `hc-confirm`.
- Todo `!run` es `currentUserElevated` y sale de `Executables/`.

**Usuario que ejecuta el motor:** `!run` se ejecuta por defecto como **TrustedInstaller**. El motor debe lanzarse con `runas: currentUserElevated`. Si no, los cambios en `HKCU` (por ejemplo Game DVR o las apps en segundo plano) irían al perfil equivocado y no al del usuario.

### 5.6 App "OpTicXoptimizer menu"

- **Inicio:** perfil actual (p. ej. "Competitivo (personalizado)"), resumen de estados (aplicadas / no aplicadas / revertidas por Windows) y botón para cambiar de perfil.
- **Catálogo:** lista por categorías, con buscador y filtros (estado, riesgo, perfil). Cada función muestra nombre, qué hace, qué pierdes, riesgo, estado y un botón aplicar/revertir.
- **Cambiar de perfil:** la misma pantalla de revisión detallada que se diseñó en la conversación. Muestra lo que se aplica y lo que se revierte, con todas las casillas.
- **Overclock:** guías de procesador y RAM, ajustes de memoria y subida por pasos de la gráfica con comprobación de estabilidad. Ver [spec de overclock](2026-12-01-opticx-overclock-design.md).

```
Perfil: Competitivo                                       [ES | EN]
───────────────────────────────────────────────────────────────────
Se van a aplicar 32 cambios. Desmarca los que no quieras.
▼ Energía (5)
  [x] Plan de energía de alto rendimiento
      La CPU trabaja siempre a máxima frecuencia. Más consumo y calor.
▼ Servicios (8)
  [x] Desactivar el servicio de impresión (Spooler)
      ⚠ No podrás imprimir ni usar "Imprimir a PDF".
                              [Cancelar]   [Aplicar 31 de 32]
```

- **Confirmación de Hardcore:** para cambiar a Hardcore desde la app hay que escribir el nombre del perfil.
- **Energía avanzada** *(revisión 30/11; detalle en `docs/perfiles/energia-avanzada.md`)*:
  - pantalla con **todos** los ajustes de energía, ocultos incluidos, agrupados y con buscador;
  - cada ajuste muestra el nombre y la descripción que da Windows (`PowerReadFriendlyName` / `PowerReadDescription`, en el idioma del sistema), más una nota de OpTicX (ES/EN) en los que conocemos;
  - valores enchufado y con batería, valor por defecto, Restablecer, y mostrar u ocultar cada ajuste;
  - antes de cada cambio se guarda el original, como en el resto del motor.
- **Probador de ratón** *(revisión 30/11)*: mide los Hz reales que llegan a Windows (Raw Input) y su variación mientras el usuario mueve el ratón. Muestra los consejos físicos para 8000 Hz.
- **Drivers** *(revisión 01/12; detalle en `docs/specs/2026-12-01-opticx-drivers-design.md`)*: lista los drivers del PC con ventajas y desventajas, y permite borrar los viejos sin uso, con copia previa y restauración.
- **Idioma:** español / inglés, elegible en la app. Por defecto, el idioma de Windows.
- **Requiere administrador** (manifiesto `requireAdministrator`).
- **Registro de cambios:** cada aplicar/revertir queda en `%ProgramData%\OpTicXoptimizer\log.txt`, en texto legible.

### 5.7 Actualizaciones y versiones de Windows *(decisiones mías)*

- **Nuevas versiones del producto:** se publica un `.apbx` nuevo. Al ejecutarlo sobre una instalación existente:
  - el playbook actualiza la app;
  - **conserva las copias** (`backup-*.json`);
  - no vuelve a aplicar nada que el usuario haya revertido a propósito.

  La app comprueba al abrirse si hay una versión nueva en GitHub Releases y, si la hay, **solo avisa** con un enlace. No descarga ni instala nada sola.
- **Versionado:** los IDs del catálogo son estables (no se renombran). Las copias llevan un número de formato para poder migrarlas.
- **Builds de Windows no listadas:**
  - **El playbook** las rechaza (lo hace AME con `SupportedBuilds`).
  - **La app** funciona igual, pero muestra un aviso, y cada función respeta su propio rango de builds del catálogo. Las que no aplican salen como "No compatible".

### 5.8 Aprobación del contenido

Antes de publicar, el autor revisa y aprueba la lista final de funciones, qué perfil incluye cada una y sus textos ES/EN. El plan de construcción debe incluir ese paso.

### 5.9 Catálogo v1: punto de partida

Candidatos que salieron de los análisis (ver `analisis/`):
- MPO/FSO, Game DVR;
- MMCSS "Games", NetworkThrottlingIndex, SystemResponsiveness;
- Win32PrioritySeparation;
- HAGS;
- PowerThrottling (sobremesa);
- MouseKeys;
- plan de energía, PCIe ASPM (sobremesa);
- telemetría de NVIDIA;
- mantenimiento automático, apps en segundo plano, Fault Tolerant Heap;
- ahorro de energía de la tarjeta de red;
- resolución del temporizador;
- interruptores de Wi-Fi y Bluetooth (solo en la app);
- servicios de impresión, fax y mapas;
- mitigaciones de CPU y VBS (desde Extremo);
- de MiniOS11 *(revisión 30/11)*: `ContentDeliveryManager` completo, Copilot/Chat/Cortana, `GlobalTimerResolutionRequests`, hibernación, ratón 1:1, `NtfsDisableLastAccessUpdate`, `AutoEndTasks` y tiempos de espera;
- Torneo y Hardcore: Defender, SmartScreen, UAC, niveles de Windows Update, hipervisor, periféricos a 8000 Hz;
- opciones de energía ocultas y ajustes de energía seleccionados (desde Competitivo).

Cada uno se documenta con fuentes oficiales y queda con `evidence: pending` hasta la fase de medición.

## 6. Pendiente de verificar al empezar

- **Idiomas en AME:** la documentación de AME no menciona traducciones en `playbook.conf`. Salvo que la prueba demuestre lo contrario, se generan **dos playbooks** (`OpTicXoptimizer-ES.apbx` y `OpTicXoptimizer-EN.apbx`) desde el mismo catálogo. La app sí es bilingüe dentro de un solo `.exe`.
- **Defender:** que un playbook sin `DefenderToggled` puede instalar la app y ejecutar el motor sin que Defender lo bloquee. Se prueba en una VM con Windows 10 y Windows 11.
- **Carpeta segura `%ProgramData%\OpTicXoptimizer` (prueba con permisos de administrador, en VM):**
  - se crea con propietario Administradores;
  - se reinicia una carpeta preexistente con permisos por defecto;
  - los archivos y enlaces plantados por un usuario sin permisos se mueven a `untrusted-<fecha>` y no se leen nunca;
  - los archivos que crea el propio motor quedan con propietario Administradores (política por defecto de Windows), así que no se mueven.
- **Torneo y Hardcore (en VM, revisión 30/11):**
  - anticheats (Vanguard, FACEIT, EAC, BattlEye) con VBS, Defender o el hipervisor desactivados;
  - qué apps de la Tienda dejan de abrir con `EnableLUA=0`;
  - si Windows Home respeta `NoAutoUpdate` y `ExcludeWUDriversInQualityUpdate`;
  - que Defender se desactiva y se reactiva bien con la Protección contra alteraciones apagada a mano, y que se salta si está encendida.
- **Periféricos y energía:**
  - modo MSI y afinidad del controlador USB en varias placas, con un ratón de 8000 Hz;
  - los valores de energía seleccionados en Intel, AMD y en un procesador híbrido (núcleos P y E).
- **Lo que la documentación de AME no aclara** (orden de hijos en `CheckboxPage`, `option:` en `!writeStatus`, `log` en `handleExitCodes`, textos largos, casillas por página, casillas de páginas saltadas, enlace `windowsdefender://`) pasa a `docs/playbook-checklist.md`, para probarlo en el PC real.
- **Ejecutables en AME:** resuelto (ver 5.5). Queda probar en la VM que `runas: currentUserElevated` aplica los cambios de `HKCU` al usuario correcto.

## 7. Lo que se deja al constructor

- Estructura interna del código C#, nombres de clases, formato exacto del JSON embebido.
- La herramienta de build (lenguaje y forma), mientras genere playbook y datos de la app desde `catalog/`.
- Estilo visual de la app. Se decidirá con el autor mediante maquetas antes de implementar la interfaz final; hasta entonces, una interfaz funcional sencilla.
- Valores concretos de cada tweak, siempre documentados con fuente.
- Pruebas: tests del motor (detectar/aplicar/revertir sobre un registro de prueba) y prueba completa en VM de Windows 10 y 11.
