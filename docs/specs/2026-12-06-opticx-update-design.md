# OpTicX — Actualizaciones, acceso en el escritorio y repositorio público

Fecha: 2026-12-06. Plan 12 (va después del plan 9, antes de los planes 10 y 11).

## Por qué

El autor quiere poder sacar optimizaciones nuevas y corregir fallos después de que la gente ya instaló la playbook, sin que tengan que reinstalar Windows ni la playbook. También quiere que la app se vea en el escritorio en cuanto termine la instalación, para entrar directo.

## Decisiones del autor (2026-12-06)

- El repositorio actual **OpTicXit/OpTicXoptimizer se hace público**. Las versiones se publican como *Releases* de GitHub de ese mismo repositorio.
- Antes de publicarlo se reescribe todo el historial con la identidad **OpTicXit <198239155+OpTicXit@users.noreply.github.com>** (autor y committer), y se sube con force push.
- Licencia: **todos los derechos reservados** (el código se puede ver, no copiar, modificar ni redistribuir sin permiso).
- "Actualizar el equipo": **se muestra una lista y el usuario confirma**. La lista trae las funciones del perfil instalado que no están aplicadas (nuevas o corregidas) y las que Windows revirtió; todas marcadas; una confirmación las aplica con copia de los valores originales.
- Cuándo se busca: **al abrir la app (en silencio) y con el botón**.
- Ejecución: Claude directo (sin subagentes), un revisor final. Primera versión con actualizador: **0.2.0**. Claude genera la clave en `%USERPROFILE%.opticx`; el autor copia las privadas a un USB. Antes del force push y de hacerlo público, Claude pide el último sí.
- La app tiene que tener un **acceso directo en el escritorio** desde que se instala.

## Objetivos

1. Acceso directo "OpTicX" en el escritorio público (todos los usuarios), creado al instalar y borrado al desinstalar.
2. Botón **"Buscar actualizaciones"** en el menú lateral (pie del menú) y en Ajustes → Aplicación, con la versión actual visible.
3. Comprobación silenciosa al abrir la app; si hay versión nueva, aviso en la campana de notificaciones y una franja en Inicio con "Instalar ahora".
4. Instalación de la versión nueva con verificación de firma, sustitución de los archivos en Program Files y reapertura de la app.
5. Tras actualizar, la pantalla **"Actualizar el equipo"** con la lista descrita arriba.
6. Herramienta de publicación para el autor: genera el zip, el manifiesto y la firma.
7. Repositorio público limpio: historial reescrito, sin datos personales, con LICENSE.

## No objetivos

- Actualizaciones parciales (delta), canal beta, cambio de canal.
- Actualizar el archivo de la playbook de AME (eso sigue siendo reinstalar la playbook).
- Telemetría o cualquier envío de datos del usuario.

## Anti-objetivos (sería un fracaso aunque funcione)

- Que la app instale algo que no esté firmado con la clave del autor.
- Que se instale o se aplique nada sin que el usuario pulse un botón.
- Que la app se quede rota a medias si falla la copia (tiene que seguir funcionando la versión vieja).
- Que se suba al repositorio público la clave privada, el correo real, el nombre de usuario de Windows de la máquina de desarrollo o la carpeta analisis/.

## Enfoques considerados

- **A. Repositorio aparte solo con versiones compiladas.** El código sigue privado. Descartado por el autor.
- **B. Hacer público el repositorio actual y usar sus Releases.** Elegido. Una sola fuente, y la API de GitHub sin contraseña.
- **C. Actualizar desde un archivo que pasa el autor.** Sin internet, pero no es automático. Descartado.

## Diseño

### 1. Acceso directo en el escritorio

`Installer` recibe también la carpeta del escritorio público (`Environment.SpecialFolder.CommonDesktopDirectory`) y crea `OpTicX.lnk` ahí, igual que el del menú Inicio, con el mismo `IShortcuts`. `Uninstall` lo borra. Así lo crea el `--install` que ya ejecuta la playbook; no hace falta tocar la playbook.

### 2. Publicación (lado del autor)

- `tools/OpTicX.Build` gana dos órdenes:
  - `--make-update-key <carpeta>`: genera un par RSA 3072 con `RSACryptoServiceProvider` y escribe `update-private.xml` (en esa carpeta, fuera del repositorio; por defecto `%USERPROFILE%\.opticx\`) y `update-public.xml`. No sobrescribe una clave que ya existe.
  - `--release <versión> --key <ruta privada>`: compila en Release, empaqueta la carpeta de la app en `OpTicX-<versión>.zip`, escribe `update.json` = `{ "version", "zip", "sha256", "notes": { "es", "en" } }` y `update.json.sig` (RSA-SHA256 sobre los bytes exactos de `update.json`, en Base64).
- La clave pública va dentro de la app como recurso (`UpdatePublicKey.xml`). La privada nunca entra al repositorio (`.gitignore` incluye `*.private.xml` y `update-private.xml`).
- La versión sale de `Directory.Build.props` (`<Version>`). La etiqueta del Release es `v<versión>`.
- Subir el Release (`gh release create v<versión> <zip> update.json update.json.sig`) lo hace el autor o Claude con su permiso; publicar es una acción externa.

### 3. Comprobación

- `UpdateChecker` (Engine) con `IUpdateSource` para poder probarlo sin red. La fuente real (`GitHubUpdateSource`) pide `https://api.github.com/repos/OpTicXit/OpTicXoptimizer/releases/latest` con `HttpWebRequest`, `User-Agent: OpTicX`, sin datos del usuario, y activa TLS 1.2 (`ServicePointManager.SecurityProtocol |= Tls12`, net48 no lo trae siempre por defecto).
- Compara `tag_name` (sin la "v") con la versión del ensamblado usando `System.Version`. Si es mayor y el Release trae los tres archivos, hay actualización.
- Al abrir la app: una comprobación en segundo plano, a los pocos segundos, con tiempo límite de 15 s. Sin red o con error: no se muestra nada (el botón sí muestra el error).
- El resultado aparece en la campana (`NotificationCount`) y en una franja en Inicio: "Hay una versión nueva (X). Instalar ahora · Ver cambios".

### 4. Instalación

1. Descarga `update.json`, `update.json.sig` y el zip a `%ProgramData%\OpTicXoptimizer\updates\<versión>\`.
2. Verifica la firma de `update.json` con la clave pública incluida. Si falla: se borra la descarga y se avisa "La actualización no está firmada por OpTicX; no se instaló nada."
3. Verifica que el SHA-256 del zip coincide con `update.json` y que la versión del manifiesto es la del Release.
4. Extrae el zip a `updates\<versión>\staging\` (rechaza entradas con `..` o rutas absolutas).
5. Copia `OpTicX.Cli.exe` y sus DLL desde staging a una carpeta temporal y lo lanza con `--self-update <staging> --wait <pid>`; la app se cierra.
6. El CLI espera a que el proceso termine, renombra la carpeta actual de Program Files a `OpTicXoptimizer.old`, copia staging en su lugar (reutilizando `Installer.Install(sourceDir)`, que también rehace los accesos directos y la entrada de desinstalación) y abre la app con `--after-update`. Si la copia falla, restaura `.old` y abre la versión vieja con un aviso. Si todo va bien, borra `.old` y la descarga.
7. Se anota en el registro de actividad (`ActivityLog`) "Actualizada a X".

Durante una operación de la app (aplicar, revertir, perfil) el botón "Instalar ahora" está desactivado.

### 5. Actualizar el equipo

- Se abre al arrancar con `--after-update`, y también desde un enlace en la franja de Inicio mientras haya funciones pendientes.
- Lista: funciones del perfil guardado en `profile.txt` que no están en estado Aplicado (incluye las nuevas y las que cambiaron de valor en la versión nueva, porque su estado deja de ser Aplicado) más las que están en "Revertido por Windows". Se excluyen las no compatibles y las de riesgo alto que el usuario no tenía (las de riesgo alto salen desmarcadas con su aviso, como hoy).
- Reutiliza la pantalla y la lógica de revisión de perfil que ya existen (`ProfileMath.Plan`, `ReviewViewModel`): casillas, confirmación, punto de restauración y copia de originales.
- Si no hay perfil guardado (se instaló sin playbook) la pantalla dice que no hay nada que actualizar en el equipo.

### 6. Repositorio público

Orden, en la máquina de desarrollo, después de fusionar las ramas pendientes:

1. Comprobar que `analisis/` nunca entró al historial (`git log --all -- analisis`), y buscar en todo el historial el correo real, el nombre de usuario de Windows y rutas `C:\Users\...`; quitar lo que aparezca.
2. Reescribir autor y committer de todos los commits de todas las ramas y etiquetas a la identidad noreply; configurar esa identidad en el repositorio para los commits siguientes.
3. Añadir `LICENSE` (todos los derechos reservados, texto propio) y una línea en los README.
4. Force push de todas las ramas y etiquetas.
5. `gh repo edit OpTicXit/OpTicXoptimizer --visibility public`.
6. Publicar el primer Release firmado.

## Decisiones tras la revisión del constructor (llamadas de Claude)

- **Primera versión con actualizador.** La versión 0.1.0 instalada hoy no sabe actualizarse; quien la tenga reinstala la playbook una vez. La playbook todavía no está publicada para nadie más que el autor, así que no hace falta un camino de migración. Orden fijo: generar la clave → compilar con la clave pública dentro → construir la playbook → publicar el primer Release.
- **Clave perdida o filtrada.** La app trae **dos** claves públicas: la principal y una de reserva. Acepta un manifiesto firmado con cualquiera de las dos. `--make-update-key` genera ambas; la privada de reserva se guarda fuera de la máquina (USB) y solo se usa si la principal se pierde o se filtra. En ese caso la versión siguiente, firmada con la de reserva, trae un par nuevo. Al autor se le dice que haga copia de las dos.
- **Publicación del repositorio.** Son tareas del plan con comprobaciones automáticas: buscar en el historial el correo, el nombre de usuario y `C:\Users\`, y comprobar que `analisis/` nunca entró. Se ejecutan al final, después de fusionar las ramas. El autor ya dio el visto bueno a reescribir, hacer force push y hacer público el repositorio. El primer Release se sube en el mismo paso.
- **Contenido del zip.** Es la misma estructura que la carpeta `Executables` que arma hoy el constructor de la playbook: `OpTicXoptimizer.exe` en la raíz, `OpTicX.Cli.exe`, las DLL, `catalog/` y `catalog-notes/`. El Release lleva además los `.apbx` de la playbook, para instalaciones nuevas.
- **Procesos en uso.** Antes de cambiar la carpeta, `--self-update` comprueba que no quede ningún `OpTicXoptimizer.exe` ni otro `OpTicX.Cli.exe` corriendo desde Program Files. Espera hasta 60 s; si siguen abiertos, aborta sin tocar nada y abre la versión vieja con un aviso. La entrada RunOnce de las notas apunta a notepad y al escritorio, no a Program Files, así que no le afecta.

## Pruebas

- Firma: manifiesto válido pasa; un byte cambiado en el manifiesto, en la firma o en el zip falla; clave distinta falla.
- Versiones: mayor, igual, menor, etiqueta mal formada.
- Zip con `..` o ruta absoluta se rechaza.
- `--self-update` con un instalador falso: copia correcta; copia que falla restaura `.old`.
- Lista de "Actualizar el equipo" con un catálogo falso: nuevas, cambiadas, revertidas por Windows, no compatibles excluidas.
- Instalador: crea y borra el acceso directo del escritorio.
- Ninguna prueba usa la red, Program Files, ProgramData real ni el registro real.

## Lo que queda al constructor

Textos exactos (es/en, propios), el diseño visual de la franja y del botón dentro del sistema visual del plan 9, y los nombres internos de clases que no se fijan arriba.

## Por verificar en el PC real (smoke test §20)

Acceso directo en el escritorio tras la playbook; comprobación al abrir sin red; actualizar de una versión de prueba a otra; firma inválida rechazada; "Actualizar el equipo" tras la actualización.
