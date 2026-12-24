# Revisión del catálogo

Generado con `dotnet run --project tools/OpTicX.Build -c Release -- --review`. No lo edites a mano: cambia el catálogo y vuelve a generarlo.

Cada perfil incluye todo lo del anterior, así que cada función aparece solo en el primer perfil que la trae. Opciones: `opt-in` = desmarcada por defecto; `desktop-only` = no disponible en portátiles; `laptop-warn` = aviso en portátiles; `tamper-off` = necesita la Protección contra alteraciones apagada; `no-printer`, `no-bluetooth`, `no-work`, `no-remote` = no se ofrece si el PC usa impresora, Bluetooth, cuenta de trabajo o Escritorio remoto.
; `undo-only` = retirada: OpTicX ya no la aplica, solo se puede deshacer
## Seguro

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `ads` | `ads-suggestions-off` | low | — | Quitar los anuncios y las sugerencias de Windows | Desactiva las sugerencias, las apps que Windows instala sin preguntar, las experiencias del consumidor y el ID de publicidad. | Pierdes las sugerencias de Inicio y de Configuración y los fondos de Windows Spotlight en la pantalla de bloqueo. |
| `audio-ducking` | `audio-ducking-off` | low | — | No bajar el sonido durante una llamada | Windows deja de bajar el volumen del juego y de los demás programas cuando detecta una llamada. Es la opción «No hacer nada» de Sonido, Comunicaciones. Puede hacer falta cerrar sesión. | En una llamada, el resto de sonidos ya no bajan para que oigas mejor. |
| `background-apps` | `background-apps-off` | low | — | Impedir que las apps se ejecuten en segundo plano | Las apps de la Tienda dejan de ejecutarse escondidas cuando no las usas. | Algunas apps, como Correo o Teams de la Tienda, no te avisarán mientras estén cerradas. |
| `disks-startup` | `defrag-schedule-on` | low | — | Mantener la optimización semanal de los discos | Vuelve a encender la tarea con la que Windows desfragmenta los discos duros y hace TRIM a los SSD una vez por semana. Windows la trae encendida: solo sirve si un programa o un Windows recortado la apagó. | Mientras trabaja, el disco va algo más lento. Windows la lanza con el PC sin usar. |
| `disks-startup` | `menu-delay-short` | low | — | Menús sin espera | Los submenús se abren a los 50 ms en vez de a los 400. Cierra sesión para que se note. | Un submenú puede abrirse sin querer al pasar el ratón. |
| `disks-startup` | `startup-delay-off` | low | — | Quitar la espera de los programas de inicio | Windows espera unos segundos tras entrar antes de abrir los programas de inicio. Esto quita esa espera. | El escritorio puede ir más lento justo después de entrar, sobre todo con disco duro. |
| `disks-startup` | `trim-on` | low | — | Mantener activado TRIM | Fija el valor que deja a Windows avisar al SSD de los bloques borrados. Windows ya lo trae activado: solo sirve si un programa lo apagó. | Ninguno conocido. Si ya estaba activado, no cambia nada. |
| `fso` | `fso-off` | low | — | Desactivar las optimizaciones de pantalla completa | Los juegos usan la pantalla completa exclusiva de verdad, lo que puede reducir la latencia en algunos juegos. | Alt+Tab puede tardar un poco más y las notificaciones no aparecen encima del juego. |
| `games-display` | `nvidia-highest-refresh` | low | `nvidia` | NVIDIA: usar los Hz más altos | Los juegos a pantalla completa usan la frecuencia más alta de tu pantalla aunque pidan otra. Es el ajuste global del Panel de control de NVIDIA. | Ninguno conocido. Los juegos en ventana usan los Hz de Windows. |
| `games-display` | `nvidia-shader-cache-max` | low | `nvidia` | NVIDIA: caché de sombreadores sin límite | Quita el tope de espacio donde el driver guarda los sombreadores ya preparados. Es el ajuste global del Panel de control de NVIDIA. | Puede ocupar muchos gigas en el disco del sistema. |
| `games-display` | `windowed-games-on` | low | — | Optimizaciones para juegos en ventana | Activa la función de Windows 11 que muestra antes los fotogramas de los juegos DirectX 10 y 11 en ventana o sin bordes. Es el mismo interruptor de Configuración, Pantalla, Gráficos. Se nota al volver a abrir el juego. | Algún juego antiguo puede parpadear o mostrarse mal. Si pasa, desactívalo. |
| `gaming-capture` | `gamedvr-off` | low | — | Desactivar la grabación en segundo plano (Game DVR) | Desactiva la grabación continua de la Barra de juegos mientras juegas. | No podrás grabar clips con Win+Alt+G ni Win+Alt+R. La Barra de juegos sigue abriendo. |
| `hags` | `hags-on` | low | — | Activar la programación de GPU acelerada por hardware | La tarjeta gráfica gestiona su propia memoria de vídeo. Solo funciona si la GPU y el driver lo admiten, y necesita reiniciar. | Con algunos drivers antiguos puede dar tirones; si pasa, puedes revertirlo. |
| `maintenance-wake-off` | `maintenance-wake-off` | low | — | Que el mantenimiento no despierte el PC | El mantenimiento automático de Windows ya no saca el equipo de la suspensión para trabajar de madrugada, así que no se enciende solo ni gasta batería. | El mantenimiento se hace cuando el PC está despierto y en reposo, y puede retrasarse si casi nunca lo dejas encendido sin usar. |
| `microsoft-data` | `activity-history-off` | low | — | No guardar el historial de actividad | Windows deja de guardar y enviar a Microsoft qué aplicaciones y archivos abres. | No podrás seguir en otro PC lo que tenías abierto en este. |
| `microsoft-data` | `edge-telemetry-off` | low | — | Edge: no enviar datos de uso | Edge deja de enviar a Microsoft datos de diagnóstico y de usar tu navegación para personalizar anuncios y noticias. | Edge mostrará «Administrado por tu organización». |
| `microsoft-data` | `experimentation-off` | low | — | Desactivar los experimentos de Microsoft | Pide a Windows que no use este PC para probar configuraciones distintas. Algunas versiones de Windows no hacen caso a este valor. | Puedes recibir más tarde algunas funciones nuevas. |
| `microsoft-data` | `feedback-requests-off` | low | — | Desactivar las encuestas de Windows | Aplica la directiva que impide a Windows pedirte opinión y apaga las dos tareas que preparan esas encuestas. | Windows no te pedirá opinión. Puedes seguir enviándola a mano. |
| `microsoft-data` | `quality-tasks-off` | low | — | Apagar las tareas de calidad y medición | Desactiva las tareas que miden el PC (WinSAT), las que envían el uso de funciones nuevas y el solucionador que se ejecuta solo. Solo toca las que existan en tu versión. | Windows no corregirá solo algunos problemas conocidos. |
| `microsoft-data` | `tailored-experiences-off` | low | — | Sin consejos basados en tus datos | Windows deja de usar los datos de diagnóstico para enseñarte consejos, anuncios y recomendaciones. | Las recomendaciones serán genéricas. |
| `microsoft-data` | `tip-notifications-off` | low | — | Silenciar los avisos de consejos y de inicio | Apaga los avisos de «sugerencias» y los de «programa añadido al inicio». Los de seguridad y los de tus apps siguen saliendo. | No sabrás al momento que un programa se ha puesto en el inicio. |
| `microsoft-data` | `usage-insights-off` | low | — | Desactivar Usage and Quality Insights | Desactiva el servicio que reúne datos de uso y calidad en las versiones recientes de Windows 11. | No se conoce ninguna función que dependa de él. |
| `mpo` | `mpo-off` | low | `laptop-warn` | Desactivar MPO (superposiciones de varios planos) | Desactiva MPO, que en algunas tarjetas gráficas causa parpadeos y tirones. | En portátiles, algo más de consumo al reproducir vídeo. |
| `network` | `network-throttling-off` | low | — | Quitar el límite de red de Windows | Quita el límite que Windows pone al tráfico de red solo mientras se reproduce audio o vídeo; puede ayudar a reducir el retardo en juegos en línea, aunque el efecto suele ser pequeño. | Puede aumentar un poco el uso de CPU mientras reproduces multimedia. |
| `power-plan` | `opticx-power-plan` | low | `laptop-warn` | OpTicXit Power plan | Activa el plan «OpTicXit Power plan»: el procesador no baja de velocidad y usa el turbo agresivo. Solo cambia los valores con el PC enchufado. En la página Energía puedes aplicar la configuración completa del plan. | Más consumo y temperatura; en portátiles, menos batería. En los Ryzen X3D de dos bloques (7900X3D, 7950X3D, 9900X3D y 9950X3D), AMD recomienda el plan Equilibrado: su driver deja dormida la mitad de los núcleos al jugar. |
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
| `copilot-cortana` | `copilot-cortana-off` | low | — | Desactivar Copilot, Chat, Cortana y la búsqueda web | Aplica las directivas de Windows que desactivan Copilot, el Chat de Teams en la barra de tareas, Cortana y las sugerencias web en la búsqueda de Inicio. | Pierdes Copilot, el Chat de Teams en la barra de tareas y los resultados de Bing en Inicio. En Windows 11 24H2 o posterior puede que la app de Copilot siga instalada. |
| `cpu-boost` | `cpu-boost-epp` | low | `laptop-warn` | Procesador: priorizar el rendimiento | Pone a 0 la preferencia de energía del procesador (EPP) para que priorice el rendimiento sobre el ahorro. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto. | Más consumo y temperatura. |
| `cpu-power` | `cpu-parking-off` | medium | `laptop-warn` | Mantener despiertos todos los núcleos del procesador | Desactiva el estacionamiento de núcleos: todos los núcleos del procesador quedan siempre despiertos. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto. | Más consumo y temperatura en reposo. En los Ryzen X3D de dos bloques (7900X3D, 7950X3D, 9900X3D y 9950X3D), AMD recomienda el plan Equilibrado: su driver deja dormida la mitad de los núcleos al jugar. |
| `delivery-optimization-off` | `delivery-optimization-off` | low | — | Desactivar Delivery Optimization | Windows descarga las actualizaciones solo desde los servidores de Microsoft y deja de compartirlas con otros PC por internet o por la red local, así no gasta tu subida. | Las actualizaciones ya no se pueden bajar de otros PC de tu red, así que pueden tardar más si tienes varios equipos con conexión lenta. |
| `fth-off` | `fth-off` | low | — | Desactivar el Fault Tolerant Heap | Windows deja de aplicar parches automáticos de memoria a los programas que se han cerrado por error varias veces, parches que a veces restan rendimiento a juegos y apps. | Un programa que falle a menudo ya no recibe esa ayuda y puede seguir cerrándose por el mismo error. |
| `gpu-performance` | `amd-graphics-performance` | low | `amd`, `laptop-warn` | AMD: gráfica integrada a máximo rendimiento | Pone el ahorro de energía de la gráfica AMD (PowerPlay) en máximo rendimiento con el PC enchufado, si tu driver lo ofrece. Se aplica dentro de «OpTicXit Power plan». | Más calor, que comparte con el procesador. |
| `gpu-performance` | `intel-graphics-performance` | low | `intel`, `laptop-warn` | Intel: gráfica integrada a máximo rendimiento | Pone el plan de energía de la gráfica Intel en máximo rendimiento con el PC enchufado, si tu driver lo ofrece. «OpTicXit Power plan» ya lo trae así; aquí puedes quitarlo o volver a ponerlo. | Más calor, que comparte con el procesador. |
| `gpu-performance` | `nvidia-low-latency` | low | `nvidia` | NVIDIA: latencia baja | El procesador solo prepara un fotograma por adelantado. Es el ajuste global del Panel de control de NVIDIA. | Si el que va justo es el procesador, puedes perder algunos FPS. No afecta a juegos con DirectX 12 o Vulkan ni suma nada a NVIDIA Reflex. |
| `gpu-performance` | `nvidia-max-performance` | low | `nvidia`, `laptop-warn` | NVIDIA: preferir rendimiento máximo | La gráfica mantiene la frecuencia alta mientras hay un juego abierto. Es el ajuste global del Panel de control de NVIDIA. | Más calor, ruido y consumo. En un portátil que ya va caliente puede ir peor. |
| `gpu-performance` | `nvidia-texture-performance` | low | `nvidia` | NVIDIA: texturas en alto rendimiento | Cambia el filtrado de texturas de «Calidad» a «Alto rendimiento». Es el ajuste global del Panel de control de NVIDIA. | Las texturas lejanas se ven algo menos nítidas o parpadean. |
| `hibernation` | `hibernation-off` | low | `laptop-warn` | Desactivar la hibernación | Desactiva la hibernación, lo que puede liberar los varios GB de disco que ocupa el archivo de hibernación. | No podrás hibernar el PC y se desactiva el inicio rápido. En portátiles, con la batería crítica el PC no podrá hibernar y puedes perder el trabajo sin guardar. Puede hacer falta reiniciar. |
| `mouse-accel` | `mouse-accel-off` | low | — | Quitar la aceleración del ratón | Quita 'Mejorar la precisión del puntero': el puntero se mueve en proporción 1:1 con el ratón. | El ratón se siente distinto y hay que acostumbrarse. |
| `network-power` | `nic-power-off` | low | `laptop-warn` | Quitar el ahorro de energía de la tarjeta de red | Impide que Windows apague la tarjeta de red para ahorrar energía y, si tu tarjeta los ofrece, desactiva también sus ahorros internos (como Ethernet de bajo consumo y la agrupación de DMA). | Más consumo de energía (también el de la tarjeta, que ya no baja la velocidad ni agrupa transferencias para ahorrar), y la tarjeta de red ya no podrá despertar el PC por red (Wake-on-LAN). Puede hacer falta reiniciar la tarjeta de red o el PC. |
| `ntfs-8dot3-off` | `ntfs-8dot3-off` | low | — | No crear nombres cortos 8.3 en NTFS | Al crear archivos nuevos, Windows deja de generar además un nombre corto antiguo de 8 caracteres, lo que ahorra trabajo de disco en carpetas con muchos archivos. | Instaladores o programas muy antiguos de 16 bits que dependen de esos nombres cortos pueden fallar con los archivos nuevos; los ya existentes no cambian. |
| `ntfs-last-access` | `ntfs-last-access-off` | low | — | No guardar la fecha de último acceso | El disco deja de escribir la fecha de último acceso cada vez que se lee un archivo. | Algunos programas de copia o limpieza usan esa fecha. |
| `nvidia-min-quality` | `nvidia-ansel-off` | low | `opt-in`, `nvidia` | NVIDIA: desactivar Ansel | No permite que los juegos carguen Ansel, la herramienta de capturas de NVIDIA. Es el perfil global del driver. | Pierdes el modo foto de Ansel en los juegos que lo usan. |
| `nvidia-min-quality` | `nvidia-min-quality` | low | `opt-in`, `nvidia` | NVIDIA: calidad de imagen mínima | Fuerza en todos los juegos el filtrado de texturas más barato, sin filtro anisotrópico, y apaga el FXAA y la oclusión ambiental del driver. También deja activada la caché de sombreadores. Es el perfil global de NVIDIA; un juego con perfil propio puede usar otros valores. | Los suelos y paredes lejanos se ven borrosos, aunque el juego pida más calidad. |
| `power-hidden` | `power-hidden-visible` | low | — | Mostrar las opciones de energía ocultas | Muestra en Opciones de energía, Configuración avanzada, todos los ajustes que Windows esconde. Solo cambia lo que se ve, no los valores. | No pierdes nada; esa ventana tendrá más opciones. |
| `search-voice` | `cloud-search-off` | low | — | Quitar la nube y los destacados del buscador | El buscador de Windows deja de mirar en OneDrive, Outlook y la cuenta de trabajo, y quita los dibujos y noticias del cuadro de búsqueda. | Los archivos que solo están en la nube no aparecen al buscar en Inicio. |
| `search-voice` | `online-speech-off` | low | — | Desactivar la voz en línea | Impide que Windows envíe tu voz a los servidores de Microsoft para reconocerla. | El dictado con Win+H deja de funcionar o pierde precisión. |
| `search-voice` | `typing-data-off` | low | — | Desactivar la recopilación de escritura | Windows deja de aprender de lo que escribes y de tus contactos, y de enviar muestras de escritura a Microsoft. | Las sugerencias del teclado táctil y la escritura a mano son menos precisas. |
| `search-voice` | `voice-activation-off` | low | — | Desactivar la activación por voz | Ninguna app de la Tienda puede quedarse escuchando una palabra clave, tampoco con la pantalla bloqueada. | No puedes abrir asistentes hablando. El micrófono sigue funcionando en juegos y llamadas. |
| `search-voice` | `widgets-off` | low | — | Quitar los widgets | Apaga el panel de widgets y noticias de la barra de tareas para todos los usuarios. Se nota al reiniciar. | No verás el tiempo ni las noticias en la barra. |
| `services-print` | `print-spooler-off` | low | `no-printer` | Desactivar el servicio de impresión | Detiene el servicio de cola de impresión, que casi nadie usa mientras juega, y libera un poco de memoria. | No podrás imprimir ni usar 'Imprimir a PDF'. Puedes volver a activarlo en cualquier momento desde el menú de OpTicXoptimizer. Si tienes una impresora instalada, no se ofrece. |
| `services-unused` | `services-unused-off` | low | `no-work` | Desactivar servicios que no se usan para jugar | Desactiva los servicios de Fax, Mapas, el modo demo de tienda, los mensajes WAP y el informe de errores de Windows. | No podrás usar el fax ni los mapas sin conexión, y Windows deja de enviar informes de error a Microsoft. Si tu PC lo gestiona tu trabajo o centro de estudios (MDM, Intune), esa gestión puede fallar, así que en ese PC no se ofrece. |
| `sleep-study-off` | `sleep-study-off` | low | — | Apagar el registro de diagnóstico de energía (Sleep Study) | Deja de escribir los registros de diagnóstico de suspensión y energía y desactiva la tarea que los analiza, para que no trabajen en segundo plano. | Si algún día investigas por qué el equipo gasta batería al suspender o falla al dormir, no habrá datos de Sleep Study que consultar. |
| `small-extras` | `discord-gpu-off` | low | — | Discord: quitar la aceleración por hardware | Apaga la aceleración por hardware en el archivo de ajustes de Discord y guarda una copia. Cierra antes Discord del todo, también el icono junto al reloj. | Discord usa más procesador, y las llamadas con vídeo o compartir pantalla pueden ir peor. |
| `small-extras` | `sticky-keys-off` | low | — | Quitar los atajos de Teclas especiales | Pulsar Mayús cinco veces, mantenerla ocho segundos o mantener Bloq Num ya no abre avisos en mitad del juego. | Son funciones de accesibilidad: si las necesitas, tendrás que activarlas desde Configuración. |
| `telemetry-full` | `diagtrack-off` | low | — | Desactivar el servicio de telemetría | Desactiva el servicio de telemetría de Windows (DiagTrack) y su registro de arranque. | No pierdes ninguna función; Microsoft deja de recibir diagnósticos de este PC. |
| `telemetry-tasks-off` | `telemetry-tasks-off` | low | — | Apagar las tareas de recopilación de datos | Desactiva cuatro tareas programadas que reúnen datos de uso del equipo, del USB y del disco para enviarlos a Microsoft, y que se despiertan en segundo plano. | Habrá menos datos de diagnóstico si algún día necesitas investigar un fallo del disco o informar de un problema a Microsoft. |
| `usb-pcie-power` | `usb-pcie-power-off` | low | `laptop-warn` | Quitar el ahorro de energía de USB y PCIe | Quita la suspensión selectiva USB, la suspensión de los concentradores USB y el ahorro de enlace de USB 3 y de PCIe. Ayuda a evitar cortes del ratón, el teclado o el mando. Solo cambia los valores con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto. | Más consumo de energía. |
| `vsync-off` | `nvidia-vsync-off` | low | `nvidia` | NVIDIA: apagar la sincronización vertical | Fuerza la sincronización vertical apagada en todos los juegos, digan lo que digan sus opciones. Es el ajuste global del Panel de control de NVIDIA. | La imagen puede verse cortada al girar rápido. |
| `windows-ai-off` | `windows-ai-off` | low | — | Apagar las funciones de IA de Windows | Desactiva Recall, el análisis de tus datos con IA y Click to Do, para que Windows no guarde capturas de lo que haces ni gaste recursos en esas funciones. | Pierdes la búsqueda por historial de Recall y las acciones rápidas de Click to Do sobre lo que ves en pantalla. |

## Extremo

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `background-saving` | `browsers-background-off` | medium | — | Navegadores: cerrar del todo al cerrarlos | Aplica las directivas oficiales de Edge, Chrome y Brave para que no sigan en segundo plano, y quita el arranque anticipado de Edge. | El navegador tarda algo más en abrir y sus webs no te avisan estando cerrado. Mostrará «administrado por tu organización». |
| `background-saving` | `nvme-power-saving-off` | medium | `laptop-warn` | Quitar el reposo de los SSD NVMe | Con el PC enchufado, el SSD NVMe deja de pasar a sus estados de ahorro cuando está sin usar. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto. | El SSD se calienta más y gasta algo más. En algunos modelos cambiar estos tiempos causa cuelgues: si pasa, deshazlo. |
| `background-saving` | `power-throttling-off` | medium | `laptop-warn` | No frenar los programas en segundo plano | Apaga el ahorro que baja la velocidad a los programas que no estás usando (Power Throttling). Necesita reiniciar. | Esos programas pueden quitarle más procesador al juego, y un portátil gasta más batería. |
| `cpu-mitigations` | `cpu-mitigations-off` | high | — | Quitar las mitigaciones de Spectre y Meltdown | Desactiva las protecciones del procesador contra Spectre (variante 2) y Meltdown. La ganancia es notable en Intel antiguos (hasta la 9.ª generación, más o menos) y casi nula en procesadores recientes. Necesita reiniciar. | Un programa malicioso que ya se ejecute en el PC podría leer la memoria de otros programas, por ejemplo contraseñas. Algunos anticheats (como Vanguard o FACEIT) pueden exigir estas protecciones o el aislamiento del núcleo: si juegas a esos, desmárcalo. |
| `defender-exclusions` | `defender-game-exclusions` | medium | — | Excluir las carpetas de juegos del análisis de Defender | Defender sigue activo, pero deja de analizar las carpetas de Steam, Epic Games, EA, Ubisoft, Battle.net y Xbox (XboxGames). Puede reducir los tirones al cargar y al compilar shaders. Solo cubre las carpetas de instalación por defecto en el disco C. En Battle.net solo excluye la carpeta del lanzador: sus juegos se instalan en carpetas propias, que siguen analizándose. | Un malware escondido en esas carpetas no se detectaría al leerlo ni al ejecutarlo. |
| `extra-apps` | `appx-copilot` | low | — | Quitar Copilot | Desinstala Copilot para tu usuario. El asistente de Microsoft. | No tendrás la app de Copilot; sigue en la web. Puedes reinstalarla desde la Tienda. |
| `extra-apps` | `appx-devhome` | low | — | Quitar Dev Home | Desinstala Dev Home para tu usuario. Un panel para programadores que Microsoft ya retiró. | Nada, salvo que lo uses para programar. Puedes reinstalarla desde la Tienda. |
| `extra-apps` | `appx-linkedin` | low | — | Quitar LinkedIn | Desinstala LinkedIn para tu usuario. La app de LinkedIn que instalan algunos equipos. | No tendrás la app; sigue en la web. Puedes reinstalarla desde la Tienda. |
| `extra-apps` | `appx-power-automate` | low | — | Quitar Power Automate | Desinstala Power Automate para tu usuario. Crea tareas automáticas. | Tus automatizaciones dejarán de ejecutarse. Puedes reinstalarla desde la Tienda. |
| `search-index` | `wsearch-off` | medium | `no-work` | Desactivar la indexación de búsqueda | Desactiva el servicio Windows Search: el disco deja de indexar archivos en segundo plano. | La búsqueda en Inicio y en el Explorador es más lenta e incompleta, y también la de Outlook. No se ofrece en un PC del trabajo o del centro de estudios. |
| `settings-sync` | `settings-sync-off` | low | — | Desactivar la sincronización de ajustes | Aplica la directiva de Windows que impide sincronizar tus ajustes con la cuenta de Microsoft. | Si usas varios PC, temas, idioma y otros ajustes ya no pasan de uno a otro. |
| `sysmain` | `sysmain-off` | medium | `no-hdd-system` | Desactivar SysMain (Superfetch) | Desactiva el servicio SysMain: Windows deja de precargar en memoria las apps que más usas. | En discos duros (HDD) y con poca RAM, las apps tardan más en abrir. En un SSD casi no se nota. Si Windows está en un HDD, OpTicX no lo ofrece. |
| `vbs-hvci` | `vbs-hvci-off` | high | `opt-in` | Desactivar el aislamiento del núcleo (VBS) y la integridad de memoria (HVCI) | Apaga la seguridad basada en virtualización que protege el núcleo de Windows, y con ella la integridad de memoria. Microsoft reconoce que puede restar rendimiento en juegos. Necesita reiniciar. | Pierdes la protección frente a drivers maliciosos o vulnerables, y Seguridad de Windows mostrará un aviso. Algunos anticheats (como Vanguard o FACEIT) pueden exigir VBS/HVCI y no dejarte jugar sin ellos: si juegas a esos, desmárcalo. |
| `visual-effects` | `animations-off` | low | — | Quitar las animaciones de ventanas | Quita la animación al minimizar y maximizar y las de la barra de tareas. Se nota al cerrar sesión y volver a entrar. | Windows se ve menos fluido. No cambia los FPS. |
| `visual-effects` | `transparency-off` | low | — | Quitar la transparencia | Las ventanas y la barra de tareas dejan de ser translúcidas. | Solo cambia el aspecto. En una gráfica dedicada no se nota. |

## Torneo

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `cpu-idle` | `cpu-idle-off` | medium | `opt-in`, `desktop-only` | Desactivar los estados de reposo del procesador | El procesador nunca entra en reposo, así que atiende al instante las interrupciones de un ratón o teclado de alta frecuencia (como 8000 Hz). Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto. Viene desmarcado y no está disponible en portátiles. | Más temperatura, ruido y consumo todo el tiempo, aunque no estés jugando. El Administrador de tareas puede mostrar el procesador siempre ocupado. |
| `discord-priority` | `discord-low-priority` | medium | — | Discord con prioridad baja | Windows abre Discord con prioridad de procesador por debajo de lo normal. Se nota al volver a abrirlo. | Con el procesador lleno, la voz de Discord puede cortarse. |
| `hypervisor` | `hypervisor-off` | medium | — | Desactivar el hipervisor de Windows | Impide que el hipervisor de Windows arranque con el sistema. Completa el apagado del aislamiento del núcleo (VBS). Necesita reiniciar. | Dejan de funcionar WSL 2, Docker Desktop, Windows Sandbox, las máquinas virtuales Hyper-V y el modo Hyper-V de emuladores como BlueStacks. Los anticheats que exigen VBS (como Vanguard o FACEIT) pueden no dejarte jugar. |
| `reserved-storage` | `reserved-storage-off` | medium | — | Desactivar el almacenamiento reservado | Windows deja de apartar unos 7 GB de disco para sus actualizaciones y te los devuelve como espacio libre. | Si el disco está casi lleno, una actualización puede tener que liberar espacio por otro lado, tardar más o pedirte limpiar archivos antes de instalarse. |
| `smartscreen` | `smartscreen-off` | high | — | Desactivar SmartScreen | Desactiva SmartScreen al abrir archivos descargados desde el Explorador y en las webs que cargan las apps de la Tienda. No toca Edge, que mantiene sus propios avisos. | Ya no avisa al abrir un programa descargado desconocido, ni de webs de phishing dentro de las apps de la Tienda. Edge sigue avisando de webs de phishing y descargas peligrosas. |
| `uac-silent` | `uac-no-prompt` | high | — | UAC sin avisos | En cuentas de administrador, los programas que piden permisos de administrador los obtienen sin mostrar el aviso de UAC. UAC sigue activo, así que la Tienda y Game Pass funcionan. | Cualquier programa que pida permisos de administrador los obtiene sin aviso, también un malware. |
| `usb-device-power` | `usb-device-power-off` | low | `laptop-warn` | Quitar el ahorro de energía de cada dispositivo USB | En los ratones, teclados y otros dispositivos de entrada USB (HID), quita la suspensión selectiva y el ahorro de energía del dispositivo. En los concentradores USB 3, desmarca «Permitir que el equipo apague este dispositivo para ahorrar energía». Ayuda a que un ratón o teclado de alta frecuencia (como 8000 Hz) no se duerma ni llegue tarde. Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Puede hacer falta reconectar el dispositivo o reiniciar. | Algo más de consumo con el PC en reposo; en portátiles, menos batería. |
| `usb-interrupts` | `xhci-msi-affinity` | high | `opt-in` | Atender el controlador USB en otro núcleo | Hace que las interrupciones del controlador USB (xHCI) las atienda otro núcleo en lugar del 0, que suele ser el más cargado. OpTicX mira tu procesador y elige un núcleo rápido que no comparte nada con el 0. No toca el modo MSI: casi todos los controladores xHCI ya lo traen activado. Puede reducir los tirones con un ratón de alta frecuencia (como 8000 Hz). Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Necesita reiniciar. Viene desmarcado. | Si algo falla, el USB (también el ratón y el teclado) puede dejar de funcionar hasta que reviertas el cambio, por ejemplo con un punto de restauración o en modo seguro. |
| `wu-manual` | `wu-manual` | high | — | Windows Update solo a mano | Windows deja de descargar e instalar actualizaciones por su cuenta: actualizas desde Configuración cuando quieras. Además, Windows Update deja de instalar drivers, para que no sustituya tu driver de NVIDIA, AMD o Intel. | Los parches de seguridad no llegan solos: acuérdate de actualizar. Los drivers los actualizas tú desde la web del fabricante. En Windows Home estas directivas pueden no respetarse. |

## Hardcore

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `settings-pages` | `settings-hide-security` | high | `opt-in` | Ocultar Seguridad de Windows en Configuración | Oculta la página Seguridad de Windows de la app Configuración (directiva SettingsPageVisibility). Lo que hay en ella no cambia; solo deja de verse. Recuperación sigue visible. Viene desmarcado. | No ves en Configuración que el PC está desprotegido. No mejora el rendimiento. |

## Solo en la app

Interruptores de la app: ningún perfil los aplica y no aparecen en el playbook.

| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |
|---|---|---|---|---|---|---|
| `amd-software-info` | `amd-software-info` | low | `amd` | AMD: ajustes de la gráfica Radeon | En la página «Perfiles Radeon» eliges baja latencia, alto rendimiento o calidad máxima, o cambias cada ajuste por separado: Anti-Lag, Boost, sincronización vertical, límite de FPS y más. Son los mismos ajustes de AMD Software. | Sin sincronización vertical la imagen puede verse cortada. |
| `amd-ulps-off` | `amd-ulps-off` | medium | `amd`, `laptop-warn` | AMD: apagar el reposo profundo (ULPS) | Evita que el driver apague una gráfica AMD que no se usa. Solo si tu driver tiene ese valor. Necesita reiniciar. | Más consumo en reposo. En un portátil, bastante menos batería. |
| `app-archiving-off` | `app-archiving-off` | low | — | No archivar apps que usas poco | Aplica la directiva oficial para que Windows no quite del disco las apps y juegos de la Tienda que llevas tiempo sin abrir. | Windows no recupera ese espacio por su cuenta. |
| `app-inventory-off` | `app-inventory-off` | low | — | Desactivar el inventario de programas | Windows deja de hacer la lista de tus programas, archivos y drivers para enviarla a Microsoft. | Windows puede no avisarte de un programa incompatible antes de una versión nueva. |
| `app-launch-tracking-off` | `app-launch-tracking-off` | low | — | No registrar qué programas usas | Windows deja de apuntar los programas y archivos que abres para ordenar menús y sugerencias. | Inicio no mostrará tus programas más usados. |
| `apps-preinstalled` | `appx-outlook` | low | — | Quitar Outlook (nuevo) | Desinstala Outlook (nuevo) para tu usuario. El correo y el calendario de Windows. | No podrás leer el correo en esta app; tus mensajes siguen en tu cuenta. Puedes reinstalarla desde la Tienda. |
| `apps-preinstalled` | `appx-phone-link` | low | — | Quitar Enlace Móvil | Desinstala Enlace Móvil para tu usuario. Conecta el teléfono con el PC. | No verás llamadas, mensajes ni fotos del móvil en el PC. Puedes reinstalarla desde la Tienda. |
| `appx-m365-copilot` | `appx-m365-copilot` | low | — | Quitar Microsoft 365 Copilot | Desinstala para tu usuario la app Microsoft 365 Copilot, que antes se llamaba Office. | Pierdes el acceso rápido a tus documentos de Office. Word, Excel y PowerPoint siguen igual. Puedes reinstalarla desde la Tienda. |
| `auto-hdr-on` | `auto-hdr-on` | low | — | HDR automático en los juegos | Da colores y brillo HDR a juegos DirectX 11 y 12 que no lo traen. Es el mismo interruptor de Configuración, Pantalla, HDR. Se nota al volver a abrir el juego. | No sube los FPS y puede costar alguno. Sin pantalla HDR, o con HDR apagado en Windows, no hace nada. |
| `auto-sr-info` | `auto-sr-info` | low | — | Superresolución automática (Auto SR) | Windows dibuja el juego a menos resolución y lo agranda con el chip de IA. Está en Configuración, Pantalla, Gráficos, y solo aparece en algunos Copilot+ PC y consolas ROG Xbox Ally X. | Sin chip de IA compatible no se puede activar. En una gráfica dedicada usa DLSS, FSR o XeSS. |
| `autoplay-off` | `autoplay-off` | low | — | Desactivar la reproducción automática | Windows no abre ni pregunta nada al conectar un USB, un disco o una tarjeta. | Tendrás que abrir el USB tú desde el Explorador. |
| `bluetooth` | `bluetooth-off` | medium | — | Desactivar el Bluetooth | Desactiva el servicio de compatibilidad con Bluetooth (bthserv): Windows deja de buscar y emparejar dispositivos Bluetooth. Solo es un interruptor de la app; ningún perfil lo aplica. | Los mandos, auriculares, ratones y teclados Bluetooth ya emparejados pueden dejar de funcionar, y no puedes emparejar otros, hasta volver a activarlo desde la app. |
| `brave-extras-off` | `brave-extras-off` | low | — | Brave: sin cartera, Rewards, VPN ni IA | Con directivas de Brave, quita la cartera de criptomonedas, Rewards, la VPN, las noticias, Talk y el asistente Leo. | Si usas la cartera o Rewards, guarda antes tu frase de recuperación. Brave dirá «administrado por tu organización». |
| `brave-gpu-off` | `brave-gpu-off` | medium | — | Brave: quitar la aceleración por hardware | Aplica la directiva oficial para que Brave dibuje las páginas con el procesador en lugar de la gráfica. | El vídeo usa mucho más procesador y batería, y puede dar tirones. El navegador mostrará «administrado por tu organización». |
| `cellular-off` | `cellular-off` | low | `desktop-only` | Desactivar la red móvil | Desactiva los servicios de tarjeta SIM: conexión 4G/5G, mensajes SMS y hora por red móvil. | Un módem USB 4G/5G dejará de conectar desde Windows. |
| `chrome-ai-model-off` | `chrome-ai-model-off` | low | — | No descargar el modelo de IA de Chrome | Impide que Chrome baje su modelo de IA al disco, y borra el que ya haya bajado. | Las funciones de Chrome que usan ese modelo dejan de ir. Chrome dirá que lo gestiona tu organización. |
| `chrome-gpu-off` | `chrome-gpu-off` | medium | — | Chrome: quitar la aceleración por hardware | Aplica la directiva oficial para que Chrome dibuje las páginas con el procesador en lugar de la gráfica. | El vídeo usa mucho más procesador y batería, y puede dar tirones. El navegador mostrará «administrado por tu organización». |
| `chrome-memory-saver-on` | `chrome-memory-saver-on` | low | — | Ahorro de memoria en Chrome | Obliga a Chrome a descargar las pestañas de fondo cuando llevan un rato sin usarse. | Una pestaña descargada se recarga al volver. Chrome dirá que lo gestiona tu organización. |
| `clipboard-history-off` | `clipboard-history-off` | low | — | Desactivar el historial del portapapeles | Windows guarda solo lo último que copias, no la lista que sale con Win + V. | Win + V deja de mostrar lo que copiaste antes. |
| `contacts-services-off` | `contacts-services-off` | low | `no-work` | Desactivar los datos de contactos y mensajes | Desactiva cuatro servicios que guardan contactos, calendario y mensajes para las apps de Windows. Se nota al volver a iniciar sesión. | El correo, el calendario y los contactos de Windows pueden quedarse vacíos. Un programa de correo propio, como Thunderbird, no se ve afectado. |
| `cross-device-off` | `cross-device-off` | low | — | Desactivar seguir en otro dispositivo | Este PC deja de anunciarse a tus otros equipos para continuar una página o una app en ellos. | El uso compartido en proximidad y algunas funciones de Enlace Móvil pueden dejar de ir. |
| `cross-device-resume-off` | `cross-device-resume-off` | low | — | Desactivar Reanudar (seguir lo que hacías en el móvil) | Apaga el interruptor Reanudar de Configuración, Aplicaciones, que ofrece seguir en el PC lo que tenías abierto en el móvil. | No verás avisos para continuar en el PC archivos o canciones del móvil. |
| `dangerous-tweaks-info` | `dangerous-tweaks-info` | high | — | Ajustes peligrosos que otros venden | OpTicX no hace esto a propósito: quitar el vaciado de la caché de escritura del disco, quitar la protección de TCP contra ataques, apagar la recuperación de la gráfica cuando se cuelga y ocultar los errores de hardware en la BIOS. Tampoco el «máximo de NVMe activos»: ese valor no existe en el driver NVMe de Windows. | Si otro programa te los ha puesto: puedes perder archivos en un corte de luz, quedarte con la pantalla congelada o no ver que el hardware está fallando. Deshazlos con ese programa. |
| `defender` | `defender-realtime-off` | high | `tamper-off` | Desactivar la protección en tiempo real de Microsoft Defender | Con directivas, apaga la protección en tiempo real de Defender, la supervisión de comportamiento, el análisis de descargas y adjuntos, la protección en la nube y el envío de muestras a Microsoft. Menos uso de CPU y disco, sobre todo al cargar juegos. Solo se aplica si apagaste a mano la Protección contra alteraciones; si sigue encendida, se omite. Necesita reiniciar. | No hay antivirus en tiempo real: una descarga maliciosa se ejecuta sin freno. Ten otro antivirus o no uses este PC para banca ni descargas. Se omite si la Protección contra alteraciones sigue encendida, y Windows puede reactivar Defender tras una actualización grande. |
| `defender-remove` | `defender-remove` | high | `tamper-off` | Desactivar Microsoft Defender por completo | Apaga Defender del todo: sus servicios y controladores (WinDefend, MDCoreSvc, WdNisSvc, WdNisDrv, WdFilter, WdBoot y Sense) y sus análisis programados. Antes tienes que apagar a mano la Protección contra alteraciones en Seguridad de Windows; mientras siga encendida, se omite. No borra nada y se deshace desde aquí. Necesita reiniciar. | Te quedas sin antivirus: un archivo malicioso se ejecuta sin freno. Úsalo solo si tienes otro antivirus o si no usas este PC para banca, compras ni descargas. Algunos anticheats y Windows pueden avisarte, y una actualización grande puede volver a encenderlo. |
| `defender-scheduled-scans-off` | `defender-scheduled-scans-off` | high | — | Quitar los análisis programados de Defender | Aplica las directivas que cancelan el análisis programado y los de recuperación. La protección en tiempo real sigue activa. | Un archivo malicioso antiguo puede pasar meses sin detectarse. Haz un análisis a mano de vez en cuando. |
| `desktop-extras` | `folder-type-fixed` | low | — | Carpetas grandes sin espera | El Explorador deja de mirar qué hay dentro de cada carpeta para elegir su vista, y usa la general. | Las carpetas de fotos y música que no hayas abierto antes salen como una lista normal. Puedes cambiar cada una a mano. |
| `desktop-extras` | `snap-popups-off` | low | — | Sin menús al arrastrar ventanas | Quita el menú de diseños que sale al pasar por el botón de maximizar, la barra que baja al arrastrar una ventana arriba y la bandeja para compartir archivos. | Puedes seguir acoplando ventanas con Win + flechas o arrastrando a los bordes. |
| `desktop-extras` | `start-recommendations-off` | low | — | Inicio y Explorador sin recomendaciones | Quita de Inicio las recomendaciones de consejos y apps y los avisos de la cuenta de Microsoft, y del Explorador los anuncios de OneDrive. | El Explorador tampoco mostrará avisos útiles de programas de nube, como un fallo de sincronización. |
| `desktop-extras` | `taskbar-end-task` | low | — | Cerrar programas colgados desde la barra de tareas | Añade «Finalizar tarea» al clic derecho sobre un programa en la barra de tareas. | Cierra el programa de golpe: se pierde lo que no hayas guardado. |
| `device-encryption-off` | `device-encryption-off` | high | `laptop-warn` | No cifrar el disco automáticamente | Evita que Windows active solo el cifrado del dispositivo (BitLocker). No descifra un disco que ya está cifrado. | Si te roban el PC, pueden leer tus archivos. No recomendado en un portátil. |
| `device-metadata-off` | `device-metadata-off` | low | — | No descargar iconos y apps de aparatos | Al conectar un aparato, Windows no baja de Internet su foto, su ficha ni la app del fabricante. | Verás iconos genéricos y tendrás que instalar tú el programa del fabricante. |
| `devices-timers` | `devices-timers-off` | high | `laptop-warn` | Desactivar temporizadores y controladores heredados | Desactiva temporizadores y dispositivos heredados de la placa: el temporizador HPET, el temporizador del sistema, el reloj de tiempo real, el controlador DMA antiguo y el coprocesador matemático. Solo toca los que existan en tu equipo. Si tenías activo un ajuste de temporizador del arranque, OpTicX lo deshace antes. Es un interruptor de la app; ningún perfil lo aplica. | Algunos equipos dependen de estos dispositivos: puede haber fallos de reloj, de suspensión o incluso que el sistema no arranque bien. Es más arriesgado en portátiles y equipos antiguos. Se revierte por completo: al desactivar el ajuste, la app vuelve a activar exactamente los dispositivos que desactivó. |
| `devices-unused` | `devices-unused-off` | high | `laptop-warn` | Desactivar dispositivos que casi nadie usa | Desactiva dispositivos virtuales y controladores que la mayoría de equipos no usan: el adaptador de red de depuración, el bus compuesto, el altavoz interno del sistema (el pitido de la placa) y algunos controladores PCI de memoria y procesado de señal. Solo toca los que existan en tu equipo. Es un interruptor de la app; ningún perfil lo aplica. | Si usas de verdad alguno de esos dispositivos, dejará de funcionar. Es más arriesgado en portátiles y equipos antiguos. Se revierte por completo: al desactivar el ajuste, la app vuelve a activar exactamente los dispositivos que desactivó. |
| `directstorage-info` | `directstorage-info` | low | — | DirectStorage | Permite que un juego cargue sus datos del SSD con menos trabajo del procesador. No hay nada que activar: lo usa el juego, si su estudio lo ha incluido. Instala el juego en un SSD NVMe. | No cambia nada en los demás juegos. En un disco duro no aporta. |
| `disable-paging-executive` | `disable-paging-executive` | medium | `ram-min-16` | Mantener el núcleo de Windows en la RAM | Evita que Windows lleve al disco partes del núcleo y de los controladores (DisablePagingExecutive). Solo con 16 GB de RAM o más. Necesita reiniciar. | Gasta más RAM. Microsoft lo documenta solo para diagnosticar, durante un rato. |
| `dma-protection-off` | `dma-protection-off` | high | — | Permitir siempre los dispositivos DMA externos | Cambia la directiva de protección DMA para aceptar cualquier dispositivo Thunderbolt o PCIe externo, aunque no sea seguro. Necesita reiniciar. | Alguien con acceso al PC puede leer su memoria conectando un aparato preparado, incluso con la sesión bloqueada. |
| `dns-cloudflare` | `dns-cloudflare` | low | — | Usar el DNS de Cloudflare | Cambia los servidores DNS (IPv4) de tus tarjetas de red conectadas a los de Cloudflare: 1.1.1.1 y 1.0.0.1. El DNS traduce los nombres de las webs a direcciones; uno más rápido puede acortar lo que tarda en empezar a cargar una página. | Cloudflare ve los nombres de las webs que visitas en vez de tu proveedor de internet. Si tu red usa nombres internos (empresa, NAS), pueden dejar de resolverse. Al revertir vuelves a lo que tenías. |
| `dns-google` | `dns-google` | low | — | Usar el DNS de Google | Cambia los servidores DNS (IPv4) de tus tarjetas de red conectadas a los de Google: 8.8.8.8 y 8.8.4.4. El DNS traduce los nombres de las webs a direcciones; uno más rápido puede acortar lo que tarda en empezar a cargar una página. | Google ve los nombres de las webs que visitas en vez de tu proveedor de internet. Si tu red usa nombres internos (empresa, NAS), pueden dejar de resolverse. Al revertir vuelves a lo que tenías. |
| `dns-quad9` | `dns-quad9` | low | — | Usar el DNS de Quad9 | Cambia los servidores DNS (IPv4) de tus tarjetas de red conectadas a los de Quad9: 9.9.9.9 y 149.112.112.112. El DNS traduce los nombres de las webs a direcciones; uno más rápido puede acortar lo que tarda en empezar a cargar una página. | Quad9 ve los nombres de las webs que visitas en vez de tu proveedor de internet. Si tu red usa nombres internos (empresa, NAS), pueden dejar de resolverse. Al revertir vuelves a lo que tenías. |
| `drag-outline-on` | `drag-outline-on` | low | — | Mover ventanas solo con el borde | Al arrastrar una ventana se ve solo su borde en vez de todo su contenido. Se ve al volver a iniciar sesión. | La ventana no se ve entera mientras la mueves. |
| `dxvk-info` | `dxvk-info` | high | — | DXVK en juegos antiguos | Cambia el DirectX 8, 9, 10 u 11 de un juego por Vulkan copiando unos archivos en su carpeta. OpTicX no lo instala. Si lo pruebas, descárgalo solo de su página oficial y guarda los archivos originales. | Sus propios autores avisan de que en juegos en línea te pueden expulsar la cuenta, también en los de un jugador con parte en línea. |
| `dynamic-lighting-off` | `dynamic-lighting-off` | low | — | Apagar la iluminación RGB de Windows | Windows deja de controlar las luces del teclado, el ratón y otros dispositivos. | Los dispositivos que solo controla Windows vuelven a su efecto de fábrica. |
| `dynamic-refresh-info` | `dynamic-refresh-info` | low | — | Frecuencia de pantalla dinámica | Windows sube los Hz al desplazarte o escribir y los baja cuando no hace falta. Está en Configuración, Pantalla, Pantalla avanzada, y solo sale en pantallas compatibles, casi siempre de portátil. | Para jugar es mejor dejar fijos los Hz más altos. |
| `edge-ai-extras-off` | `edge-ai-extras-off` | low | — | Edge: sin IA en textos, historial ni webs | Con directivas oficiales, apaga en Edge la redacción con IA, la búsqueda con IA en el historial, los modelos de IA que pueden usar las webs y el envío del historial a Copilot. | El historial solo encuentra palabras exactas. Edge dirá que lo gestiona tu organización. |
| `edge-copilot-off` | `edge-copilot-off` | low | — | Edge: sin Copilot ni IA | Con directivas oficiales, quita de Edge las sugerencias de Copilot en la barra de direcciones y en el clic derecho, impide que Copilot lea la página, apaga los temas creados con IA y borra el modelo de IA que Edge guarda en el disco. | Edge dirá que lo gestiona tu organización. Si has iniciado sesión en Edge con una cuenta personal de Microsoft, Edge puede ignorar casi todas; la del modelo sí se cumple. |
| `edge-extras-off` | `edge-extras-off` | low | — | Quitar los añadidos de Edge | Quita de Edge la barra lateral, el ayudante de compras y la búsqueda por imagen. | Pierdes cupones, comparación de precios y las apps de la barra. Edge dirá que lo gestiona tu organización. |
| `edge-gpu-off` | `edge-gpu-off` | medium | — | Edge: quitar la aceleración por hardware | Aplica la directiva oficial para que Edge dibuje las páginas con el procesador en lugar de la gráfica. | El vídeo usa mucho más procesador y batería, y puede dar tirones. El navegador mostrará «administrado por tu organización». |
| `edge-network-less` | `edge-network-less` | low | — | Edge: menos conexiones por su cuenta | Edge deja de cargar por adelantado páginas que quizá no abras, de descargar extras, de agrupar pestañas con un servicio en la nube y de consultar a Microsoft cuando una página falla. | Algunas páginas tardan un poco más en abrir. Edge dirá que lo gestiona tu organización. |
| `edge-preload-off` | `edge-preload-off` | low | — | No precargar pestañas nuevas en Edge | Edge deja de preparar por adelantado la página de nueva pestaña. | La pestaña nueva tarda un poco más en aparecer. Edge dirá que lo gestiona tu organización. |
| `edge-quiet` | `edge-quiet` | low | — | Edge: sin noticias, recompensas ni sugerencias | Con directivas oficiales, quita de Edge las noticias de la pestaña nueva, Microsoft Rewards, las recomendaciones, los avisos para enviar comentarios, el botón de Copilot, la pantalla de bienvenida y la importación automática de otros navegadores. | No ganas puntos de Rewards ni ves noticias en Edge. Edge dirá que lo gestiona tu organización. |
| `edge-sleeping-tabs-fast` | `edge-sleeping-tabs-fast` | low | — | Edge: dormir las pestañas a los 5 minutos | Las pestañas de fondo se duermen a los 5 minutos sin uso, en lugar de los 15 habituales. | Al volver a una pestaña dormida tarda un momento. Edge dirá que lo gestiona tu organización. |
| `edge-sleeping-tabs-on` | `edge-sleeping-tabs-on` | low | — | Dormir las pestañas de Edge que no usas | Obliga a Edge a dormir las pestañas de fondo cuando llevan un rato sin usarse. | Una pestaña dormida tarda un momento en volver. Edge dirá que lo gestiona tu organización. |
| `edge-update-manual` | `edge-update-manual` | medium | — | Edge: que EdgeUpdate no trabaje en segundo plano | El actualizador de Edge deja de conectarse cada pocas horas: se apagan sus tareas programadas y sus búsquedas automáticas. Para actualizar, abre Edge y entra en Ayuda, Acerca de Microsoft Edge. | Edge y WebView2, el motor web que usan muchas apps, solo reciben arreglos de seguridad cuando los actualizas tú. |
| `edge-update-off` | `edge-update-off` | high | — | Edge: apagar los servicios de EdgeUpdate | Desactiva los dos servicios de EdgeUpdate. Junto con «que EdgeUpdate no trabaje en segundo plano», queda apagado por completo. Edge no se actualiza ni a mano hasta que lo reviertas. El servicio de elevación de Edge no se toca, porque protege tus contraseñas y cookies. | Edge y WebView2 se quedan sin arreglos de seguridad, y las apps que instalan WebView2 pueden fallar. Úsalo solo si navegas con otro navegador. |
| `error-reporting-off` | `error-reporting-off` | low | — | Desactivar los informes de error | Windows no reúne ni envía informes cuando un programa se cierra solo, y se desactiva la tarea que los manda. | Microsoft y el estudio no reciben el fallo, y será más difícil averiguar por qué se cerró. |
| `event-processor-off` | `event-processor-off` | medium | `laptop-warn` | Apagar el procesador de eventos de energía | Pone a 0 el valor EventProcessorEnabled, que viene en 1. Microsoft no explica qué hace. Necesita reiniciar. | Puede afectar al ahorro de energía o a la suspensión. Si notas algo raro, deshazlo. |
| `explorer-fast-start-on` | `explorer-fast-start-on` | medium | — | Apertura rápida del Explorador | Activa las mejoras de julio de 2026, que hacen que el Explorador de archivos arranque antes. Microsoft las reparte poco a poco. Necesita reiniciar. | El interruptor no es oficial y activa todo el paquete de julio, con cambios que no son de rendimiento. |
| `explorer-preload-on` | `explorer-preload-on` | low | — | Tener el Explorador listo de antemano | Windows deja el Explorador de archivos cargado en segundo plano para que aparezca al momento. Es la casilla de precarga de las Opciones de carpeta. En la versión 26H2 suele venir activada aunque aquí salga apagada. | Ocupa algo de RAM todo el tiempo. Con 8 GB o menos puede no compensar. |
| `explorer-recents-off` | `explorer-recents-off` | low | — | Explorador sin archivos recientes | Quita del Inicio del Explorador los archivos recientes, las carpetas frecuentes y los archivos de la nube. | Tendrás que ir a cada carpeta para encontrar tus archivos recientes. |
| `explorer-this-pc` | `explorer-this-pc` | low | — | Abrir el Explorador en «Este equipo» | El Explorador empieza en los discos en vez de en Inicio. | No verás los archivos recientes al abrirlo. |
| `fast-shutdown` | `fast-shutdown` | high | — | Cerrar rápido las apps colgadas al apagar | Al apagar o cerrar sesión, Windows no se queda esperando a las apps que no responden: las cierra él solo a los 2 segundos. | AutoEndTasks cierra los programas al apagar sin preguntar si quieres guardar: puedes perder trabajo sin guardar. |
| `fast-startup-off` | `fast-startup-off` | low | — | Apagar de verdad (sin inicio rápido) | Al apagar, Windows cierra también el núcleo y los drivers en vez de guardarlos en el disco. La hibernación sigue disponible. | Encender tarda unos segundos más, sobre todo en disco duro. |
| `feature-internet-printing` | `feature-internet-printing-off` | low | `no-printer` | Desactivar la impresión por Internet | Apaga el cliente que imprime en impresoras compartidas a través de una dirección web. No borra sus archivos, así que vuelve a activarse sin descargar nada. | No podrás imprimir en impresoras que se añaden por una dirección http. Puede pedir reiniciar. Si tienes una impresora instalada, no se ofrece. |
| `feature-powershell2` | `feature-powershell2-off` | low | — | Desactivar PowerShell 2.0 | Apaga la versión antigua de PowerShell, que Microsoft dejó de usar. La versión actual sigue funcionando igual. En Windows que ya no la traen, no aparece. | Algún script o programa muy antiguo que exija PowerShell 2.0 dejará de funcionar. Puede pedir reiniciar. |
| `feature-print-pdf-off` | `feature-print-pdf-off` | low | `no-work` | Quitar Imprimir en PDF | Apaga la impresora virtual que guarda documentos en PDF. Puede pedir reiniciar. | Los programas no podrán guardar en PDF con «Imprimir». Los navegadores siguen pudiendo. |
| `feature-workfolders` | `feature-workfolders-off` | low | `no-work` | Desactivar Carpetas de trabajo | Apaga la característica de Windows que sincroniza archivos con el servidor de una empresa. No borra sus archivos, así que vuelve a activarse sin descargar nada. | Si tu empresa usa Carpetas de trabajo, dejarás de sincronizar. Puede pedir reiniciar. No se ofrece en un PC del trabajo o del centro de estudios. |
| `feature-xps-off` | `feature-xps-off` | low | `no-work` | Quitar los documentos XPS | Apaga la impresora virtual XPS, un formato antiguo de Microsoft parecido al PDF. Puede pedir reiniciar. | No podrás crear documentos XPS, y alguna impresora que los necesite puede fallar. |
| `file-extensions-visible` | `file-extensions-visible` | low | — | Ver las extensiones de los archivos | El Explorador enseña el final del nombre de cada archivo (.txt, .exe…). | Al cambiar un nombre, cuidado con no borrar la extensión. |
| `file-sharing-off` | `file-sharing-off` | medium | `no-work` | Dejar de compartir archivos en la red | Desactiva los servicios que comparten carpetas e impresoras de este PC y lo anuncian a los demás equipos. | Otros equipos no verán las carpetas ni las impresoras de este PC, y Red no mostrará algunos equipos. Entrar desde aquí a un NAS por su nombre puede fallar. |
| `font-download-off` | `font-download-off` | low | — | No descargar fuentes de Internet | Windows usa solo las fuentes instaladas y no consulta el catálogo de fuentes de Microsoft. Necesita reiniciar. | Un documento con una fuente que no tienes se verá con otra parecida. |
| `foreground-priority` | `win32-priority` | low | `undo-only` | Más CPU para el programa activo | Retirada: en Windows de escritorio, el valor de fábrica (2) ya da lo mismo que 38, así que no cambia nada. Si la aplicaste antes, aquí puedes deshacerla. Da más tiempo de CPU a la ventana activa, que normalmente es el juego. | Las descargas y otras tareas de fondo van algo más lentas mientras juegas. |
| `frame-limit-info` | `frame-limit-info` | low | — | Limitar los FPS | Si tu pantalla tiene frecuencia variable (G-Sync o FreeSync), limita los FPS unos 3 por debajo de sus Hz: por ejemplo, 141 en una de 144 Hz. Hazlo en el propio juego si lo permite; si no, con RTSS, que está en Programas. | FPS máximos algo menores. RTSS se engancha al juego: algún anticheat puede bloquearlo. |
| `game-mode-info` | `game-mode-info` | low | — | Modo Juego | Mientras juegas, Windows deja los drivers y las actualizaciones para después y da preferencia al juego. Viene activado: compruébalo en Configuración, Juegos, Modo de juego. | En algún PC da tirones al grabar o emitir. Para ese caso está la opción de desactivarlo en el Catálogo. |
| `game-mode-off` | `game-mode-off` | medium | — | Desactivar el Modo Juego | Windows deja de dar un trato especial al juego que está en primer plano. | Windows Update y otras tareas pueden trabajar mientras juegas. En la mayoría de equipos es mejor dejarlo activado. |
| `gamebar-capture-service-off` | `gamebar-capture-service-off` | low | — | Desactivar el servicio de grabación de Game Bar | Desactiva el servicio que graba partidas y emite en directo desde Xbox Game Bar. Se nota al volver a iniciar sesión. | No podrás grabar ni emitir con Game Bar. OBS, NVIDIA y AMD siguen igual. |
| `geolocation-off` | `geolocation-off` | low | `laptop-warn` | Desactivar la ubicación | Desactiva el servicio que calcula dónde está el PC y se lo dice a las apps. | El tiempo, los mapas, Encontrar mi dispositivo y la zona horaria automática no sabrán dónde estás. |
| `gpu-preemption-off` | `gpu-preemption-off` | high | — | Desactivar las interrupciones de la gráfica | Impide que Windows interrumpa un trabajo de la gráfica para colar otro (EnablePreemption = 0). Necesita reiniciar. | Puede dar tirones, pantalla negra o cuelgues del driver, sobre todo con dos pantallas, vídeo de fondo o grabando. Si notas algo raro, deshazlo. |
| `hybrid-laptop-info` | `hybrid-laptop-info` | low | — | Portátiles con dos gráficas (CASO) | En portátiles con gráfica integrada y dedicada, Windows 11 manda la imagen a la pantalla con una copia menos. Va solo en los equipos compatibles: mantén al día los drivers de las dos gráficas. | Si tu portátil deja usar solo la gráfica dedicada (interruptor MUX), eso rinde todavía mejor. |
| `icmp-hardening` | `icmp-hardening` | low | — | Rechazar desvíos de red no pedidos | Windows deja de aceptar avisos que le cambian la ruta (ICMP redirect) y descarta los paquetes que traen su propia ruta (source routing). Necesita reiniciar. | En una red con varios routers, por ejemplo de empresa, algún destino puede ir por un camino más largo o dejar de responder. |
| `input-myths-info` | `input-myths-info` | low | — | MouseHoverTime y ForegroundLockTimeout | MouseHoverTime solo decide cuándo salen las descripciones al dejar el ratón quieto; no cambia el ratón en los juegos. ForegroundLockTimeout impide que otras ventanas te quiten el foco: bajarlo hace que una ventana emergente pueda sacarte del juego. OpTicX no los cambia. | Ninguno: es solo información, OpTicX no cambia nada. |
| `insider-service-off` | `insider-service-off` | low | — | Desactivar el servicio Windows Insider | Desactiva el servicio que ofrece versiones de prueba de Windows. | No podrás entrar en el programa Insider ni recibir versiones de prueba. |
| `intel-apo-info` | `intel-apo-info` | low | `cpu-intel` | Intel: optimización por juego (APO) | Una app de Intel que reparte cada juego de su lista entre los núcleos como mejor le va. Necesita activar Intel DTT en la BIOS, su driver y la app Intel Application Optimization. | En los demás juegos no cambia nada. Los modelos de 12.ª y 13.ª generación tienen soporte limitado, y algunos con menos de 6 núcleos rápidos no funcionan. |
| `intel-bot-info` | `intel-bot-info` | low | `cpu-intel` | Intel Binary Optimization Tool | Adapta el código de unos pocos juegos a los procesadores Intel más nuevos. Se activa dentro de la app Intel Application Optimization, en el modo avanzado, y pide reiniciar. | Solo funciona con unos pocos procesadores y unos pocos juegos. |
| `intel-hybrid-info` | `intel-hybrid-info` | low | `cpu-intel` | Intel: núcleos rápidos y de eficiencia | Tu procesador tiene núcleos rápidos y núcleos de eficiencia, y Windows 11 sabe repartir el trabajo entre ellos: el juego a los rápidos y lo de fondo a los otros. | No apagues los núcleos de eficiencia por costumbre: lo de fondo pasaría a los rápidos. Prueba solo si un juego antiguo da tirones. |
| `intel-software-info` | `intel-software-info` | low | `intel` | Intel: qué tocar en Intel Graphics Software | En una gráfica Arc, abre Intel Graphics Software, Gráficos, y activa el modo de latencia baja. En una integrada, lo que más ayuda es tener dos módulos de RAM y bajar la resolución del juego. | Nada: solo es información. |
| `intel-ultra200-info` | `intel-ultra200-info` | low | `cpu-intel` | Intel Core Ultra 200S: arreglo de rendimiento | Estos procesadores de sobremesa salieron rindiendo menos de lo debido. Se corrige con Windows al día y con la última BIOS de tu placa. | En pruebas independientes la mejora fue pequeña. Hacen falta las dos cosas: Windows y BIOS. |
| `intel-vmin-info` | `intel-vmin-info` | low | `cpu-intel` | Intel de 13.ª y 14.ª: evitar cuelgues | Los procesadores de sobremesa de 13.ª y 14.ª generación podían desgastarse y dar cuelgues. Actualiza la BIOS de tu placa a una versión con el microcódigo 0x12F o posterior y usa los ajustes predeterminados de Intel. | No repara un procesador ya dañado. Los de portátil no tienen este problema, según Intel. |
| `inventory-service-off` | `inventory-service-off` | low | — | Desactivar el inventario de compatibilidad | Desactiva el servicio que hace la lista de tus programas y piezas para que Microsoft evalúe si son compatibles con versiones nuevas de Windows. | Windows puede avisarte peor de un programa incompatible antes de una versión nueva. |
| `iolatencycap-off` | `iolatencycap-off` | medium | — | Quitar el tope de espera de los discos SATA | Pone a 0 el valor IoLatencyCap del driver SATA de Windows, que viene en 500. Microsoft no explica qué hace. No afecta a los discos NVMe ni a los que usan el driver de Intel. Necesita reiniciar. | Por su nombre limita cuánto puede esperar una lectura; sin él, alguna podría tardar más con el disco muy ocupado. Si notas tirones, deshazlo. |
| `ip-helper-off` | `ip-helper-off` | medium | — | Desactivar el ayudante de IP | Desactiva el servicio que crea túneles IPv6 y avisa a los programas de los cambios de red. | Pueden fallar el chat de grupo de Xbox, algunas VPN y las redes de WSL. |
| `irq8-priority` | `irq8-priority` | low | — | Prioridad del reloj (IRQ8) | Escribe el valor IRQ8Priority, que muchos optimizadores incluyen para dar prioridad al reloj del sistema. Microsoft no lo documenta en ninguna versión de Windows. Necesita reiniciar. | Nada conocido. |
| `iscsi-off` | `iscsi-off` | low | `no-work` | Desactivar los discos iSCSI | Desactiva el servicio que conecta discos de un servidor a través de la red. | Los discos iSCSI de un NAS dejan de aparecer. Las carpetas compartidas normales siguen igual. |
| `kernel-worker-threads` | `kernel-worker-threads` | medium | — | Más hilos de trabajo del sistema | Añade 16 hilos a los que Windows usa para trabajos internos. Es un ajuste pensado para servidores con muchos discos. Necesita reiniciar. | Usa algo más de memoria del sistema y puede repartir peor el procesador. |
| `large-system-cache` | `large-system-cache` | medium | `ram-min-16`, `undo-only` | Caché de archivos grande | Retirada: es un ajuste para servidores de archivos y en juegos puede ir peor. Si la aplicaste antes, aquí puedes deshacerla. Da prioridad en la RAM a los archivos leídos antes que a los programas (LargeSystemCache). Es un ajuste para servidores de archivos. Solo con 16 GB de RAM o más. Necesita reiniciar. | Puede quitar memoria al juego y causar tirones. No recomendado. |
| `le-audio-info` | `le-audio-info` | low | — | Sonido estéreo con el micrófono abierto | Con auriculares Bluetooth LE Audio, el juego sigue sonando en estéreo y con buena calidad mientras hablas por el chat. Antes pasaba a mono. | Los auriculares, el Bluetooth del PC y sus drivers tienen que ser compatibles. Con cable sigue habiendo menos retardo. |
| `link-tracking-off` | `link-tracking-off` | low | `no-work` | Desactivar el seguimiento de accesos directos | Desactiva el servicio que apunta adónde se mueve cada archivo para arreglar los accesos directos rotos. | Si mueves un programa de carpeta, su acceso directo puede dejar de encontrarlo. |
| `list-effects-off` | `list-effects-off` | low | — | Quitar efectos del Explorador | Quita el recuadro translúcido al seleccionar, la sombra de los nombres del escritorio y la vista previa del escritorio. Se ve al volver a iniciar sesión. | Los nombres del escritorio se leen peor sobre un fondo claro. |
| `llmnr-off` | `llmnr-off` | low | — | Apagar LLMNR | Aplica la directiva oficial para que Windows no pregunte por nombres de equipos a toda la red local. | En alguna red de casa, un PC o disco de red puede no encontrarse por su nombre; por su IP sí. |
| `logon-blur-off` | `logon-blur-off` | low | — | Quitar el desenfoque al iniciar sesión | Muestra nítido el fondo de la pantalla de inicio de sesión, sin el efecto de cristal. | El fondo se ve nítido al escribir la contraseña. Solo cambia el aspecto. |
| `lossless-scaling-info` | `lossless-scaling-info` | low | — | Lossless Scaling | Programa de pago de Steam que añade fotogramas inventados entre los reales o agranda la imagen de un juego. | Ver más fotogramas no es responder antes: añade retardo y gasta gráfica. Mala idea en juegos competitivos. |
| `low-disk-warning-off` | `low-disk-warning-off` | low | — | Quitar el aviso de poco espacio | Windows deja de avisar cuando a un disco le queda poco espacio. | Puedes quedarte sin espacio sin enterarte, y Windows va mal con el disco lleno. |
| `low-latency-apps-on` | `low-latency-apps-on` | medium | — | Baja latencia al abrir programas | Lleva ese mismo impulso del procesador a cualquier programa que abras. Windows lo hace con todos: no deja elegir cuáles. Llegó con la actualización de agosto de 2026. Necesita reiniciar. | El interruptor no es oficial. Solo funciona si también tienes la baja latencia en Inicio y menús y la apertura rápida del Explorador. |
| `low-latency-shell-on` | `low-latency-shell-on` | medium | — | Baja latencia en Inicio y menús | Activa el perfil de baja latencia de Windows 11: el procesador sube a su velocidad máxima de uno a tres segundos al abrir Inicio, la búsqueda o un menú, y luego vuelve a la normal. Microsoft lo reparte poco a poco desde junio de 2026. Necesita reiniciar. | El interruptor no es oficial y Microsoft puede cambiarlo. Trae también otras novedades de junio de 2026. En un portátil a batería gasta un poco más. |
| `maintenance-extra-tasks-off` | `maintenance-extra-tasks-off` | low | — | Desactivar tareas de fondo poco útiles | Desactiva seis tareas: uso del disco, aviso de programas al inicio, avisos de ubicación y de mapas, y dos de red móvil. | Windows deja de avisar cuando un programa nuevo se añade al inicio. |
| `media-player-usage-off` | `media-player-usage-off` | low | — | Desactivar el seguimiento del Reproductor | El Reproductor de Windows Media clásico deja de enviar datos de uso a Microsoft. | No pierdes nada. No afecta a la app nueva Reproductor multimedia. |
| `media-sense-off` | `media-sense-off` | medium | `laptop-warn` | No reaccionar a cortes breves del cable | Windows deja de renovar la dirección de red cada vez que detecta que el cable se ha soltado un momento (Media Sense). Necesita reiniciar. | Si cambias de router o de red, Windows puede seguir con la dirección antigua y quedarse sin internet hasta que reconectes o reinicies. No lo uses en un portátil que cambia de red. |
| `memory-diagnostic-tasks-off` | `memory-diagnostic-tasks-off` | low | — | Apagar el diagnóstico automático de la RAM | Desactiva las tareas con las que Windows propone o prepara una prueba de memoria después de un fallo. Puedes seguir haciendo la prueba a mano desde Arreglos. | Si tu RAM empieza a fallar, Windows no te avisará. No recomendado si haces overclock de memoria. |
| `memory-legacy-info` | `memory-legacy-info` | low | — | Ajustes de memoria antiguos o de servidor | IoPageLockLimit y SecondLevelDataCache ya no hacen nada en Windows actual: el sistema calcula solo esos valores. LargeSystemCache está pensado para servidores de archivos y en juegos puede ir peor. Quitar la compresión de memoria hace que un PC con poca RAM use más el disco. OpTicX no los aplica. | Ninguno: es solo información, OpTicX no cambia nada. |
| `microsoft-data` | `web-language-off` | low | — | No dar tu lista de idiomas a las webs | Las páginas dejan de recibir la lista de idiomas de Windows. | Alguna web puede abrirse en otro idioma. Los navegadores con su propia lista no cambian. |
| `mmcss-games` | `mmcss-games` | low | `undo-only` | Más prioridad para los juegos (MMCSS) | Retirada: según Microsoft, «SFIO Priority» no se usa y «Priority» se ignora con la categoría High; la parte útil está ahora en «Prioridad alta para los hilos de juego registrados en MMCSS». Si la aplicaste antes, aquí puedes deshacerla. Da más prioridad de CPU y de disco a los juegos en el programador multimedia de Windows. | No pierdes nada visible. |
| `mmcss-games` | `mmcss-games-category` | medium | — | Prioridad alta para los hilos de juego registrados en MMCSS | Pone la categoría «High» en la tarea «Games» del programador multimedia de Windows. Solo afecta a juegos que registran sus hilos en esa tarea, que son pocos; en el resto no cambia nada. | Microsoft pensó esta categoría para audio profesional: puede quitar tiempo al sonido o al sistema y causar chasquidos. |
| `mmcss-myths-info` | `mmcss-myths-info` | low | — | Ajustes del programador multimedia que no hacen nada | Muchas guías cambian «GPU Priority», «SFIO Priority» o ponen «SystemResponsiveness» a 0. Según Microsoft, los dos primeros no se usan, y cualquier valor de SystemResponsiveness por debajo de 10 vuelve a 20, el de fábrica. Con la categoría «High», «Priority» se trata siempre como 2. OpTicX no los aplica. | Ninguno: es solo información, OpTicX no cambia nada. |
| `mobile-hotspot-off` | `mobile-hotspot-off` | low | — | Desactivar la zona con cobertura móvil | Desactiva el servicio que comparte la conexión de este PC con otros equipos por Wi-Fi. | No podrás usar el PC como punto Wi-Fi. |
| `modern-standby-off` | `modern-standby-off` | high | `laptop-warn` | Apagar la suspensión moderna | Pide a Windows que deje la suspensión moderna (S0), en la que el equipo sigue conectado, y use la clásica (S3) si tu BIOS la tiene. Necesita reiniciar. | Si tu BIOS no tiene la clásica, la opción Suspender desaparece. Comprueba que el PC se duerme y despierta antes de fiarte. |
| `mouse-high-rate-info` | `mouse-high-rate-info` | low | — | Ratones de muchos Hz sin tirones | Windows 11 trabaja menos con los ratones de 1000 Hz o más mientras juegas. Llegó con la actualización de julio de 2023. | A 4000 u 8000 Hz el procesador sigue trabajando bastante. Si tu juego se resiente, baja a 1000 Hz. |
| `mouse-stutter-fix-info` | `mouse-stutter-fix-info` | low | — | Arreglo de los tirones con el ratón | Microsoft corrigió un fallo de Windows 11 que daba tirones al mover el ratón en algunos juegos. Llega con la actualización de octubre de 2026. | Microsoft no dice qué juegos eran. Si los tirones siguen, la causa es otra. |
| `native-nvme-info` | `native-nvme-info` | low | — | Driver NVMe nativo | Windows Server 2025 trae un driver nuevo para SSD NVMe. En Windows 11 Microsoft no lo ofrece, y bloqueó el truco del registro que lo forzaba. OpTicX no lo activa. | Forzarlo puede dejar Windows sin arrancar o hacer que otros programas no vean el disco. Espera a que llegue oficialmente. |
| `network-myths-info` | `network-myths-info` | low | — | TCPNoDelay y DefaultTTL | Nagle lo desactiva cada juego en su propia conexión, no un valor del registro por tarjeta de red. DefaultTTL solo decide cuántos saltos aguanta un paquete y no cambia el ping. Además, casi todos los juegos competitivos usan UDP, donde ninguno de los dos actúa. OpTicX no los aplica. | Ninguno: es solo información, OpTicX no cambia nada. |
| `network-placebo-info` | `network-placebo-info` | low | — | Ajustes de red que no te dan nada | Otros programas cobran por esto y OpTicX no lo toca: «TCP Heuristics» ya está apagado en Windows actual; «Weak Host» es para servidores con varias redes; NDP y «Neighbor Cache» guardan direcciones de tu red local; y quitar las direcciones temporales de IPv6 solo te hace más fácil de rastrear. | Nada: solo es información. Para ver si algo mejora tu red, usa la prueba de la página Red antes y después. |
| `nfc-payments-off` | `nfc-payments-off` | low | `desktop-only` | Desactivar los pagos y el NFC | Desactiva el servicio de pagos por contacto, que solo usan los equipos con lector NFC. | No podrás usar un lector NFC con las apps de Windows. |
| `nic-interrupt-moderation-off` | `nic-interrupt-moderation-off` | medium | — | Avisar de cada paquete de red al momento | Apaga la moderación de interrupciones: la tarjeta deja de juntar varios paquetes antes de avisar al procesador. Solo en tarjetas que lo ofrecen. Reinicia el PC para que se note. | Más trabajo para el procesador, sobre todo al descargar: en uno justo puede costar FPS. No lo uses mientras emites. |
| `notepad-paint-ai-off` | `notepad-paint-ai-off` | low | — | Bloc de notas y Paint sin IA | Apaga las funciones de IA del Bloc de notas (reescribir y resumir) y de Paint (Cocreator, crear imágenes y relleno generativo). | No podrás usar esas funciones. Lo demás de las dos apps sigue igual. |
| `ntfs-memory-more` | `ntfs-memory-more` | medium | — | Dar más memoria al sistema de archivos | Sube el límite de memoria que NTFS usa para recordar los archivos abiertos (valor 2). Necesita reiniciar. | Quita memoria a lo demás, y Microsoft avisa de que puede bajar el rendimiento general. No lo uses con 8 GB o menos. |
| `nvidia-fps-cap` | `nvidia-fps-cap` | low | `nvidia` | NVIDIA: limitar los FPS a tu pantalla | Limita los FPS a 3 por debajo de los Hz que usa ahora tu pantalla más rápida: 141 en una de 144 Hz. Si cambias los Hz, vuelve a activarlo. Es el ajuste global del Panel de control de NVIDIA. | Nunca verás más FPS que ese límite. Sin pantalla de frecuencia variable, muchos jugadores competitivos prefieren no limitar. |
| `nvidia-hdcp-off` | `nvidia-hdcp-off` | high | `nvidia` | NVIDIA: desactivar HDCP | Desactiva la protección de copia entre la gráfica y el monitor. NVIDIA no documenta este valor. Necesita reiniciar. | Netflix, Disney+ y otros pueden bajar de calidad o no reproducir, y SteamVR puede no funcionar. |
| `nvidia-opengl-threads` | `nvidia-opengl-threads` | low | `nvidia` | NVIDIA: OpenGL en varios núcleos | Activa siempre la optimización de subprocesos para juegos OpenGL, como Minecraft Java. Es el ajuste global del Panel de control de NVIDIA. | Otros van peor o se cierran. Si pasa, desactívalo. |
| `nvidia-p0-force` | `nvidia-p0-force` | high | `nvidia`, `laptop-warn` | NVIDIA: forzar la frecuencia máxima | Impide que la gráfica baje de frecuencia cuando no trabaja. NVIDIA no documenta este valor y su efecto cambia según la gráfica y el driver. Necesita reiniciar. | Más calor, ruido y consumo todo el tiempo, también en el escritorio. En algunas gráficas fija la frecuencia base y rinde menos. Mal en portátiles. |
| `nvidia-power-saving-info` | `nvidia-power-saving-info` | high | `nvidia` | NVIDIA: quitar todo el ahorro de energía | Otros programas escriben valores internos del driver (RMElcg, RMBlcg, RMElpg, GC6, ASPM). NVIDIA no los documenta y no hemos podido comprobar qué hace cada uno, así que OpTicX no los cambia. Alternativa segura, con botón: «NVIDIA: preferir rendimiento máximo». | Más calor y consumo, y posibles cuelgues del driver, sobre todo en portátiles. |
| `nvidia-thermal-limit-info` | `nvidia-thermal-limit-info` | high | `nvidia` | NVIDIA: quitar el límite de temperatura | Otros programas dicen quitar el límite de temperatura desde el registro. No hay documentación ni forma de comprobarlo, así que OpTicX no lo cambia. El límite de la gráfica se ve y se baja en la página Overclock. | Es una protección: sin ella la gráfica puede apagarse, degradarse o estropearse. |
| `office-telemetry-off` | `office-telemetry-off` | low | — | Office: no enviar datos de diagnóstico | Aplica la directiva oficial para que Word, Excel y los demás no envíen datos de diagnóstico a Microsoft. | Office sigue enviando lo mínimo que necesita para funcionar. |
| `offline-files-off` | `offline-files-off` | low | `no-work` | Desactivar los archivos sin conexión | Desactiva los servicios que guardan copias de carpetas de empresa y las reparten entre equipos (BranchCache). | Las carpetas de red marcadas como sin conexión dejan de estar disponibles sin red. |
| `onedrive-startup` | `onedrive-startup-off` | low | — | Que OneDrive no arranque con Windows | Apaga el inicio automático de OneDrive con la misma marca que usa el Administrador de tareas. OneDrive sigue instalado y tus archivos no se tocan. Solo aparece si OneDrive arranca con Windows. | Tus archivos dejan de sincronizarse hasta que abras OneDrive tú mismo. Las carpetas Escritorio o Documentos guardadas en OneDrive no suben cambios mientras esté cerrado. |
| `onesettings-off` | `onesettings-off` | low | — | No descargar ajustes remotos de Microsoft | Impide que Windows pida al servicio OneSettings cambios de configuración a distancia. | Microsoft avisa de que las apps que usan ese servicio pueden dejar de funcionar. |
| `opera-gx-info` | `opera-gx-info` | low | — | Opera GX: fondo y aceleración | No conocemos una directiva oficial de Opera GX, así que se cambia en el navegador: Configuración, Avanzado, Sistema. GX Control, en la barra lateral, limita la memoria y el procesador que usa. | Sin aceleración, el vídeo usa más procesador. |
| `page-combining-off` | `page-combining-off` | low | `ram-min-16` | No unir páginas de memoria iguales | Windows busca cada cierto tiempo trozos iguales en la RAM y los junta para ahorrar espacio. Esto apaga esa búsqueda. Solo con 16 GB de RAM o más. Puede necesitar un reinicio. | Se usa algo más de RAM. Con poca memoria libre, perjudica. |
| `parental-controls-off` | `parental-controls-off` | low | `no-work` | Desactivar el control parental | Desactiva el servicio de control parental y las dos tareas que lo vigilan y sincronizan. | Los límites de Microsoft Family dejan de cumplirse en este PC. No lo uses en el PC de un menor. |
| `phone-service-off` | `phone-service-off` | low | — | Desactivar el servicio de teléfono | Desactiva el servicio que lleva las llamadas de telefonía dentro de Windows. | Las apps de llamadas que usen la telefonía de Windows y Enlace Móvil dejan de llamar. |
| `prefetcher-off` | `prefetcher-off` | medium | — | Desactivar la precarga de programas | Impide que Windows aprenda qué archivos usa cada programa para abrirlo antes (EnablePrefetcher). No toca el servicio SysMain, que tiene su propia opción. Necesita reiniciar. | Windows y los programas tardan más en abrirse, sobre todo con disco duro. No sube los FPS. |
| `program-compat-off` | `program-compat-off` | low | — | Desactivar el asistente de compatibilidad | Desactiva el servicio que vigila cada programa que abres para avisar de problemas con programas antiguos. | Windows deja de avisar y de proponer arreglos cuando un programa o un juego antiguo falla. |
| `remote-app-install-off` | `remote-app-install-off` | low | — | Desactivar la instalación de apps a distancia | Desactiva el servicio que instala apps cuando lo pides desde la web de Microsoft Store en otro equipo. | Las apps de la Store solo se podrán instalar desde este PC. |
| `remote-assistance-off` | `remote-assistance-off` | low | `no-work` | Desactivar la Asistencia remota | Impide pedir ayuda a otra persona para que controle este PC con la Asistencia remota de Windows. | Quien te ayude tendrá que usar otro programa, como Asistencia rápida. |
| `reopen-after-update-off` | `reopen-after-update-off` | low | — | No iniciar sesión solo tras actualizar | Tras reiniciar por una actualización, Windows espera a que entres tú en vez de abrir tu sesión por detrás. | La primera entrada después de actualizar tarda un poco más. |
| `ryzen-branch-info` | `ryzen-branch-info` | low | `cpu-amd` | Más rendimiento en AMD Ryzen | Solo para procesadores AMD Ryzen: Windows aprovecha mejor cómo el procesador adivina el siguiente paso. Viene en 24H2 y llegó a 23H2 en agosto de 2024. | En Intel no cambia nada, y no todos los juegos lo notan. |
| `scanner-services-off` | `scanner-services-off` | low | — | Desactivar los servicios de escáner | Desactiva los servicios que hablan con escáneres y algunas cámaras de fotos. | No podrás escanear ni importar fotos de algunas cámaras. |
| `scheduled-diagnosis-off` | `scheduled-diagnosis-off` | low | — | Desactivar el diagnóstico programado | Desactiva la tarea que cada cierto tiempo busca y arregla problemas de Windows por su cuenta. | Windows deja de quitar accesos rotos y de corregir la hora o los iconos en ese repaso. |
| `scheduler-quantum-info` | `scheduler-quantum-info` | low | — | Win32PrioritySeparation | Decide cuánto tiempo seguido usa el procesador cada programa y cuánto se favorece la ventana activa. En Windows de escritorio, el valor de fábrica (2) ya da turnos cortos, variables y el triple de tiempo a la ventana activa, lo mismo que el 38 que recomiendan muchas guías. Por eso OpTicX no lo cambia. | Ninguno: es solo información, OpTicX no cambia nada. |
| `security-notifications-off` | `security-notifications-off` | high | — | Ocultar los avisos de Seguridad de Windows | Aplica la directiva que oculta todos los avisos de Seguridad de Windows, también los importantes. | No te enterarás de que hay un virus o de que el antivirus está apagado. |
| `sensors-off` | `sensors-off` | low | `desktop-only` | Desactivar los sensores | Desactiva los servicios de sensores de giro, luz y presencia, que un PC de sobremesa no tiene. | El brillo y el giro automáticos dejan de funcionar en una pantalla que los tenga. |
| `setup-reminders-off` | `setup-reminders-off` | low | — | Quitar «Terminar de configurar el PC» | Quita la pantalla que a veces sale al iniciar sesión para ofrecerte servicios de Microsoft. | Windows ya no te recuerda las opciones de Microsoft que dejaste sin configurar. Siguen en Configuración. |
| `shader-delivery-info` | `shader-delivery-info` | low | — | Sombreadores ya preparados (Advanced Shader Delivery) | La app Xbox descarga el juego con los sombreadores ya preparados para tu gráfica. No hay interruptor: actualiza Windows, la app Xbox y el driver. Funciona en gráficas AMD, Intel, NVIDIA y Qualcomm compatibles. | Solo con juegos preparados y descargados de la Tienda o la app Xbox. Steam y Epic aún no lo tienen. |
| `shortcut-search-off` | `shortcut-search-off` | low | — | No buscar accesos directos rotos | Si un acceso directo no encuentra su programa, Windows no se pone a buscarlo por el disco ni por la red. | Los accesos directos de programas movidos no se arreglan solos. |
| `shutdown-timeouts-info` | `shutdown-timeouts-info` | low | — | Tiempos de espera al apagar | WaitToKillServiceTimeout ya es de unos 5 segundos en Windows 10 y 11. Bajarlo más puede cortar servicios antes de que guarden. AutoEndTasks cierra los programas sin preguntarte si quieres guardar. OpTicX no los aplica desde los perfiles. | Ninguno: es solo información, OpTicX no cambia nada. |
| `small-extras` | `keyboard-delay-short` | low | — | Repetición de teclas más rápida al escribir | Acorta la espera antes de que una tecla mantenida se repita (de unos 500 ms a unos 250 ms). Solo cambia la sensación al escribir: los juegos leen la pulsación, no la repetición, así que no da FPS ni menos latencia. Se nota al volver a iniciar sesión. | Es más fácil repetir una letra sin querer. |
| `small-extras` | `nagle-off` | low | `undo-only` | Desactivar el algoritmo de Nagle | Retirada: TCPNoDelay por tarjeta de red no está documentado para Windows actual; la parte documentada está ahora en «Confirmar al instante los paquetes TCP». Si la aplicaste antes, aquí puedes deshacerla. Hace que Windows envíe cada paquete TCP al momento y confirme cada uno recibido, en vez de agruparlos. Se aplica en cada tarjeta de red con dirección. Puede bajar algo el retardo en juegos antiguos; la mayoría de juegos actuales ya lo hacen por su cuenta. | Más paquetes pequeños en la red; en descargas grandes no ganas nada. Un adaptador que conectes después no lo recibe hasta que vuelvas a aplicarlo. |
| `small-extras` | `ndu-off` | low | — | Apagar el contador de uso de datos | Desactiva el driver que cuenta cuántos datos gasta cada programa (Ndu). No mejora los FPS ni el ping; sirve si sospechas que ese driver gasta memoria con tu tarjeta de red. Necesita reiniciar. | Configuración deja de mostrar el uso de datos y los límites de datos dejan de funcionar. |
| `small-extras` | `tcp-ack-immediate` | low | — | Confirmar al instante los paquetes TCP | Hace que Windows confirme cada paquete TCP recibido sin esperar al siguiente. Solo cambia algo en juegos que usan TCP; la mayoría de shooters usan UDP y no lo notan. | Un poco más de tráfico de confirmaciones. Microsoft no recomienda cambiarlo sin estudiar la red. |
| `smart-card-off` | `smart-card-off` | low | `no-work` | Desactivar las tarjetas inteligentes | Desactiva los tres servicios que leen tarjetas con chip, como el DNI electrónico o una tarjeta de empresa. | No podrás usar el DNI electrónico, certificados en tarjeta ni algunas llaves USB de firma. |
| `smb-throttling-off` | `smb-throttling-off` | low | — | Copiar más rápido desde un NAS | Quita el freno que Windows pone a las copias por red cuando la conexión tarda en responder. Necesita reiniciar. | Una copia grande puede ocupar toda la conexión mientras dura. |
| `specialk-info` | `specialk-info` | high | — | Special K | Programa gratuito que se mete en el juego para añadir HDR, limitar los FPS y hacerlos más regulares. OpTicX no lo instala dentro de ningún juego: lo haces tú con su programa oficial. | Puede costarte la cuenta: los anticheats pueden tomarlo por trampas. Nunca en juegos en línea, aunque solo juegues su modo historia. |
| `speech-updates-off` | `speech-updates-off` | low | — | No actualizar los modelos de voz | Windows deja de descargar versiones nuevas de su reconocimiento y síntesis de voz. | El dictado y el Narrador se quedan con la versión que ya tienen. |
| `storage-sense-off` | `storage-sense-off` | low | — | Desactivar el sensor de almacenamiento | Impide que Windows borre archivos temporales y vacíe la papelera por su cuenta. | Si te queda poco espacio, tendrás que limpiar tú. |
| `store-auto-update-off` | `store-auto-update-off` | medium | — | Microsoft Store: sin actualizaciones automáticas | Activa la directiva oficial que impide a la Tienda descargar e instalar actualizaciones de apps por su cuenta. La Tienda sigue abriendo e instalando, y puedes actualizar a mano desde su página de descargas. | Las apps y los juegos de la Tienda y Xbox se quedan en su versión, sin arreglos de seguridad, hasta que los actualices tú. Algún juego en línea puede pedir la versión nueva para entrar. |
| `svchost-split` | `svchost-split` | low | `ram-min-16` | Agrupar servicios en menos procesos svchost | Con 16 GB de RAM o más, Windows reparte los servicios en muchos procesos svchost. Este ajuste hace que los agrupe en menos: menos procesos y algo menos de memoria. El beneficio es pequeño. Solo es un interruptor de la app; ningún perfil lo aplica. | Pierdes aislamiento: si un servicio falla, puede arrastrar a otros de su mismo grupo. Con 8 GB o menos no se ofrece, porque Windows ya los agrupa. |
| `taskbar-clean` | `taskbar-clean` | low | — | Barra de tareas más limpia | Quita el botón de Vista de tareas y deja el buscador como un icono. | Vista de tareas sigue en Win + Tab. |
| `tcp-autotuning-off` | `tcp-autotuning-off` | high | — | Fijar la ventana de descarga TCP | Impide que Windows amplíe la cantidad de datos que acepta de golpe en cada descarga (autotuning). | Las descargas pueden caer mucho con una conexión rápida. No recomendado. |
| `tcp-ecn-on` | `tcp-ecn-on` | medium | — | Aviso de congestión de red (ECN) | Permite que los routers avisen de que la red está llena antes de empezar a perder datos (ECN). | Con algún router antiguo, ciertas páginas o servicios pueden dejar de conectar. Si pasa, desactívalo. |
| `tcp-legacy-info` | `tcp-legacy-info` | low | — | TCP Chimney, un ajuste retirado | Microsoft retiró TCP Chimney y Windows lo trae apagado. Los programas que prometen optimizarlo apagan algo que ya está apagado, así que OpTicX no lo toca. | Nada: solo es información. |
| `tcp-rsc-off` | `tcp-rsc-off` | medium | — | No agrupar los datos recibidos (RSC) | Windows deja de juntar varios paquetes TCP antes de procesarlos (RSC). Es un ajuste de Windows: no toca las funciones de la tarjeta de red. | Más trabajo para el procesador y descargas grandes algo más lentas. |
| `tcp-timestamps-on` | `tcp-timestamps-on` | low | — | Marcas de tiempo TCP siempre activas | Añade la hora a todos los paquetes TCP. De fábrica, Windows 11 solo las usa cuando las pide el otro equipo. | Unos bytes más por paquete, y el otro equipo puede estimar cuánto lleva encendido el PC. |
| `teredo-off` | `teredo-off` | medium | — | Desactivar los túneles Teredo | Pone en desactivado Teredo, que mete tráfico IPv6 dentro de IPv4 para atravesar el router. Necesita reiniciar. | El chat de grupo y algunas partidas de la app Xbox usan Teredo y pueden dejar de conectar. |
| `thumbnails-off` | `thumbnails-off` | low | — | Mostrar iconos en vez de miniaturas | El Explorador enseña el icono del archivo en vez de crear una miniatura de cada foto y vídeo. | No verás el contenido de fotos y vídeos sin abrirlos. |
| `timer-resolution` | `global-timer-resolution` | low | `undo-only` | Resolución del temporizador para todo el sistema | Retirada: Windows reparte la resolución del temporizador por programa desde la versión 2004, y forzarla para todo el sistema gasta más batería sin dar FPS. Si la aplicaste antes, aquí puedes deshacerla. En Windows 11, la resolución fina del temporizador que pide un juego vuelve a aplicarse a todo el sistema, como en versiones antiguas de Windows. | Algo más de consumo de energía. |
| `timer-resolution-info` | `timer-resolution-info` | low | — | Resolución del temporizador | Desde Windows 10 2004, cada programa pide su propia resolución del temporizador y no afecta a los demás; desde Windows 11, un programa minimizado o tapado no la tiene garantizada. Los juegos que la necesitan ya la piden. Forzarla para todo el sistema gasta más batería y no da FPS. OpTicX no lo hace. | Ninguno: es solo información, OpTicX no cambia nada. |
| `timers` | `bcd-dynamic-tick-off` | high | `laptop-warn` | Temporizador sin pausas en reposo | Impide que Windows detenga su temporizador cuando el procesador descansa (disabledynamictick). Solo puede haber un ajuste de temporizador activo: si tenías otro, OpTicX lo deshace antes. Necesita reiniciar. | Más consumo en reposo y menos batería; puede afectar a la suspensión. Si el PC no arrancara bien, en la consola de recuperación de Windows: bcdedit /deletevalue {default} disabledynamictick. |
| `timers` | `bcd-platform-clock` | high | — | Usar el reloj de la placa (HPET) | Obliga a Windows a usar el reloj de la placa en lugar del que lleva el procesador (useplatformclock). Solo puede haber un ajuste de temporizador activo: si tenías otro, OpTicX lo deshace antes. Necesita reiniciar. | Lo esperable en un PC moderno es que vaya peor: leer ese reloj es más lento y puede bajar los FPS. No recomendado. Si el PC no arrancara bien, en la consola de recuperación de Windows: bcdedit /deletevalue {default} useplatformclock. |
| `timers` | `bcd-platform-tick` | high | — | Usar el pulso de la placa | Obliga a Windows a marcar su ritmo con el temporizador de la placa (useplatformtick). Solo puede haber un ajuste de temporizador activo: si tenías otro, OpTicX lo deshace antes. Necesita reiniciar. | Puede empeorar la fluidez o la precisión del temporizador; compruébalo en Diagnóstico antes y después. Si el PC no arrancara bien, en la consola de recuperación de Windows: bcdedit /deletevalue {default} useplatformtick. |
| `uac-off` | `uac-off` | high | — | Desactivar UAC por completo | Desactiva el Control de cuentas de usuario (EnableLUA = 0): en una cuenta de administrador, todos los programas se ejecutan como administrador sin preguntar. Necesita reiniciar. | Las apps de la Tienda (app Xbox, Game Pass, Calculadora, Fotos…) pueden negarse a abrir. Cualquier programa, también un malware, tiene control total del PC. No mejora el rendimiento en juegos. |
| `ultimate-performance-plan` | `ultimate-performance-plan` | medium | `laptop-warn` | Plan «Máximo rendimiento» de Windows | Activa una copia del plan oculto de Microsoft «Máximo rendimiento» (Ultimate Performance). Si usas el OpTicXit Power plan, OpTicX lo deshace antes: solo puede haber un plan activo. Al desactivarlo se borra la copia y vuelve el plan anterior. | Más consumo y calor; en portátiles, menos batería. Algunos equipos no lo permiten. |
| `upnp-discovery-off` | `upnp-discovery-off` | medium | — | Dejar de buscar aparatos en la red | Desactiva los servicios que buscan televisores, altavoces y otros aparatos UPnP de tu casa. | No podrás enviar vídeo a la tele desde Windows, y algún juego puede no abrir puertos en el router por su cuenta (NAT estricta). |
| `wifi` | `wifi-off` | medium | — | Desactivar el Wi-Fi | Desactiva el servicio Configuración automática de WLAN (WlanSvc): Windows deja de buscar y usar redes Wi-Fi. Solo es un interruptor de la app; ningún perfil lo aplica. | Sin Wi-Fi: si el PC solo se conecta por Wi-Fi, te quedas sin internet hasta volver a activarlo desde la app. Tampoco puedes compartir la conexión como zona Wi-Fi. |
| `wifi-hotspots-off` | `wifi-hotspots-off` | low | — | No conectar a redes Wi-Fi sugeridas | Impide que Windows se conecte por su cuenta a redes Wi-Fi abiertas que Microsoft sugiere. | Tendrás que elegir a mano las redes abiertas. |
| `windowed-vrr-on` | `windowed-vrr-on` | low | — | Frecuencia variable en más juegos | Activa la frecuencia variable de Windows en juegos DirectX 11 que no la usan por su cuenta. Es el mismo interruptor de Configuración, Pantalla, Gráficos. Se nota al volver a abrir el juego. | Solo sirve con una pantalla G-Sync, FreeSync o de frecuencia variable. Alguna pantalla puede parpadear. |
| `wireless-display-off` | `wireless-display-off` | low | — | Desactivar las pantallas inalámbricas | Desactiva el servicio que conecta el PC con pantallas y bases por Wi-Fi (Miracast). | No podrás enviar la pantalla a una tele por Miracast. |
| `wpbt-off` | `wpbt-off` | medium | — | Impedir que la placa instale programas | Algunas placas meten su programa (Armoury Crate, por ejemplo) cada vez que arranca Windows, aunque lo borres. Esto hace que Windows no lo ejecute. | Pierdes las funciones que dependan de él, como el antirrobo de algunos portátiles. No quita lo que ya esté instalado. |
| `wu-off` | `wu-off` | high | — | Desactivar Windows Update por completo | Desactiva los servicios Windows Update (wuauserv) y Orquestador de actualizaciones (UsoSvc), y pausa las actualizaciones hasta 2099. No busca, descarga ni instala nada, tampoco a mano. Necesita reiniciar. | No llega ningún parche, ni siquiera a mano, hasta que lo reviertas. La Tienda y Game Pass pueden dejar de instalar y actualizar juegos: si los usas, elige la otra opción, que los respeta. El servicio de reparación de Windows Update (WaaSMedicSvc) está protegido y no se toca: si Windows vuelve a activar los servicios, la app lo muestra como «Revertido por Windows»; para que ni así encuentre nada, activa también la opción que respeta la Tienda. En Recuperación tampoco funciona «Corregir problemas con Windows Update». |
| `wu-off-keep-store` | `wu-off-keep-store` | high | — | Desactivar Windows Update sin tocar la Tienda ni Xbox | Windows busca sus actualizaciones en un servidor que no existe, así que no encuentra ni instala ninguna. No apaga ningún servicio: la Tienda, Xbox y Game Pass usan otra dirección y siguen instalando y actualizando. Necesita reiniciar. | No llega ningún parche de seguridad de Windows hasta que lo reviertas. Las firmas de Defender pueden tardar más en llegar. Configuración dirá que tu organización gestiona las actualizaciones. En Windows Home puede no respetarse. |
| `xbox-mode-on` | `xbox-mode-on` | low | — | Modo Xbox | Pone la app Xbox como pantalla principal de juego, a pantalla completa y pensada para mando. Es la opción Modo Xbox de Configuración, Juegos. Se entra con Win + F11. | Necesita la app Xbox y solo está en algunos países: en el resto no hace nada. |
| `xbox-services-off` | `xbox-services-off` | medium | — | Desactivar los servicios de Xbox | Desactiva los cuatro servicios de Xbox (cuenta, partidas guardadas, red y mandos) y la tarea que sube las partidas. | Dejan de funcionar Game Pass, la app Xbox y los juegos que entran con cuenta de Xbox, como Minecraft o Forza. Algunos mandos de Xbox pierden funciones. |

## Fuentes

- `ads-suggestions-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy, https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `audio-ducking-off`: https://learn.microsoft.com/windows/win32/coreaudio/stream-attenuation, https://learn.microsoft.com/answers/questions/3777676/
- `background-apps-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy
- `defrag-schedule-on`: https://learn.microsoft.com/windows-server/administration/windows-commands/defrag
- `menu-delay-short`: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa
- `startup-delay-off`: https://learn.microsoft.com/windows/win32/setupapi/run-and-runonce-registry-keys
- `trim-on`: https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-behavior
- `fso-off`: https://devblogs.microsoft.com/directx/demystifying-full-screen-optimizations/
- `nvidia-highest-refresh`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `nvidia-shader-cache-max`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `windowed-games-on`: https://support.microsoft.com/windows/optimizations-for-windowed-games-in-windows-11-3f006843-2c7e-4ed0-9a5e-f9389e535952
- `gamedvr-off`: https://learn.microsoft.com/gaming/game-bar/, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-applicationmanagement
- `hags-on`: https://devblogs.microsoft.com/directx/hardware-accelerated-gpu-scheduling/
- `maintenance-wake-off`: https://learn.microsoft.com/windows/win32/taskschd/task-maintenance
- `activity-history-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `edge-telemetry-off`: https://learn.microsoft.com/deployedge/microsoft-edge-policies
- `experimentation-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-system
- `feedback-requests-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `quality-tasks-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `tailored-experiences-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `tip-notifications-off`: https://support.microsoft.com/windows
- `usage-insights-off`: https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization
- `mpo-off`: https://learn.microsoft.com/windows-hardware/drivers/display/multiplane-overlay-support
- `network-throttling-off`: https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service
- `opticx-power-plan`: https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options, https://www.notebookcheck.net/AMD-Ryzen-9-9950X3D-Review-Ryzen-7-9800X3D-levels-of-gaming-performance-and-power-efficiency-for-50-markup-over-the-Ryzen-9-9950X.976049.0.html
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
- `cpu-boost-epp`: https://learn.microsoft.com/windows-hardware/customize/power-settings/options-for-perf-state-engine-perfenergypreference
- `cpu-parking-off`: https://learn.microsoft.com/windows-hardware/customize/power-settings/options-for-core-parking-cpmincores, https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-processor-power-management-options, https://www.notebookcheck.net/AMD-Ryzen-9-9950X3D-Review-Ryzen-7-9800X3D-levels-of-gaming-performance-and-power-efficiency-for-50-markup-over-the-Ryzen-9-9950X.976049.0.html
- `delivery-optimization-off`: https://learn.microsoft.com/windows/deployment/do/waas-delivery-optimization-reference
- `fth-off`: https://learn.microsoft.com/windows/win32/win7appqual/fault-tolerant-heap
- `amd-graphics-performance`: https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-power-settings
- `intel-graphics-performance`: https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-power-settings
- `nvidia-low-latency`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `nvidia-max-performance`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `nvidia-texture-performance`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `hibernation-off`: https://learn.microsoft.com/troubleshoot/windows-client/setup-upgrade-and-drivers/disable-and-re-enable-hibernation
- `mouse-accel-off`: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa
- `nic-power-off`: https://learn.microsoft.com/answers/questions/1233821/how-to-turn-off-allow-this-computer-to-turn-off-th
- `ntfs-8dot3-off`: https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-8dot3name
- `ntfs-last-access-off`: https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-behavior
- `nvidia-ansel-off`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `nvidia-min-quality`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `power-hidden-visible`: https://learn.microsoft.com/windows/win32/api/powrprof/nf-powrprof-powerwritesettingattributes
- `cloud-search-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search
- `online-speech-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy
- `typing-data-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-textinput
- `voice-activation-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy
- `widgets-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-newsandinterests
- `print-spooler-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `services-unused-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `sleep-study-off`: https://learn.microsoft.com/windows-hardware/design/device-experiences/modern-standby-sleep-study, https://learn.microsoft.com/windows/win32/wes/eventmanifestschema-channeltype-complextype
- `discord-gpu-off`: https://support.discord.com/
- `sticky-keys-off`: https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-stickykeys
- `diagtrack-off`: https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization, https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `telemetry-tasks-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `usb-pcie-power-off`: https://learn.microsoft.com/windows-hardware/drivers/usbcon/usb-selective-suspend, https://learn.microsoft.com/windows-hardware/customize/power-settings/pci-express-settings-link-state-power-management
- `nvidia-vsync-off`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `windows-ai-off`: https://learn.microsoft.com/windows/client-management/manage-recall
- `browsers-background-off`: https://learn.microsoft.com/deployedge/microsoft-edge-policies, https://chromeenterprise.google/policies/
- `nvme-power-saving-off`: https://learn.microsoft.com/windows-hardware/customize/power-settings/disk-settings-nvme-power-state-transition-latency-tolerance
- `power-throttling-off`: https://learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessinformation
- `cpu-mitigations-off`: https://support.microsoft.com/help/4073119
- `defender-game-exclusions`: https://learn.microsoft.com/defender-endpoint/microsoft-defender-antivirus-exclusions-configure
- `appx-copilot`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-devhome`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-linkedin`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-power-automate`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `wsearch-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `settings-sync-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `sysmain-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `vbs-hvci-off`: https://learn.microsoft.com/windows/security/hardware-security/enable-virtualization-based-protection-of-code-integrity
- `animations-off`: https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-animationinfo
- `transparency-off`: https://support.microsoft.com/windows
- `cpu-idle-off`: https://learn.microsoft.com/previous-versions/mt422913(v=vs.85), https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-processor-power-management-options
- `discord-low-priority`: https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities
- `hypervisor-off`: https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set
- `reserved-storage-off`: https://learn.microsoft.com/windows-hardware/manufacture/desktop/reserved-storage
- `smartscreen-off`: https://learn.microsoft.com/windows/security/operating-system-security/virus-and-threat-protection/microsoft-defender-smartscreen/available-settings
- `uac-no-prompt`: https://learn.microsoft.com/windows/security/application-security/application-control/user-account-control/settings-and-configuration
- `usb-device-power-off`: https://learn.microsoft.com/windows-hardware/drivers/usbcon/usb-selective-suspend, https://learn.microsoft.com/windows-hardware/drivers/wdf/user-control-of-device-idle-and-wake-behavior
- `xhci-msi-affinity`: https://learn.microsoft.com/windows-hardware/drivers/kernel/enabling-message-signaled-interrupts-in-the-registry, https://learn.microsoft.com/windows-hardware/drivers/kernel/interrupt-affinity-and-priority
- `wu-manual`: https://learn.microsoft.com/windows/deployment/update/waas-wu-settings
- `settings-hide-security`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-settings, https://learn.microsoft.com/windows/apps/develop/launch/launch-settings-app
- `amd-software-info`: https://www.amd.com/en/products/software/adrenalin.html, https://gpuopen.com/manuals/adlx/
- `amd-ulps-off`: https://www.amd.com/en/support
- `app-archiving-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-applicationmanagement
- `app-inventory-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-appcompat, https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `app-launch-tracking-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-startmenu
- `appx-outlook`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-phone-link`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `appx-m365-copilot`: https://learn.microsoft.com/powershell/module/appx/remove-appxpackage
- `auto-hdr-on`: https://support.microsoft.com/en-us/windows/hardware/display-graphics/use-auto-hdr-for-better-gaming-in-windows
- `auto-sr-info`: https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/
- `autoplay-off`: https://learn.microsoft.com/windows/win32/shell/autoplay-reg, https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `bluetooth-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `brave-extras-off`: https://support.brave.app/hc/en-us/articles/360039248271-Group-Policy
- `brave-gpu-off`: https://support.brave.app/hc/en-us/articles/360039248271-Group-Policy
- `cellular-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `chrome-ai-model-off`: https://chromeenterprise.google/policies/gen-ai-local-foundational-model-settings/
- `chrome-gpu-off`: https://chromeenterprise.google/policies/
- `chrome-memory-saver-on`: https://chromeenterprise.google/policies/high-efficiency-mode-enabled/
- `clipboard-history-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience
- `contacts-services-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services, https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `cross-device-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `cross-device-resume-off`: https://support.microsoft.com/windows
- `dangerous-tweaks-info`: https://learn.microsoft.com/windows-hardware/drivers/display/timeout-detection-and-recovery
- `defender-realtime-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-defender, https://learn.microsoft.com/defender-endpoint/tamper-protection-overview
- `defender-remove`: https://learn.microsoft.com/defender-endpoint/tamper-protection-overview, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-defender
- `defender-scheduled-scans-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-defender
- `folder-type-fixed`: https://learn.microsoft.com/windows/win32/shell/how-to-implement-custom-verbs-for-folders-through-desktop-ini
- `snap-popups-off`: https://support.microsoft.com/windows/snap-your-windows-885a9b1e-a983-a3b1-16cd-c531795e6241
- `start-recommendations-off`: https://support.microsoft.com/windows/customize-the-windows-start-menu-9ea90c77-5bc6-43e2-a6b1-9b9d2ed8d2a9
- `taskbar-end-task`: https://learn.microsoft.com/windows/advanced-settings/
- `device-encryption-off`: https://learn.microsoft.com/windows/security/operating-system-security/data-protection/bitlocker/
- `device-metadata-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-deviceinstallation, https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `devices-timers-off`: https://learn.microsoft.com/windows-hardware/drivers/devtest/pnputil-command-syntax
- `devices-unused-off`: https://learn.microsoft.com/windows-hardware/drivers/devtest/pnputil-command-syntax
- `directstorage-info`: https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/
- `disable-paging-executive`: https://learn.microsoft.com/windows/win32/api/evntrace/ns-evntrace-enable_trace_parameters
- `dma-protection-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-dmaguard
- `dns-cloudflare`: https://developers.cloudflare.com/1.1.1.1/, https://learn.microsoft.com/windows-server/networking/technologies/netsh/netsh-contexts
- `dns-google`: https://developers.google.com/speed/public-dns/docs/using, https://learn.microsoft.com/windows-server/networking/technologies/netsh/netsh-contexts
- `dns-quad9`: https://www.quad9.net/service/service-addresses-and-features, https://learn.microsoft.com/windows-server/networking/technologies/netsh/netsh-contexts
- `drag-outline-on`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `dxvk-info`: https://github.com/doitsujin/dxvk
- `dynamic-lighting-off`: https://support.microsoft.com/windows/control-dynamic-lighting-devices-in-windows-8e8f22e3-e820-476c-8f9d-9ffc7b6ffcd2
- `dynamic-refresh-info`: https://support.microsoft.com/windows/change-the-refresh-rate-on-your-monitor-in-windows-c8ea729e-0678-015c-c415-f806f04aae5a
- `edge-ai-extras-off`: https://learn.microsoft.com/deployedge/microsoft-edge-policies/composeinlineenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/edgehistoryaisearchenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/builtinaiapisenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/sharebrowsinghistorywithcopilotsearchallowed
- `edge-copilot-off`: https://learn.microsoft.com/deployedge/microsoft-edge-policies/copilotaddressbarsuggestionsenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/commercialcopilotcontextmenuenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/copilotpagecontext, https://learn.microsoft.com/deployedge/microsoft-edge-policies/genailocalfoundationalmodelsettings
- `edge-extras-off`: https://learn.microsoft.com/deployedge/microsoft-edge-policies/hubssidebarenabled, https://learn.microsoft.com/deployedge/microsoft-edge-browser-policies/edgeshoppingassistantenabled, https://learn.microsoft.com/deployedge/microsoft-edge-browser-policies/visualsearchenabled
- `edge-gpu-off`: https://learn.microsoft.com/deployedge/microsoft-edge-policies
- `edge-network-less`: https://learn.microsoft.com/deployedge/microsoft-edge-policies/networkpredictionoptions, https://learn.microsoft.com/deployedge/microsoft-edge-policies/edgeassetdeliveryserviceenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/tabservicesenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/alternateerrorpagesenabled
- `edge-preload-off`: https://learn.microsoft.com/deployedge/microsoft-edge-policies/NewTabPagePrerenderEnabled
- `edge-quiet`: https://learn.microsoft.com/deployedge/microsoft-edge-policies/newtabpagecontentenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/showmicrosoftrewards, https://learn.microsoft.com/deployedge/microsoft-edge-policies/spotlightexperiencesandrecommendationsenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/showrecommendationsenabled, https://learn.microsoft.com/deployedge/microsoft-edge-policies/microsoft365copilotchaticonenabled
- `edge-sleeping-tabs-fast`: https://learn.microsoft.com/deployedge/microsoft-edge-policies/sleepingtabstimeout
- `edge-sleeping-tabs-on`: https://learn.microsoft.com/deployedge/microsoft-edge-browser-policies/sleepingtabsenabled
- `edge-update-manual`: https://learn.microsoft.com/deployedge/microsoft-edge-update-policies
- `edge-update-off`: https://learn.microsoft.com/deployedge/microsoft-edge-update-policies
- `error-reporting-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `event-processor-off`: https://learn.microsoft.com/windows-hardware/design/device-experiences/modern-standby
- `explorer-fast-start-on`: https://allthings.how/vivetool-codes-for-hidden-windows-11-features/, https://www.techpowerup.com/350444/microsoft-improves-file-explorer-launch-speed-in-windows-11
- `explorer-preload-on`: https://www.askvg.com/how-to-enable-or-disable-file-explorer-preloading-in-windows-11/
- `explorer-recents-off`: https://support.microsoft.com/windows/file-explorer-in-windows-ef370130-1cca-9dc5-e0df-2f7416fe1cb1
- `explorer-this-pc`: https://learn.microsoft.com/windows/win32/shell/app-registration
- `fast-shutdown`: https://learn.microsoft.com/previous-versions/windows/it-pro/windows-2000-server/cc978624(v=technet.10)
- `fast-startup-off`: https://learn.microsoft.com/windows-hardware/drivers/kernel/distinguishing-fast-startup-from-wake-from-hibernation
- `feature-internet-printing-off`: https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism
- `feature-powershell2-off`: https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism
- `feature-print-pdf-off`: https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism
- `feature-workfolders-off`: https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism, https://learn.microsoft.com/windows-server/storage/work-folders/work-folders-overview
- `feature-xps-off`: https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism
- `file-extensions-visible`: https://learn.microsoft.com/windows/win32/shell/app-registration
- `file-sharing-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `font-download-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration, https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `win32-priority`: https://learn.microsoft.com/windows/win32/cimwin32prov/win32-operatingsystem, https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities
- `frame-limit-info`: https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/
- `game-mode-info`: https://support.xbox.com/help/games-apps/game-setup-and-play/use-game-mode-gaming-on-pc
- `game-mode-off`: https://support.xbox.com/help/games-apps/game-setup-and-play/use-game-mode-gaming-on-pc
- `gamebar-capture-service-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services, https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `geolocation-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `gpu-preemption-off`: https://learn.microsoft.com/windows-hardware/drivers/display/debugging-tips-for-wddm-drivers
- `hybrid-laptop-info`: https://devblogs.microsoft.com/directx/optimizing-hybrid-laptop-performance-with-cross-adapter-scan-out-caso/
- `icmp-hardening`: https://learn.microsoft.com/powershell/module/nettcpip/set-netipv4protocol
- `input-myths-info`: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa
- `insider-service-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `intel-apo-info`: https://www.intel.com/content/www/us/en/support/articles/000095419/processors.html, https://www.intel.com/content/www/us/en/support/articles/000098240/processors.html
- `intel-bot-info`: https://www.intel.com/content/www/us/en/support/articles/000102604/processors.html
- `intel-hybrid-info`: https://cdrdv2-public.intel.com/685865/211112_Hybrid_WP_2_Developing_v1.2.pdf
- `intel-software-info`: https://www.intel.com/content/www/us/en/download-center/home.html
- `intel-ultra200-info`: https://www.club386.com/intel-core-ultra-200s-cpus-now-perform-as-intended-with-new-fixes/
- `intel-vmin-info`: https://www.tomshardware.com/pc-components/cpus/raptor-lake-instability-saga-continues-as-intel-releases-0x12f-update-to-fix-vmin-instability
- `inventory-service-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `iolatencycap-off`: https://learn.microsoft.com/windows-hardware/drivers/storage/registry-entries-for-scsi-miniport-drivers
- `ip-helper-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `irq8-priority`: https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities
- `iscsi-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `kernel-worker-threads`: https://learn.microsoft.com/windows-server/administration/performance-tuning/role/file-server/
- `large-system-cache`: https://learn.microsoft.com/previous-versions/windows/it-pro/windows-server-2003/cc784562(v=ws.10)
- `le-audio-info`: https://techcommunity.microsoft.com/blog/windowsosplatform/cutting-the-wire-without-cutting-the-audio-quality/4447942
- `link-tracking-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `list-effects-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `llmnr-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-dnsclient
- `logon-blur-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-logon
- `lossless-scaling-info`: https://store.steampowered.com/app/993090/Lossless_Scaling/
- `low-disk-warning-off`: https://learn.microsoft.com/windows/win32/api/shlobj_core/ne-shlobj_core-restrictions
- `low-latency-apps-on`: https://admin365.blog/2026/08/14/kb5121003-windows-11-low-latency-profile-now-boosts-every-app/, https://pureinfotech.com/windows-11-enable-low-latency-profile-cpu-boost-feature/
- `low-latency-shell-on`: https://pureinfotech.com/windows-11-enable-low-latency-profile-cpu-boost-feature/
- `maintenance-extra-tasks-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `media-player-usage-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `media-sense-off`: https://learn.microsoft.com/troubleshoot/windows-server/networking/disable-media-sensing-feature-for-tcpip
- `memory-diagnostic-tasks-off`: https://learn.microsoft.com/windows/win32/taskschd/task-scheduler-start-page
- `memory-legacy-info`: https://learn.microsoft.com/previous-versions/windows/it-pro/windows-server-2003/cc784562(v=ws.10), https://learn.microsoft.com/powershell/module/mmagent/disable-mmagent
- `web-language-off`: https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `mmcss-games`: https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service
- `mmcss-games-category`: https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service
- `mmcss-myths-info`: https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service
- `mobile-hotspot-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `modern-standby-off`: https://learn.microsoft.com/windows-hardware/design/device-experiences/modern-standby
- `mouse-high-rate-info`: https://support.microsoft.com/help/5028185
- `mouse-stutter-fix-info`: https://support.microsoft.com/help/5127648
- `native-nvme-info`: https://www.tomshardware.com/software/windows/microsoft-blocks-the-registry-hack-trick-that-unlocked-native-nvme-performance-on-windows-11
- `network-myths-info`: https://learn.microsoft.com/windows/win32/winsock/ipproto-tcp-socket-options
- `network-placebo-info`: https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting
- `nfc-payments-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `nic-interrupt-moderation-off`: https://learn.microsoft.com/windows-hardware/drivers/network/interrupt-moderation
- `notepad-paint-ai-off`: https://learn.microsoft.com/windows/client-management/manage-notepad, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsai
- `ntfs-memory-more`: https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-behavior
- `nvidia-fps-cap`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `nvidia-hdcp-off`: https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS
- `nvidia-opengl-threads`: https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h
- `nvidia-p0-force`: https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS
- `nvidia-power-saving-info`: https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS
- `nvidia-thermal-limit-info`: https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS
- `office-telemetry-off`: https://learn.microsoft.com/microsoft-365-apps/privacy/manage-privacy-controls
- `offline-files-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services, https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `onedrive-startup-off`: https://support.microsoft.com/office/turn-off-disable-or-uninstall-onedrive-f32a17ce-3336-40fe-9c38-6efb09f944b0
- `onesettings-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-system
- `opera-gx-info`: https://help.opera.com/en/latest/
- `page-combining-off`: https://learn.microsoft.com/powershell/module/mmagent/disable-mmagent
- `parental-controls-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services, https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `phone-service-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `prefetcher-off`: https://learn.microsoft.com/previous-versions/windows/embedded/ms940847(v=winembedded.5)
- `program-compat-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-appcompat
- `remote-app-install-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `remote-assistance-off`: https://learn.microsoft.com/azure/governance/policy/samples/guest-configuration-baseline-windows-server-2025
- `reopen-after-update-off`: https://learn.microsoft.com/windows-server/security/windows-authentication/winlogon-automatic-restart-sign-on-arso
- `ryzen-branch-info`: https://www.tomshardware.com/software/windows/microsoft-backports-branch-prediction-improvements-to-windows-11-23h2-more-users-will-see-ryzen-performance-improvements
- `scanner-services-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `scheduled-diagnosis-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `scheduler-quantum-info`: https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities
- `security-notifications-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsdefendersecuritycenter
- `sensors-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `setup-reminders-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `shader-delivery-info`: https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/
- `shortcut-search-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-windowsexplorer, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-startmenu
- `shutdown-timeouts-info`: https://learn.microsoft.com/windows/win32/shutdown/shutdown-changes-for-windows-vista
- `keyboard-delay-short`: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa
- `nagle-off`: https://learn.microsoft.com/troubleshoot/windows-client/networking/tcpip-and-nbt-configuration-parameters
- `ndu-off`: https://learn.microsoft.com/answers/questions/2189851/memory-leak-on-win2022-domain-controllers-icp-nonp
- `tcp-ack-immediate`: https://learn.microsoft.com/troubleshoot/windows-server/networking/registry-entry-control-tcp-acknowledgment-behavior
- `smart-card-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `smb-throttling-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `specialk-info`: https://www.special-k.info/
- `speech-updates-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration, https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `storage-sense-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration, https://learn.microsoft.com/windows/client-management/mdm/policy-csp-storage
- `store-auto-update-off`: https://learn.microsoft.com/windows/client-management/mdm/policy-csp-applicationmanagement#allowappstoreautoupdate
- `svchost-split`: https://learn.microsoft.com/windows/application-management/svchost-service-refactoring
- `taskbar-clean`: https://support.microsoft.com/windows/customize-the-taskbar-in-windows-0657a50f-0cc7-dbfd-ae6b-05020b195b07
- `tcp-autotuning-off`: https://learn.microsoft.com/windows-server/networking/technologies/network-subsystem/net-sub-performance-tuning-nics, https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting
- `tcp-ecn-on`: https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting
- `tcp-legacy-info`: https://learn.microsoft.com/windows-server/networking/technologies/network-subsystem/net-sub-performance-tuning-nics
- `tcp-rsc-off`: https://learn.microsoft.com/powershell/module/nettcpip/set-netoffloadglobalsetting
- `tcp-timestamps-on`: https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting
- `teredo-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `thumbnails-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration
- `global-timer-resolution`: https://learn.microsoft.com/windows/win32/api/timeapi/nf-timeapi-timebeginperiod
- `timer-resolution-info`: https://learn.microsoft.com/windows/win32/api/timeapi/nf-timeapi-timebeginperiod
- `bcd-dynamic-tick-off`: https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set
- `bcd-platform-clock`: https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set, https://learn.microsoft.com/windows/win32/sysinfo/acquiring-high-resolution-time-stamps
- `bcd-platform-tick`: https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set
- `uac-off`: https://learn.microsoft.com/windows/security/application-security/application-control/user-account-control/settings-and-configuration
- `ultimate-performance-plan`: https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options
- `upnp-discovery-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `wifi-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server
- `wifi-hotspots-off`: https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration, https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- `windowed-vrr-on`: https://devblogs.microsoft.com/directx/os-variable-refresh-rate/
- `wireless-display-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services
- `wpbt-off`: https://learn.microsoft.com/windows-hardware/drivers/bringup/acpi-system-description-tables
- `wu-off`: https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server, https://learn.microsoft.com/windows/deployment/update/waas-wu-settings
- `wu-off-keep-store`: https://learn.microsoft.com/windows/deployment/update/waas-wu-settings, https://learn.microsoft.com/windows/deployment/update/wufb-wsus
- `xbox-mode-on`: https://www.elevenforum.com/t/enable-or-disable-xbox-mode-in-windows-11.42303/, https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/
- `xbox-services-off`: https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services, https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration

## Notas de drivers

De `catalog-notes/driver-notes.yml`. La pantalla de drivers busca la nota de marca + tipo, luego la del tipo, luego la de marca y, si no hay ninguna, la genérica. Si la marca tiene nota y no es la elegida, la fila añade una línea con el resumen de la marca (p. ej. «Sobre AMD: …»).

### Tipos

#### Tarjeta gráfica (`{4d36e968-e325-11ce-bfc1-08002be10318}`)

Driver de la tarjeta gráfica, integrada o dedicada. Es el driver que más influye en cómo corren los juegos.

- **Juegos** — Ventaja: El driver del fabricante del chip (AMD, NVIDIA o Intel) trae correcciones y ajustes para juegos nuevos. Desventaja: Una versión nueva puede dar fallos en algún juego; si algo empeora al actualizar, vuelve a la anterior.
- **Portátil** — Ventaja: El driver del fabricante del portátil viene ajustado a su pantalla, su energía y su cambio entre gráficas. Desventaja: Suele ir por detrás del de AMD, NVIDIA o Intel, y el de ellos puede perder ajustes del portátil; depende del equipo.
- **PC viejo** — Ventaja: Una rama de driver antigua pensada para tu generación de gráfica a veces va más estable que la última. Desventaja: El panel de control y las apps del fabricante ocupan RAM; si el instalador lo permite, instala solo el driver.

#### Audio (`{4d36e96c-e325-11ce-bfc1-08002be10318}`)

Driver de la tarjeta de sonido y otros dispositivos multimedia. Decide cómo suena el equipo y qué ajustes de audio tienes.

- **Juegos** — Ventaja: El driver del fabricante habilita las funciones de audio del equipo, como el ecualizador o el sonido envolvente. Desventaja: Las mejoras de audio y sus apps pueden añadir retraso o crujidos; si los notas, desactívalas.
- **Portátil** — Ventaja: El driver del fabricante del portátil trae el ajuste de sus altavoces y su micrófono. Desventaja: Algunos instalan apps de audio que arrancan con Windows y gastan batería y RAM.
- **PC viejo** — Ventaja: El driver de audio de alta definición de Windows funciona bien y no instala apps extra. Desventaja: Con el driver de Windows pierdes el panel del fabricante y sus funciones extra.

#### Red cableada (Ethernet) (`{4d36e972-e325-11ce-bfc1-08002be10318}`)

Driver de la tarjeta de red por cable. Jugar con cable da el ping más estable.

- **Juegos** — Ventaja: El driver del fabricante corrige fallos de conexión y da acceso a los ajustes avanzados de la tarjeta. Desventaja: Funciones de ahorro como Ethernet de bajo consumo pueden causar cortes breves; si los notas, desactívalas.
- **Portátil** — Ventaja: El ahorro de energía apaga el enlace cuando no hay cable y alarga la batería. Desventaja: Al volver de la suspensión algunos drivers tardan en reconectar; el del fabricante del portátil suele arreglarlo.
- **PC viejo** — Ventaja: El driver que trae Windows suele bastar y no añade nada en segundo plano. Desventaja: Las suites de red de algunos fabricantes (priorización de tráfico) gastan RAM y CPU que el juego necesita.

#### Wi-Fi (`wifi`)

Driver del adaptador de red inalámbrica. Influye en la estabilidad del ping y en el consumo.

- **Juegos** — Ventaja: El driver reciente del fabricante del chip o del equipo suele corregir caídas y mejorar la estabilidad. Desventaja: El Wi-Fi siempre tiene más ping y más variación que el cable; ningún driver lo iguala.
- **Portátil** — Ventaja: El ahorro de energía alarga la batería. Desventaja: Puede subir el ping en juegos online; enchufado, pon el adaptador en máximo rendimiento.
- **PC viejo** — Ventaja: Un driver de Windows Update suele funcionar sin instalar apps del fabricante. Desventaja: Los adaptadores viejos pueden no tener driver nuevo; usa el último que publique el fabricante del equipo.

#### Bluetooth (`{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}`)

Driver del Bluetooth. Lo usan mandos, auriculares y ratones inalámbricos que no tienen receptor propio.

- **Juegos** — Ventaja: El driver del fabricante mejora la compatibilidad con mandos y auriculares y corrige desconexiones. Desventaja: Los auriculares Bluetooth tienen más retraso que los de cable o con receptor propio, sea cual sea el driver.
- **Portátil** — Ventaja: El driver del fabricante del portátil coordina Bluetooth y Wi-Fi, que suelen compartir chip y antena. Desventaja: Usar Bluetooth y Wi-Fi a la vez en el mismo chip puede empeorar el ping; depende del equipo.
- **PC viejo** — Ventaja: Si no usas Bluetooth, no te aporta nada. Desventaja: Los adaptadores Bluetooth antiguos pueden llevarse mal con mandos y auriculares nuevos.

#### Sistema y chipset (`{4d36e97d-e325-11ce-bfc1-08002be10318}`)

Drivers de la placa base y del chipset, como buses, energía, temporizadores y controladores internos.

- **Juegos** — Ventaja: Con el driver de chipset del fabricante, Windows reconoce bien cada componente de la placa y su energía. Desventaja: Rara vez dan rendimiento visible en juegos; no esperes más FPS por actualizarlos.
- **Portátil** — Ventaja: El fabricante del portátil incluye drivers de energía, teclas especiales y sensores que el genérico no tiene. Desventaja: Si los borras o los cambias por genéricos, pueden dejar de ir las teclas de brillo o volumen o el control de ventiladores.
- **PC viejo** — Ventaja: Mantener los drivers de chipset del fabricante del equipo evita problemas de suspensión y de energía. Desventaja: Los fabricantes dejan de actualizarlos en equipos viejos; el último que publicaron suele ser el correcto.

#### Controladora de discos SATA (`{4d36e96a-e325-11ce-bfc1-08002be10318}`)

Driver de la controladora SATA (AHCI), por donde van los discos duros y los SSD SATA.

- **Juegos** — Ventaja: El driver AHCI estándar de Windows es estable y rinde bien en casi todos los equipos. Desventaja: Cambiar este driver no hace que los juegos carguen mucho más rápido; lo que más influye es el disco.
- **Portátil** — Ventaja: El driver del fabricante (por ejemplo Intel RST) puede gestionar mejor el ahorro de energía del disco. Desventaja: Si el equipo usa modo RAID o RST, borrar ese driver puede dejar Windows sin arrancar.
- **PC viejo** — Ventaja: Con un disco duro, el driver estándar de Windows ya saca todo lo que el disco puede dar. Desventaja: En un PC viejo con disco duro, el disco limita mucho más que el driver; un SSD se nota más que cualquier driver.

#### Controladora NVMe o RAID (`{4d36e97b-e325-11ce-bfc1-08002be10318}`)

Driver de controladoras NVMe, RAID y otras de almacenamiento avanzado.

- **Juegos** — Ventaja: El driver NVMe de Windows funciona bien con casi todos los SSD; algunos fabricantes publican el suyo. Desventaja: Borrar el driver de la controladora de tu disco de sistema puede dejar Windows sin arrancar.
- **Portátil** — Ventaja: Algunos portátiles necesitan el driver RAID o VMD del fabricante para ver el SSD. Desventaja: Si tu portátil usa Intel VMD, ese driver es imprescindible; no lo borres.
- **PC viejo** — Ventaja: Si el equipo no tiene NVMe ni RAID, los drivers NVMe o RAID del fabricante sobran. Este tipo también incluye otros, como los de discos USB. Desventaja: Borrar el driver de almacenamiento equivocado puede dejar Windows sin arrancar; si dudas, déjalo.

#### Controladora USB (`{36fc9e60-c465-11cf-8056-444553540000}`)

Drivers de las controladoras y los concentradores USB. En Windows 10 y 11 los pone Windows.

- **Juegos** — Ventaja: Los drivers USB de Windows funcionan bien con ratones y teclados de alta frecuencia. Desventaja: La suspensión selectiva USB puede dormir puertos y dar pequeños retrasos al despertar; puedes desactivarla en el plan de energía.
- **Portátil** — Ventaja: La suspensión selectiva USB ahorra batería cuando no usas los dispositivos. Desventaja: Esa misma suspensión puede hacer que un ratón o un mando tarde en responder.
- **PC viejo** — Ventaja: No necesitas drivers USB de terceros; Windows trae los suyos para USB 3. Desventaja: Pueden quedar drivers USB 3 de fabricantes de la época de Windows 7 sin uso; son candidatos a limpiar.

#### Ratón y panel táctil (`{4d36e96f-e325-11ce-bfc1-08002be10318}`)

Driver del ratón, el panel táctil y otros dispositivos apuntadores.

- **Juegos** — Ventaja: El driver de Windows ya lee el ratón sin filtros; los de marca añaden botones extra y perfiles. Desventaja: El software del ratón suele quedarse en segundo plano; si el ratón guarda los perfiles, puedes cerrarlo.
- **Portátil** — Ventaja: El driver del panel táctil del fabricante trae gestos y el rechazo de la palma al escribir. Desventaja: Si borras el driver del panel táctil, puedes perder gestos o la opción de desactivarlo con un ratón conectado.
- **PC viejo** — Ventaja: El driver de Windows no consume nada extra. Desventaja: Las apps de ratones gaming pueden ocupar bastante RAM, y en un PC con poca RAM se nota.

#### Teclado (`{4d36e96b-e325-11ce-bfc1-08002be10318}`)

Driver del teclado. Windows trae uno que vale para casi todos.

- **Juegos** — Ventaja: El driver de Windows funciona con cualquier teclado; los de marca añaden macros e iluminación. Desventaja: El software de teclados gaming corre en segundo plano y gasta RAM y algo de CPU.
- **Portátil** — Ventaja: El fabricante del portátil añade sus teclas especiales, como brillo, modo avión o perfiles de energía. Desventaja: Sin esos drivers algunas teclas Fn pueden dejar de funcionar.
- **PC viejo** — Ventaja: El driver estándar de Windows basta para jugar. Desventaja: Las apps de iluminación y macros restan memoria al juego en un PC con poca RAM.

#### Dispositivos HID (mandos y otros) (`{745a17a0-74d3-11d0-b6fe-00a0c90f57da}`)

Drivers de dispositivos de entrada genéricos, como mandos, botones especiales, pantallas táctiles y sensores de tapa.

- **Juegos** — Ventaja: La mayoría de mandos funcionan con el driver HID de Windows sin instalar nada. Desventaja: Algunos mandos necesitan el driver o la app de su marca para la vibración o los botones extra.
- **Portátil** — Ventaja: Los portátiles usan drivers HID para teclas especiales, sensores y la pantalla táctil. Desventaja: Borrar un driver HID del fabricante puede desactivar teclas de función o la pantalla táctil.
- **PC viejo** — Ventaja: Son drivers pequeños; casi no cuestan rendimiento. Desventaja: Limpiar los de dispositivos que ya no conectas ordena la lista, pero no acelera el equipo.

#### Cámara (`{ca3e7ab9-b4c3-4ae6-8251-579ef933890f}`)

Driver de la webcam, integrada o externa.

- **Juegos** — Ventaja: Hace falta si haces streaming o videollamadas mientras juegas. Desventaja: Si no la usas, no aporta nada al rendimiento en juegos.
- **Portátil** — Ventaja: El driver del fabricante del portátil trae el ajuste de imagen de su cámara y, a veces, Windows Hello. Desventaja: Algunas cámaras traen apps de efectos que gastan CPU y batería.
- **PC viejo** — Ventaja: El driver genérico de Windows para cámaras USB funciona con la mayoría. Desventaja: Usar la cámara mientras juegas carga la CPU, y en un PC viejo se nota.

#### Escáneres y dispositivos de imagen (`{6bdd1fc6-810f-11d0-bec7-08002be2092f}`)

Drivers de escáneres, impresoras multifunción y algunas cámaras de fotos.

- **Juegos** — Ventaja: No afectan a los juegos. Desventaja: Algunos instalan servicios de escaneo que arrancan con Windows.
- **Portátil** — Ventaja: Solo hacen falta si conectas un escáner o una multifunción. Desventaja: Los servicios que dejan instalados pueden gastar algo de batería en segundo plano.
- **PC viejo** — Ventaja: Si ya no tienes ese escáner, su driver es candidato a limpiar. Desventaja: El software del fabricante del escáner suele ser pesado para un PC con poca RAM.

#### Huella y biometría (`{53d29ef7-377c-4d14-864b-eb3a85769359}`)

Driver del lector de huellas u otros sensores biométricos para Windows Hello.

- **Juegos** — Ventaja: No afecta a los juegos. Desventaja: No aporta rendimiento; solo sirve para iniciar sesión.
- **Portátil** — Ventaja: Permite iniciar sesión con la huella en vez de con la contraseña. Desventaja: Si lo borras, Windows Hello con huella deja de funcionar hasta reinstalarlo.
- **PC viejo** — Ventaja: Es un driver ligero; no hace falta quitarlo para ganar rendimiento. Desventaja: Los lectores viejos pueden no tener driver para Windows 11 y dejar de funcionar.

#### Batería (`{72631e54-78a4-11d0-bcf7-00aa00b7b32a}`)

Drivers de la batería y de la gestión de energía ACPI. Normalmente los pone Windows.

- **Juegos** — Ventaja: Informan a Windows del estado de la energía para que elija el modo correcto. Desventaja: Enchufado no cambian el rendimiento.
- **Portátil** — Ventaja: Son imprescindibles para ver el nivel de batería y para que la suspensión funcione bien. Desventaja: No los borres; sin ellos Windows no sabe cuánta batería queda.
- **PC viejo** — Ventaja: En un sobremesa no influyen en el rendimiento; suelen ser drivers de Windows. Desventaja: Una batería gastada limita el portátil más que cualquier driver; para jugar, mejor enchufado.

#### Monitor (`{4d36e96e-e325-11ce-bfc1-08002be10318}`)

Información del monitor, como las resoluciones y frecuencias que admite. No procesa la imagen.

- **Juegos** — Ventaja: Con el driver genérico de Windows ya puedes elegir las frecuencias de refresco que admite el monitor. Desventaja: Si no aparece la frecuencia alta, revisa el cable y el driver de la gráfica antes que este.
- **Portátil** — Ventaja: La pantalla interna del portátil funciona con el driver genérico. Desventaja: El perfil de color del fabricante puede no venir con el genérico; depende del equipo.
- **PC viejo** — Ventaja: No consume recursos; no hace falta tocarlo. Desventaja: Quedan entradas de monitores que ya no conectas; borrarlas no acelera nada.

#### Impresora (`{4d36e979-e325-11ce-bfc1-08002be10318}`)

Drivers de impresoras.

- **Juegos** — Ventaja: No influyen en los juegos. Desventaja: El servicio de impresión y las apps de la impresora siguen en marcha aunque no imprimas.
- **Portátil** — Ventaja: Windows instala muchas impresoras por su cuenta, sin el paquete completo del fabricante. Desventaja: Los paquetes completos de algunos fabricantes traen apps y servicios que gastan batería.
- **PC viejo** — Ventaja: Si ya no tienes esa impresora, su driver es candidato a limpiar. Desventaja: Los paquetes de impresora del fabricante suelen ser pesados para un PC con poca RAM.

#### Puertos serie y paralelo (`{4d36e978-e325-11ce-bfc1-08002be10318}`)

Drivers de puertos COM y LPT y de adaptadores USB a serie.

- **Juegos** — Ventaja: No influyen en los juegos. Desventaja: Solo los usan algunos simuladores, placas de desarrollo y equipos antiguos.
- **Portátil** — Ventaja: Algunos portátiles exponen el módem o el chip de gestión como puerto serie. Desventaja: Borrar el del fabricante puede romper funciones de gestión o del módem.
- **PC viejo** — Ventaja: Si no usas dispositivos serie, sobran. Desventaja: Los adaptadores USB a serie baratos a veces piden drivers de webs dudosas; usa solo los del fabricante del chip.

#### Sensores (`{5175d334-c371-4806-b3ba-71fd53c9258d}`)

Drivers de sensores como luz ambiente, acelerómetro, giroscopio o ubicación.

- **Juegos** — Ventaja: No influyen en los juegos. Desventaja: El brillo automático puede cambiar el brillo de la pantalla mientras juegas.
- **Portátil** — Ventaja: Permiten el brillo automático y girar la pantalla en los convertibles. Desventaja: Si los borras, el brillo automático y la rotación dejan de funcionar.
- **PC viejo** — Ventaja: Son ligeros; no cuestan rendimiento. Desventaja: En un sobremesa casi nunca hacen falta.

#### Firmware (`{f2e7dd72-6468-4e36-b6f1-6488f42c1b52}`)

Paquetes de actualización de firmware (BIOS o UEFI y otros componentes) que llegan por Windows Update o del fabricante.

- **Juegos** — Ventaja: Una BIOS nueva puede mejorar la estabilidad y la compatibilidad con memoria y procesadores. Desventaja: Una actualización de firmware no se deshace fácilmente; volver atrás depende del fabricante.
- **Portátil** — Ventaja: El fabricante del portátil los usa para corregir fallos de batería, ventiladores y seguridad. Desventaja: Una actualización interrumpida puede dejar el equipo sin arrancar; hazla siempre enchufado.
- **PC viejo** — Ventaja: En equipos viejos el fabricante ya no publica firmware nuevo; el último disponible suele ser el más estable. Desventaja: Un firmware que no es exactamente de tu modelo puede dejar el equipo inservible.

#### Extensión del fabricante (`{e2f84ce7-8efa-411c-aa69-97454ca4cb57}`)

Paquetes que añaden a otro driver los ajustes del fabricante del equipo, por ejemplo a la gráfica o al audio.

- **Juegos** — Ventaja: Llevan los ajustes del fabricante para ese equipo concreto. Desventaja: Pueden instalar apps del fabricante junto al driver.
- **Portátil** — Ventaja: En portátiles suelen traer la configuración de energía, audio o pantalla de ese modelo. Desventaja: Si borras una extensión en uso, el dispositivo vuelve al ajuste genérico y puedes perder funciones.
- **PC viejo** — Ventaja: Son pequeñas y no consumen nada por sí mismas. Desventaja: Las apps que instalan junto al driver sí ocupan RAM.

#### Componente de software (`{5c4c3332-344d-483c-8739-259e934c9cc8}`)

Paquetes que instalan apps o servicios del fabricante ligados a un dispositivo, como paneles de control o servicios de audio.

- **Juegos** — Ventaja: Instalan el panel de control de la gráfica o del audio, donde ajustas el dispositivo. Desventaja: Muchas de esas apps quedan en segundo plano y gastan RAM y CPU.
- **Portátil** — Ventaja: Traen las utilidades del fabricante para modos de energía, ventiladores y teclas. Desventaja: Sus servicios pueden gastar batería; si no usas la app, valora quitarla.
- **PC viejo** — Ventaja: Quitar componentes que no usas puede liberar RAM y aligerar el arranque. Desventaja: Windows Update puede volver a instalarlos mientras el dispositivo siga en el equipo.

#### Procesador (`{50127dc3-0f36-415e-a6cc-4cb3be910b65}`)

Driver de gestión de energía del procesador. Normalmente es el de Windows.

- **Juegos** — Ventaja: El driver de Windows reconoce bien los procesadores modernos de AMD e Intel. Desventaja: Cambiarlo no da más rendimiento; lo que decide es el plan de energía.
- **Portátil** — Ventaja: Gestiona las frecuencias y el reposo del procesador para ahorrar batería. Desventaja: No lo borres; sin él la gestión de energía del procesador empeora.
- **PC viejo** — Ventaja: En la mayoría de equipos no necesita nada del fabricante. Desventaja: Un procesador muy antiguo puede no estar soportado por Windows 11, aunque el driver funcione.

### Marcas

#### AMD (`amd`)

Alias: AMD, Advanced Micro Devices, ATI Technologies

Fabricante de procesadores Ryzen y Athlon, chipsets y gráficas Radeon. Publica sus drivers en amd.com.

- **Juegos** — Ventaja: Sus drivers de gráfica traen ajustes para juegos nuevos y funciones como Radeon Anti-Lag. Desventaja: El paquete Adrenalin completo instala apps y servicios en segundo plano; puedes elegir la instalación mínima o solo el driver.
- **Portátil** — Ventaja: El driver del fabricante del portátil incluye el ajuste de energía y pantalla de su procesador AMD. Desventaja: El driver de amd.com a veces no se instala en gráficas de portátil personalizadas por el fabricante; depende del equipo.
- **PC viejo** — Ventaja: Para gráficas Radeon antiguas, AMD mantiene ramas de driver propias que siguen siendo las correctas. Desventaja: Las Radeon más antiguas ya no reciben drivers nuevos; no fuerces uno moderno que no las admite.

#### Intel (`intel`)

Alias: Intel

Fabricante de procesadores, chipsets, gráficas integradas y Arc, Wi-Fi, Bluetooth y red. Publica drivers en intel.com y con su propio asistente.

- **Juegos** — Ventaja: Sus drivers de red y Wi-Fi se actualizan a menudo y suelen ser estables. Desventaja: Un driver nuevo de gráfica integrada mejora la compatibilidad, pero no la convierte en una dedicada.
- **Portátil** — Ventaja: Muchos portátiles usan Wi-Fi, Bluetooth y gráficos de Intel que el fabricante del portátil ajusta a su modelo. Desventaja: El driver de intel.com puede quitar ajustes del fabricante del portátil o pedirte usar el de este.
- **PC viejo** — Ventaja: Para gráficas integradas antiguas Intel mantiene una rama de drivers propia. Desventaja: Las generaciones más antiguas ya no reciben drivers; el último publicado para tu modelo es el que vale.

#### NVIDIA (`nvidia`)

Alias: NVIDIA

Fabricante de gráficas GeForce. Publica drivers Game Ready, pensados para juegos nuevos, y Studio, más conservadores.

- **Juegos** — Ventaja: Los drivers Game Ready traen ajustes para juegos recién salidos y permiten funciones como Reflex y DLSS. Desventaja: La app de NVIDIA y su superposición quedan en segundo plano; si no las usas, instala solo el driver.
- **Portátil** — Ventaja: En portátiles el driver gestiona el cambio entre la gráfica integrada y la NVIDIA (Optimus). Desventaja: La gráfica NVIDIA puede despertarse con apps que no la necesitan y gastar batería.
- **PC viejo** — Ventaja: Para GeForce antiguas, el último driver que las admite suele ser el más adecuado. Desventaja: NVIDIA deja de dar soporte a generaciones antiguas, y un driver nuevo puede no instalarse en ellas.

#### Realtek (`realtek`)

Alias: Realtek

Fabricante de chips de audio, red cableada, Wi-Fi, lectores de tarjetas y USB, presentes en muchísimas placas y portátiles.

- **Juegos** — Ventaja: Sus drivers de audio y red, del fabricante del equipo, suelen funcionar sin problemas. Desventaja: Su consola de audio y sus servicios arrancan con Windows, y algunos efectos de audio añaden retraso.
- **Portátil** — Ventaja: El fabricante del portátil adapta el driver de audio de Realtek a sus altavoces. Desventaja: El driver genérico de Realtek a menudo no se instala en portátiles o pierde ese ajuste.
- **PC viejo** — Ventaja: Si sus apps te sobran, los drivers que trae Windows para chips Realtek suelen bastar. Desventaja: Realtek publica muchos drivers a través de los fabricantes; búscalos en realtek.com o en la web de tu placa o portátil.

#### MediaTek (`mediatek`)

Alias: MediaTek, Ralink

Fabricante de chips Wi-Fi y Bluetooth (antes también Ralink), comunes en portátiles recientes.

- **Juegos** — Ventaja: Con el driver al día, sus adaptadores recientes son estables para jugar online; depende del modelo. Desventaja: No suele publicar drivers para usuarios; dependes del fabricante del equipo y de Windows Update.
- **Portátil** — Ventaja: Su Wi-Fi y su Bluetooth comparten chip, y el driver del fabricante del portátil coordina ambos. Desventaja: Algunos modelos dan cortes con el ahorro de energía activo; desactívalo si notas caídas.
- **PC viejo** — Ventaja: Los chips antiguos de Ralink funcionan con los drivers que trae Windows. Desventaja: Los adaptadores Ralink muy antiguos pueden no tener driver nuevo; usa el último de Windows Update.

#### Qualcomm (Atheros y Killer) (`qualcomm`)

Alias: Qualcomm, Atheros, Killer, Rivet Networks

Fabricante de chips Wi-Fi, Bluetooth y red (antes Atheros). El chip de las tarjetas Killer depende del modelo; las antiguas usaban Qualcomm Atheros, las Wi-Fi recientes llevan Intel y las de red cableada recientes, Realtek.

- **Juegos** — Ventaja: Instalar solo el driver, sin la suite Killer, suele dar una conexión estable. Desventaja: La priorización de tráfico de la suite Killer puede dar cortes o ping irregular; si lo notas, prueba sin ella.
- **Portátil** — Ventaja: Muchos portátiles gaming llevan Killer, y el driver del fabricante del portátil viene probado con ese modelo. Desventaja: Las apps Killer arrancan con Windows y gastan RAM y batería.
- **PC viejo** — Ventaja: Los chips Atheros antiguos funcionan con los drivers que trae Windows. Desventaja: Los Atheros más viejos ya no reciben drivers; el último publicado suele ser el que vale.

#### Broadcom (`broadcom`)

Alias: Broadcom

Fabricante de chips Wi-Fi, Bluetooth y red, frecuentes en portátiles antiguos y en Mac con Boot Camp.

- **Juegos** — Ventaja: El driver del fabricante del equipo suele ser el más estable para sus chips. Desventaja: Broadcom apenas publica drivers para usuarios; dependes del fabricante del equipo y de Windows Update.
- **Portátil** — Ventaja: El driver del fabricante del portátil coordina el Wi-Fi y el Bluetooth del mismo chip. Desventaja: En chips viejos el ahorro de energía puede causar cortes; desactívalo si los notas.
- **PC viejo** — Ventaja: Windows Update suele tener driver para sus chips más comunes. Desventaja: Muchos chips Broadcom antiguos no tienen driver para Windows 11; depende del modelo.

#### Marvell (Aquantia) (`marvell`)

Alias: Marvell, Aquantia

Fabricante de controladoras de red, incluidas las rápidas de Aquantia, y de algunas controladoras de almacenamiento.

- **Juegos** — Ventaja: El driver de Marvell o del fabricante de la placa da acceso a todos los ajustes de la tarjeta. Desventaja: Una red local más rápida no baja el ping de tus partidas; el ping depende de tu conexión a internet.
- **Portátil** — Ventaja: Rara vez están dentro de un portátil; suelen ser adaptadores externos o de placas de sobremesa. Desventaja: Si es un adaptador externo, su driver solo hace falta cuando lo conectas.
- **PC viejo** — Ventaja: Muchas controladoras SATA antiguas de Marvell funcionan con el driver AHCI de Windows. Desventaja: Borrar el driver de la controladora donde está tu disco puede dejarte sin acceso al disco.

#### Synaptics (`synaptics`)

Alias: Synaptics

Fabricante de paneles táctiles, lectores de huellas y chips de audio (antes Conexant).

- **Juegos** — Ventaja: Su driver de panel táctil permite desactivar el panel mientras juegas con ratón. Desventaja: Su servicio sigue en segundo plano aunque juegues con ratón.
- **Portátil** — Ventaja: El driver del fabricante del portátil trae gestos, rechazo de la palma y ajuste fino del panel. Desventaja: Si lo borras, el panel puede quedar como un ratón básico sin gestos.
- **PC viejo** — Ventaja: En paneles antiguos, el driver de Synaptics del fabricante del portátil es el que mejor funciona. Desventaja: Las versiones genéricas de Synaptics a menudo no se instalan; usa la del fabricante del portátil.

#### ELAN (`elan`)

Alias: ELAN, ELANTECH

Fabricante de paneles táctiles, pantallas táctiles y lectores de huellas para portátiles.

- **Juegos** — Ventaja: Su driver permite desactivar el panel táctil cuando juegas con ratón. Desventaja: Su app de ajustes queda en segundo plano.
- **Portátil** — Ventaja: El driver del fabricante del portátil trae gestos y rechazo de la palma. Desventaja: Si lo borras, puedes perder gestos o el panel puede dejar de responder.
- **PC viejo** — Ventaja: Windows suele reconocer sus paneles con el driver estándar. Desventaja: Con el driver estándar pierdes los ajustes finos del panel.

#### Conexant (`conexant`)

Alias: Conexant

Fabricante de chips de audio para portátiles, ahora parte de Synaptics. Sus drivers llegan por el fabricante del portátil.

- **Juegos** — Ventaja: El driver del fabricante del portátil da el audio completo con el ajuste del equipo. Desventaja: Algunos incluyen paneles y efectos que pueden causar cortes de sonido.
- **Portátil** — Ventaja: Trae el ajuste de altavoces y micrófono del portátil. Desventaja: Sus apps de audio arrancan con Windows.
- **PC viejo** — Ventaja: Si da problemas, el driver de audio de alta definición de Windows suele funcionar. Desventaja: Con el driver de Windows puedes perder el ajuste de altavoces y, a veces, el micrófono interno.

#### Cirrus Logic (`cirrus-logic`)

Alias: Cirrus Logic

Fabricante de chips y amplificadores de audio, en portátiles recientes de gama alta y algunos Mac.

- **Juegos** — Ventaja: El driver del fabricante del portátil controla los amplificadores de los altavoces. Desventaja: No influye en el rendimiento en juegos; solo en el sonido.
- **Portátil** — Ventaja: Protege los altavoces del portátil con un control de potencia ajustado al modelo. Desventaja: Sin el driver correcto los altavoces pueden sonar muy bajo o no sonar.
- **PC viejo** — Ventaja: En equipos antiguos casi no aparece, y si está, es del fabricante del equipo. Desventaja: No hay una versión genérica útil; depende del fabricante del equipo.

#### VIA (`via`)

Alias: VIA

Fabricante de chipsets antiguos, controladoras USB 3 y chips de audio VIA HD Audio.

- **Juegos** — Ventaja: Su driver de audio trae un panel con ecualizador. Desventaja: Sus drivers apenas se actualizan; los juegos nuevos no dependen de ellos.
- **Portátil** — Ventaja: Rara vez aparece en portátiles modernos. Desventaja: Si aparece en un portátil, usa el driver del fabricante del portátil.
- **PC viejo** — Ventaja: En placas antiguas, el driver de VIA de la web del fabricante de la placa es el que funciona. Desventaja: En Windows 10 y 11 el driver USB 3 de Windows sustituye al de VIA, y los paquetes viejos pueden quedar sin uso.

#### ASMedia (`asmedia`)

Alias: ASMedia

Fabricante de controladoras USB y SATA y de puentes PCIe en placas base.

- **Juegos** — Ventaja: Sus controladoras USB funcionan con el driver de Windows en Windows 10 y 11. Desventaja: Si un dispositivo USB da problemas en sus puertos, prueba uno de los puertos del chipset.
- **Portátil** — Ventaja: Algunos portátiles la usan para puertos USB extra. Desventaja: Sus drivers USB 3 antiguos ya no hacen falta en Windows 10 y 11.
- **PC viejo** — Ventaja: En Windows 7 sus drivers USB 3 hacían falta; en Windows 10 y 11, no. Desventaja: Pueden quedar paquetes antiguos de ASMedia sin uso; son candidatos a limpiar.

#### Logitech (`logitech`)

Alias: Logitech

Fabricante de ratones, teclados, auriculares, volantes y webcams. Su software es G HUB para gaming y Logi Options+.

- **Juegos** — Ventaja: G HUB ajusta DPI y botones y puede guardar perfiles en la memoria del ratón. Desventaja: G HUB queda en segundo plano y gasta RAM; con el perfil guardado en el ratón, puedes cerrarlo.
- **Portátil** — Ventaja: Sus receptores inalámbricos funcionan sin software extra. Desventaja: Sus apps arrancan con Windows y gastan batería.
- **PC viejo** — Ventaja: Sus ratones y teclados funcionan con el driver de Windows sin instalar nada. Desventaja: G HUB es pesado para un PC con poca RAM; úsalo para configurar y después ciérralo.

#### Razer (`razer`)

Alias: Razer

Fabricante de periféricos gaming y de portátiles Blade. Su software es Razer Synapse.

- **Juegos** — Ventaja: Synapse ajusta sensibilidad, botones e iluminación y puede guardar perfiles en el dispositivo. Desventaja: Synapse y sus módulos arrancan con Windows y gastan RAM y CPU.
- **Portátil** — Ventaja: En los portátiles Razer, Synapse controla los modos de rendimiento y los ventiladores. Desventaja: Si lo quitas en un Razer Blade, pierdes el control de esos modos.
- **PC viejo** — Ventaja: Sus periféricos funcionan con los drivers de Windows sin Synapse. Desventaja: Synapse es pesado para un PC con poca RAM.

#### Corsair (`corsair`)

Alias: Corsair

Fabricante de periféricos, memoria RAM, fuentes y refrigeración. Su software es iCUE.

- **Juegos** — Ventaja: iCUE controla la iluminación, los ventiladores y los perfiles de los periféricos. Desventaja: iCUE queda en segundo plano y gasta RAM y CPU, más cuantos más dispositivos controla.
- **Portátil** — Ventaja: Sus periféricos funcionan sin iCUE. Desventaja: iCUE gasta batería si lo dejas abierto.
- **PC viejo** — Ventaja: Sin iCUE los periféricos siguen funcionando con los ajustes guardados, si el dispositivo tiene memoria. Desventaja: iCUE es pesado para un PC con poca RAM.

#### SteelSeries (`steelseries`)

Alias: SteelSeries

Fabricante de periféricos gaming. Su software es SteelSeries GG, antes Engine.

- **Juegos** — Ventaja: GG ajusta sensibilidad, botones e iluminación y puede guardar perfiles en el dispositivo. Desventaja: GG incluye extras como grabación y audio que gastan recursos si los activas.
- **Portátil** — Ventaja: Algunos portátiles MSI usan SteelSeries para la iluminación del teclado. Desventaja: Si lo quitas en esos portátiles, pierdes el control de la iluminación.
- **PC viejo** — Ventaja: Sus periféricos funcionan con los drivers de Windows sin GG. Desventaja: GG ocupa RAM que en un PC viejo hace falta para el juego.

#### HP (`hp`)

Alias: HP, Hewlett-Packard

Fabricante de portátiles, sobremesas e impresoras. Publica drivers en su web de soporte y con HP Support Assistant.

- **Juegos** — Ventaja: En equipos OMEN, sus drivers y OMEN Gaming Hub controlan modos de rendimiento y ventiladores. Desventaja: Sus apps, como Support Assistant u OMEN Gaming Hub, quedan en segundo plano.
- **Portátil** — Ventaja: Los drivers de HP para tu modelo traen la gestión de energía, las teclas de función y el audio ajustado. Desventaja: HP actualiza poco los modelos viejos, y los drivers más nuevos de AMD, Intel o NVIDIA pueden perder sus ajustes.
- **PC viejo** — Ventaja: La web de soporte de HP guarda drivers de modelos antiguos. Desventaja: Los paquetes completos de impresora de HP son pesados; si solo imprimes, el driver básico suele bastar.

#### Dell (`dell`)

Alias: Dell

Fabricante de portátiles, sobremesas y monitores, Alienware incluido. Publica drivers en su web de soporte y con SupportAssist.

- **Juegos** — Ventaja: En Alienware, sus drivers y Alienware Command Center controlan modos de rendimiento y ventiladores. Desventaja: SupportAssist y sus servicios quedan en segundo plano.
- **Portátil** — Ventaja: Los drivers de Dell para tu modelo traen energía, audio y teclas ajustados. Desventaja: Si cambias su driver de audio por el genérico, puedes perder el ajuste de altavoces de Dell.
- **PC viejo** — Ventaja: Dell mantiene drivers de modelos antiguos en su web de soporte. Desventaja: SupportAssist pesa en un PC con poca RAM; puedes bajar los drivers a mano desde la web de Dell.

#### Lenovo (`lenovo`)

Alias: Lenovo

Fabricante de portátiles y sobremesas como Legion, IdeaPad y ThinkPad. Publica drivers en su web de soporte y con Lenovo Vantage.

- **Juegos** — Ventaja: En equipos Legion, sus drivers y su app controlan modos de rendimiento y ventiladores. Desventaja: Vantage y sus servicios quedan en segundo plano.
- **Portátil** — Ventaja: Los drivers de Lenovo para tu modelo traen la gestión de energía, la conservación de batería y las teclas Fn. Desventaja: Si borras su driver de energía, pueden dejar de funcionar las teclas Fn y los modos de rendimiento.
- **PC viejo** — Ventaja: La web de soporte de Lenovo guarda drivers de modelos antiguos. Desventaja: Vantage ocupa RAM; en un PC con poca RAM puedes quedarte solo con los drivers.

#### ASUS (`asus`)

Alias: ASUS, ASUSTeK

Fabricante de placas base, gráficas y portátiles ROG y TUF. Publica drivers en su web de soporte y con Armoury Crate o MyASUS.

- **Juegos** — Ventaja: Armoury Crate controla modos de rendimiento, ventiladores e iluminación. Desventaja: Armoury Crate instala varios servicios que gastan RAM y CPU.
- **Portátil** — Ventaja: Los drivers de ASUS para tu modelo traen las teclas Fn, la energía y el cambio de gráfica. Desventaja: Si quitas sus drivers de sistema, pueden dejar de funcionar teclas y modos de rendimiento.
- **PC viejo** — Ventaja: En placas ASUS, los drivers de chipset y audio de la web de tu placa son los correctos. Desventaja: Armoury Crate es pesado para un PC con poca RAM.

#### MSI (`msi`)

Alias: MSI, Micro-Star

Fabricante de placas base, gráficas y portátiles gaming. Publica drivers en su web de soporte y con MSI Center.

- **Juegos** — Ventaja: En sus portátiles, MSI Center controla modos de rendimiento y ventiladores. Desventaja: MSI Center y sus módulos quedan en segundo plano.
- **Portátil** — Ventaja: Los drivers de MSI para tu modelo traen las teclas Fn, la energía y el cambio de gráfica. Desventaja: Sin sus drivers de sistema puedes perder el control de ventiladores y modos.
- **PC viejo** — Ventaja: En placas MSI, la web de tu placa tiene los drivers de chipset, audio y red correctos. Desventaja: MSI Center es pesado para un PC con poca RAM.

#### Gigabyte (`gigabyte`)

Alias: Gigabyte

Fabricante de placas base, gráficas y portátiles AORUS. Publica drivers en su web de soporte y con GIGABYTE Control Center.

- **Juegos** — Ventaja: La web de tu placa trae los drivers de chipset, audio y red probados con ella. Desventaja: Control Center instala varias utilidades en segundo plano.
- **Portátil** — Ventaja: En sus portátiles, sus drivers traen los modos de rendimiento y las teclas Fn. Desventaja: Sin esos drivers puedes perder el control de modos y ventiladores.
- **PC viejo** — Ventaja: Los drivers de placas antiguas siguen en su web de soporte. Desventaja: Sus utilidades son pesadas para un PC con poca RAM.

#### Acer (`acer`)

Alias: Acer

Fabricante de portátiles y sobremesas como Predator, Nitro y Aspire. Publica drivers en su web de soporte.

- **Juegos** — Ventaja: PredatorSense y NitroSense controlan ventiladores y modos de rendimiento. Desventaja: Esas apps y sus servicios quedan en segundo plano.
- **Portátil** — Ventaja: Los drivers de Acer para tu modelo traen las teclas Fn, la energía y el audio ajustados. Desventaja: Acer actualiza poco los drivers de modelos viejos.
- **PC viejo** — Ventaja: Muchos Aspire antiguos funcionan bien con los drivers de Windows Update. Desventaja: Sin los drivers de Acer pueden fallar algunas teclas Fn.

#### Samsung (`samsung`)

Alias: Samsung

Fabricante de SSD, monitores, portátiles y móviles. Para sus SSD publica Samsung Magician y un driver NVMe propio.

- **Juegos** — Ventaja: Samsung Magician muestra el estado del SSD y actualiza su firmware. Desventaja: Su driver NVMe solo admite algunos modelos; en el resto se usa el de Windows.
- **Portátil** — Ventaja: Sus portátiles traen drivers propios para teclas, energía y pantalla. Desventaja: Samsung actualiza poco los drivers de sus portátiles antiguos.
- **PC viejo** — Ventaja: Si no conectas un móvil Samsung por cable, sus drivers USB para móviles sobran. Desventaja: Magician ocupa recursos; úsalo para actualizar el firmware y después ciérralo.

#### Western Digital (SanDisk) (`western-digital`)

Alias: Western Digital, SanDisk

Fabricante de discos duros, SSD y memorias (WD y SanDisk). Para sus SSD publica WD Dashboard.

- **Juegos** — Ventaja: WD Dashboard muestra el estado de sus SSD y actualiza su firmware. Desventaja: Sus SSD usan el driver NVMe o AHCI de Windows; no hay driver propio que dé más FPS.
- **Portátil** — Ventaja: El driver de Windows gestiona bien el ahorro de energía de sus SSD. Desventaja: Algunos discos externos WD instalan drivers que solo usa su software de copia o cifrado.
- **PC viejo** — Ventaja: Si ya no usas su software de copia o cifrado, esos drivers sobran. Desventaja: Dashboard ocupa RAM; úsalo para actualizar y después ciérralo.

#### Micron (Crucial) (`micron`)

Alias: Micron, Crucial

Fabricante de memoria RAM y SSD con la marca Crucial. Para sus SSD publica Crucial Storage Executive.

- **Juegos** — Ventaja: Storage Executive actualiza el firmware de sus SSD. Desventaja: Sus SSD usan el driver de Windows; no hay driver propio que acelere los juegos.
- **Portátil** — Ventaja: Sus SSD funcionan con el ahorro de energía de Windows sin drivers extra. Desventaja: Momentum Cache guarda escrituras en RAM; si el portátil se apaga de golpe, puedes perder datos.
- **PC viejo** — Ventaja: Sus SSD funcionan con el driver de Windows sin instalar nada. Desventaja: Momentum Cache usa parte de la RAM; en un PC con poca RAM no conviene activarlo.

#### Kingston (`kingston`)

Alias: Kingston

Fabricante de memoria RAM, SSD y memorias USB. Para sus SSD publica Kingston SSD Manager.

- **Juegos** — Ventaja: SSD Manager actualiza el firmware de sus SSD. Desventaja: Sus SSD y su RAM usan los drivers de Windows; no hay driver propio que dé rendimiento extra.
- **Portátil** — Ventaja: Sus SSD no necesitan drivers del fabricante para el ahorro de energía. Desventaja: SSD Manager solo hace falta para actualizar el firmware; no lo dejes abierto.
- **PC viejo** — Ventaja: Sus productos funcionan sin instalar nada. Desventaja: Si ves un driver de Kingston, suele ser de una utilidad antigua; comprueba si la sigues usando.

#### Microsoft (`microsoft`)

Alias: Microsoft

Drivers que trae Windows o que publica Microsoft, como los de Xbox, Surface y los genéricos. Son la base de casi todos los dispositivos.

- **Juegos** — Ventaja: Los drivers de Windows son estables y funcionan con casi todo, incluidos los mandos de Xbox. Desventaja: Para la gráfica, el adaptador de pantalla básico de Microsoft no sirve para jugar; instala el del fabricante.
- **Portátil** — Ventaja: En los Surface, Microsoft publica todos los drivers y el firmware por Windows Update. Desventaja: En otros portátiles, los genéricos de Microsoft pueden perder ajustes del fabricante.
- **PC viejo** — Ventaja: Los genéricos de Windows no traen apps extra y gastan poco. Desventaja: No borres drivers de Microsoft que estén en uso; muchos son la base del sistema.

### Marca + tipo

#### AMD + tarjeta gráfica (`amd|{4d36e968-e325-11ce-bfc1-08002be10318}`)

Drivers Radeon (Adrenalin) para gráficas AMD dedicadas e integradas, incluidas las de Ryzen y Athlon.

- **Juegos** — Ventaja: Adrenalin trae Radeon Anti-Lag y ajustes por juego; en gráficas RDNA, también Radeon Super Resolution. Desventaja: Una versión nueva puede dar fallos en algún juego; reinstalar la anterior lo deshace.
- **Portátil** — Ventaja: El driver del fabricante del portátil va ajustado a su pantalla y su energía; el de AMD suele ser más nuevo. Desventaja: Funciones de ahorro como Vari-Bright pueden bajar el brillo o el contraste en batería.
- **PC viejo** — Ventaja: Las gráficas Vega y Polaris (Athlon, Ryzen y RX antiguos) tienen su propia rama de drivers; usa la que AMD indique para tu modelo. Desventaja: La gráfica integrada usa parte de la RAM del sistema como memoria de vídeo, y con poca RAM el juego y la gráfica compiten por ella.

#### NVIDIA + tarjeta gráfica (`nvidia|{4d36e968-e325-11ce-bfc1-08002be10318}`)

Drivers GeForce (Game Ready o Studio) y, en portátiles, la gestión de la gráfica híbrida (Optimus).

- **Juegos** — Ventaja: Game Ready trae ajustes para juegos recién salidos y permite Reflex y DLSS en los juegos que los admiten. Desventaja: Instalar con la app de NVIDIA añade procesos en segundo plano; puedes instalar solo el driver.
- **Portátil** — Ventaja: Con Optimus, la gráfica NVIDIA se apaga cuando no juegas y alarga la batería. Desventaja: Si un juego arranca en la integrada rinde mucho menos; asígnale la gráfica NVIDIA en la configuración de gráficos de Windows.
- **PC viejo** — Ventaja: Para GeForce antiguas, el último driver que las admite suele ser estable y suficiente. Desventaja: Los drivers más nuevos dejan fuera generaciones antiguas; no intentes forzarlos.

#### Intel + tarjeta gráfica (`intel|{4d36e968-e325-11ce-bfc1-08002be10318}`)

Drivers de gráficas Intel integradas (HD, UHD, Iris Xe) y dedicadas Arc.

- **Juegos** — Ventaja: Los drivers recientes mejoran la compatibilidad con juegos, sobre todo en Arc. Desventaja: Con una gráfica integrada, los ajustes del juego pesan más que la versión del driver.
- **Portátil** — Ventaja: El driver del fabricante del portátil incluye su ajuste de pantalla y el ahorro de energía del panel. Desventaja: Ese ahorro de energía del panel puede cambiar el brillo o el contraste en batería.
- **PC viejo** — Ventaja: Las gráficas Intel antiguas tienen una rama de drivers propia que sigue siendo la correcta para ellas. Desventaja: La integrada usa parte de la RAM del sistema; con poca RAM, el juego y la gráfica compiten por ella.

#### Intel + Wi-Fi (`intel|wifi`)

Drivers de Wi-Fi Intel (Wireless-AC, Wi-Fi 6, 6E y 7), incluidas las tarjetas Killer recientes.

- **Juegos** — Ventaja: Intel publica drivers de Wi-Fi a menudo y suelen ser estables. Desventaja: Alguna versión puede dar caídas o ping irregular; si empeora al actualizar, vuelve a la anterior.
- **Portátil** — Ventaja: El ahorro de energía del adaptador alarga la batería. Desventaja: Ese ahorro puede subir el ping en juegos online; enchufado, ponlo en máximo rendimiento.
- **PC viejo** — Ventaja: Los adaptadores Intel antiguos tienen drivers en Windows Update. Desventaja: Intel retira el soporte de modelos antiguos; para ellos, el último driver publicado es el que vale.

#### Realtek + Wi-Fi (`realtek|wifi`)

Drivers de Wi-Fi Realtek, comunes en portátiles económicos y adaptadores USB.

- **Juegos** — Ventaja: El driver más reciente del fabricante del equipo suele corregir caídas de conexión. Desventaja: Algunos adaptadores dan ping irregular con el ahorro de energía activo; desactívalo si lo notas.
- **Portátil** — Ventaja: El ahorro de energía alarga la batería. Desventaja: Puede subir el ping en juegos online.
- **PC viejo** — Ventaja: Windows Update tiene drivers para la mayoría de chips Wi-Fi de Realtek. Desventaja: Busca drivers de adaptadores USB solo en la web del fabricante del adaptador, nunca en webs de descargas.

#### MediaTek + Wi-Fi (`mediatek|wifi`)

Drivers de Wi-Fi MediaTek (antes Ralink), habituales en portátiles recientes con Wi-Fi 6.

- **Juegos** — Ventaja: Con el driver al día son estables para jugar online; depende del modelo. Desventaja: No hay descarga directa de MediaTek para usuarios; dependes del fabricante del equipo y de Windows Update.
- **Portátil** — Ventaja: El ahorro de energía alarga la batería. Desventaja: Algunos modelos dan caídas al volver de la suspensión; el driver del fabricante del portátil suele arreglarlo.
- **PC viejo** — Ventaja: Los chips Ralink antiguos funcionan con los drivers que trae Windows. Desventaja: Los Ralink muy antiguos pueden no tener driver para Windows 11.

#### Qualcomm o Killer + Wi-Fi (`qualcomm|wifi`)

Drivers de Wi-Fi Qualcomm Atheros y de las primeras Killer. Las Killer Wi-Fi 6 y posteriores suelen ser chips Intel.

- **Juegos** — Ventaja: Instalar solo el driver, sin la suite Killer, suele dar una conexión estable. Desventaja: La priorización de tráfico de la suite Killer puede dar ping irregular; prueba sin ella si notas cortes.
- **Portátil** — Ventaja: El ahorro de energía alarga la batería. Desventaja: Puede subir el ping en juegos online, y la suite Killer además gasta RAM y batería.
- **PC viejo** — Ventaja: Los chips Atheros antiguos tienen drivers en Windows Update. Desventaja: Los Atheros más viejos ya no reciben drivers; el último publicado suele ser el que vale.

#### Broadcom + Wi-Fi (`broadcom|wifi`)

Drivers de Wi-Fi Broadcom, frecuentes en portátiles antiguos y en Mac con Boot Camp.

- **Juegos** — Ventaja: El driver del fabricante del equipo es el más probado para ese modelo. Desventaja: Broadcom no publica drivers para usuarios; dependes del fabricante del equipo y de Windows Update.
- **Portátil** — Ventaja: El ahorro de energía alarga la batería. Desventaja: Puede subir el ping en juegos online, y en chips viejos también causar caídas.
- **PC viejo** — Ventaja: Windows Update suele tener driver para los chips más comunes. Desventaja: Muchos chips antiguos no tienen driver para Windows 11; depende del modelo.

#### Realtek + red cableada (`realtek|{4d36e972-e325-11ce-bfc1-08002be10318}`)

Drivers de red Realtek (Gigabit y 2,5 Gigabit), los más comunes en placas y portátiles.

- **Juegos** — Ventaja: El driver de Realtek o del fabricante de la placa corrige fallos y da acceso a los ajustes avanzados. Desventaja: Funciones de ahorro como Green Ethernet pueden causar cortes breves; desactívalas si los notas.
- **Portátil** — Ventaja: El ahorro de energía apaga el enlace sin cable y alarga la batería. Desventaja: Algunas versiones tardan en reconectar al volver de la suspensión.
- **PC viejo** — Ventaja: El driver que trae Windows suele bastar. Desventaja: Baja los drivers de Realtek solo de realtek.com o de la web de tu placa o portátil.

#### Intel + red cableada (`intel|{4d36e972-e325-11ce-bfc1-08002be10318}`)

Drivers de tarjetas de red Intel, comunes en placas de gama media y alta.

- **Juegos** — Ventaja: Intel publica drivers de red a menudo, y algunos modelos de 2,5 Gigabit recibieron correcciones de cortes. Desventaja: Ethernet de bajo consumo puede dar cortes breves; desactívalo si los notas.
- **Portátil** — Ventaja: El ahorro de energía alarga la batería cuando no hay cable. Desventaja: Algunos portátiles necesitan el driver de su fabricante para que funcione el encendido por red.
- **PC viejo** — Ventaja: Los adaptadores Intel antiguos funcionan con los drivers que trae Windows. Desventaja: Intel retira el soporte de modelos antiguos; para ellos, usa el último driver publicado.

#### Qualcomm o Killer + red cableada (`qualcomm|{4d36e972-e325-11ce-bfc1-08002be10318}`)

Drivers de red cableada Qualcomm Atheros y Killer Ethernet. El chip de las Killer depende del modelo; las recientes llevan Realtek.

- **Juegos** — Ventaja: Instalar solo el driver, sin la suite Killer, suele dar una conexión estable. Desventaja: La priorización de tráfico de Killer puede limitar la velocidad o dar ping irregular; prueba sin ella si lo notas.
- **Portátil** — Ventaja: El ahorro de energía alarga la batería cuando no hay cable. Desventaja: La suite Killer arranca con Windows y gasta RAM y batería.
- **PC viejo** — Ventaja: Las tarjetas antiguas con chip Atheros suelen funcionar con los drivers que trae Windows; en una Killer, depende del modelo. Desventaja: Los modelos antiguos ya no reciben drivers; el último publicado suele ser el que vale.

#### Realtek + audio (`realtek|{4d36e96c-e325-11ce-bfc1-08002be10318}`)

Drivers de audio Realtek, el chip de sonido más común en placas y portátiles.

- **Juegos** — Ventaja: El driver del fabricante del equipo trae Realtek Audio Console, con ecualizador y detección de conectores. Desventaja: Las mejoras de audio y algunos efectos pueden añadir retraso o crujidos; desactívalos si los notas.
- **Portátil** — Ventaja: El fabricante del portátil ajusta el driver a sus altavoces y su micrófono. Desventaja: El driver genérico de Realtek a menudo no se instala o pierde ese ajuste; usa el del fabricante del portátil.
- **PC viejo** — Ventaja: Si no usas el panel, el driver de audio de alta definición de Windows funciona sin apps extra. Desventaja: Con el driver de Windows pierdes el panel de Realtek y algunas funciones de los conectores.

#### Conexant + audio (`conexant|{4d36e96c-e325-11ce-bfc1-08002be10318}`)

Drivers de audio Conexant, ahora de Synaptics, habituales en portátiles de hace unos años.

- **Juegos** — Ventaja: El driver del fabricante del portátil da el audio completo con el ajuste del equipo. Desventaja: Sus paneles y efectos pueden causar cortes; desactiva los efectos si los notas.
- **Portátil** — Ventaja: Trae el ajuste de altavoces y micrófono del portátil. Desventaja: Sin el driver del fabricante, el micrófono interno o la salida de auriculares pueden fallar.
- **PC viejo** — Ventaja: Si da problemas, el driver de audio de alta definición de Windows suele funcionar. Desventaja: No hay drivers Conexant genéricos fiables; usa solo los del fabricante del portátil.

#### Cirrus Logic + audio (`cirrus-logic|{4d36e96c-e325-11ce-bfc1-08002be10318}`)

Drivers de audio y amplificadores Cirrus Logic, en portátiles recientes de gama alta y Mac con Boot Camp.

- **Juegos** — Ventaja: El driver del fabricante controla los amplificadores y da el volumen y la calidad previstos. Desventaja: No influye en el rendimiento; solo en el sonido.
- **Portátil** — Ventaja: Protege los altavoces limitando su potencia según el modelo. Desventaja: Sin el driver correcto los altavoces pueden sonar muy bajo o no sonar.
- **PC viejo** — Ventaja: Rara vez está en equipos viejos, salvo algunos Mac con Boot Camp. Desventaja: Solo vale el driver del fabricante del equipo, o Boot Camp en un Mac.

#### AMD + chipset (`amd|{4d36e97d-e325-11ce-bfc1-08002be10318}`)

Drivers de chipset AMD para Ryzen y Athlon, incluido el driver de energía del procesador.

- **Juegos** — Ventaja: El paquete de chipset de AMD instala el driver de energía y, en procesadores con 3D V-Cache, el que ayuda a repartir el juego entre núcleos. Desventaja: En la mayoría de equipos no da FPS extra; corrige y ajusta, no acelera.
- **Portátil** — Ventaja: El fabricante del portátil incluye el driver de energía de AMD ajustado a su modelo. Desventaja: El paquete de amd.com puede no traer los ajustes del fabricante del portátil; depende del equipo.
- **PC viejo** — Ventaja: El paquete de chipset de AMD sigue admitiendo muchos Athlon y Ryzen antiguos. Desventaja: El paquete instala varios drivers a la vez; borrar uno suelto puede afectar a la suspensión o a la energía.

#### Intel + chipset (`intel|{4d36e97d-e325-11ce-bfc1-08002be10318}`)

Drivers de chipset Intel, como el INF de chipset, Management Engine, Serial IO y la gestión térmica.

- **Juegos** — Ventaja: Con los drivers de Intel, Windows nombra y gestiona bien cada componente de la placa. Desventaja: El INF de chipset no da FPS; actualizarlo solo corrige nombres y compatibilidad.
- **Portátil** — Ventaja: El fabricante del portátil incluye Management Engine, Serial IO y la gestión térmica ajustados a su modelo. Desventaja: Si borras Serial IO o la gestión térmica, pueden dejar de ir el panel táctil o el control de ventiladores.
- **PC viejo** — Ventaja: Los drivers de chipset de Intel admiten muchas generaciones antiguas. Desventaja: Un Management Engine antiguo puede tener avisos de seguridad; actualízalo solo con el paquete del fabricante del equipo.

### Genérica

#### Otro dispositivo (`generic`)

Driver de un dispositivo sin notas propias. Antes de borrarlo, mira de qué marca es y si lo sigues usando.

- **Juegos** — Ventaja: Si es de un dispositivo que usas para jugar, mantenlo con la versión del fabricante. Desventaja: Si no sabes qué es, no lo borres sin hacer antes una copia.
- **Portátil** — Ventaja: En portátiles, muchos dispositivos poco conocidos son del fabricante del equipo y llevan funciones propias. Desventaja: Borrar un driver del fabricante del portátil puede desactivar teclas, sensores o el ahorro de energía.
- **PC viejo** — Ventaja: Limpiar drivers de dispositivos que ya no tienes ordena el almacén y libera algo de espacio. Desventaja: Limpiar drivers no da más FPS; en un PC viejo lo que más se nota es la RAM y el disco.

## Overclock: patrones y guías

De `catalog-notes/overclock.yml`. Un procesador de sobremesa está desbloqueado si su nombre encaja con algún patrón; en portátil siempre se trata como bloqueado. Para la RAM gana el primer patrón que encaja con el número de pieza, y los MT/s son el grupo `mts` por el multiplicador.

### Procesadores desbloqueados

- `\A.*\b(?:i[3579]-[0-9]{4,5}|Ultra [579] [0-9]{3})K[FS]?\b.*\z`
- `\A.*\bi[79]-[0-9]{4,5}XE?\b.*\z`
- `\A.*\bRyzen [3579] (?:PRO )?(?!5[0-9]{3}X3D\b)[0-9]{4}(?:X3D|XT|X|GE|GT|G|F)?\b.*\z`

### Números de pieza de RAM

- **Corsair**: `\ACM[A-Z]{1,4}[0-9]{1,3}GX[345]M[0-9][A-Z](?<mts>[0-9]{4})C[0-9]{1,2}[A-Z0-9./-]*\z` (MT/s = `mts` × 1)
- **G.Skill**: `\AF[345]-(?<mts>[0-9]{4})(?!CL)[A-Z][A-Z0-9/-]*\z` (MT/s = `mts` × 1)
- **Kingston**: `\A(?:KF|HX)4(?<mts>24|30|32|36|40|46|48)[CS][0-9]{2}[A-Z0-9/-]*\z` (MT/s = `mts` × 100)
- **Kingston**: `\AKF5(?<mts>[4-8][0-9])[CS][0-9]{2}[A-Z0-9/-]*\z` (MT/s = `mts` × 100)
- **Crucial**: `\ABLM?(?:[0-9]K)?[0-9]{1,2}G(?<mts>24|30|32|36|40|44)C[0-9]{2}[A-Z0-9./-]*\z` (MT/s = `mts` × 100)
- **Crucial**: `\ABL[SET](?:[0-9]K)?[0-9]{1,2}G4D(?<mts>24|30|32|36)[0-9A-Z][A-Z0-9./-]*\z` (MT/s = `mts` × 100)
- **Crucial**: `\AC[TP](?:[0-9]K)?[0-9]{1,2}G4[DS]F(?:S8|D8|RA)(?<mts>24|32)A[A-Z0-9./-]*\z` (MT/s = `mts` × 100)
- **Crucial**: `\AC[TP](?:[0-9]K)?[0-9]{1,2}G(?<mts>[4-8][0-9])C[0-9]{2}[US]5[A-Z0-9./-]*\z` (MT/s = `mts` × 100)
- **TeamGroup**: `\A[TF][A-Z0-9]{1,4}D[45][0-9]{1,3}G(?<mts>[0-9]{4})H?C[0-9]{2}[A-Z0-9-]*\z` (MT/s = `mts` × 1)
- **ADATA/XPG**: `\AA[DX][45][US](?<mts>[0-9]{4})[A-Z0-9-]*\z` (MT/s = `mts` × 1)

### Guías de BIOS

#### `ram-xmp-asus`

1. Reinicia y pulsa Supr (o F2) al arrancar para entrar en la BIOS.
2. Pulsa F7 para pasar al modo avanzado y ve a Ai Tweaker → Ai Overclock Tuner.
3. Elige XMP (en algunas placas, XMP I o XMP II) y el primer perfil.
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `ram-expo-asus`

En placas AM5, actualiza antes la BIOS: las primeras versiones subían demasiado el voltaje con EXPO y podían dañar el procesador.

1. Reinicia y pulsa Supr (o F2) al arrancar para entrar en la BIOS.
2. Pulsa F7 para pasar al modo avanzado y ve a Ai Tweaker → Ai Overclock Tuner.
3. Elige EXPO (placas AM5) o D.O.C.P. (placas AM4) y el primer perfil.
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `ram-xmp-msi`

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS.
2. Activa el botón XMP de la parte superior de la pantalla, o pulsa F7 para el modo avanzado y ve a OC → Extreme Memory Profile (XMP).
3. Elige el perfil 1.
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `ram-expo-msi`

En placas AM5, actualiza antes la BIOS: las primeras versiones subían demasiado el voltaje con EXPO y podían dañar el procesador.

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS.
2. Activa el botón A-XMP (placas AM4) o EXPO (placas AM5) de la parte superior de la pantalla, o pulsa F7 para el modo avanzado y busca la misma opción en OC.
3. Elige el perfil 1.
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `ram-xmp-gigabyte`

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS.
2. Pulsa F2 para pasar al modo avanzado y ve a Tweaker → Extreme Memory Profile (X.M.P.).
3. Elige el primer perfil (Profile1).
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `ram-expo-gigabyte`

En placas AM5, actualiza antes la BIOS: las primeras versiones subían demasiado el voltaje con EXPO y podían dañar el procesador.

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS.
2. Pulsa F2 para pasar al modo avanzado y ve a Tweaker.
3. En «Extreme Memory Profile (X.M.P.)» o «EXPO» (el nombre depende de la placa y de la versión de la BIOS), elige el primer perfil.
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa).

#### `ram-xmp-asrock`

1. Reinicia y pulsa F2 o Supr al arrancar para entrar en la BIOS.
2. Pasa al modo avanzado y ve a OC Tweaker → DRAM Profile (en algunas versiones de la BIOS, «DRAM Profile Configuration»).
3. Elige XMP y el primer perfil.
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `ram-expo-asrock`

En placas AM5, actualiza antes la BIOS: las primeras versiones subían demasiado el voltaje con EXPO y podían dañar el procesador.

1. Reinicia y pulsa F2 o Supr al arrancar para entrar en la BIOS.
2. Pasa al modo avanzado y ve a OC Tweaker → DRAM Profile (en algunas versiones de la BIOS, «DRAM Profile Configuration»).
3. Elige EXPO (placas AM5) o XMP (placas AM4) y el primer perfil.
4. Pulsa F10 para guardar y reiniciar.

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `ram-xmp-generic`

1. Reinicia y entra en la BIOS (suele ser Supr o F2 al arrancar; depende de la placa).
2. Busca en el apartado de memoria o de overclock la opción XMP y elige el primer perfil.
3. Guarda y reinicia (casi siempre con F10).

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Si no encuentras la opción, puede que tu placa no la tenga.

#### `ram-expo-generic`

En placas AM5, actualiza antes la BIOS: las primeras versiones subían demasiado el voltaje con EXPO y podían dañar el procesador.

1. Reinicia y entra en la BIOS (suele ser Supr o F2 al arrancar; depende de la placa).
2. Busca en el apartado de memoria o de overclock la opción EXPO, DOCP o XMP (el nombre depende de la marca) y elige el primer perfil.
3. Guarda y reinicia (casi siempre con F10).

El primer arranque puede tardar más de lo normal. Si el PC no arranca, espera: muchas placas vuelven solas a los valores de fábrica tras varios intentos. Si no lo hace, borra la CMOS (mira el manual de tu placa). Si no encuentras la opción, puede que tu placa no la tenga.

#### `cpu-intel-asus`

Antes de empezar: si tu procesador es Intel Core de 13.ª o 14.ª generación, no sigas estos pasos: actualiza la BIOS y deja «Intel Default Settings».

1. Reinicia y pulsa Supr (o F2) al arrancar para entrar en la BIOS. Pulsa F7 para el modo avanzado y ve a Ai Tweaker.
2. En «ASUS MultiCore Enhancement» elige la opción que quita los límites de potencia (por ejemplo «Enabled – Remove All limits»; el texto exacto depende de la BIOS). En muchas placas ya viene así de fábrica.
3. Pulsa F10 para guardar y reiniciar.

Así el procesador mantiene el turbo más tiempo, pero gasta más energía y se calienta más: necesitas un buen disipador. Vigila la temperatura y, si sube mucho o el PC se vuelve inestable, vuelve atrás eligiendo «Disabled – Enforce All limits» (con «Auto» muchas placas siguen sin límites).

#### `cpu-intel-msi`

Antes de empezar: si tu procesador es Intel Core de 13.ª o 14.ª generación, no sigas estos pasos: actualiza la BIOS y deja «Intel Default Settings».

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS. Pulsa F7 para el modo avanzado y ve a OC.
2. En placas recientes, en «CPU Cooler Tuning» elige el tipo de disipador que tienes de verdad: con un disipador grande o refrigeración líquida la placa sube los límites de potencia; con el disipador de serie los deja bajos. En placas más antiguas la opción puede llamarse «Enhanced Turbo» (depende de la BIOS).
3. Pulsa F10 para guardar y reiniciar.

Así el procesador mantiene el turbo más tiempo, pero gasta más energía y se calienta más. Vigila la temperatura y, si sube mucho o el PC se vuelve inestable, vuelve a la opción anterior.

#### `cpu-intel-gigabyte`

Antes de empezar: si tu procesador es Intel Core de 13.ª o 14.ª generación, no sigas estos pasos: actualiza la BIOS y deja «Intel Default Settings».

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS. Pulsa F2 para el modo avanzado y ve a Tweaker → Advanced CPU Settings (el nombre depende de la BIOS).
2. En placas más antiguas, activa «Enhanced Multi-Core Performance». En las recientes, deja los límites de potencia en «Auto»: en muchas placas de la serie Z ya vienen quitados de fábrica. No escribas cifras de vatios a mano.
3. Pulsa F10 para guardar y reiniciar.

Sin límites el procesador mantiene el turbo más tiempo, pero gasta más energía y se calienta más: necesitas un buen disipador. Vigila la temperatura y, si sube mucho o el PC se vuelve inestable, desactiva la opción.

#### `cpu-intel-asrock`

Antes de empezar: si tu procesador es Intel Core de 13.ª o 14.ª generación, no sigas estos pasos: actualiza la BIOS y deja «Intel Default Settings».

1. Reinicia y pulsa F2 o Supr al arrancar para entrar en la BIOS y pasa al modo avanzado.
2. Los límites de potencia están en OC Tweaker (el apartado exacto depende de la BIOS). Déjalos en «Auto»: en muchas placas de la serie Z eso ya deja al procesador usar los límites altos que fija la placa. No escribas cifras de vatios a mano.
3. Pulsa F10 para guardar y reiniciar.

Con límites altos el procesador mantiene el turbo más tiempo, pero gasta más energía y se calienta más: necesitas un buen disipador. Vigila la temperatura y, si el PC se vuelve inestable, carga los valores por defecto de la BIOS.

#### `cpu-intel-generic`

Antes de empezar: si tu procesador es Intel Core de 13.ª o 14.ª generación, no sigas estos pasos: actualiza la BIOS y deja «Intel Default Settings».

1. Reinicia y entra en la BIOS (suele ser Supr o F2 al arrancar; depende de la placa).
2. Busca en el apartado de overclock o de procesador las opciones de límites de potencia («Power Limit») o «Multi-Core Enhancement». Usa solo las opciones automáticas del fabricante; no escribas vatios ni voltajes a mano.
3. Guarda y reinicia (casi siempre con F10).

Sin límites el procesador mantiene el turbo más tiempo, pero gasta más energía y se calienta más: necesitas un buen disipador. Vigila la temperatura y, si el PC se vuelve inestable, carga los valores por defecto de la BIOS.

#### `cpu-amd-asus`

1. Reinicia y pulsa Supr (o F2) al arrancar para entrar en la BIOS. Pulsa F7 para el modo avanzado.
2. Ve a Advanced → AMD Overclocking (acepta el aviso) → Precision Boost Overdrive y elige «Enabled». En algunas placas también está en Ai Tweaker.
3. Pulsa F10 para guardar y reiniciar.

«Enabled» deja que la placa suba sola los límites del procesador. No entres en «Curve Optimizer» ni cambies voltajes. La ganancia suele ser pequeña y el procesador se calienta más: vigila la temperatura y, si el PC se vuelve inestable, vuelve a «Auto». Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `cpu-amd-msi`

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS. Pulsa F7 para el modo avanzado y ve a OC.
2. En «Precision Boost Overdrive» elige «Enabled» (en algunas versiones de la BIOS está dentro de «AMD Overclocking»).
3. Pulsa F10 para guardar y reiniciar.

«Enabled» deja que la placa suba sola los límites del procesador. No entres en «Curve Optimizer» ni cambies voltajes. La ganancia suele ser pequeña y el procesador se calienta más: vigila la temperatura y, si el PC se vuelve inestable, vuelve a «Auto». Los nombres de los menús dependen de la placa y de la versión de la BIOS.

#### `cpu-amd-gigabyte`

1. Reinicia y pulsa Supr al arrancar para entrar en la BIOS. Pulsa F2 para el modo avanzado.
2. Busca «Precision Boost Overdrive» en Tweaker o en Settings → AMD Overclocking (depende de la versión de la BIOS) y elige «Enabled».
3. Pulsa F10 para guardar y reiniciar.

«Enabled» deja que la placa suba sola los límites del procesador. No entres en «Curve Optimizer» ni cambies voltajes. La ganancia suele ser pequeña y el procesador se calienta más: vigila la temperatura y, si el PC se vuelve inestable, vuelve a «Auto».

#### `cpu-amd-asrock`

1. Reinicia y pulsa F2 o Supr al arrancar para entrar en la BIOS y pasa al modo avanzado.
2. Busca «Precision Boost Overdrive» en Advanced → AMD Overclocking o en OC Tweaker (depende de la versión de la BIOS) y elige «Enabled».
3. Pulsa F10 para guardar y reiniciar.

«Enabled» deja que la placa suba sola los límites del procesador. No entres en «Curve Optimizer» ni cambies voltajes. La ganancia suele ser pequeña y el procesador se calienta más: vigila la temperatura y, si el PC se vuelve inestable, vuelve a «Auto».

#### `cpu-amd-generic`

1. Reinicia y entra en la BIOS (suele ser Supr o F2 al arrancar; depende de la placa).
2. Busca «Precision Boost Overdrive» en el apartado de overclock o en «AMD Overclocking» y elige «Enabled».
3. Guarda y reinicia (casi siempre con F10).

«Enabled» deja que la placa suba sola los límites del procesador. No entres en «Curve Optimizer» ni cambies voltajes. La ganancia suele ser pequeña y el procesador se calienta más: vigila la temperatura y, si el PC se vuelve inestable, vuelve a «Auto».

#### `ram-laptop`

En los portátiles casi nunca existe la opción XMP o EXPO en la BIOS, y si la RAM va soldada no se puede cambiar. Si tu portátil tiene ranuras libres, lo que más ayuda es tener dos módulos iguales (doble canal) de una velocidad que admita el portátil; míralo en su manual.

#### `cpu-locked`

Este procesador viene bloqueado de fábrica: no se puede subir. OpTicX ya lo deja en su turbo máximo.

## Notas de la instalación

De `catalog-notes/install-notes.yml`. El archivo se deja en el escritorio al terminar la instalación y se abre una vez tras el reinicio. El contenido sale del estado real del PC, no del perfil teórico.

### Cabecera

- **Nombre del archivo**: Notas de OpTicX.txt
- **Título**: Notas de la instalación de OpTicX
- **Perfil**: Perfil
- **Fecha**: Fecha
- **Windows**: Windows (compilación)
- **Perfil desconocido**: no se pudo saber qué perfil se eligió

### Secciones

- **Aplicados**: Cambios aplicados
- **Aplicaciones quitadas**: Aplicaciones quitadas
- **Otros ajustes activos**: Otros ajustes activos (fuera del perfil)
- **No aplicado**: No aplicado
- **Arranque y recuperación**: Arranque y recuperación
- **Cómo deshacer**: Cómo deshacer
- **Reinicio**: Reinicio

### Motivos de omisión

- **No compatible**: no es compatible con este equipo
- **Protección contra alteraciones**: requiere desactivar la Protección contra alteraciones de Windows Security
- **No quedó aplicado**: no quedó aplicado
- **Parcial**: aplicado solo en parte
- **Error**: error al comprobarlo

### Arranque y recuperación

- **Menú ya estándar**: El menú de arranque ya estaba en modo estándar.
- **Menú corregido**: El menú de arranque estaba en modo clásico y se pasó a modo estándar.
- **Menú no revisado**: No se pudo revisar el menú de arranque.
- **Recuperación activa**: El entorno de recuperación de Windows está activo.
- **Recuperación no activada**: No se pudo activar el entorno de recuperación de Windows.

### Textos fijos

- **Deshacer**: Para deshacer un cambio o todos, abre OpTicX y usa las páginas Catálogo y Perfiles.
- **Antes de OpTicX**: Al revertir, el equipo vuelve a como estaba antes de OpTicX. Si antes instalaste otro playbook, sus cambios se quedan.
- **Reinicio**: Reinicia el equipo para que todos los cambios surtan efecto.

### Perfiles

- **seguro**: Seguro
- **competitivo**: Competitivo
- **extremo**: Extremo
- **torneo**: Torneo
- **hardcore**: Hardcore

### Categorías

- **gaming**: Juegos
- **input**: Ratón y teclado
- **network**: Red
- **dns**: DNS
- **power**: Energía
- **system**: Sistema
- **services**: Servicios
- **privacy**: Privacidad
- **security**: Seguridad
- **apps**: Aplicaciones
