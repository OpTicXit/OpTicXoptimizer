# Revisión del catálogo

Generado con `dotnet run --project tools/OpTicX.Build -c Release -- --review`. No lo edites a mano: cambia el catálogo y vuelve a generarlo.

Cada perfil incluye todo lo del anterior, así que cada función aparece solo en el primer perfil que la trae. Opciones: `opt-in` = desmarcada por defecto; `desktop-only` = no disponible en portátiles; `laptop-warn` = aviso en portátiles; `tamper-off` = necesita la Protección contra alteraciones apagada.

## Seguro

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `ads` | `ads-suggestions-off` | low | — | Quitar los anuncios y las sugerencias de Windows | Desactiva las sugerencias, las apps que Windows instala sin preguntar, las experiencias del consumidor y el ID de publicidad. | Pierdes las sugerencias de Inicio y de Configuración y los fondos de Windows Spotlight en la pantalla de bloqueo. |
| `background-apps` | `background-apps-off` | low | — | Impedir que las apps se ejecuten en segundo plano | Las apps de la Tienda dejan de ejecutarse escondidas cuando no las usas. | Algunas apps, como Correo o Teams de la Tienda, no te avisarán mientras estén cerradas. |
| `fso` | `fso-off` | low | — | Desactivar las optimizaciones de pantalla completa | Los juegos usan la pantalla completa exclusiva de verdad, lo que puede reducir la latencia en algunos juegos. | Alt+Tab puede tardar un poco más y las notificaciones no aparecen encima del juego. |
| `gaming-capture` | `gamedvr-off` | low | — | Desactivar la grabación en segundo plano (Game DVR) | Desactiva la grabación continua de la Barra de juegos mientras juegas. | No podrás grabar clips con Win+Alt+G ni Win+Alt+R. La Barra de juegos sigue abriendo. |
| `hags` | `hags-on` | low | — | Activar la programación de GPU acelerada por hardware | La tarjeta gráfica gestiona su propia memoria de vídeo. Solo funciona si la GPU y el driver lo admiten, y necesita reiniciar. | Con algunos drivers antiguos puede dar tirones; si pasa, puedes revertirlo. |
| `mmcss-games` | `mmcss-games` | low | — | Más prioridad para los juegos (MMCSS) | Da más prioridad de CPU y de disco a los juegos en el programador multimedia de Windows. | No pierdes nada visible. |
| `mpo` | `mpo-off` | low | `laptop-warn` | Desactivar MPO (superposiciones de varios planos) | Desactiva MPO, que en algunas tarjetas gráficas causa parpadeos y tirones. | En portátiles, algo más de consumo al reproducir vídeo. |
| `network` | `network-throttling-off` | low | — | Quitar el límite de red de Windows | Quita el límite que Windows pone al tráfico de red solo mientras se reproduce audio o vídeo; puede ayudar a reducir el retardo en juegos en línea, aunque el efecto suele ser pequeño. | Puede aumentar un poco el uso de CPU mientras reproduces multimedia. |
| `power-plan` | `opticx-power-plan` | low | `laptop-warn` | Plan de energía de alto rendimiento de OpTicX | Activa el plan «OpTicX Alto rendimiento», una copia del plan Alto rendimiento de Windows: el procesador se mantiene a toda velocidad y con sus núcleos despiertos. | Más consumo y temperatura; en portátiles, menos batería. |
| `system-responsiveness` | `system-responsiveness` | low | — | Menos CPU reservada para tareas de fondo | Baja del 20 % al 10 % la parte de la CPU que Windows reserva para tareas en segundo plano. | El audio o el streaming de fondo puede ir algo peor mientras juegas. |
| `telemetry-basic` | `telemetry-basic` | low | — | Telemetría al mínimo | Reduce los datos de diagnóstico que Windows envía a Microsoft al nivel obligatorio (el mínimo en Home y Pro). | No pierdes ninguna función. |

## Competitivo

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `apps-preinstalled` | `appx-clipchamp` | low | — | Quitar Clipchamp | Desinstala la app Clipchamp para tu usuario; no se usa para jugar. | No tendrás Clipchamp. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-family` | low | — | Quitar Microsoft Family | Desinstala la app Microsoft Family para tu usuario; no se usa para jugar. | No tendrás Microsoft Family. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-feedback` | low | — | Quitar Centro de opiniones | Desinstala la app Centro de opiniones para tu usuario; no se usa para jugar. | No tendrás Centro de opiniones. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-maps` | low | — | Quitar Mapas | Desinstala la app Mapas para tu usuario; no se usa para jugar. | No tendrás Mapas. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-news` | low | — | Quitar Microsoft Noticias | Desinstala la app Microsoft Noticias para tu usuario; no se usa para jugar. | No tendrás Microsoft Noticias. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-solitaire` | low | — | Quitar Microsoft Solitaire Collection | Desinstala la app Microsoft Solitaire Collection para tu usuario; no se usa para jugar. | No tendrás Microsoft Solitaire Collection. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-teams` | low | — | Quitar Microsoft Teams | Desinstala la app Microsoft Teams para tu usuario; no se usa para jugar. | Quita Teams, también el de trabajo o clase. Puedes reinstalarlo desde la Tienda. |
| `apps-preinstalled` | `appx-tips` | low | — | Quitar Sugerencias | Desinstala la app Sugerencias para tu usuario; no se usa para jugar. | No tendrás Sugerencias. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-todo` | low | — | Quitar Microsoft To Do | Desinstala la app Microsoft To Do para tu usuario; no se usa para jugar. | No tendrás Microsoft To Do. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-weather` | low | — | Quitar El Tiempo | Desinstala la app El Tiempo para tu usuario; no se usa para jugar. | No tendrás El Tiempo. Puedes reinstalarla desde la Tienda. |
| `copilot-cortana` | `copilot-cortana-off` | low | — | Desactivar Copilot, Chat, Cortana y la búsqueda web | Aplica las directivas de Windows que desactivan Copilot, el Chat de Teams en la barra de tareas, Cortana y las sugerencias web en la búsqueda de Inicio. | Pierdes Copilot, el Chat de Teams en la barra de tareas y los resultados de Bing en Inicio. |
| `cpu-boost` | `cpu-boost-epp` | low | `laptop-warn` | Impulso del procesador al máximo | Pone el impulso del procesador en agresivo y le pide que priorice el rendimiento sobre el ahorro de energía. Solo cambia los valores con el PC enchufado. Se aplica dentro del plan «OpTicX Alto rendimiento» del perfil Seguro; si desmarcas ese plan, no tiene efecto. | Más consumo y temperatura. |
| `cpu-power` | `cpu-parking-off` | medium | `laptop-warn` | Mantener despiertos todos los núcleos del procesador | Desactiva el estacionamiento de núcleos: todos los núcleos del procesador quedan siempre despiertos. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicX Alto rendimiento» del perfil Seguro; si desmarcas ese plan, no tiene efecto. | Más consumo y temperatura en reposo. |
| `foreground-priority` | `win32-priority` | low | — | Más CPU para el programa activo | Da más tiempo de CPU a la ventana activa, que normalmente es el juego. | Las descargas y otras tareas de fondo van algo más lentas mientras juegas. |
| `hibernation` | `hibernation-off` | low | `laptop-warn` | Desactivar la hibernación | Desactiva la hibernación, lo que puede liberar los varios GB de disco que ocupa el archivo de hibernación. | No podrás hibernar el PC y se desactiva el inicio rápido. En portátiles, con la batería crítica el PC no podrá hibernar y puedes perder el trabajo sin guardar. Puede hacer falta reiniciar. |
| `mouse-accel` | `mouse-accel-off` | low | — | Quitar la aceleración del ratón | Quita 'Mejorar la precisión del puntero': el puntero se mueve en proporción 1:1 con el ratón. | El ratón se siente distinto y hay que acostumbrarse. |
| `network-power` | `nic-power-off` | low | `laptop-warn` | Quitar el ahorro de energía de la tarjeta de red | Impide que Windows apague la tarjeta de red para ahorrar energía. | Más consumo de energía, y la tarjeta de red ya no podrá despertar el PC por red (Wake-on-LAN). Puede hacer falta reiniciar la tarjeta de red o el PC. |
| `ntfs-last-access` | `ntfs-last-access-off` | low | — | No guardar la fecha de último acceso | El disco deja de escribir la fecha de último acceso cada vez que se lee un archivo. | Algunos programas de copia o limpieza usan esa fecha. |
| `power-hidden` | `power-hidden-visible` | low | — | Mostrar las opciones de energía ocultas | Muestra en Opciones de energía, Configuración avanzada, todos los ajustes que Windows esconde. Solo cambia lo que se ve, no los valores. | No pierdes nada; esa ventana tendrá más opciones. |
| `services-print` | `print-spooler-off` | low | — | Desactivar el servicio de impresión | Detiene el servicio de cola de impresión, que casi nadie usa mientras juega, y libera un poco de memoria. | No podrás imprimir ni usar 'Imprimir a PDF'. Puedes volver a activarlo en cualquier momento desde el menú de OpTicXoptimizer. |
| `services-unused` | `services-unused-off` | low | — | Desactivar servicios que no se usan para jugar | Desactiva los servicios de Fax, Mapas, el modo demo de tienda, los mensajes WAP y el informe de errores de Windows. | No podrás usar el fax ni los mapas sin conexión, y Windows deja de enviar informes de error a Microsoft. Si tu PC lo gestiona tu trabajo o centro de estudios (MDM, Intune), esa gestión puede fallar. |
| `telemetry-full` | `diagtrack-off` | low | — | Desactivar el servicio de telemetría | Desactiva el servicio de telemetría de Windows (DiagTrack) y su registro de arranque. | No pierdes ninguna función; Microsoft deja de recibir diagnósticos de este PC. |
| `timer-resolution` | `global-timer-resolution` | low | — | Resolución del temporizador para todo el sistema | En Windows 11, la resolución fina del temporizador que pide un juego vuelve a aplicarse a todo el sistema, como en versiones antiguas de Windows. | Algo más de consumo de energía. |
| `usb-pcie-power` | `usb-pcie-power-off` | low | `laptop-warn` | Quitar el ahorro de energía de USB y PCIe | Quita la suspensión selectiva USB, la suspensión de los concentradores USB y el ahorro de enlace de USB 3 y de PCIe. Ayuda a evitar cortes del ratón, el teclado o el mando. Solo cambia los valores con el PC enchufado. Se aplica dentro del plan «OpTicX Alto rendimiento» del perfil Seguro; si desmarcas ese plan, no tiene efecto. | Más consumo de energía. |

## Extremo

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `cpu-mitigations` | `cpu-mitigations-off` | high | — | Quitar las mitigaciones de Spectre y Meltdown | Desactiva las protecciones del procesador contra Spectre (variante 2) y Meltdown. La ganancia es notable en Intel antiguos (hasta la 9.ª generación, más o menos) y casi nula en procesadores recientes. Necesita reiniciar. | Un programa malicioso que ya se ejecute en el PC podría leer la memoria de otros programas, por ejemplo contraseñas. Algunos anticheats (como Vanguard o FACEIT) pueden exigir estas protecciones o el aislamiento del núcleo: si juegas a esos, desmárcalo. |
| `defender-exclusions` | `defender-game-exclusions` | medium | — | Excluir las carpetas de juegos del análisis de Defender | Defender sigue activo, pero deja de analizar las carpetas de Steam, Epic Games, EA, Ubisoft, Battle.net y Xbox (XboxGames). Puede reducir los tirones al cargar y al compilar shaders. Solo cubre las carpetas de instalación por defecto en el disco C. En Battle.net solo excluye la carpeta del lanzador: sus juegos se instalan en carpetas propias, que siguen analizándose. | Un malware escondido en esas carpetas no se detectaría al leerlo ni al ejecutarlo. |
| `fast-shutdown` | `fast-shutdown` | medium | — | Cerrar rápido las apps colgadas al apagar | Al apagar o cerrar sesión, Windows no se queda esperando a las apps que no responden: las cierra él solo a los 2 segundos. | Al apagar, las apps con trabajo sin guardar se cierran sin preguntar y pierdes ese trabajo. |
| `search-index` | `wsearch-off` | medium | — | Desactivar la indexación de búsqueda | Desactiva el servicio Windows Search: el disco deja de indexar archivos en segundo plano. | La búsqueda en Inicio y en el Explorador es más lenta e incompleta, y también la de Outlook. |
| `sysmain` | `sysmain-off` | medium | — | Desactivar SysMain (Superfetch) | Desactiva el servicio SysMain: Windows deja de precargar en memoria las apps que más usas. | En discos duros (HDD) y con poca RAM, las apps tardan más en abrir. En un SSD casi no se nota. |
| `vbs-hvci` | `vbs-hvci-off` | high | — | Desactivar el aislamiento del núcleo (VBS) y la integridad de memoria (HVCI) | Apaga la seguridad basada en virtualización que protege el núcleo de Windows, y con ella la integridad de memoria. Microsoft reconoce que puede restar rendimiento en juegos. Necesita reiniciar. | Pierdes la protección frente a drivers maliciosos o vulnerables, y Seguridad de Windows mostrará un aviso. Algunos anticheats (como Vanguard o FACEIT) pueden exigir VBS/HVCI y no dejarte jugar sin ellos: si juegas a esos, desmárcalo. |

## Torneo

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `cpu-idle` | `cpu-idle-off` | medium | `opt-in`, `desktop-only` | Desactivar los estados de reposo del procesador | El procesador nunca entra en reposo, así que atiende al instante las interrupciones de un ratón o teclado de alta frecuencia (como 8000 Hz). Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicX Alto rendimiento» del perfil Seguro; si desmarcas ese plan, no tiene efecto. Viene desmarcado y no está disponible en portátiles. | Más temperatura, ruido y consumo todo el tiempo, aunque no estés jugando. El Administrador de tareas puede mostrar el procesador siempre ocupado. |
| `defender` | `defender-realtime-off` | high | `tamper-off` | Desactivar la protección en tiempo real de Microsoft Defender | Con directivas, apaga la protección en tiempo real de Defender, la supervisión de comportamiento, el análisis de descargas y adjuntos, la protección en la nube y el envío de muestras a Microsoft. Menos uso de CPU y disco, sobre todo al cargar juegos. Solo se aplica si apagaste a mano la Protección contra alteraciones; si sigue encendida, se omite. Necesita reiniciar. | No hay antivirus en tiempo real: una descarga maliciosa se ejecuta sin freno. Ten otro antivirus o no uses este PC para banca ni descargas. Se omite si la Protección contra alteraciones sigue encendida, y Windows puede reactivar Defender tras una actualización grande. |
| `hypervisor` | `hypervisor-off` | medium | — | Desactivar el hipervisor de Windows | Impide que el hipervisor de Windows arranque con el sistema. Completa el apagado del aislamiento del núcleo (VBS). Necesita reiniciar. | Dejan de funcionar WSL 2, Docker Desktop, Windows Sandbox, las máquinas virtuales Hyper-V y el modo Hyper-V de emuladores como BlueStacks. Los anticheats que exigen VBS (como Vanguard o FACEIT) pueden no dejarte jugar. |
| `smartscreen` | `smartscreen-off` | high | — | Desactivar SmartScreen | Desactiva SmartScreen al abrir archivos descargados desde el Explorador y en las webs que cargan las apps de la Tienda. No toca Edge, que mantiene sus propios avisos. | Ya no avisa al abrir un programa descargado desconocido, ni de webs de phishing dentro de las apps de la Tienda. Edge sigue avisando de webs de phishing y descargas peligrosas. |
| `uac-silent` | `uac-no-prompt` | high | — | UAC sin avisos | En cuentas de administrador, los programas que piden permisos de administrador los obtienen sin mostrar el aviso de UAC. UAC sigue activo, así que la Tienda y Game Pass funcionan. | Cualquier programa que pida permisos de administrador los obtiene sin aviso, también un malware. |
| `usb-device-power` | `usb-device-power-off` | low | `laptop-warn` | Quitar el ahorro de energía de cada dispositivo USB | En los ratones, teclados y otros dispositivos de entrada USB (HID), quita la suspensión selectiva y el ahorro de energía del dispositivo. En los concentradores USB 3, desmarca «Permitir que el equipo apague este dispositivo para ahorrar energía». Ayuda a que un ratón o teclado de alta frecuencia (como 8000 Hz) no se duerma ni llegue tarde. Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Puede hacer falta reconectar el dispositivo o reiniciar. | Algo más de consumo con el PC en reposo; en portátiles, menos batería. |
| `usb-interrupts` | `xhci-msi-affinity` | high | `opt-in` | Atender el controlador USB en otro procesador | Pone el controlador USB (xHCI) en modo MSI si aún no lo está, y hace que sus interrupciones las atienda el procesador lógico 1 en lugar del 0, que suele ser el más cargado. Puede reducir los tirones con un ratón de alta frecuencia (como 8000 Hz). Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Necesita reiniciar. Viene desmarcado. | Si algo falla, el USB (también el ratón y el teclado) puede dejar de funcionar hasta que reviertas el cambio, por ejemplo con un punto de restauración o en modo seguro. Con Hyper-Threading o SMT, el procesador lógico 1 comparte núcleo con el 0 y la mejora puede ser menor. |
| `wu-manual` | `wu-manual` | high | — | Windows Update solo a mano | Windows deja de descargar e instalar actualizaciones por su cuenta: actualizas desde Configuración cuando quieras. Además, Windows Update deja de instalar drivers, para que no sustituya tu driver de NVIDIA, AMD o Intel. | Los parches de seguridad no llegan solos: acuérdate de actualizar. Los drivers los actualizas tú desde la web del fabricante. En Windows Home estas directivas pueden no respetarse. |

## Hardcore

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `optical-fs` | `cdfs-udfs-off` | medium | `opt-in` | Desactivar la lectura de CD, DVD y UDF | Deja desactivados los sistemas de archivos cdfs (CD) y udfs (DVD, Blu-ray y UDF). En muchos PC ya vienen así de fábrica y no cambia nada. Viene desmarcado. | Rendimiento: ninguno. Puede que dejes de leer discos ópticos, Blu-ray y algunas imágenes .iso. |
| `settings-pages` | `settings-hide-security` | high | `opt-in` | Ocultar Seguridad y Recuperación en Configuración | Oculta las páginas Seguridad de Windows y Recuperación de la app Configuración (directiva SettingsPageVisibility). Lo que hay en ellas no cambia; solo deja de verse. Viene desmarcado. | No ves en Configuración que el PC está desprotegido, ni tienes a mano «Restablecer este PC». No mejora el rendimiento. |
| `uac-off` | `uac-off` | high | — | Desactivar UAC por completo | Desactiva el Control de cuentas de usuario (EnableLUA = 0): en una cuenta de administrador, todos los programas se ejecutan como administrador sin preguntar. Necesita reiniciar. | Las apps de la Tienda (app Xbox, Game Pass, Calculadora, Fotos…) pueden negarse a abrir. Cualquier programa, también un malware, tiene control total del PC. No mejora el rendimiento en juegos. |
| `wu-off` | `wu-off` | high | — | Desactivar Windows Update | Desactiva los servicios Windows Update (wuauserv) y Orquestador de actualizaciones (UsoSvc), y pausa las actualizaciones hasta 2099. Windows deja de buscar, descargar e instalar actualizaciones, también a mano. | No llega ningún parche, ni siquiera a mano, hasta que lo reviertas. La Tienda y Game Pass pueden fallar al instalar o actualizar juegos. El servicio de reparación de Windows Update (WaaSMedicSvc) está protegido y no se toca: si Windows vuelve a activar los servicios, la app lo muestra como «Revertido por Windows». |

## Solo en la app

Interruptores de la app: ningún perfil los aplica y no aparecen en el playbook.

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `bluetooth` | `bluetooth-off` | medium | — | Desactivar el Bluetooth | Desactiva el servicio de compatibilidad con Bluetooth (bthserv): Windows deja de buscar y emparejar dispositivos Bluetooth. Solo es un interruptor de la app; ningún perfil lo aplica. | Los mandos, auriculares, ratones y teclados Bluetooth ya emparejados pueden dejar de funcionar, y no puedes emparejar otros, hasta volver a activarlo desde la app. |
| `wifi` | `wifi-off` | medium | — | Desactivar el Wi-Fi | Desactiva el servicio Configuración automática de WLAN (WlanSvc): Windows deja de buscar y usar redes Wi-Fi. Solo es un interruptor de la app; ningún perfil lo aplica. | Sin Wi-Fi: si el PC solo se conecta por Wi-Fi, te quedas sin internet hasta volver a activarlo desde la app. Tampoco puedes compartir la conexión como zona Wi-Fi. |

## Fuentes

- `ads-suggestions-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy, https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `background-apps-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy
- `fso-off`: https://devblogs.microsoft.com/directx/demystifying-full-screen-optimizations/
- `gamedvr-off`: https://learn.microsoft.com/gaming/game-bar/, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-applicationmanagement
- `hags-on`: https://devblogs.microsoft.com/directx/hardware-accelerated-gpu-scheduling/
- `mmcss-games`: https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service
- `mpo-off`: https://learn.microsoft.com/windows-hardware/drivers/display/multiplane-overlay-support
- `network-throttling-off`: https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service
- `opticx-power-plan`: https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options
- `system-responsiveness`: https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service
- `telemetry-basic`: https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-system
- `appx-clipchamp`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-family`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-feedback`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-maps`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-news`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-solitaire`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-teams`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-tips`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-todo`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-weather`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `copilot-cortana-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsai, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-windowsexplorer
- `cpu-boost-epp`: https://learn.microsoft.com/windows-hardware/customize/power-settings/options-for-perf-state-engine-perfboostmode, https://learn.microsoft.com/windows-hardware/customize/power-settings/options-for-perf-state-engine-perfenergypreference
- `cpu-parking-off`: https://learn.microsoft.com/windows-hardware/customize/power-settings/options-for-core-parking-cpmincores, https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-processor-power-management-options
- `win32-priority`: https://learn.microsoft.com/windows/win32/cimwin32prov/win32-operatingsystem, https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities
- `hibernation-off`: https://learn.microsoft.com/troubleshoot/windows-client/setup-upgrade-and-drivers/disable-and-re-enable-hibernation
- `mouse-accel-off`: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa
- `nic-power-off`: https://learn.microsoft.com/answers/questions/1233821/how-to-turn-off-allow-this-computer-to-turn-off-th
- `ntfs-last-access-off`: https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-behavior
- `power-hidden-visible`: https://learn.microsoft.com/windows/win32/api/powrprof/nf-powrprof-powerwritesettingattributes
- `print-spooler-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `services-unused-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `diagtrack-off`: https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization, https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `global-timer-resolution`: https://learn.microsoft.com/windows/win32/api/timeapi/nf-timeapi-timebeginperiod
- `usb-pcie-power-off`: https://learn.microsoft.com/windows-hardware/drivers/usbcon/usb-selective-suspend, https://learn.microsoft.com/windows-hardware/customize/power-settings/pci-express-settings-link-state-power-management
- `cpu-mitigations-off`: https://support.microsoft.com/help/4073119
- `defender-game-exclusions`: https://learn.microsoft.com/defender-endpoint/microsoft-defender-antivirus-exclusions-configure
- `fast-shutdown`: https://learn.microsoft.com/previous-versions/windows/it-pro/windows-2000-server/cc978624(v=technet.10)
- `wsearch-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `sysmain-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `vbs-hvci-off`: https://learn.microsoft.com/windows/security/hardware-security/enable-virtualization-based-protection-of-code-integrity
- `cpu-idle-off`: https://learn.microsoft.com/previous-versions/mt422913(v=vs.85), https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-processor-power-management-options
- `defender-realtime-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-defender, https://learn.microsoft.com/defender-endpoint/tamper-protection-overview
- `hypervisor-off`: https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set
- `smartscreen-off`: https://learn.microsoft.com/windows/security/operating-system-security/virus-and-threat-protection/microsoft-defender-smartscreen/available-settings
- `uac-no-prompt`: https://learn.microsoft.com/windows/security/application-security/application-control/user-account-control/settings-and-configuration
- `usb-device-power-off`: https://learn.microsoft.com/windows-hardware/drivers/usbcon/usb-selective-suspend, https://learn.microsoft.com/windows-hardware/drivers/wdf/user-control-of-device-idle-and-wake-behavior
- `xhci-msi-affinity`: https://learn.microsoft.com/windows-hardware/drivers/kernel/enabling-message-signaled-interrupts-in-the-registry, https://learn.microsoft.com/windows-hardware/drivers/kernel/interrupt-affinity-and-priority
- `wu-manual`: https://learn.microsoft.com/windows/deployment/update/waas-wu-settings
- `cdfs-udfs-off`: https://learn.microsoft.com/windows-hardware/drivers/install/inf-addservice-directive, https://support.microsoft.com/kb/816071
- `settings-hide-security`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-settings, https://learn.microsoft.com/windows/apps/develop/launch/launch-settings-app
- `uac-off`: https://learn.microsoft.com/windows/security/application-security/application-control/user-account-control/settings-and-configuration
- `wu-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server, https://learn.microsoft.com/windows/deployment/update/waas-wu-settings
- `bluetooth-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `wifi-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
