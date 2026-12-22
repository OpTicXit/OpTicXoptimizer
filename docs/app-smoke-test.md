# Prueba manual de la app (VM)

Comprobaciones a mano en una máquina virtual Windows limpia, con la app compilada. Cada paso indica el resultado esperado. Haz una captura o toma nota de cualquier diferencia.

Preparación: toma un snapshot de la VM antes de empezar para poder volver atrás.

## 1. Abrir (pide permisos de administrador)

1. Ejecuta `OpTicXoptimizer.exe` con doble clic.
   - Esperado: Windows muestra el aviso de control de cuentas (UAC). Sin aceptarlo, la app no abre.
2. Acepta el aviso.
   - Esperado: se abre la ventana con el menú lateral (Inicio, Catálogo, Perfiles, Ajustes) y la página Inicio. Se ve el perfil actual y los tres contadores (Aplicadas, No aplicadas, Revertidas por Windows).

## 2. Catálogo inválido

1. Cierra la app. En la carpeta `catalog\` junto a `OpTicXoptimizer.exe`, abre un archivo `.yml` (por ejemplo, `gaming\gamedvr-off.yml`) y borra su línea `id:`.
2. Abre la app.
   - Esperado: el menú lateral sigue visible, pero sus botones no responden. El contenido muestra el título "No se pudo cargar el catálogo" en color de aviso y, debajo, la lista de errores (incluye el problema del archivo editado). La app no se cierra ni se cuelga.
3. Restaura el archivo y vuelve a abrir.
   - Esperado: carga normal.

## 3. Cambiar de idioma

1. Ve a Ajustes. El botón del idioma activo aparece resaltado (fondo de acento).
2. Pulsa el otro idioma.
   - Esperado: todos los textos del menú y de la página cambian al instante; el resaltado pasa al otro botón.
3. Ve a Catálogo, Perfiles e Inicio.
   - Esperado: nombres, descripciones y etiquetas de perfil están en el nuevo idioma. Los botones ES/EN del catálogo muestran el mismo resaltado.
4. Cierra y reabre la app.
   - Esperado: se conserva el idioma elegido.

## 4. Aplicar, revertir y restaurar una función

1. En Catálogo, elige una función con riesgo bajo y estado "No aplicada". Pulsa su interruptor.
   - Esperado: el estado pasa a "Aplicada" (pastilla de acento) y el contador de Inicio sube.
2. Despliega la función (botón de detalles).
   - Esperado: se ven "Qué hace" y, si existe, "Qué pierdes" en color de aviso.
3. Pulsa "Revertir a tu valor original".
   - Esperado: vuelve a "No aplicada" y el valor del registro es el que había antes de aplicar.
4. Aplica de nuevo y pulsa "Valor de Windows".
   - Esperado: la función queda como en Windows por defecto y el estado se actualiza.
5. En una función de tipo acción, pulsa "Ejecutar" dos veces (omite este paso si el catálogo no tiene ninguna).
   - Esperado: se ejecuta las dos veces, nunca revierte; si falla, aparece el mensaje de error bajo la fila.

## 5. Cambiar de perfil con una función desmarcada

1. Ve a Perfiles y elige un perfil normal (por ejemplo, Competitivo).
   - Esperado: se abre la pantalla de revisión con las funciones agrupadas por categoría y todas marcadas, salvo las opt-in.
2. Desmarca una función y pulsa Aplicar.
   - Esperado: el resultado muestra cuántas se aplicaron y revirtieron. La función desmarcada no cambia.
3. Ve a Inicio.
   - Esperado: perfil actual correcto y contadores acordes; aparece como personalizado.

## 6. Avisos de Extremo y Torneo, Hardcore y opt-in

1. En Perfiles, elige Extremo.
   - Esperado: aparece una tarjeta de aviso (fondo y texto de aviso) con "Entiendo el riesgo" y "Cancelar". "Entiendo el riesgo" continúa a la revisión; "Cancelar" vuelve a las tarjetas.
2. Repite con Torneo.
   - Esperado: mismo aviso, con su propio texto.
3. Elige Hardcore.
   - Esperado: el aviso incluye un cuadro de texto. Con el cuadro vacío o con otro texto, "Entiendo el riesgo" no avanza. Solo al escribir exactamente el nombre del perfil se puede confirmar.
4. En la revisión de cualquier perfil, localiza una función opt-in (omite este paso si el catálogo no tiene ninguna).
   - Esperado: aparece desmarcada por defecto.

## 7. Revertido por Windows

1. Aplica una función que escriba una clave de registro.
2. Abre `regedit`, localiza esa clave y cambia el valor a mano a uno distinto del aplicado.
3. Vuelve a la app, abre Catálogo y pulsa "Actualizar" (o reabre la app).
   - Esperado: la función muestra "Revertida por Windows" en color de aviso; en Inicio, el contador de revertidas sube y el de aplicadas baja.

## 8. Teclado sin ratón

Sin tocar el ratón:

1. Con Tab recorre la ventana.
   - Esperado: el foco pasa primero por el menú lateral y luego por el contenido, en orden visual (búsqueda, filtros, perfil, "Actualizar", idioma, filas). Siempre se ve el contorno de foco claro en botones e interruptores.
2. Enter sobre una entrada del menú.
   - Esperado: cambia de página.
3. En una fila del catálogo: Espacio sobre el interruptor aplica o revierte; Espacio sobre el botón de detalles despliega.
   - Esperado: ambos responden igual que con el ratón.
4. En Perfiles: Enter sobre una tarjeta; en la revisión, Espacio marca o desmarca; Tab hasta Aplicar y Enter.
   - Esperado: se completa el flujo completo sin ratón. Shift+Tab recorre en orden inverso.
5. Opcional: con Narrador activo, cada control anuncia un nombre propio (los interruptores y los botones de detalles de una misma fila se distinguen).

## 9. Una función falla

1. Aplica "Quitar el límite de red de Windows" y cierra la app.
2. Copia `C:\ProgramData\OpTicXoptimizer\backup-machine.json` a otra carpeta. Abre el original con el Bloc de notas como administrador, sustituye todo su contenido por `{` y guarda.
3. Abre la app y ve a Catálogo.
   - Esperado: la app abre con normalidad. las funciones que no están aplicadas muestran "Error" con el mensaje debajo, porque la app no puede leer la copia; las que están aplicadas se ven normales.
4. Pulsa el interruptor de "Quitar el límite de red de Windows" para revertirla.
   - Esperado: aparece el mensaje de error bajo la fila; el interruptor sigue encendido y el estado sigue en "Aplicada". Las demás filas siguen respondiendo. En Ajustes, "Abrir registro" muestra una línea `error | network-throttling-off | ...`.
5. Ve a Perfiles, elige Competitivo y aplica.
   - Esperado: el resultado muestra "Errores" con las funciones que no se pudieron aplicar (con la copia dañada pueden ser todas); la app no se cierra y el resto de la página sigue respondiendo.
6. Cierra la app, restaura la copia del archivo y vuelve a abrirla. Pulsa el interruptor de "Quitar el límite de red de Windows".
   - Esperado: ahora revierte y pasa a "No aplicada".

## 10. Clics rápidos

1. En Catálogo, pulsa muy rápido los interruptores de varias funciones seguidas y haz doble clic sobre uno.
   - Esperado: mientras una operación corre, los interruptores y botones de las filas se ven desactivados un instante. Ningún interruptor queda encendido con el estado "No aplicada" ni apagado con "Aplicada".
2. Pulsa "Actualizar".
   - Esperado: ninguna fila cambia de estado.
3. En la revisión de un perfil, pulsa Aplicar y, mientras trabaja, intenta pulsar "Cancelar".
   - Esperado: "Cancelar" está desactivado hasta que termina.

## 11. Energía avanzada

1. Abre "Energía" en el menú lateral.
   - Esperado: aparecen ajustes ocultos de Windows con su nombre y su descripción, agrupados y plegados. Cada fila tiene "Enchufado", "Batería", "Restablecer enchufado", "Restablecer batería" y "Ocultar de nuevo" o "Mostrar".
2. Busca "USB" y cambia "Suspensión selectiva USB" en "Enchufado". En una consola ejecuta `powercfg /q` (o `powercfg /q SCHEME_CURRENT SUB_USB`).
   - Esperado: el valor de CA de ese ajuste coincide con el elegido; la fila no se pliega ni se recarga.
3. Pulsa "Restablecer enchufado" en esa fila y vuelve a comprobar con `powercfg /q`.
   - Esperado: el valor vuelve al por defecto mostrado en la fila.
4. Pulsa "Ocultar de nuevo" en un ajuste que estaba visible en Opciones de energía (Panel de control, Cambiar la configuración del plan, Cambiar la configuración avanzada de energía) y comprueba que desaparece de allí. Luego pulsa "Mostrar" y comprueba que vuelve.
5. Cambia varios ajustes y pulsa "Restaurar todo".
   - Esperado: no cambia nada todavía; aparece "Se van a restaurar N ajustes de energía, también los que cambió un perfil." con N igual al número de ajustes cambiados, y los botones "Restaurar" y "Cancelar".
   - Pulsa "Cancelar": el aviso desaparece y los ajustes siguen cambiados.
   - Vuelve a pulsar "Restaurar todo" y luego "Restaurar": todo queda como antes de empezar (compruébalo con `powercfg /q` y en Opciones de energía).
   - Pulsa otra vez "Restaurar todo": aparece "No hay ajustes de energía que restaurar." y no se pide confirmación.
6. En Ajustes, "Abrir registro".
   - Esperado: hay líneas `set | power-screen | …` de los cambios hechos.
7. Marca y desmarca "Mostrar ocultos" y "Solo los que usa OpTicX"; pulsa "Actualizar".
   - Esperado: la lista se filtra y recarga sin errores; si algún ajuste no se puede leer, aparece "Algunos ajustes no se pudieron leer:" y el resto sigue usable.
8. Solo con teclado: Tab recorre búsqueda, casillas, botones y luego cada fila en orden; Espacio y Enter activan los botones.
9. En un portátil con Modern Standby (S0/AOAC; `powercfg /a` lista el estado S0 como disponible), pulsa "Mostrar" en un ajuste oculto y búscalo en Opciones de energía (Cambiar la configuración avanzada de energía).
   - Esperado: el ajuste aparece allí. Anota el resultado: la especificación pedía `Attributes=2` y la app solo quita el bit 0x1; si en este portátil no aparece, apúntalo para corregirlo.

## 12. Probador de ratón

1. Abre "Ratón" y pulsa "Empezar a medir"; mueve el ratón sobre "Mueve el ratón por aquí".
   - Esperado: "Frecuencia", "Pico" y "Variación" se actualizan; "Empezar a medir" queda desactivado y "Parar" activado.
2. Con un ratón de 1000 Hz marca ~1000 Hz; con uno de 4000 u 8000 Hz marca cerca de su valor.
3. Deja de mover el ratón unos segundos.
   - Esperado: las cifras no se hunden.
4. Pulsa "Parar", cambia de página y vuelve.
   - Esperado: la medición se detiene y no sigue leyendo al salir de la página.
5. Si no se puede empezar, aparece "No se pudo empezar a medir el ratón." sin texto técnico en inglés.
6. En un PC físico con un ratón de 1000 Hz, pulsa "Empezar a medir" y muévelo sin parar unos 15 segundos.
   - Esperado: "Variación" es pequeña y estable, sin saltos grandes. Es un valor aproximado: se cronometra en el hilo de la interfaz, así que puede subir un poco si la app está ocupada.

Nota: dentro de una VM el ratón suele informar de coordenadas absolutas, así que los Hz de allí no reflejan el hardware real. La comprobación de verdad necesita un PC físico con un ratón de 1000 Hz y otro de 4000/8000 Hz. En la VM solo se verifica que la página abre, mide algo y para.

## 13. Valores de fábrica de Energía (para el plan 4)

Objetivo: anotar el `AcDefault` de los 8 ajustes de `power-notes.yml` en máquinas distintas.

1. Repite en una VM (o equipo) con Intel, otra con AMD y un procesador híbrido (P/E cores). En cada una, con el plan "Equilibrado" activo, abre "Energía" y anota el texto "Por defecto" de enchufado de cada uno de los 8 ajustes.
   - Esperado: valores coherentes con el plan base o "Por defecto: desconocido"; nunca un valor inventado.
2. Plan personalizado: en Opciones de energía duplica "Alto rendimiento", actívalo y abre "Energía".
   - Esperado: los valores por defecto salen de la base de Alto rendimiento o "Por defecto: desconocido", nunca los de Equilibrado. Esto comprueba la correspondencia de PERSONALITY: 0 es ahorro de energía, 1 alto rendimiento, 2 equilibrado.
3. Activa "Máximo rendimiento" (Ultimate Performance; si no aparece en Opciones de energía, créalo con `powercfg -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61`) y abre "Energía".
   - Esperado: los valores por defecto son los de ese plan o "Por defecto: desconocido", nunca los de Equilibrado.
4. Devuelve el plan original y borra los duplicados.

## 14. Confirmación de riesgo alto, funciones omitidas y Defender

1. En el catálogo, activa una función de riesgo alto (por ejemplo, "Desactivar la protección en tiempo real de Microsoft Defender").
   - Esperado: aparece la confirmación con el nombre, una línea en blanco, "Qué pierdes: …", otra línea en blanco y "¿Aplicarlo?". Los saltos de línea se ven; no hay `&#10;` ni texto pegado. "No" deja el interruptor apagado.
2. Con la Protección contra alteraciones encendida, busca "Desactivar la protección en tiempo real de Microsoft Defender".
   - Esperado: la fila dice "Se omite: apaga a mano la Protección contra alteraciones para aplicarlo", y debajo no aparece "Windows build …".
3. Apaga a mano la Protección contra alteraciones y pulsa "Actualizar" sin cerrar la app.
   - Esperado: la fila deja de estar omitida y se puede activar.
4. En una VM con otro antivirus instalado (Defender desactivado por él), abre el catálogo.
   - Esperado: las exclusiones de Defender salen como no compatibles, sin error; "Revertir" no da error y "Revertir todo" al desinstalar tampoco.

## 15. Drivers

1. Abre "Drivers" en el menú lateral.
   - Esperado: se ve "Cargando drivers…" y después la lista agrupada por tipo, con el número de drivers. Anota cuánto tarda en cargar en el Athlon (4 GB).
2. Busca una versión vieja de un driver (de una familia con dos o más versiones instaladas).
   - Esperado: sale con estado "Versión vieja" y casilla para marcarla; los drivers "En uso" y "De Windows" no tienen casilla. Al pulsar una fila se despliegan el resumen y las columnas Gaming, Portátil y PC viejo con Ventajas y Desventajas.
3. Marca una versión vieja y pulsa "Borrar marcados (1)".
   - Esperado: pide confirmación, crea un punto de restauración, guarda la copia y borra el driver. La copia aparece en "Copias" con nombre, versión, tamaño y fecha.
4. En "Copias", pulsa "Restaurar" en esa copia.
   - Esperado: "Driver restaurado." y el driver vuelve a la lista.
5. Marca otra vez ese mismo driver restaurado y pulsa "Borrar marcados (1)".
   - Esperado: no se borra y el resultado dice "Ya hay una copia de este driver; bórrala antes de borrarlo otra vez". La copia sigue igual.
6. Pulsa "Borrar copia".
   - Esperado: pide confirmación, la copia desaparece de la lista y de disco.
7. Comprobaciones pendientes en el PC real (spec de drivers, §6):
   - No hay dos paquetes con el mismo `oemN.inf` (si los hay, no se pueden marcar).
   - Formato binario de `Version` (fecha y versión) en Windows 10 22H2 y 11. Si no coincide, hay que mostrar los valores del dispositivo (`DriverVersion`/`DriverDate`) y "desconocida" en paquetes sin uso.
   - `pnputil /delete-driver` sin `/force` se niega con paquetes en uso, incluidos los de tipo Extensión.
   - Exportar y luego `/add-driver` deja el paquete igual que estaba (mismo `oemN.inf` o uno nuevo: se acepta cualquiera de los dos).
   - Tiempo de carga de la pantalla en el Athlon.

## 16. Overclock

Resultado del punto de control en el PC del autor (2026-12-01, RTX 3050 Laptop + Intel iGPU, Afterburner con MACM 0x20003):
- `OpTicX.Cli.exe --macm-probe` → Ready. GPU 0 `VEN_10DE&DEV_25A2` con solo CoreBoost (−502296…1000000 kHz) y MemoryBoost (−502296…3000000 kHz) disponibles. GPU 1 Intel `VEN_8086&DEV_46A3` sin nada disponible.
- `--write` → +15000 Applied, lectura 15000; restauración a 0 Applied, lectura 0.

Pasos:
1. Abre "Overclock" en el menú lateral.
   - Esperado: "Analizando tu PC…" y después la línea "Tu PC", las tarjetas Gráfica, Procesador y RAM. Anota cuánto tarda en el Athlon.
2. Con una gráfica compatible, sube un paso, juega un rato y pulsa "Estable".
   - Esperado: antes del primer cambio pide confirmación; el paso queda como estable.
3. Sube un paso y fuerza un apagado brusco (mantén pulsado el botón de encendido hasta que se apague), para que Windows registre Kernel-Power 41. Al abrir la app, el paso queda "Fallido" y los valores vuelven atrás.
   - Con un reinicio normal (Inicio → Reiniciar) no hay cuelgue: Afterburner vuelve a fábrica y la app dice que el paso en prueba se quitó solo (queda "Interrumpido", sin escribir nada).
4. Portátil: desenchufa el cargador durante la prueba y comprueba que el paso queda "Interrumpido".
5. Con «aplicar al iniciar» activado en Afterburner, "Subir un paso" queda bloqueado y el aviso se ve junto al botón.
6. Comprobaciones pendientes en el PC real (spec de overclock, §6):
   - Con Afterburner instalado: que la versión actual publica la memoria compartida MACM 2.0, que la orden "aplicar" cambia los valores y que la ventana de Afterburner los muestra.
   - Qué reporta Afterburner para la gráfica integrada AMD del Athlon.
   - Que «aplicar al iniciar» está desactivado por defecto en Afterburner, y que tras reiniciar la gráfica vuelve a fábrica.
   - Que los eventos `Display` 4101 y `Kernel-Power` 41 se leen sin problema.
   - Dónde guarda Afterburner «aplicar al iniciar Windows» y que OpTicX lo lee bien.
   - Velocidad nominal frente a configurada que da `Win32_PhysicalMemory` en el Athlon.
   - Tiempo del análisis en el Athlon.

## 17. Funciones de Atlas (plan 7)

Las nuevas funciones de perfil (FTH, nombres 8.3, mantenimiento sin despertar, Delivery Optimization, Recall/Click to Do, Sleep Study, tareas de telemetría, almacenamiento reservado y los 5 valores extra de la tarjeta de red) se prueban como el resto del catálogo: aplicar, ver "Aplicado", revertir desde la app. Las tres funciones solo-app aparecen con el filtro de perfil en "todos".

1. **Desactivar dispositivos sin uso / temporizadores** (riesgo alto, solo-app): aplica cada una, comprueba en el Administrador de dispositivos que solo se desactivaron los dispositivos esperados (y ninguno que uses), y que al revertir se vuelven a activar exactamente esos. En portátil, confirma que avisa antes (laptop-warn).
2. **Desactivar Defender por completo** (`defender-remove`, riesgo alto, solo-app):
   - Con la Protección contra alteraciones ENCENDIDA: la función se omite (NotCompatible), nada cambia.
   - Apágala a mano, aplica: verifica que `sc query WinDefend` (y MDCoreSvc, WdNisSvc, WdNisDrv, WdFilter, WdBoot, Sense) quedan en `DISABLED`. **Aquí se prueba el TrustedInstallerRunner**: que arranca, duplica el token como primario y `sc.exe config` no da "Acceso denegado" (error 1349/1314 = el token está mal). Reinicia.
   - Revierte desde la app: los siete servicios vuelven a su arranque de fábrica (WinDefend y MDCoreSvc auto, WdFilter/WdBoot boot, los demás manual). Confirma los valores de fábrica reales en un PC limpio.
3. **Almacenamiento reservado**: `dism /Online /Get-ReservedStorageState` antes y después; que acepta el código 3010 (pedir reinicio) sin marcarlo como fallo.
4. Comprobaciones pendientes en el PC real: que el canal de eventos SleepStudy existe en esa build (si falta, `sleep-study-off` queda NotCompatible); que las tareas de telemetría opcionales ausentes no anulan la función; que los 5 valores de la tarjeta de red existen en ese adaptador; que `AllowRecallEnablement`/`WakeUp` se escriben en 24H2+.

## 18. Playbook final (plan 8)

Pruebas en el PC real de lo que añade el playbook: arreglo del menú de arranque, notas del escritorio y cambio de perfil.

1. **Menú de arranque y recuperación**: aplica a mano `bcdedit /set {current} bootmenupolicy legacy` y `reagentc /disable`, instala la playbook y comprueba que el menú vuelve a `standard`, que WinRE queda activo (`reagentc /info`) y que en Inicio avanzado aparece "Usar un dispositivo".
2. **Instalar sobre otro playbook**: instala sobre un PC con Atlas (máquina virtual) y anota si AME Wizard lo permite.
3. **Notas tras el reinicio**: tras reiniciar, las notas (`Notas de OpTicX.txt` en el escritorio) se abren solas una vez y coinciden con lo que muestra el Catálogo.
   - Al iniciar sesión por segunda vez no se vuelven a abrir.
4. **Cambio de perfil**: cambia de Hardcore a Seguro y de Seguro a Torneo desde la app y comprueba en el Catálogo que el estado coincide. La pantalla de cambio lista lo que no se puede revertir y reescribe las notas.
5. **El arreglo de arranque no se revierte**: tras `--revert-all` o desinstalar, `bootmenupolicy` sigue en `standard` y WinRE sigue activo (`reagentc /info`).
6. **Recuperación visible (0.6.4)**: pon a mano `SettingsPageVisibility` = `hide:recovery` en `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer` y aplica un perfil desde la app. Comprueba que en Windows Update › Opciones avanzadas › Recuperación se abre la página y que funciona «Restablecer este PC» (llega a la primera pantalla y cancelas).
7. **Actualización importante**: actualiza desde la app una 0.6.3 que tenga perfil puesto. Comprueba:
   - que vuelve a aplicar el perfil;
   - que avisa y reinicia el equipo una sola vez;
   - que al abrirla después no repite nada;
   - que en Actividad aparece «Cambio de perfil».


## 19. Rediseño de la interfaz (plan 9)

Comprobaciones en el PC real (Athlon Silver, 4 GB) con la interfaz nueva. Las capturas de `docs/redesign-screens/` usan datos de prueba; aquí se mira lo que son lecturas de verdad.

1. **Lecturas en vivo**: con Inicio abierto, CPU, RAM y GPU muestran valores reales (o «—» si no se pueden leer) y el uso de CPU de OpTicX en el Administrador de tareas se mantiene bajo en el Athlon.
2. **El muestreo se detiene**: al cambiar de pantalla, el uso de CPU de OpTicX baja a casi cero (comprobar en el Administrador de tareas con Inicio, Overclock y Ratón).
3. **Tamaños y escala**: la ventana a 1366x768 y con escala de pantalla al 125 % y al 150 % no recorta texto, no tapa botones ni muestra barras horizontales; a menos de 1200 px la barra lateral queda solo con iconos.
4. **Confirmaciones**: siguen apareciendo todas (riesgo alto, Defender, UAC/Windows Update, restaurar todo, borrar drivers, cambio de perfil).
5. **Revertir todo desde Ajustes**: pide confirmación, revierte lo aplicado y Catálogo e Inicio quedan al día.
6. **Actividad reciente**: tras instalar la playbook, Inicio muestra la instalación en «Actividad reciente».

## 20. Actualizaciones y acceso directo (plan 12)

1. **Acceso directo**: tras instalar la playbook aparece «OpTicX» en el escritorio y abre la app; al desinstalar desaparece.
2. **Sin internet**: con el cable o el wifi quitados, la app abre normal y no muestra ningún aviso; el botón «Buscar actualizaciones» dice que no se pudo comprobar.
3. **Ya al día**: con la 0.2.0 instalada y el Release v0.2.0 publicado, el botón dice «Ya tienes la última versión».
4. **Actualizar**: con una versión de prueba más nueva publicada, aparece la campana con 1 y la franja en Inicio; «Instalar ahora» cierra la app, la vuelve a abrir en la versión nueva y muestra «Actualizar el equipo» (la revisión del perfil instalado).
5. **Firma inválida**: un Release con `update.json.sig2` cambiado (`update.json.sig` en la 0.9.9 y anteriores) muestra «La actualización no está firmada por OpTicX; no se instaló nada.» y la app sigue en su versión.
6. **Copia de las claves**: las dos claves privadas de `%USERPROFILE%\.opticx` están copiadas en un USB.

## 21. Marca, fondo de pantalla y bienvenida (planes 10 y 11)

1. **Icono y carga**: el ejecutable, la ventana, la barra de tareas y el acceso directo del escritorio muestran el isotipo «Cristal X»; al abrir la app aparece la pantalla de carga con el logo.
2. **Fondo con la playbook**: con la casilla «Poner el fondo de OpTicX» marcada, al terminar la instalación el fondo es el de OpTicX (relleno, sin bandas ni bordes negros) y existe `%LocalAppData%\OpTicXoptimizer\wallpaper-backup\previous.txt`. Las notas del escritorio tienen la sección «Fondo de pantalla».
3. **Casilla desmarcada**: el fondo no cambia y las notas lo dicen.
4. **Restaurar**: Ajustes → Personalización de Windows → «Restaurar mi fondo anterior» devuelve el fondo de antes; el botón queda desactivado después.
5. **Conservar mi fondo**: con la casilla marcada, «Aplicar fondo de OpTicX» queda desactivado y una nueva instalación de la playbook no cambia el fondo.
6. **Reinicio**: tras reiniciar el fondo sigue siendo el mismo.
7. **Revertir todo / desinstalar**: devuelven también el fondo anterior.
8. **Bienvenida**: la primera vez que se abre la app tras la playbook aparece «¡Bienvenido a OpTicX!» con el perfil y los números reales; si hubo errores o falló el arranque, no dice que todo fue bien. La segunda vez ya no aparece.
9. **Fluidez**: en el Athlon, la bienvenida y Ajustes abren sin tirones.

## 22. Versión 0.7.0

Primero en el PC de prueba de 4 GB; después en el principal. Haz antes una copia de tus archivos.

1. **Actualizar desde 0.6.4 con un perfil puesto**: el aviso dice, antes de instalar, que el PC se reiniciará. Tras el reinicio sale «Novedades» una sola vez.
2. **Análisis**: «Prueba corta» sube el uso de procesador y gráfica al 100 %, muestra temperaturas reales y se puede parar. Si la temperatura llega al límite, para sola. «Mientras juego» mide sin cargar el PC.
3. **Energía**: OpTicXit usa los valores calculados solo con el PC enchufado; con batería no cambia nada. «Revertir» devuelve el plan anterior.
4. **Servicios**: los protegidos no tienen lista. Cambia «Fax» a Desactivado, comprueba `services.msc` y pulsa «Volver al original». Después aplica «Básico»: el aviso dice qué pierdes, la tarjeta pasa a Activo y «Volver al original» deja los servicios como estaban. Con impresora o Bluetooth, «Avanzado» los deja encendidos.
5. **Programas**: instala uno pequeño (7-Zip). Aparece como instalado. Repite sin Internet: avisa y no se queda parado.
6. **Limpieza**: los tamaños se parecen a los de Windows. Borra solo temporales y comprueba que Descargas sigue igual.
7. **Arreglos**: «Comprobar el disco» y «Bluetooth» primero. «Wi-Fi y red» al final: tras reiniciar hay conexión y las redes guardadas siguen.
8. **Diagnóstico**: los errores coinciden con el Visor de eventos. El archivo exportado no tiene tu usuario, IP ni números de serie.
9. **Registro**: deshaz un cambio y mira que el Catálogo lo muestra quitado.
10. **Menú**: las secciones se pliegan, «Nuevo» desaparece al abrir cada página y no vuelve tras reiniciar la app.
11. **USB**: con cualquier perfil puesto, el PC sigue arrancando desde un USB de instalación.

## 23. Versión 0.8.0

1. **Actualizar desde 0.7.4**: no reinicia el PC. «Novedades» sale una sola vez y el perfil sigue puesto.
2. **Gráfica**: detecta bien cada tarjeta (integrada o dedicada). Activa «NVIDIA: latencia baja», mira en el Panel de control de NVIDIA que cambia el ajuste global, y desactívala: vuelve el valor que tenías.
3. **AMD** (PC del Athlon): la página muestra el grupo de AMD y ninguno de NVIDIA; los dos ajustes se activan y se deshacen sin error, o salen como no compatibles.
4. **Discord**: con Discord abierto pide cerrarlo. Cerrado, se activa; al abrir Discord la aceleración está apagada. Deshacer la devuelve.
5. **Buscar en Energía**: termina en unos 3 minutos o se para a 100 °C, y en ese caso los valores quedan como estaban.
6. **Buscar en Overclock**: con «aplicar al iniciar Windows» activado en Afterburner no empieza. Sin él, sube pasos o dice que no hay margen. Cancelar a mitad devuelve los valores de antes.
7. **Medidor de FPS**: tres medidas antes y tres después de un cambio dan un resultado.
8. **Modo Directo**: empieza, abre OBS, graba un minuto y ciérralo: todo vuelve a como estaba.
9. **Grabar y emitir**: un ajuste de OBS se aplica con OBS cerrado y OBS abre bien después.
10. **Interrupciones**: cambia un dispositivo de núcleo, reinicia, comprueba que funciona y deshaz.
11. **Catálogo**: entre los interruptores no sale ninguna ficha de solo lectura; están todas en la página **Tarjetas informativas**.
12. **Intel APO** (solo con procesador Intel compatible): cada paso dice si está instalado; «Reiniciar en la BIOS» pregunta antes; con la app de Intel instalada, «Abrir la app» la abre.
13. **Perfiles NVIDIA** (solo con gráfica NVIDIA): sale elegida la gráfica del PC. «Descargar y aplicar» pregunta, guarda el .nip en Documentos\OpTicX NVIDIA y NVIDIA Profile Inspector muestra esos valores en el perfil global. Cambiar de modo y «Quitar el perfil» deja los valores que había al principio.
14. **Revertir todo**: devuelve también los ajustes de NVIDIA, su perfil y Discord.

## 24. Versión 0.9.0: Hz USB

Antes: punto de restauración, y otro ratón o teclado a mano por si el que pruebas deja de responder. Empieza por un mando o un ratón viejo, nunca por el único teclado.

1. **Lista**: salen el mando, el ratón y el teclado USB conectados, con sus Hz de fábrica correctos.
2. **Driver**: «Descargar el driver» dice cuántas versiones valen (deberían ser 4). Sin conexión lo explica. «Elegir hidusbf.zip» rechaza cualquier otro ZIP.
3. **1000 Hz**: cambia un dispositivo, pulsa «Conservar» y mide el ratón en su página: los Hz suben.
4. **Sin conservar**: repite y no toques nada. A los 20 segundos vuelve como estaba y el dispositivo sigue funcionando.
5. **Reiniciar el PC** con el cambio puesto: el dispositivo funciona desde la pantalla de inicio.
6. **Dos dispositivos** con Hz distintos: cambiar uno no estropea el otro.
7. **4000 y 8000 Hz** (Integridad de memoria desactivada, dispositivo de velocidad normal en un puerto USB 3): funciona, sobrevive a un reinicio y el ratón lo mide.
8. **Protección**: con 8000 Hz puesto, desactivar en el Catálogo la opción de Integridad de memoria (la devolvería) se niega y explica por qué.
9. **Desenchufado**: desconecta el dispositivo cambiado, pulsa «Deshacer todos» y enchúfalo: funciona con sus Hz de fábrica.
10. **Revertir todo**: quita el filtro y el driver (`sc query hidusbf` dice que no existe).

## 25. Ajustes: inicio, ventana y aceleración (0.9.1)

1. **Al cerrar, seguir junto al reloj**: la X oculta la ventana y sale el icono con un aviso la primera vez. Clic en el icono la devuelve; «Salir» la cierra del todo.
2. **Abrir dos veces**: con OpTicX oculto o detrás de otra ventana, el acceso directo muestra la ventana que ya había y no abre otra.
3. **Cerrar sesión y apagar** con la app oculta: Windows no se queda esperando.
4. **Abrir al iniciar sesión** (solo instalada): tras reiniciar sale junto al reloj sin pedir permiso, también con batería. Al desactivarlo, la tarea «OpTicXoptimizer startup» desaparece del Programador de tareas.
5. **Recordar tamaño y posición**: mueve, cierra y abre. Con el segundo monitor desconectado, la ventana sale en la pantalla que queda.
6. **Aceleración desactivada**: la app se ve igual y, en el Administrador de tareas, deja de usar la gráfica.
7. **Actualizar y desinstalar** con la app oculta: las dos cosas terminan bien.

## 26. Perfil tras actualizar (0.9.2)

1. **Perfiles:** el perfil en uso dice «Ya aplicado», sin botón para activarlo. «Personalizar» sigue abriendo su revisión.
2. Actualiza a una versión que **no cambia** tu perfil: la app se abre en Inicio, con el aviso de la versión nueva.
3. Actualiza a una que **sí lo cambia**: se abre la revisión con lo que falta aplicar. La primera actualización a la 0.9.2 nunca la abre.

## 27. Arranque (0.9.3)

1. **En reposo**: tras la animación la ventana sale y responde al momento, sin «No responde».
2. **Con un juego abierto** (pantalla completa y ventana sin bordes): la app abre, se puede usar y el juego sigue.
3. **Fallo de la gráfica** con la app abierta (Win+Ctrl+Mayús+B reinicia el driver): la app sigue o se vuelve a abrir sola, sin avisos en cadena. `log.txt` dice `error | unhandled` o `error | crash` si algo falló.

## 28. Programas instalados (0.9.4)

1. **Programas → Instalados**: sale la lista en unos segundos; Visual C++, .NET, Edge y los drivers aparecen bloqueados con su motivo.
2. Desinstala un programa pequeño (por ejemplo 7-Zip): se abre su desinstalador; al terminar sale «Restos de …» con casillas. Desmarca uno, pulsa «Borrar restos»: lo marcado va a la Papelera y la copia del registro queda en `C:\ProgramData\OpTicXoptimizer\uninstall`.
3. Cancela el desinstalador de otro: el programa dice que Windows aún lo tiene y ofrece «Buscar restos» y «Borrado forzado» (este pide confirmación con sus pros y contras).
4. Una app de la Store: se quita sin ventana y luego busca su carpeta en `Packages`.

## 29. Discos (0.9.5)

1. **Discos** muestra cada disco con su tipo correcto (en el Optiplex: HDD con Windows y el USB aparte), su salud y, como administrador, desgaste o temperatura si el disco los da.
2. «Probar velocidad» en cada disco: salen MB/s de lectura, escritura y 4K aleatoria; no queda ningún `opticx-speed-*.tmp` en la carpeta temporal ni en la raíz del disco.
3. «Optimizar» en un HDD desfragmenta (tarda) y en un SSD hace TRIM (segundos).
4. Con Windows en un HDD: el catálogo marca «Desactivar SysMain» como no compatible y aplicar Extremo deja SysMain en automático.
5. Con un NVMe: «Quitar el reposo de los SSD NVMe» aplica y se deshace sin cuelgues.

## 30. Aspecto, idiomas, latencia y perfiles de gráfica (0.9.6)

1. **Ajustes → Aspecto**: cambia a Claro, pulsa «Reiniciar»: toda la app sale clara y legible (botones morados con texto blanco). Vuelve a Oscuro. Con el arcoíris activado, la marca del menú cambia de color despacio y se para al cambiar de ventana.
2. **Inicio**: con una carga en el PC, el uso de CPU y GPU se parece al del Administrador de tareas; con MSI Afterburner abierto la temperatura de la CPU sale sin «aprox.».
3. **Ajustes → Idioma**: Português, Français y Deutsch cambian toda la interfaz; en un Windows en otro idioma no soportado sale en inglés.
4. **Latencia de drivers**: «Aplicar corrección» pide confirmación, activa 4 ajustes y el botón pasa a «Deshacer», que los quita.
5. **Overclock** con MSI Afterburner abierto y tras «Buscar»: salen 5 perfiles; «Aplicar» cambia los valores en Afterburner. «Guardar en Afterburner» deja las ranuras 1 a 5 con esos valores al reabrir Afterburner, y una copia `.opticx-backup` junto al archivo del perfil.
6. **Perfiles**: Seguro muestra 28 funciones, Competitivo 72, Extremo 88 y Torneo 98.

## 31. Reinicio por funciones nuevas, BIOS y menú (0.9.7)

1. **Actualización que añade funciones a tu perfil** (de 0.9.7 a la siguiente que lo haga): al abrir la app sale el aviso «Tu perfil … tiene N ajustes nuevos» y Windows se reinicia a los 10 segundos. Al volver, abrir la app no reinicia otra vez.
2. **Energía** en un portátil con Modern Standby: elegir el plan de OpTicX ya no muestra «Unable to create a new power scheme… already exists».
3. **BIOS**: arriba salen los «Revisar», luego «Se puede hacer» y al final «No aplica a tu PC». En un portátil AMD, XMP, ventiladores, Speed Shift y vPro salen como «No aplica».
4. **Menú lateral**: todos los grupos abiertos en dos columnas, sin nombres cortados; plegado, una columna de iconos.

## 32. Perfiles sin apagar Defender, medidor de FPS y accesibilidad (0.9.8)
1. **Perfiles:** Torneo y Hardcore ya no tienen «Desactivar la protección en tiempo real», «UAC completo» ni «Windows Update desactivado». En Extremo, el aislamiento del núcleo sale desmarcado.
2. **Opciones retiradas:** en el Catálogo, «Desactivar la protección en tiempo real» y «Quitar Defender» solo aparecen si están aplicadas, y solo se pueden deshacer.
3. **Inicio:** con el Modo de juego apagado, «Por revisar» lo dice. La tarjeta «Primeros pasos» sale una vez y «Entendido» la cierra para siempre.
4. **Medidor de FPS:** tras medir, cada pasada muestra 0,1 % bajo, tiempo medio, p95 y p99, y hay una fila frente a los Hz de la pantalla. Las medidas de 0.9.7 se siguen leyendo.
5. **Ajustes:** apagar «Animaciones» quita las transiciones; apagar «Avisos emergentes» quita los avisos salvo los errores.
6. **Narrador** (Win+Ctrl+Enter): en Inicio lee el valor de los anillos; en el Catálogo, el riesgo y el estado; los avisos se leen al salir.
7. **Diagnóstico:** con Discord o Steam abiertos aparece «Superposiciones abiertas» con dónde apagar cada una.

## 33. BIOS real, registro revisado y actualización limpia (0.9.9)
1. **BIOS en un HP, Lenovo o Dell:** la tarjeta de la placa dice cuántos ajustes publica el fabricante. Las filas que están en la lista muestran «En tu BIOS se llama…»; las que no, «No está en tu BIOS». La virtualización y el arranque seguro nunca salen como «No está».
2. **BIOS en un portátil de otra marca:** solo arranque, arranque seguro, virtualización y versión salen como disponibles; el resto, «Tu portátil suele ocultarlo». El modo de arranque no sale «—».
3. **Botón «Hacer lo parecido desde Windows»:** en Estados C o ASPM abre el Catálogo con el ajuste buscado.
4. **Catálogo:** las cinco opciones retiradas solo aparecen si están aplicadas y solo se deshacen. «Cerrar rápido las apps colgadas al apagar» pide confirmación (riesgo alto). La página Red no muestra Nagle ni fichas informativas.
5. **Actualizar desde 0.9.8:** la ventana de novedades sale una vez con lo de 0.9.9. A los pocos segundos, `C:\ProgramData\OpTicXoptimizer\updates` queda vacía y no hay `OpTicXoptimizer.old` junto a la carpeta de instalación.

## 34. Llaves nuevas, diseño y opciones desmarcadas (0.9.10)
1. **Actualizar desde 0.9.9 con el perfil Competitivo:** la app se actualiza sola, no reinicia el PC y «NVIDIA: calidad de imagen mínima» sigue sin aplicar.
2. **Actualizar desde una versión más antigua** (por ejemplo 0.9.5): va directa a la 0.9.10.
3. **Temas:** cambiar entre claro, oscuro y neón no reinicia la app ni deja textos ilegibles.
4. **Ventana:** al cerrar y abrir, conserva el tamaño.
5. **Novedades:** la ventana sale una vez con lo de la 0.9.10.

## 35. Perfiles confirmados, compactar y opciones nuevas (0.9.12)
1. **Actualizar desde 0.9.10 con un perfil puesto:** no reinicia el PC ni aplica nada nuevo. La ventana de novedades sale una vez.
2. **Aplicar un perfil:** el resultado muestra cuántos ajustes quedan activos y cuáles faltan. El PC se reinicia a los 30 segundos, y Cancelar lo detiene.
3. **Tras ese reinicio:** la app se abre una vez en Perfiles con la confirmación. Al reiniciar otra vez ya no sale.
4. **Servicios:** con el Avanzado aplicado, el Básico dice «Incluido en Avanzado».
5. **Limpieza, Compactar Windows:** el espacio libre sube y pasa a «Compactado». Descompactar lo devuelve.
6. **Windows Update sin tocar la Tienda:** tras reiniciar, buscar actualizaciones no encuentra nada, y se instalan un juego de la Tienda y otro de Game Pass.
7. **Edge:** los ajustes salen en `edge://policy`. Con EdgeUpdate frenado, Acerca de Microsoft Edge todavía actualiza.

## 36. Copilot y Tienda (0.9.13)
1. **Debloat, «Eliminar Copilot»:** pregunta con la lista, y al terminar no están Copilot ni Microsoft 365 Copilot en Inicio. Tras reiniciar, el Bloc de notas y Paint no muestran funciones de IA y `edge://policy` enseña las directivas.
2. **«Recuperarlo»:** vuelven las dos apps si queda una copia en el PC; si no, dice cuál no pudo.
3. **Tienda sin actualizaciones automáticas:** en los ajustes de la Tienda, «Actualizaciones de la aplicación» sale apagado y bloqueado. Instalar y actualizar a mano funciona.

## 37. AMD, tarjetas y apertura (0.9.14)
1. **Perfiles Radeon** (PC con gráfica AMD y AMD Software): sale el nombre de la gráfica dedicada. Aplica cada modo y compara con AMD Software, Gráficos: los ajustes coinciden.
2. **Uno a uno:** cambia cada ajuste y míralo en AMD Software. Al encender Chill, Anti-Lag se apaga y la lista lo muestra.
3. **«Quitar los cambios» y «Revertir todo»:** vuelve lo que había antes. Con el driver de Windows, sin AMD Software, la página lo explica y no falla.
4. **AMD Ryzen:** el driver del chipset, Game Bar y el plan de energía coinciden con lo que hay en el PC.
5. **Ryzen X3D de dos bloques** (7900X3D, 7950X3D, 9900X3D, 9950X3D): añade un juego con «Más caché», ábrelo y mira en el Administrador de tareas qué núcleos trabajan. Pruébalo también con «Más velocidad». «Quitar» lo deja como estaba.
6. **«Más información»:** se abre con suavidad en los tres temas, y con las animaciones de Windows apagadas aparece de golpe.
7. **Apertura:** la barra se mueve sin tirones, se desvanece y después aparece la ventana.

## 38. Programas y planes de energía (0.9.14)
1. **Programas, Instalar:** arriba salen las herramientas de tu gráfica y procesador. Instala NVIDIA Profile Inspector: al terminar, el driver queda con las mejoras puestas. Los enlaces de AMD e Intel abren la web oficial.
2. **Microsoft Edge y Battle.net:** se instalan desde Navegadores y Juegos.
3. **Programas, Desinstalar** (en un PC de pruebas): «Eliminar a la fuerza» enseña la lista antes de borrar. Al terminar no quedan carpetas, entradas de inicio, tareas, servicios ni reglas del cortafuegos del programa. Si un archivo está en uso, dice que se borra al reiniciar.
4. **OpTicX Equilibrio** (portátil y sobremesa): `powercfg /getactivescheme` lo muestra. Con batería el procesador baja al descansar y sube al abrir un juego.
5. **OpTicX Ultra Max Performance:** vigila la temperatura en Monitor durante 10 minutos con un juego. Compara los FPS con OpTicXit Power plan antes de recomendarlo.
6. **«Restaurar todo»:** vuelve el plan que había antes.
7. **Modo de prueba:** en una máquina virtual con `testsigning` activado, Inicio lo avisa en «Por revisar».
8. **Memoria en segundo plano:** con OpTicX abierto, pasa a otro programa y espera 15 segundos. En el Administrador de tareas su memoria baja mucho. Al volver, la ventana responde al momento y se ve igual.
