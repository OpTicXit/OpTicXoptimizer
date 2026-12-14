# Lista de comprobación del playbook (PC real)

Se prueba en el PC real del autor: un equipo de 4 GB con AMD Athlon Silver. Antes de nada, crea un punto de restauración o una imagen. Marca cada punto y anota las diferencias.

## Carga y páginas

- [ ] El playbook (`.apbx` o carpeta) carga en AME Wizard y las páginas se ven.
- [ ] Orden de los hijos de `CheckboxPage`: TopLine, Options, BottomLine. Se muestran en ese orden.
- [ ] Cuántas casillas caben por página sin desplazarse (el generador usa 6).
- [ ] Los textos largos de `RadioOption` (unos 190 caracteres) se ven completos.
- [ ] `!writeStatus` se acepta, también con `option:`.
- [ ] `log` es un valor válido de `handleExitCodes`.
- [ ] `'!0': halt` es un valor válido de `handleExitCodes` (lo usa `--install`).
- [ ] Qué hace AME cuando `--begin` o `--prepare` (sin `handleExitCodes`) salen con un código distinto de 0: ¿sigue o se detiene?
- [ ] El enlace `windowsdefender://threatsettings` abre la página de Seguridad de Windows.

## Casillas de páginas saltadas

- [ ] Elige un perfil y mira el log del motor: para los otros perfiles debe aparecer `skip | group … | profile … not prepared`.
- [ ] Las casillas de páginas saltadas no aplican nada.
- [ ] Marca Hardcore y la casilla `hc-confirm`, vuelve atrás y elige Seguro: el log muestra solo `seguro` preparado y nada de Hardcore aplicado.

## Instalación y desinstalación

- [ ] Se crea el acceso directo "OpTicXoptimizer menu" en el menú Inicio.
- [ ] Aparece la entrada en "Desinstalar programas".
- [ ] Desinstalar ofrece revertir todo: probar Sí, No y Cancelar.
- [ ] Tras desinstalar desaparece `C:\Program Files\OpTicXoptimizer`; `%ProgramData%\OpTicXoptimizer` sigue.
- [ ] Los cambios en `HKCU` llegan al usuario correcto (`currentUserElevated`).
- [ ] Reinstalar conserva las copias de los valores originales.
- [ ] Reinstalar con la app abierta: `--install` sale con 1 y el playbook se detiene.
- [ ] Desinstalar y dejar abierto el mensaje final más de 10 s: al cerrarlo, la carpeta desaparece igualmente.
- [ ] La guarda de arranque (`--boot-guard`) se ejecuta en cada instalación; si falla, la instalación continúa y solo queda en el registro. Nunca se revierte.

## Por verificar en el PC de prueba (plan 4)

Anota el valor o el resultado real de cada punto; si no coincide, abre una tarea para corregir el catálogo.

- [ ] Plan OpTicX: de qué plan sale la copia (Alto rendimiento o, si falta, Equilibrado) y que se llame "OpTicX Alto rendimiento" en Opciones de energía.
- [ ] El control deslizante "Modo de energía" de Configuración sigue funcionando con el plan OpTicX activo, o anota qué hace.
- [ ] Modern Standby: `powercfg /a` y si el plan OpTicX y los ajustes de energía se comportan igual con S0.
- [ ] HID: `SelectiveSuspendEnabled` binario `00` se acepta (el ratón y el teclado siguen funcionando y el valor se queda).
- [ ] Hubs USB: `IdleInWorkingState` a 0 en `Device Parameters\WDF` desmarca la casilla "Permitir que el equipo apague este dispositivo" del Administrador de dispositivos.
- [ ] `AssignmentSetOverride` (`02`, o `04` con Hyper-Threading o SMT) se acepta y el USB sigue funcionando tras reiniciar.
- [ ] La VM necesita al menos 2 vCPU para probar la afinidad del xHCI (con 1 vCPU no hay otro núcleo y la opción sale como no compatible).
- [ ] Directivas de Copilot y Chat en Windows 11 24H2: qué ocultan y si la app de Copilot sigue instalada.
- [ ] MPO: `OverlayTestMode` sigue teniendo efecto en las builds recientes.
- [ ] `HibernateEnabled` frente a `powercfg /h off`: mismo resultado (sin `hiberfil.sys`, sin inicio rápido).
- [ ] HVCI: valor por defecto en una instalación limpia.
- [ ] `sc config UsoSvc` se permite (no devuelve acceso denegado).
- [ ] La pausa de Windows Update hasta 2099 se respeta en Configuración.
- [ ] Protección contra alteraciones: valor de `TamperProtection` tras apagarla y encenderla a mano.
- [ ] Tras aplicar Torneo con la Protección contra alteraciones apagada, `Get-MpComputerStatus` muestra la protección en tiempo real desactivada.
- [ ] Tras quitar una app preinstalada, `Get-AppxPackage -AllUsers -Name <paquete>` sigue listándola (copia en el sistema), así que Revertir puede reinstalarla.
- [ ] Las apps quitadas con `currentUserElevated` son las del usuario que inició sesión, no las del administrador.
- [ ] Valores por defecto de `EnableWebContentEvaluation`, `hypervisorlaunchtype` y del inicio rápido (fast shutdown) en una instalación limpia.

## Buscar los mejores valores (Energía)

- [ ] En un portátil que se calienta y en un sobremesa frío: termina en unos 3 minutos y el resultado se repite al lanzarlo otra vez.
- [ ] Pararlo a medias, desenchufar o llegar a 100 °C deja los valores de antes (mirar `powercfg /qh`).
- [ ] «Volver a lo de antes» y «Restaurar todo» devuelven los valores.
- [ ] Lo que gana se nota, o no, en el Medidor de FPS.

## Medidor de FPS

- [ ] Con un juego DirectX 11 o 12, uno DirectX 9 y uno Vulkan: los FPS medios coinciden con los de RTSS o PresentMon en el mismo minuto.
- [ ] Repetir 3 + 3 medidas sin cambiar nada: el resultado es «Sin efecto».
- [ ] Se oyen los pitidos con el juego a pantalla completa, y volver a OpTicX cancela la medida.
- [ ] Cerrar OpTicX a mitad de una medida y volver a medir funciona.

## Latencia de drivers

- [ ] Medir un minuto con un juego: los drivers más lentos y sus tiempos se parecen a los de LatencyMon en el mismo rato.
- [ ] En Windows 11 24H2 o posterior salen nombres de driver, no «Driver desconocido».
- [ ] Durante la medida OpTicX gasta poco procesador y Windows no pierde datos.
- [ ] «Vaciar memoria en espera» sigue funcionando (comparte código con esta página).

## Grabar y emitir

- [ ] Tras una emisión y una grabación con OBS, los tres porcentajes coinciden con Ver, Estadísticas de OBS.
- [ ] Con el juego sin límite de FPS y la gráfica al 99 %, el resultado señala a la gráfica.
- [ ] «Abrir OBS siempre como administrador» marca la casilla en Propiedades, Compatibilidad de `obs64.exe`, y deshacer la quita.
- [ ] Ajustes de OBS: tras activarlos, OBS abre sin avisos y muestra los valores nuevos en Ajustes; al deshacerlos, los de antes.
- [ ] Ajustes de OBS: con x264, «Codificar con la gráfica» graba bien con NVENC, AMF y QuickSync (tres PC).
- [ ] Modo Directo: activa lo que dice, y al cerrar OBS vuelven el plan de energía y las opciones de antes.
- [ ] Modo Directo: apagar el PC a medias y abrir OpTicX deja todo como antes.
- [ ] Modo Directo: cerrar OpTicX con OBS abierto lo deshace sin cortar la emisión.
- [ ] `audio-ducking-off` deja marcado «No hacer nada» en Sonido, Comunicaciones.

## Rendimiento en el Athlon

- [ ] Tiempo desde abrir la app hasta ver el catálogo con todos los estados (Detect), y lo que tarda "Actualizar". Anota ambos.

## Pendientes de la prueba manual de la app

- [ ] Los puntos abiertos de `docs/app-smoke-test.md`.
