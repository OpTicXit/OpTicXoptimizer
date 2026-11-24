# OpTicXoptimizer: documento de diseño

Fecha: 23/11/2026 · Estado: borrador para aprobación

## 1. Qué es y por qué

OpTicXoptimizer es un optimizador de Windows para gaming. Tiene dos partes:

1. **Un playbook de AME Wizard** (como AtlasOS o ReviOS). Aplica un perfil de optimización elegido por el usuario: Seguro, Competitivo o Extremo.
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
- Tres perfiles, con revisión agrupada y casillas antes de aplicar.
- App bilingüe (español / inglés) con el catálogo completo, detección del estado real y aplicar/revertir por función.
- Revertir siempre deja el **valor original** que tenía el usuario.

**No-objetivos (por ahora)**
- Licencias, pagos, cuentas de usuario.
- La web de promoción: es un proyecto aparte, se diseña después.
- ISO modificada de Windows.
- Medir los tweaks con benchmarks. Es una fase posterior, pero el catálogo deja sitio para guardar la evidencia.

**Anti-objetivos (aunque "funcione", sería un fracaso)**
- Romper el PC del usuario, o que un cambio solo se pueda deshacer reinstalando Windows.
- Desactivar Defender, Windows Update o protecciones de seguridad sin que el usuario lo elija a sabiendas.
- Romper anticheats, Game Pass, mandos Xbox, impresión, Wi-Fi o Bluetooth sin avisar antes.
- Pedir al usuario que desactive el antivirus para instalar.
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
profiles: [competitivo, extremo] # perfiles que la incluyen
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
- app preinstalada (Appx) para el usuario actual.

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

### 5.4 Perfiles (propuesta inicial; el contenido exacto sale del catálogo)

| Perfil | Incluye | No toca |
|---|---|---|
| **Seguro** | Game DVR/captura, MPO/FSO, MMCSS (tarea "Games"), NetworkThrottlingIndex, SystemResponsiveness, HAGS (si la GPU lo soporta), plan de energía de alto rendimiento, apps en segundo plano, telemetría básica | Seguridad, servicios, nada que quite funciones |
| **Competitivo** | Seguro + servicios innecesarios para gaming (impresión, fax, mapas…), ahorro de energía de CPU/USB/red, Win32PrioritySeparation, resolución del temporizador, apps preinstaladas | Seguridad |
| **Extremo** | Competitivo + mitigaciones de CPU desactivadas y aislamiento del núcleo (VBS/HVCI) desactivado, con pantalla de aviso propia | Defender, Windows Update |

**Fuera de todos los perfiles** (solo a mano desde la app, con aviso y confirmación) *(decisiones mías)*:
- **Defender:** la app **no lo desactiva por programa**. La Protección contra alteraciones lo impide, y saltársela obligaría a usar los mismos trucos que criticamos en los packs. Además haría que Defender marcara toda la app. En su lugar, un **flujo guiado**: explica los riesgos y abre Seguridad de Windows en la página correcta para que el usuario lo haga él mismo. La app detecta y muestra el estado.
- **Windows Update:** la app ofrece **pausar las actualizaciones** con el mecanismo oficial de Windows (hasta 5 semanas), y quitar la pausa. No se desactivan servicios de Windows Update.
- **Wi-Fi y Bluetooth:** interruptores **solo en la app**. No están en ningún perfil ni en las pantallas de AME.

**Nunca en el catálogo** (según los análisis):
- desactivar todos los servicios;
- borrar registros de eventos o el historial de Defender;
- `useplatformtick`, `EnableActiveProbing=0`, `DisabledComponents=255` (IPv6), `LargeSystemCache`, `MouseDataQueueSize` bajo, prioridad de `csrss`;
- borrar binarios del sistema o cambiar dueños y permisos de carpetas de Windows;
- desactivar RSS/offloads de red.

**En portátiles:** los perfiles avisan antes de aplicar las funciones con `laptop-warn` (ahorro de energía).

### 5.5 Pantallas del playbook (AME Wizard)

1. **Perfil** (`RadioPage`): Seguro / Competitivo / Extremo, con una línea de descripción cada uno.
2. **Revisión por grupos** (`CheckboxPage`, una o varias): una casilla por grupo del perfil elegido, marcada por defecto, con el aviso corto. Por ejemplo:
   - "Servicios de impresión: no podrás imprimir";
   - "Ahorro de energía USB: en portátil gasta más batería".

   Las páginas que solo aplican a un perfil usan `DependsOn` con la opción de ese perfil.
3. **Extremo:** página de aviso específica para mitigaciones y VBS, con casillas desmarcables.
4. **Instalación:** copia la app a `C:\Program Files\OpTicXoptimizer\`, crea el acceso "OpTicXoptimizer menu" en el menú Inicio y la entrada en "Desinstalar programas", y ejecuta el motor con el perfil y las exclusiones.

Las funciones excluidas quedan disponibles en la app.

**Cómo llegan las elecciones al motor** (comprobado en la documentación de AME):
- AME **no** sustituye opciones dentro de los argumentos.
- Lo que permite es condicionar cada acción con `option: "<nombre>"`, o con `option: "!<nombre>"` para "si NO se eligió".

Por eso la herramienta de build genera:

1. Un `!run` que prepara: punto de restauración y copia de valores originales.
2. **Un `!run` por cada casilla de grupo**, condicionado a esa casilla. Por ejemplo, `args: "--apply-group services-print"` con `option: "comp-services-print"`.

Como `option` admite un solo nombre, las casillas llevan nombres únicos por perfil (`seg-…`, `comp-…`, `ext-…`), y cada página de casillas usa `DependsOn` con su perfil.

**Usuario que ejecuta el motor:** `!run` se ejecuta por defecto como **TrustedInstaller**. El motor debe lanzarse con `runas: currentUserElevated`. Si no, los cambios en `HKCU` (por ejemplo Game DVR o las apps en segundo plano) irían al perfil equivocado y no al del usuario.

### 5.6 App "OpTicXoptimizer menu"

- **Inicio:** perfil actual (p. ej. "Competitivo (personalizado)"), resumen de estados (aplicadas / no aplicadas / revertidas por Windows) y botón para cambiar de perfil.
- **Catálogo:** lista por categorías, con buscador y filtros (estado, riesgo, perfil). Cada función muestra nombre, qué hace, qué pierdes, riesgo, estado y un botón aplicar/revertir.
- **Cambiar de perfil:** la misma pantalla de revisión detallada que se diseñó en la conversación. Muestra lo que se aplica y lo que se revierte, con todas las casillas.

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
- mitigaciones de CPU y VBS (solo Extremo).

Cada uno se documenta con fuentes oficiales y queda con `evidence: pending` hasta la fase de medición.

## 6. Pendiente de verificar al empezar

- **Idiomas en AME:** la documentación de AME no menciona traducciones en `playbook.conf`. Salvo que la prueba demuestre lo contrario, se generan **dos playbooks** (`OpTicXoptimizer-ES.apbx` y `OpTicXoptimizer-EN.apbx`) desde el mismo catálogo. La app sí es bilingüe dentro de un solo `.exe`.
- **Defender:** que un playbook sin `DefenderToggled` puede instalar la app y ejecutar el motor sin que Defender lo bloquee. Se prueba en una VM con Windows 10 y Windows 11.
- **Carpeta segura `%ProgramData%\OpTicXoptimizer` (prueba con permisos de administrador, en VM):**
  - se crea con propietario Administradores;
  - se reinicia una carpeta preexistente con permisos por defecto;
  - los archivos y enlaces plantados por un usuario sin permisos se mueven a `untrusted-<fecha>` y no se leen nunca;
  - los archivos que crea el propio motor quedan con propietario Administradores (política por defecto de Windows), así que no se mueven.
- **Ejecutables en AME:** resuelto (ver 5.5). Queda probar en la VM que `runas: currentUserElevated` aplica los cambios de `HKCU` al usuario correcto.

## 7. Lo que se deja al constructor

- Estructura interna del código C#, nombres de clases, formato exacto del JSON embebido.
- La herramienta de build (lenguaje y forma), mientras genere playbook y datos de la app desde `catalog/`.
- Estilo visual de la app. Se decidirá con el autor mediante maquetas antes de implementar la interfaz final; hasta entonces, una interfaz funcional sencilla.
- Valores concretos de cada tweak, siempre documentados con fuente.
- Pruebas: tests del motor (detectar/aplicar/revertir sobre un registro de prueba) y prueba completa en VM de Windows 10 y 11.
