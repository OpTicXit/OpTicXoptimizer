# Playbook final (plan 8): diseño

Fecha: 2026-12-02. Origen: requisitos del autor para "el último plan" (2026-12-01) y la conversación del 2026-12-02. Se apoya en el análisis estático de Atlas 0.6.2 (`analisis/atlas-0.6.2.md`).

## Intención
Que la playbook nunca deje atrapado al usuario y que sepa qué le hizo al PC:
- se instala aunque el PC ya tenga otra playbook (AtlasOS, ReviOS…);
- nunca quita la posibilidad de formatear arrancando desde un USB. Amigos del autor no pudieron hacerlo tras instalar AtlasOS;
- al terminar deja en el escritorio unas notas con lo que se aplicó, lo que mejora, sus desventajas y lo que se quitó;
- cambiar de perfil desde la app funciona bien entre cualquier par de perfiles.

## Objetivos

### 1. Comprobación de arranque (enfoque A, elegido por el autor)
Una acción nueva de la CLI, `--boot-guard`, que la playbook ejecuta **siempre**: no depende del perfil ni de ninguna casilla. Va justo después de `--begin`.
- **Menú de arranque:** lee `bootmenupolicy` de `{current}` como lo hace `BcdChange.ReadCurrent` (el nombre del elemento no se traduce). Si vale `legacy`, escribe `standard`. Atlas pone `legacy` siempre. Ese menú quita "Usar un dispositivo" y "Configuración de firmware UEFI", y en placas con el arranque ultrarrápido de la BIOS suele ser la única forma de llegar al USB.
- **Recuperación de Windows (WinRE):** ejecuta `reagentc /enable`. Si ya estaba activa no cambia nada. Si falla (por ejemplo, porque falta `winre.wim`), lo anota como aviso y sigue.
- **No es un ajuste del catálogo** y no guarda valor original: revertirlo volvería a impedir formatear. Solo devuelve Windows a como viene de fábrica. Ni `revert-all`, ni la desinstalación, ni cambiar de perfil lo deshacen.
- Nunca detiene la instalación: los códigos de salida distintos de 0 se anotan en el registro (`{'!0': log}`).
- No se toca Fast Startup: Atlas lo apaga, y eso ayuda a entrar en la BIOS.
- El resultado (qué estaba mal, qué se arregló, qué falló) queda en el registro de la app y en las notas (objetivo 3).

### 2. Instalar sobre otra playbook
- `playbook.conf` sigue sin `<Overhaul>` y no exige un Windows limpio. No se añade ningún requisito que bloquee otra playbook.
- No se detecta Atlas ni ReviOS: la comprobación de arranque sirve para cualquiera.
- Consecuencia que hay que documentar: si la otra playbook ya cambió un valor, el original que guarda OpTicX es **el de esa playbook**. Al revertir, el PC vuelve a como estaba antes de OpTicX, no a como venía Windows. Es correcto, pero va en la guía y en las notas.
- Si AME Wizard se negara por su cuenta a instalar sobre una playbook "Overhaul" (Atlas 0.3.x lo declaraba), no lo podemos cambiar. Se comprueba en el PC real (punto de `docs/app-smoke-test.md`) y, si pasa, se documenta en la guía.

### 3. Notas de instalación en el escritorio
- **Quién las escribe:** el motor, en una clase compartida (`InstallNotes`), a partir del estado **real**: `Detect` de cada función del perfil. El usuario puede desmarcar opciones durante la instalación, así que no se escribe el perfil teórico.
- **Cuándo:** la CLI en `--finish --lang es|en`. El generador pasa el idioma de esa playbook, ya que hay una por idioma. Y la app, después de aplicar un cambio de perfil, en el idioma de la app.
- **Dónde:** `Notas de OpTicX.txt` (`OpTicX notes.txt` en inglés) en el escritorio del usuario que instala, en UTF-8 con BOM para que el Bloc de notas muestre bien los acentos. Cada vez se sobrescribe; si existe la versión en el otro idioma, se borra.
- **Se abre una sola vez tras el reinicio:** una entrada `HKCU\...\RunOnce` que abre el archivo con `notepad.exe`. Solo la crea la playbook; tras un cambio de perfil desde la app, la app abre las notas directamente.
- **Contenido**, en este orden:
  1. Perfil, fecha y versión de Windows.
  2. **Qué se aplicó**, agrupado por categoría. Por cada función: nombre, qué hace (`does`) y desventaja (`tradeoff`).
  3. **Apps que se quitaron** (funciones `appx` aplicadas).
  4. **Qué se omitió y por qué:** funciones del perfil que no quedaron aplicadas, con el motivo cuando se conoce: no compatible con este equipo, Protección contra alteraciones activa, error, o desmarcada por el usuario.
  5. **Arranque y recuperación:** el resultado de `--boot-guard`.
  6. **Cómo deshacerlo:** la app, en Catálogo o Perfiles; aviso de que se vuelve al estado de antes de OpTicX (objetivo 2).
  7. Recordatorio de reiniciar.
- Los textos fijos de las notas (títulos de sección, frases) son del proyecto, en es y en, y viven en `catalog-notes/` junto a los de la playbook.

### 4. Cambio de perfil fiable
Ya existe: Perfiles → elegir otro → `ReviewViewModel` aplica lo que falta del nuevo y revierte (`RevertSaved`) las funciones aplicadas que no son del nuevo perfil, si tienen original guardado. Se refuerza así:
- **Pruebas de los 20 cambios entre los 5 perfiles** (cada par ordenado), con el motor sobre registro y comandos falsos: tras pasar de A a B, cada función de B queda aplicada y ninguna función de A que no esté en B queda aplicada, siempre que tenga original guardado. Lo que falle se corrige.
- **Funciones sin original guardado** que no pertenecen al nuevo perfil: hoy se ignoran en silencio. Se mostrarán en la revisión como "no se puede revertir automáticamente" (informativo, sin casilla). No se tocan, igual que el resto de reversiones en bloque.
- **Apps sin copia en Windows:** `AppxChange` ya lanza "reinstala la app desde Microsoft Store". El resultado de la revisión debe mostrar ese mensaje por app, no solo un contador de errores.
- **Reinicio:** al terminar un cambio de perfil, la revisión dice siempre que hay que reiniciar para que todo surta efecto (no hay metadatos de reinicio por función y no se añaden).
- Tras aplicar, la app reescribe las notas (objetivo 3) y las abre.

## Restricciones
- Todo lo del catálogo sigue siendo reversible; la comprobación de arranque es la única excepción, a propósito.
- Funciona en Windows en español y en inglés, desde la build 19045.
- Nada de Atlas se copia: es GPL-3. Solo ideas y valores técnicos (nombres de elementos de BCD, comandos de Windows). Los textos son nuestros.
- AME Wizard: los límites conocidos siguen (4 opciones por página de radio, 2 casillas con línea arriba y abajo, nombre corto, versión de 3 partes).

## Enfoques considerados
- **Arranque:**
  - (A) Comprobación que se ejecuta siempre. **Elegido por el autor:** sirve para cualquier playbook.
  - (B) Detectar Atlas o ReviOS y arreglar solo entonces. Descartado: más código, y con una playbook desconocida no arreglaría nada.
  - (C) Un ajuste más del catálogo. Descartado: revertirlo volvería a romper el formateo.
- **Notas:**
  - Escritas por el motor desde el estado real. **Elegido** (decisión de Claude): refleja lo que el usuario desmarcó y lo que se omitió.
  - Archivo estático generado en la build por perfil. Descartado: mentiría cuando el usuario desmarca opciones.
  - Formato `.txt`. **Elegido** (decisión de Claude): se abre en cualquier PC sin nada más. HTML quedaría más bonito, pero no hace falta.

## Decisiones tras la revisión del constructor
- **Usuario y escritorio:** la playbook ejecuta la CLI con `runas: currentUserElevated`, es decir, como el usuario que instala, con permisos de administrador. `HKCU` y `Environment.SpecialFolder.Desktop` son los suyos; esta última ya sigue la redirección del escritorio a OneDrive. No hace falta resolver otro perfil.
- **Perfil en las notas:** se lee de `ctx.ProfileFile`, que `--prepare` escribe y nadie borra. La sesión no se usa. Si no existe, las notas lo dicen ("perfil desconocido") y listan lo aplicado igualmente. (Decisión de Claude.)
- **Resultado de `--boot-guard`:** lo escribe en un archivo de la carpeta de datos, que `--finish` lee para las notas y luego borra. (Decisión de Claude.)
- **Instalación a medias:** `--finish` escribe las notas igualmente, porque reflejan el estado real. (Decisión de Claude.)
- **"Sin original guardado"** significa `HasOriginals` falso, para cualquier tipo de cambio (registro, servicios, apps…). Es la misma regla que ya usan las reversiones en bloque. (Decisión de Claude.)
- **`bootmenupolicy` ausente** equivale a `standard`, el valor de fábrica, y se informa como correcto. Si `bcdedit` falla, se anota como aviso. (Decisión de Claude.)
- **`reagentc /enable`:** el resultado se juzga solo por el código de salida, porque su salida de texto está traducida. (Decisión de Claude.)
- **Idioma de las notas tras un cambio en la app:** gana el idioma de la app, y el archivo del otro idioma se borra. (Ya estaba en el objetivo 3.)

## Lo que queda a quien lo construya
- Cómo se marca en el registro de la app la salida de `--boot-guard`, para que `InstallNotes` la lea (archivo en la carpeta de datos o línea del registro).
- Cómo se sabe que una función fue "desmarcada por el usuario" y no "no compatible": la sesión de la playbook no lo guarda hoy. Si no se puede distinguir sin complicar la CLI, basta con "no se aplicó" más el motivo cuando se conozca.
- Orden exacto de las secciones de categoría y redacción de los textos fijos (los aprueba el autor, spec 5.8).

## No objetivos
- No se detectan ni se deshacen otros cambios de Atlas o ReviOS (servicios, apps quitadas, puntos de restauración borrados).
- No se cambia la BIOS ni Fast Startup.
- No hay metadatos de reinicio por función.
- No se convierte la playbook en "Overhaul".

## Pruebas en el PC real (se añaden a `docs/app-smoke-test.md`)
- Con `bcdedit /set {current} bootmenupolicy legacy` y `reagentc /disable` aplicados a mano: instalar la playbook y comprobar que el menú vuelve a `standard`, que WinRE queda activo, y que en Inicio avanzado aparece "Usar un dispositivo".
- Instalar sobre un PC con Atlas (máquina virtual) y anotar si AME Wizard lo permite.
- Tras el reinicio, las notas se abren solas una vez y coinciden con lo que muestra el Catálogo.
- Cambiar de Hardcore a Seguro y de Seguro a Torneo desde la app y comprobar en el Catálogo que el estado coincide.
