# OpTicX: todas las funciones del sistema

Inventario de lo que hace OpTicX, qué modifica y qué valores escribe. Sirve para buscar qué optimizaciones faltan.

- **Estado:** código del 27/12/2026 (v0.9.28).
- **Origen:** las tablas de los apartados 4 a 10 salen del catálogo, las notas y el código, no de memoria. Las cifras y los apartados 3 y 4 se regeneran con `OpTicX.Build.exe --docs`; el resto se revisa a mano.
- **Para buscar ideas:** ve directo al [apartado 13](#13-qué-falta-ideas-para-añadir) y comprueba antes el [apartado 12](#12-lo-que-opticx-no-hace-a-propósito).

## Índice

- [1. Resumen](#1-resumen)
- [2. Cómo aplica y deshace cada cambio](#2-cómo-aplica-y-deshace-cada-cambio)
- [3. Perfiles](#3-perfiles)
- [4. Catálogo completo](#4-catálogo-completo)
- [5. Energía](#5-energía)
- [6. Servicios](#6-servicios)
- [7. Páginas de la app](#7-páginas-de-la-app)
- [8. BIOS y guías](#8-bios-y-guías)
- [9. Programas](#9-programas)
- [10. Arreglos y limpieza](#10-arreglos-y-limpieza)
- [11. Playbook, actualizaciones y archivos](#11-playbook-actualizaciones-y-archivos)
- [12. Lo que OpTicX no hace, a propósito](#12-lo-que-opticx-no-hace-a-propósito)
- [13. Qué falta: ideas para añadir](#13-qué-falta-ideas-para-añadir)

## 1. Resumen

| Qué | Cuánto |
|---|---|
| Opciones del catálogo | 284: 249 con interruptor y 35 solo informativas |
| Cambios concretos que escriben | 450 |
| Riesgo | 209 bajo, 42 medio, 33 alto |
| Opciones en algún perfil | 95; las otras 189 solo se activan a mano |
| Ajustes de energía con nota propia | 173, de los que «OpTicXit Power plan» escribe 48 |
| Servicios clasificados | 60 bloqueados, 10 de Defender y 73 con aviso de qué se pierde |
| Ajustes de BIOS explicados | 36 |
| Guías paso a paso de BIOS | 22 |
| Programas instalables | 33 |
| Arreglos | 13, más la prueba de RAM de Windows |
| Opciones con su efecto ya medido | 0 de 284 |

> **El dato más importante para decidir qué añadir:** 284 de las 284 opciones tienen la evidencia en «pendiente». Sabemos qué cambia cada una, pero no hay ninguna medida propia de cuánto mejora.

**Partes del sistema**

| Parte | Qué es |
|---|---|
| `OpTicX.App` | La app de escritorio (WPF, .NET Framework 4.8). Se ejecuta como administrador. Español, inglés, portugués, francés y alemán; los textos del catálogo, en español e inglés. |
| `OpTicX.Engine` | El motor: lee y escribe los cambios, guarda los originales, sensores, drivers, análisis y actualizaciones. |
| `OpTicX.Cli` | Programa de consola que usa el playbook. |
| `catalog/` | Un archivo YAML por opción: textos, riesgo, perfiles, cambios y fuentes. |
| `catalog-notes/` | Notas de energía, BIOS, drivers, overclock, programas, playbook e instalación. |
| `tools/OpTicX.Build` | Genera los playbooks para AME Wizard y los archivos de cada versión. |
| `site/` | Página web en inglés y español, publicada en Vercel (carpeta `site/` de la rama principal). |

## 2. Cómo aplica y deshace cada cambio

1. **Comprueba si es compatible:** compilación de Windows, marca de la gráfica, portátil o sobremesa, RAM y Protección contra alteraciones.
2. **Lee el valor actual.** Si ya está puesto, no escribe nada.
3. **Guarda el original** antes de escribir. Solo guarda el primero, así que repetir una opción no lo pisa.
4. **Escribe** y apunta en el registro el valor de antes y el de después.
5. **Al deshacer,** devuelve el original guardado. Si no hay, usa el valor de fábrica de Windows, salvo en «Revertir todo», que solo toca lo que OpTicX cambió.

**Estados de una opción:** aplicada, no aplicada, parcial, revertida por Windows, no compatible o error.

**Tipos de cambio que sabe hacer el motor**

| Tipo | Cómo lo hace | Usos en el catálogo |
|---|---|---|
| Registro | Escribe o borra un valor en HKLM o HKCU | 256 |
| Servicio | Tipo de inicio con `sc.exe`. Los vitales están bloqueados en el motor | 61 |
| App de Windows | La quita solo para tu usuario, nunca para todos | 17 |
| Valor de dispositivo | Un valor por cada dispositivo que coincida | 16 |
| Tarea programada | La activa o desactiva | 32 |
| Ajuste de energía | `powercfg`, dentro del plan de OpTicX | 13 |
| Driver de NVIDIA | NvAPI, la interfaz oficial; perfil global | 18 |
| Exclusión de Defender | Excluye carpetas de juegos | 6 |
| TCP de Windows | `Set-NetTCPSetting` y `Set-NetOffloadGlobalSetting` | 4 |
| Arranque | `bcdedit` | 4 |
| DNS | `netsh`, solo IPv4 | 3 |
| Adaptador de red | Un valor en cada adaptador | 3 |
| Característica opcional | DISM, sin `/Remove`: vuelve a activarse sin descargar nada. .NET, DirectPlay, vídeo, virtualización, WSL y Hyper-V están protegidos | 5 |
| Función de Windows | Activa una función que Windows ya trae y reparte poco a poco. Deshacer borra solo esa elección | 3 |
| Plan de energía | Crea y activa «OpTicXit Power plan», copia de Alto rendimiento, o una copia de Máximo rendimiento | 2 |
| Dispositivo | Lo desactiva con `pnputil` | 2 |
| Discord | Una palabra de su `settings.json`, con copia | 1 |
| Programa de inicio | La marca de «deshabilitado» del Administrador de tareas; no borra la entrada | 1 |
| Visibilidad de energía | Muestra los ajustes ocultos | 1 |
| Memoria de Windows | `Enable-MMAgent` y `Disable-MMAgent` | 1 |
| Almacenamiento reservado | DISM | 1 |
| Compresión de memoria | `Enable-MMAgent`. Solo en Overclock → RAM | — |
| Archivo de paginación | Lo devuelve a la gestión de Windows. Solo en Overclock → RAM | — |

Un ajuste que quepa en estos tipos se añade con un archivo YAML. Los demás necesitan código nuevo.

## 3. Perfiles

Cada perfil incluye todo lo del anterior. Se puede desmarcar cualquier opción antes de aplicar.

| Perfil | Opciones | Nuevas | Qué aporta |
|---|---|---|---|
| Seguro | 27 | 27 | Mejora captura, red y energía sin quitar nada que uses. También para portátiles. |
| Competitivo | 70 | 43 | Quita servicios, apps y ahorros de energía que no sirven para jugar. |
| Extremo | 85 | 15 | Quita las protecciones del procesador y del núcleo que cuestan rendimiento. |
| Torneo | 94 | 9 | Quita SmartScreen, los avisos de UAC y las actualizaciones automáticas. Defender, la Tienda y Game Pass siguen funcionando. |
| Hardcore | 95 | 1 | No da más rendimiento que Torneo: solo quita avisos. Defender, la Tienda y Game Pass siguen funcionando. |

**Seguro añade:** Desactivar las optimizaciones de pantalla completa, Desactivar la grabación en segundo plano (Game DVR), Activar la programación de GPU acelerada por hardware, Desactivar MPO (superposiciones de varios planos), NVIDIA: usar los Hz más altos, NVIDIA: caché de sombreadores sin límite, Menos CPU reservada para tareas de fondo, Optimizaciones para juegos en ventana, Que el mantenimiento no despierte el PC, OpTicXit Power plan, Quitar el límite de red de Windows, No bajar el sonido durante una llamada, Mantener la optimización semanal de los discos, Menús sin espera, Quitar la espera de los programas de inicio, Silenciar los avisos de consejos y de inicio, Mantener activado TRIM, No guardar el historial de actividad, Quitar los anuncios y las sugerencias de Windows, Impedir que las apps se ejecuten en segundo plano, Edge: no enviar datos de uso, Desactivar los experimentos de Microsoft, Desactivar las encuestas de Windows, Apagar las tareas de calidad y medición, Sin consejos basados en tus datos, Telemetría al mínimo, Desactivar Usage and Quality Insights.

**Competitivo añade:** NVIDIA: desactivar Ansel (desmarcada por defecto), NVIDIA: latencia baja, NVIDIA: preferir rendimiento máximo, NVIDIA: calidad de imagen mínima (desmarcada por defecto), NVIDIA: texturas en alto rendimiento, NVIDIA: apagar la sincronización vertical, AMD: gráfica integrada a máximo rendimiento, Procesador: priorizar el rendimiento, Mantener despiertos todos los núcleos del procesador, Desactivar la hibernación, Intel: gráfica integrada a máximo rendimiento, Mostrar las opciones de energía ocultas, Quitar el ahorro de energía de USB y PCIe, Quitar la aceleración del ratón, Quitar los atajos de Teclas especiales, Quitar el ahorro de energía de la tarjeta de red, Desactivar Delivery Optimization, Desactivar el Fault Tolerant Heap, No crear nombres cortos 8.3 en NTFS, No guardar la fecha de último acceso, Desactivar el servicio de impresión, Desactivar servicios que no se usan para jugar, Quitar la nube y los destacados del buscador, Desactivar Copilot, Chat, Cortana y la búsqueda web, Desactivar el servicio de telemetría, Desactivar la voz en línea, Apagar el registro de diagnóstico de energía (Sleep Study), Apagar las tareas de recopilación de datos, Desactivar la recopilación de escritura, Desactivar la activación por voz, Quitar los widgets, Apagar las funciones de IA de Windows, Quitar Clipchamp, Quitar Microsoft Family, Quitar Centro de opiniones, Quitar Mapas, Quitar Microsoft Noticias, Quitar Microsoft Solitaire Collection, Quitar Microsoft Teams, Quitar Sugerencias, Quitar Microsoft To Do, Quitar El Tiempo, Discord: quitar la aceleración por hardware.

**Extremo añade:** Quitar el reposo de los SSD NVMe, No frenar los programas en segundo plano, Quitar las animaciones de ventanas, Quitar la transparencia, Desactivar SysMain (Superfetch), Desactivar la indexación de búsqueda, Desactivar la sincronización de ajustes, Quitar Copilot, Quitar Dev Home, Quitar LinkedIn, Quitar Power Automate, Navegadores: cerrar del todo al cerrarlos, Quitar las mitigaciones de Spectre y Meltdown, Excluir las carpetas de juegos del análisis de Defender, Desactivar el aislamiento del núcleo (VBS) y la integridad de memoria (HVCI) (desmarcada por defecto).

**Torneo añade:** Desactivar los estados de reposo del procesador (desmarcada por defecto), Quitar el ahorro de energía de cada dispositivo USB, Atender el controlador USB en otro núcleo (desmarcada por defecto), Desactivar el hipervisor de Windows, Desactivar el almacenamiento reservado, Windows Update solo a mano, Discord con prioridad baja, Desactivar SmartScreen, UAC sin avisos.

**Hardcore añade:** Ocultar Seguridad de Windows en Configuración (desmarcada por defecto).

**Al cambiar de perfil:** la app enseña qué se aplica y qué se revierte, crea un punto de restauración y solo escribe cuando confirmas. Extremo y Torneo piden aceptar el riesgo; Hardcore pide escribir su nombre.

**En ningún perfil:** AMD: ajustes de la gráfica Radeon, AMD: apagar el reposo profundo (ULPS), HDR automático en los juegos, Superresolución automática (Auto SR), DirectStorage, DXVK en juegos antiguos, Frecuencia de pantalla dinámica, Limitar los FPS, Modo Juego, Desactivar el Modo Juego, Desactivar el servicio de grabación de Game Bar, Desactivar las interrupciones de la gráfica, Portátiles con dos gráficas (CASO), Intel: optimización por juego (APO), Intel Binary Optimization Tool, Intel: núcleos rápidos y de eficiencia, Intel: qué tocar en Intel Graphics Software, Intel Core Ultra 200S: arreglo de rendimiento, Intel de 13.ª y 14.ª: evitar cuelgues, Sonido estéreo con el micrófono abierto, Lossless Scaling, Más prioridad para los juegos (MMCSS), Prioridad alta para los hilos de juego registrados en MMCSS, Ajustes del programador multimedia que no hacen nada, Ratones de muchos Hz sin tirones, Arreglo de los tirones con el ratón, Driver NVMe nativo, NVIDIA: limitar los FPS a tu pantalla, NVIDIA: desactivar HDCP, NVIDIA: OpenGL en varios núcleos, NVIDIA: forzar la frecuencia máxima, NVIDIA: quitar todo el ahorro de energía, NVIDIA: quitar el límite de temperatura, Más rendimiento en AMD Ryzen, Sombreadores ya preparados (Advanced Shader Delivery), Special K, Frecuencia variable en más juegos, Modo Xbox, Apagar el procesador de eventos de energía, Apagar la suspensión moderna, Plan «Máximo rendimiento» de Windows, MouseHoverTime y ForegroundLockTimeout, Repetición de teclas más rápida al escribir, Desactivar el Bluetooth, Rechazar desvíos de red no pedidos, Desactivar el ayudante de IP, Apagar LLMNR, No reaccionar a cortes breves del cable, Desactivar el algoritmo de Nagle, Apagar el contador de uso de datos, TCPNoDelay y DefaultTTL, Ajustes de red que no te dan nada, Avisar de cada paquete de red al momento, Copiar más rápido desde un NAS, Confirmar al instante los paquetes TCP, Fijar la ventana de descarga TCP, Aviso de congestión de red (ECN), TCP Chimney, un ajuste retirado, No agrupar los datos recibidos (RSC), Marcas de tiempo TCP siempre activas, Desactivar los túneles Teredo, No conectar a redes Wi-Fi sugeridas, Desactivar el Wi-Fi, Usar el DNS de Cloudflare, Usar el DNS de Google, Usar el DNS de Quad9, Desactivar la reproducción automática, Temporizador sin pausas en reposo, Usar el reloj de la placa (HPET), Usar el pulso de la placa, Desactivar Reanudar (seguir lo que hacías en el móvil), Ajustes peligrosos que otros venden, No cifrar el disco automáticamente, Desactivar temporizadores y controladores heredados, Desactivar dispositivos que casi nadie usa, Mantener el núcleo de Windows en la RAM, Mover ventanas solo con el borde, Apagar la iluminación RGB de Windows, Apertura rápida del Explorador, Tener el Explorador listo de antemano, Explorador sin archivos recientes, Abrir el Explorador en «Este equipo», Cerrar rápido las apps colgadas al apagar, Apagar de verdad (sin inicio rápido), Desactivar la impresión por Internet, Quitar Imprimir en PDF, Desactivar Carpetas de trabajo, Quitar los documentos XPS, Ver las extensiones de los archivos, Carpetas grandes sin espera, Resolución del temporizador para todo el sistema, Quitar el tope de espera de los discos SATA, Prioridad del reloj (IRQ8), Más hilos de trabajo del sistema, Caché de archivos grande, Quitar efectos del Explorador, Quitar el desenfoque al iniciar sesión, Quitar el aviso de poco espacio, Baja latencia al abrir programas, Baja latencia en Inicio y menús, Desactivar tareas de fondo poco útiles, Apagar el diagnóstico automático de la RAM, Ajustes de memoria antiguos o de servidor, Dar más memoria al sistema de archivos, No unir páginas de memoria iguales, Desactivar la precarga de programas, No iniciar sesión solo tras actualizar, Desactivar el diagnóstico programado, Win32PrioritySeparation, No buscar accesos directos rotos, Tiempos de espera al apagar, Sin menús al arrastrar ventanas, Desactivar el sensor de almacenamiento, Agrupar servicios en menos procesos svchost, Barra de tareas más limpia, Cerrar programas colgados desde la barra de tareas, Mostrar iconos en vez de miniaturas, Resolución del temporizador, Más CPU para el programa activo, Desactivar Windows Update por completo, Desactivar Windows Update sin tocar la Tienda ni Xbox, Desactivar la red móvil, Desactivar los datos de contactos y mensajes, Dejar de compartir archivos en la red, Desactivar la ubicación, Desactivar el servicio Windows Insider, Desactivar el inventario de compatibilidad, Desactivar los discos iSCSI, Desactivar el seguimiento de accesos directos, Desactivar la zona con cobertura móvil, Desactivar los pagos y el NFC, Desactivar los archivos sin conexión, Desactivar el control parental, Desactivar el servicio de teléfono, Desactivar el asistente de compatibilidad, Desactivar la instalación de apps a distancia, Desactivar los servicios de escáner, Desactivar los sensores, Desactivar las tarjetas inteligentes, Dejar de buscar aparatos en la red, Desactivar las pantallas inalámbricas, Desactivar los servicios de Xbox, Desactivar el inventario de programas, No registrar qué programas usas, Desactivar el historial del portapapeles, Desactivar seguir en otro dispositivo, No descargar iconos y apps de aparatos, Desactivar los informes de error, No descargar fuentes de Internet, Desactivar el seguimiento del Reproductor, Office: no enviar datos de diagnóstico, No descargar ajustes remotos de Microsoft, Quitar «Terminar de configurar el PC», No actualizar los modelos de voz, Inicio y Explorador sin recomendaciones, No dar tu lista de idiomas a las webs, No archivar apps que usas poco, Quitar Microsoft 365 Copilot, Quitar Outlook (nuevo), Quitar Enlace Móvil, Brave: sin cartera, Rewards, VPN ni IA, Brave: quitar la aceleración por hardware, No descargar el modelo de IA de Chrome, Chrome: quitar la aceleración por hardware, Ahorro de memoria en Chrome, Edge: sin IA en textos, historial ni webs, Edge: sin Copilot ni IA, Quitar los añadidos de Edge, Edge: quitar la aceleración por hardware, Edge: menos conexiones por su cuenta, No precargar pestañas nuevas en Edge, Edge: sin noticias, recompensas ni sugerencias, Edge: dormir las pestañas a los 5 minutos, Dormir las pestañas de Edge que no usas, Edge: que EdgeUpdate no trabaje en segundo plano, Edge: apagar los servicios de EdgeUpdate, Bloc de notas y Paint sin IA, Que OneDrive no arranque con Windows, Opera GX: fondo y aceleración, Microsoft Store: sin actualizaciones automáticas, Desactivar la protección en tiempo real de Microsoft Defender, Desactivar Microsoft Defender por completo, Quitar los análisis programados de Defender, Permitir siempre los dispositivos DMA externos, Desactivar PowerShell 2.0, Desactivar la Asistencia remota, Ocultar los avisos de Seguridad de Windows, Desactivar UAC por completo, Impedir que la placa instale programas.

## 4. Catálogo completo

«No existe» significa que Windows trae ese valor sin crear. La columna «De fábrica» solo se usa si no hay un original guardado.

### Gaming (52)

#### AMD: ajustes de la gráfica Radeon

*`amd-software-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · solo AMD*

- **Qué hace:** En la página «Perfiles Radeon» eliges baja latencia, alto rendimiento o calidad máxima, o cambias cada ajuste por separado: Anti-Lag, Boost, sincronización vertical, límite de FPS y más. Son los mismos ajustes de AMD Software.
- **Qué ganas:** Menos retraso, sobre todo cuando la gráfica va al límite.
- **Qué pierdes:** Sin sincronización vertical la imagen puede verse cortada.
- **Fuente:** <https://www.amd.com/en/products/software/adrenalin.html>, <https://gpuopen.com/manuals/adlx/>

#### AMD: apagar el reposo profundo (ULPS)

*`amd-ulps-off` · riesgo medio · solo a mano · **experimental** · solo AMD · avisa en portátiles*

- **Qué hace:** Evita que el driver apague una gráfica AMD que no se usa. Solo si tu driver tiene ese valor. Necesita reiniciar.
- **Qué ganas:** Puede arreglar pantallas en negro o cuelgues al despertar, o programas de ajuste que no ven la gráfica. No da FPS.
- **Qué pierdes:** Más consumo en reposo. En un portátil, bastante menos batería.
- **Fuente:** <https://www.amd.com/en/support>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `EnableUlps` (dword) en la clave del driver; PCI {4d36e968-e325-11ce-bfc1-08002be10318} (opcional: se salta si no existe) | 0 | 1 |

#### HDR automático en los juegos

*`auto-hdr-on` · riesgo bajo · solo a mano · Windows 11*

- **Qué hace:** Da colores y brillo HDR a juegos DirectX 11 y 12 que no lo traen. Es el mismo interruptor de Configuración, Pantalla, HDR. Se nota al volver a abrir el juego.
- **Qué ganas:** Mejor imagen en una pantalla HDR.
- **Qué pierdes:** No sube los FPS y puede costar alguno. Sin pantalla HDR, o con HDR apagado en Windows, no hace nada.
- **Fuente:** <https://support.microsoft.com/en-us/windows/hardware/display-graphics/use-auto-hdr-for-better-gaming-in-windows>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\DirectX\UserGpuPreferences\DirectXUserGlobalSettings`, solo su parte `AutoHDREnable` (string) | 1 | no existe |

#### Superresolución automática (Auto SR)

*`auto-sr-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 24H2 o posterior*

- **Qué hace:** Windows dibuja el juego a menos resolución y lo agranda con el chip de IA. Está en Configuración, Pantalla, Gráficos, y solo aparece en algunos Copilot+ PC y consolas ROG Xbox Ally X.
- **Qué ganas:** Más FPS en juegos compatibles con poca pérdida de imagen.
- **Qué pierdes:** Sin chip de IA compatible no se puede activar. En una gráfica dedicada usa DLSS, FSR o XeSS.
- **Fuente:** <https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/>

#### DirectStorage

*`directstorage-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 24H2 o posterior*

- **Qué hace:** Permite que un juego cargue sus datos del SSD con menos trabajo del procesador. No hay nada que activar: lo usa el juego, si su estudio lo ha incluido. Instala el juego en un SSD NVMe.
- **Qué ganas:** Cargas más cortas en los juegos que lo usan.
- **Qué pierdes:** No cambia nada en los demás juegos. En un disco duro no aporta.
- **Fuente:** <https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/>

#### DXVK en juegos antiguos

*`dxvk-info` · riesgo alto · solo a mano · solo informa, no cambia nada · **experimental***

- **Qué hace:** Cambia el DirectX 8, 9, 10 u 11 de un juego por Vulkan copiando unos archivos en su carpeta. OpTicX no lo instala. Si lo pruebas, descárgalo solo de su página oficial y guarda los archivos originales.
- **Qué ganas:** Puede arreglar juegos antiguos que van mal con gráficas o drivers modernos.
- **Qué pierdes:** Sus propios autores avisan de que en juegos en línea te pueden expulsar la cuenta, también en los de un jugador con parte en línea.
- **Fuente:** <https://github.com/doitsujin/dxvk>

#### Frecuencia de pantalla dinámica

*`dynamic-refresh-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11*

- **Qué hace:** Windows sube los Hz al desplazarte o escribir y los baja cuando no hace falta. Está en Configuración, Pantalla, Pantalla avanzada, y solo sale en pantallas compatibles, casi siempre de portátil.
- **Qué ganas:** Movimiento fluido gastando menos batería.
- **Qué pierdes:** Para jugar es mejor dejar fijos los Hz más altos.
- **Fuente:** <https://support.microsoft.com/windows/change-the-refresh-rate-on-your-monitor-in-windows-c8ea729e-0678-015c-c415-f806f04aae5a>

#### Limitar los FPS

*`frame-limit-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** Si tu pantalla tiene frecuencia variable (G-Sync o FreeSync), limita los FPS unos 3 por debajo de sus Hz: por ejemplo, 141 en una de 144 Hz. Hazlo en el propio juego si lo permite; si no, con RTSS, que está en Programas.
- **Qué ganas:** Fotogramas más regulares y menos retardo que dejando que el juego choque con el tope de la pantalla.
- **Qué pierdes:** FPS máximos algo menores. RTSS se engancha al juego: algún anticheat puede bloquearlo.
- **Fuente:** <https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/>

#### Desactivar las optimizaciones de pantalla completa

*`fso-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Los juegos usan la pantalla completa exclusiva de verdad, lo que puede reducir la latencia en algunos juegos.
- **Qué ganas:** Puede bajar la latencia en juegos antiguos con DirectX 9 a 11.
- **Qué pierdes:** Alt+Tab puede tardar un poco más y las notificaciones no aparecen encima del juego.
- **Fuente:** <https://devblogs.microsoft.com/directx/demystifying-full-screen-optimizations/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\System\GameConfigStore\GameDVR_FSEBehaviorMode` (dword) | 2 | no existe |
| Registro | `HKCU\System\GameConfigStore\GameDVR_HonorUserFSEBehaviorMode` (dword) | 1 | no existe |
| Registro | `HKCU\System\GameConfigStore\GameDVR_DXGIHonorFSEWindowsCompatible` (dword) | 1 | no existe |
| Registro | `HKCU\System\GameConfigStore\GameDVR_FSEBehavior` (dword) | 2 | no existe |

#### Modo Juego

*`game-mode-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** Mientras juegas, Windows deja los drivers y las actualizaciones para después y da preferencia al juego. Viene activado: compruébalo en Configuración, Juegos, Modo de juego.
- **Qué ganas:** FPS más estables si tienes otras cosas abiertas.
- **Qué pierdes:** En algún PC da tirones al grabar o emitir. Para ese caso está la opción de desactivarlo en el Catálogo.
- **Fuente:** <https://support.xbox.com/help/games-apps/game-setup-and-play/use-game-mode-gaming-on-pc>

#### Desactivar el Modo Juego

*`game-mode-off` · riesgo medio · solo a mano*

- **Qué hace:** Windows deja de dar un trato especial al juego que está en primer plano.
- **Qué ganas:** En algunos equipos corrige tirones al retransmitir o grabar a la vez. Normalmente no mejora nada.
- **Qué pierdes:** Windows Update y otras tareas pueden trabajar mientras juegas. En la mayoría de equipos es mejor dejarlo activado.
- **Fuente:** <https://support.xbox.com/help/games-apps/game-setup-and-play/use-game-mode-gaming-on-pc>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\GameBar\AutoGameModeEnabled` (dword) | 0 | no existe |

#### Desactivar el servicio de grabación de Game Bar

*`gamebar-capture-service-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el servicio que graba partidas y emite en directo desde Xbox Game Bar. Se nota al volver a iniciar sesión.
- **Qué ganas:** Asegura que Windows no graba de fondo mientras juegas.
- **Qué pierdes:** No podrás grabar ni emitir con Game Bar. OBS, NVIDIA y AMD siguen igual.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>, <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\BcastDVRUserService\Start` (dword) | 4 | 3 |

#### Desactivar la grabación en segundo plano (Game DVR)

*`gamedvr-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Desactiva la grabación continua de la Barra de juegos mientras juegas.
- **Qué ganas:** Menos trabajo para la gráfica y el disco mientras juegas.
- **Qué pierdes:** No podrás grabar clips con Win+Alt+G ni Win+Alt+R. La Barra de juegos sigue abriendo.
- **Fuente:** <https://learn.microsoft.com/gaming/game-bar/>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-applicationmanagement>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\System\GameConfigStore\GameDVR_Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR\AppCaptureEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR\AllowGameDVR` (dword) | 0 | no existe |

#### Desactivar las interrupciones de la gráfica

*`gpu-preemption-off` · riesgo alto · solo a mano · **experimental***

- **Qué hace:** Impide que Windows interrumpa un trabajo de la gráfica para colar otro (EnablePreemption = 0). Necesita reiniciar.
- **Qué ganas:** Sin demostrar. Otros optimizadores lo venden como menos retraso; Microsoft lo describe solo para depurar drivers.
- **Qué pierdes:** Puede dar tirones, pantalla negra o cuelgues del driver, sobre todo con dos pantallas, vídeo de fondo o grabando. Si notas algo raro, deshazlo.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/display/debugging-tips-for-wddm-drivers>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\Scheduler\EnablePreemption` (dword) | 0 | no existe |

#### Activar la programación de GPU acelerada por hardware

*`hags-on` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** La tarjeta gráfica gestiona su propia memoria de vídeo. Solo funciona si la GPU y el driver lo admiten, y necesita reiniciar.
- **Qué ganas:** Menos trabajo para el procesador y requisito para la generación de fotogramas de DLSS.
- **Qué pierdes:** Con algunos drivers antiguos puede dar tirones; si pasa, puedes revertirlo.
- **Fuente:** <https://devblogs.microsoft.com/directx/hardware-accelerated-gpu-scheduling/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\HwSchMode` (dword) | 2 | no existe |

#### Portátiles con dos gráficas (CASO)

*`hybrid-laptop-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11*

- **Qué hace:** En portátiles con gráfica integrada y dedicada, Windows 11 manda la imagen a la pantalla con una copia menos. Va solo en los equipos compatibles: mantén al día los drivers de las dos gráficas.
- **Qué ganas:** Más FPS y menos retardo sin tocar nada.
- **Qué pierdes:** Si tu portátil deja usar solo la gráfica dedicada (interruptor MUX), eso rinde todavía mejor.
- **Fuente:** <https://devblogs.microsoft.com/directx/optimizing-hybrid-laptop-performance-with-cross-adapter-scan-out-caso/>

#### Intel: optimización por juego (APO)

*`intel-apo-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 · solo procesadores Intel*

- **Qué hace:** Una app de Intel que reparte cada juego de su lista entre los núcleos como mejor le va. Necesita activar Intel DTT en la BIOS, su driver y la app Intel Application Optimization.
- **Qué ganas:** Más FPS en los juegos de su lista, sobre todo cuando el límite es el procesador.
- **Qué pierdes:** En los demás juegos no cambia nada. Los modelos de 12.ª y 13.ª generación tienen soporte limitado, y algunos con menos de 6 núcleos rápidos no funcionan.
- **Fuente:** <https://www.intel.com/content/www/us/en/support/articles/000095419/processors.html>, <https://www.intel.com/content/www/us/en/support/articles/000098240/processors.html>

#### Intel Binary Optimization Tool

*`intel-bot-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 · solo procesadores Intel*

- **Qué hace:** Adapta el código de unos pocos juegos a los procesadores Intel más nuevos. Se activa dentro de la app Intel Application Optimization, en el modo avanzado, y pide reiniciar.
- **Qué ganas:** Más FPS en los juegos compatibles.
- **Qué pierdes:** Solo funciona con unos pocos procesadores y unos pocos juegos.
- **Fuente:** <https://www.intel.com/content/www/us/en/support/articles/000102604/processors.html>

#### Intel: núcleos rápidos y de eficiencia

*`intel-hybrid-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 · solo procesadores Intel*

- **Qué hace:** Tu procesador tiene núcleos rápidos y núcleos de eficiencia, y Windows 11 sabe repartir el trabajo entre ellos: el juego a los rápidos y lo de fondo a los otros.
- **Qué ganas:** El juego rinde bien sin que tengas que elegir núcleos a mano.
- **Qué pierdes:** No apagues los núcleos de eficiencia por costumbre: lo de fondo pasaría a los rápidos. Prueba solo si un juego antiguo da tirones.
- **Fuente:** <https://cdrdv2-public.intel.com/685865/211112_Hybrid_WP_2_Developing_v1.2.pdf>

#### Intel: qué tocar en Intel Graphics Software

*`intel-software-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · solo Intel*

- **Qué hace:** En una gráfica Arc, abre Intel Graphics Software, Gráficos, y activa el modo de latencia baja. En una integrada, lo que más ayuda es tener dos módulos de RAM y bajar la resolución del juego.
- **Qué ganas:** Con dos módulos de RAM, una gráfica integrada puede ir bastante más rápido.
- **Qué pierdes:** Nada: solo es información.
- **Fuente:** <https://www.intel.com/content/www/us/en/download-center/home.html>

#### Intel Core Ultra 200S: arreglo de rendimiento

*`intel-ultra200-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 24H2 o posterior · solo procesadores Intel*

- **Qué hace:** Estos procesadores de sobremesa salieron rindiendo menos de lo debido. Se corrige con Windows al día y con la última BIOS de tu placa.
- **Qué ganas:** Recuperas el rendimiento que faltaba en juegos.
- **Qué pierdes:** En pruebas independientes la mejora fue pequeña. Hacen falta las dos cosas: Windows y BIOS.
- **Fuente:** <https://www.club386.com/intel-core-ultra-200s-cpus-now-perform-as-intended-with-new-fixes/>

#### Intel de 13.ª y 14.ª: evitar cuelgues

*`intel-vmin-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 · solo procesadores Intel*

- **Qué hace:** Los procesadores de sobremesa de 13.ª y 14.ª generación podían desgastarse y dar cuelgues. Actualiza la BIOS de tu placa a una versión con el microcódigo 0x12F o posterior y usa los ajustes predeterminados de Intel.
- **Qué ganas:** Evita cuelgues en juegos y un desgaste que no tiene arreglo. Según Intel, no resta rendimiento.
- **Qué pierdes:** No repara un procesador ya dañado. Los de portátil no tienen este problema, según Intel.
- **Fuente:** <https://www.tomshardware.com/pc-components/cpus/raptor-lake-instability-saga-continues-as-intel-releases-0x12f-update-to-fix-vmin-instability>

#### Sonido estéreo con el micrófono abierto

*`le-audio-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 24H2 o posterior*

- **Qué hace:** Con auriculares Bluetooth LE Audio, el juego sigue sonando en estéreo y con buena calidad mientras hablas por el chat. Antes pasaba a mono.
- **Qué ganas:** Sigues oyendo por qué lado viene cada sonido mientras hablas.
- **Qué pierdes:** Los auriculares, el Bluetooth del PC y sus drivers tienen que ser compatibles. Con cable sigue habiendo menos retardo.
- **Fuente:** <https://techcommunity.microsoft.com/blog/windowsosplatform/cutting-the-wire-without-cutting-the-audio-quality/4447942>

#### Lossless Scaling

*`lossless-scaling-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · **experimental***

- **Qué hace:** Programa de pago de Steam que añade fotogramas inventados entre los reales o agranda la imagen de un juego.
- **Qué ganas:** El movimiento se ve más fluido en juegos limitados a pocos FPS.
- **Qué pierdes:** Ver más fotogramas no es responder antes: añade retardo y gasta gráfica. Mala idea en juegos competitivos.
- **Fuente:** <https://store.steampowered.com/app/993090/Lossless_Scaling/>

#### Más prioridad para los juegos (MMCSS)

*`mmcss-games` · riesgo bajo · solo a mano · **retirada: solo se puede deshacer***

- **Qué hace:** Retirada: según Microsoft, «SFIO Priority» no se usa y «Priority» se ignora con la categoría High; la parte útil está ahora en «Prioridad alta para los hilos de juego registrados en MMCSS». Si la aplicaste antes, aquí puedes deshacerla. Da más prioridad de CPU y de disco a los juegos en el programador multimedia de Windows.
- **Qué ganas:** El juego espera menos cuando otros programas usan el procesador.
- **Qué pierdes:** No pierdes nada visible.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games\Priority` (dword) | 6 | 2 |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games\Scheduling Category` (string) | High | Medium |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games\SFIO Priority` (string) | High | Normal |

#### Prioridad alta para los hilos de juego registrados en MMCSS

*`mmcss-games-category` · riesgo medio · solo a mano*

- **Qué hace:** Pone la categoría «High» en la tarea «Games» del programador multimedia de Windows. Solo afecta a juegos que registran sus hilos en esa tarea, que son pocos; en el resto no cambia nada.
- **Qué ganas:** En los juegos que la usan, sus hilos ganan al resto de programas cuando el procesador va justo.
- **Qué pierdes:** Microsoft pensó esta categoría para audio profesional: puede quitar tiempo al sonido o al sistema y causar chasquidos.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games\Scheduling Category` (string) | High | Medium |

#### Ajustes del programador multimedia que no hacen nada

*`mmcss-myths-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** Muchas guías cambian «GPU Priority», «SFIO Priority» o ponen «SystemResponsiveness» a 0. Según Microsoft, los dos primeros no se usan, y cualquier valor de SystemResponsiveness por debajo de 10 vuelve a 20, el de fábrica. Con la categoría «High», «Priority» se trata siempre como 2. OpTicX no los aplica.
- **Qué ganas:** Sabes qué ajustes del programador multimedia no hace falta tocar.
- **Qué pierdes:** Ninguno: es solo información, OpTicX no cambia nada.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service>

#### Ratones de muchos Hz sin tirones

*`mouse-high-rate-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 22H2 o posterior*

- **Qué hace:** Windows 11 trabaja menos con los ratones de 1000 Hz o más mientras juegas. Llegó con la actualización de julio de 2023.
- **Qué ganas:** Menos tirones al mover rápido un ratón de juego.
- **Qué pierdes:** A 4000 u 8000 Hz el procesador sigue trabajando bastante. Si tu juego se resiente, baja a 1000 Hz.
- **Fuente:** <https://support.microsoft.com/help/5028185>

#### Arreglo de los tirones con el ratón

*`mouse-stutter-fix-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 24H2 o posterior*

- **Qué hace:** Microsoft corrigió un fallo de Windows 11 que daba tirones al mover el ratón en algunos juegos. Llega con la actualización de octubre de 2026.
- **Qué ganas:** La cámara se mueve sin saltos en los juegos afectados.
- **Qué pierdes:** Microsoft no dice qué juegos eran. Si los tirones siguen, la causa es otra.
- **Fuente:** <https://support.microsoft.com/help/5127648>

#### Desactivar MPO (superposiciones de varios planos)

*`mpo-off` · riesgo bajo · perfil Seguro y superiores · avisa en portátiles*

- **Qué hace:** Desactiva MPO, que en algunas tarjetas gráficas causa parpadeos y tirones.
- **Qué ganas:** Corrige parpadeos o tirones en los equipos que los sufren.
- **Qué pierdes:** En portátiles, algo más de consumo al reproducir vídeo.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/display/multiplane-overlay-support>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\Dwm\OverlayTestMode` (dword) | 5 | no existe |

#### Driver NVMe nativo

*`native-nvme-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 24H2 o posterior*

- **Qué hace:** Windows Server 2025 trae un driver nuevo para SSD NVMe. En Windows 11 Microsoft no lo ofrece, y bloqueó el truco del registro que lo forzaba. OpTicX no lo activa.
- **Qué ganas:** En pruebas mejora los accesos pequeños al disco. En juegos apenas se nota.
- **Qué pierdes:** Forzarlo puede dejar Windows sin arrancar o hacer que otros programas no vean el disco. Espera a que llegue oficialmente.
- **Fuente:** <https://www.tomshardware.com/software/windows/microsoft-blocks-the-registry-hack-trick-that-unlocked-native-nvme-performance-on-windows-11>

#### NVIDIA: desactivar Ansel

*`nvidia-ansel-off` · riesgo bajo · perfil Competitivo y superiores · desmarcada por defecto · solo NVIDIA*

- **Qué hace:** No permite que los juegos carguen Ansel, la herramienta de capturas de NVIDIA. Es el perfil global del driver.
- **Qué ganas:** Una pieza menos cargada dentro del juego. No esperes más FPS.
- **Qué pierdes:** Pierdes el modo foto de Ansel en los juegos que lo usan.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `ANSEL_ALLOW` (perfil global) | 0 | lo que tenías |

#### NVIDIA: limitar los FPS a tu pantalla

*`nvidia-fps-cap` · riesgo bajo · solo a mano · solo NVIDIA*

- **Qué hace:** Limita los FPS a 3 por debajo de los Hz que usa ahora tu pantalla más rápida: 141 en una de 144 Hz. Si cambias los Hz, vuelve a activarlo. Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Con G-Sync o FreeSync, imagen sin cortes y sin el retraso de la sincronización vertical. También baja el calor.
- **Qué pierdes:** Nunca verás más FPS que ese límite. Sin pantalla de frecuencia variable, muchos jugadores competitivos prefieren no limitar.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `FRL_FPS` (perfil global) | display-hz-3 | lo que tenías |

#### NVIDIA: desactivar HDCP

*`nvidia-hdcp-off` · riesgo alto · solo a mano · solo NVIDIA*

- **Qué hace:** Desactiva la protección de copia entre la gráfica y el monitor. NVIDIA no documenta este valor. Necesita reiniciar.
- **Qué ganas:** Puede evitar pantallas negras con capturadoras. No se conoce mejora de FPS.
- **Qué pierdes:** Netflix, Disney+ y otros pueden bajar de calidad o no reproducir, y SteamVR puede no funcionar.
- **Fuente:** <https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `RMHdcpKeyglobZero` (dword) en la clave del driver; PCI nvlddmkm | 1 | no existe |

#### NVIDIA: usar los Hz más altos

*`nvidia-highest-refresh` · riesgo bajo · perfil Seguro y superiores · solo NVIDIA*

- **Qué hace:** Los juegos a pantalla completa usan la frecuencia más alta de tu pantalla aunque pidan otra. Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Evita jugar a 60 Hz sin saberlo en juegos antiguos.
- **Qué pierdes:** Ninguno conocido. Los juegos en ventana usan los Hz de Windows.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `REFRESH_RATE_OVERRIDE` (perfil global) | 1 | lo que tenías |

#### NVIDIA: latencia baja

*`nvidia-low-latency` · riesgo bajo · perfil Competitivo y superiores · solo NVIDIA*

- **Qué hace:** El procesador solo prepara un fotograma por adelantado. Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Menos retraso entre el ratón y la pantalla cuando la gráfica va al límite.
- **Qué pierdes:** Si el que va justo es el procesador, puedes perder algunos FPS. No afecta a juegos con DirectX 12 o Vulkan ni suma nada a NVIDIA Reflex.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `PRERENDERLIMIT` (perfil global) | 1 | lo que tenías |

#### NVIDIA: preferir rendimiento máximo

*`nvidia-max-performance` · riesgo bajo · perfil Competitivo y superiores · da más calor · solo NVIDIA · avisa en portátiles*

- **Qué hace:** La gráfica mantiene la frecuencia alta mientras hay un juego abierto. Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Menos bajones de frecuencia en juegos ligeros o con los FPS limitados.
- **Qué pierdes:** Más calor, ruido y consumo. En un portátil que ya va caliente puede ir peor.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `PREFERRED_PSTATE` (perfil global) | 1 | lo que tenías |

#### NVIDIA: calidad de imagen mínima

*`nvidia-min-quality` · riesgo bajo · perfil Competitivo y superiores · desmarcada por defecto · solo NVIDIA*

- **Qué hace:** Fuerza en todos los juegos el filtrado de texturas más barato, sin filtro anisotrópico, y apaga el FXAA y la oclusión ambiental del driver. También deja activada la caché de sombreadores. Es el perfil global de NVIDIA; un juego con perfil propio puede usar otros valores.
- **Qué ganas:** Algunos FPS en gráficas modestas. Si la frena el calor o el procesador, no se nota.
- **Qué pierdes:** Los suelos y paredes lejanos se ven borrosos, aunque el juego pida más calidad.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `ANISO_MODE_LEVEL` (perfil global) | 1 | lo que tenías |
| Driver de NVIDIA | `ANISO_MODE_SELECTOR` (perfil global) | 1 | lo que tenías |
| Driver de NVIDIA | `PS_TEXFILTER_ANISO_OPTS2` (perfil global) | 1 | lo que tenías |
| Driver de NVIDIA | `PS_TEXFILTER_BILINEAR_IN_ANISO` (perfil global) | 1 | lo que tenías |
| Driver de NVIDIA | `PS_TEXFILTER_DISABLE_TRILIN_SLOPE` (perfil global) | 0 | lo que tenías |
| Driver de NVIDIA | `PS_TEXFILTER_NO_NEG_LODBIAS` (perfil global) | 0 | lo que tenías |
| Driver de NVIDIA | `FXAA_ENABLE` (perfil global) | 0 | lo que tenías |
| Driver de NVIDIA | `AO_MODE` (perfil global) | 0 | lo que tenías |
| Driver de NVIDIA | `PS_SHADERDISKCACHE` (perfil global) | 1 | lo que tenías |

#### NVIDIA: OpenGL en varios núcleos

*`nvidia-opengl-threads` · riesgo bajo · solo a mano · solo NVIDIA*

- **Qué hace:** Activa siempre la optimización de subprocesos para juegos OpenGL, como Minecraft Java. Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Más FPS en algunos juegos OpenGL.
- **Qué pierdes:** Otros van peor o se cierran. Si pasa, desactívalo.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `OGL_THREAD_CONTROL` (perfil global) | 1 | lo que tenías |

#### NVIDIA: forzar la frecuencia máxima

*`nvidia-p0-force` · riesgo alto · solo a mano · da más calor · solo NVIDIA · avisa en portátiles*

- **Qué hace:** Impide que la gráfica baje de frecuencia cuando no trabaja. NVIDIA no documenta este valor y su efecto cambia según la gráfica y el driver. Necesita reiniciar.
- **Qué ganas:** Puede evitar tirones por cambios de frecuencia en juegos ligeros.
- **Qué pierdes:** Más calor, ruido y consumo todo el tiempo, también en el escritorio. En algunas gráficas fija la frecuencia base y rinde menos. Mal en portátiles.
- **Fuente:** <https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `DisableDynamicPstate` (dword) en la clave del driver; PCI nvlddmkm | 1 | no existe |

#### NVIDIA: quitar todo el ahorro de energía

*`nvidia-power-saving-info` · riesgo alto · solo a mano · solo informa, no cambia nada · da más calor · solo NVIDIA*

- **Qué hace:** Otros programas escriben valores internos del driver (RMElcg, RMBlcg, RMElpg, GC6, ASPM). NVIDIA no los documenta y no hemos podido comprobar qué hace cada uno, así que OpTicX no los cambia. Alternativa segura, con botón: «NVIDIA: preferir rendimiento máximo».
- **Qué ganas:** Esos programas prometen menos latencia. No hemos encontrado mediciones fiables.
- **Qué pierdes:** Más calor y consumo, y posibles cuelgues del driver, sobre todo en portátiles.
- **Fuente:** <https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS>

#### NVIDIA: caché de sombreadores sin límite

*`nvidia-shader-cache-max` · riesgo bajo · perfil Seguro y superiores · solo NVIDIA*

- **Qué hace:** Quita el tope de espacio donde el driver guarda los sombreadores ya preparados. Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Menos tirones en juegos que vuelven a compilarlos porque la caché se llenó.
- **Qué pierdes:** Puede ocupar muchos gigas en el disco del sistema.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `PS_SHADERDISKCACHE_MAX_SIZE` (perfil global) | 4294967295 | lo que tenías |

#### NVIDIA: texturas en alto rendimiento

*`nvidia-texture-performance` · riesgo bajo · perfil Competitivo y superiores · solo NVIDIA*

- **Qué hace:** Cambia el filtrado de texturas de «Calidad» a «Alto rendimiento». Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Unos pocos FPS en gráficas modestas. En una potente no se nota.
- **Qué pierdes:** Las texturas lejanas se ven algo menos nítidas o parpadean.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `QUALITY_ENHANCEMENTS` (perfil global) | 20 | lo que tenías |

#### NVIDIA: quitar el límite de temperatura

*`nvidia-thermal-limit-info` · riesgo alto · solo a mano · solo informa, no cambia nada · da más calor · solo NVIDIA*

- **Qué hace:** Otros programas dicen quitar el límite de temperatura desde el registro. No hay documentación ni forma de comprobarlo, así que OpTicX no lo cambia. El límite de la gráfica se ve y se baja en la página Overclock.
- **Qué ganas:** En teoría, la gráfica mantiene la frecuencia aunque se caliente más.
- **Qué pierdes:** Es una protección: sin ella la gráfica puede apagarse, degradarse o estropearse.
- **Fuente:** <https://djdallmann.github.io/GamingPCSetup/CONTENT/RESEARCH/WINDRIVERS>

#### NVIDIA: apagar la sincronización vertical

*`nvidia-vsync-off` · riesgo bajo · perfil Competitivo y superiores · solo NVIDIA*

- **Qué hace:** Fuerza la sincronización vertical apagada en todos los juegos, digan lo que digan sus opciones. Es el ajuste global del Panel de control de NVIDIA.
- **Qué ganas:** Menos retraso entre el ratón y la pantalla.
- **Qué pierdes:** La imagen puede verse cortada al girar rápido.
- **Fuente:** <https://github.com/NVIDIA/nvapi/blob/main/NvApiDriverSettings.h>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Driver de NVIDIA | `VSYNCMODE` (perfil global) | 138504007 | lo que tenías |

#### Más rendimiento en AMD Ryzen

*`ryzen-branch-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 22H2 o posterior · solo procesadores AMD*

- **Qué hace:** Solo para procesadores AMD Ryzen: Windows aprovecha mejor cómo el procesador adivina el siguiente paso. Viene en 24H2 y llegó a 23H2 en agosto de 2024.
- **Qué ganas:** Más FPS cuando el límite es el procesador. En pruebas con Ryzen 9000, en torno a un 10 % de media.
- **Qué pierdes:** En Intel no cambia nada, y no todos los juegos lo notan.
- **Fuente:** <https://www.tomshardware.com/software/windows/microsoft-backports-branch-prediction-improvements-to-windows-11-23h2-more-users-will-see-ryzen-performance-improvements>

#### Sombreadores ya preparados (Advanced Shader Delivery)

*`shader-delivery-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · Windows 11 24H2 o posterior*

- **Qué hace:** La app Xbox descarga el juego con los sombreadores ya preparados para tu gráfica. No hay interruptor: actualiza Windows, la app Xbox y el driver. Funciona en gráficas AMD, Intel, NVIDIA y Qualcomm compatibles.
- **Qué ganas:** La primera vez que abres un juego compatible esperas mucho menos y hay menos tirones.
- **Qué pierdes:** Solo con juegos preparados y descargados de la Tienda o la app Xbox. Steam y Epic aún no lo tienen.
- **Fuente:** <https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/>

#### Special K

*`specialk-info` · riesgo alto · solo a mano · solo informa, no cambia nada · **experimental***

- **Qué hace:** Programa gratuito que se mete en el juego para añadir HDR, limitar los FPS y hacerlos más regulares. OpTicX no lo instala dentro de ningún juego: lo haces tú con su programa oficial.
- **Qué ganas:** Puede arreglar juegos de un jugador que van a tirones.
- **Qué pierdes:** Puede costarte la cuenta: los anticheats pueden tomarlo por trampas. Nunca en juegos en línea, aunque solo juegues su modo historia.
- **Fuente:** <https://www.special-k.info/>

#### Menos CPU reservada para tareas de fondo

*`system-responsiveness` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Baja del 20 % al 10 % la parte de la CPU que Windows reserva para tareas en segundo plano.
- **Qué ganas:** El juego dispone de algo más de procesador cuando está al límite.
- **Qué pierdes:** El audio o el streaming de fondo puede ir algo peor mientras juegas.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\SystemResponsiveness` (dword) | 10 | 20 |

#### Optimizaciones para juegos en ventana

*`windowed-games-on` · riesgo bajo · perfil Seguro y superiores · Windows 11 22H2 o posterior*

- **Qué hace:** Activa la función de Windows 11 que muestra antes los fotogramas de los juegos DirectX 10 y 11 en ventana o sin bordes. Es el mismo interruptor de Configuración, Pantalla, Gráficos. Se nota al volver a abrir el juego.
- **Qué ganas:** Menos retardo en ventana o sin bordes, y permite usar ahí la frecuencia variable de la pantalla. No cambia nada en DirectX 9, 12 ni Vulkan.
- **Qué pierdes:** Algún juego antiguo puede parpadear o mostrarse mal. Si pasa, desactívalo.
- **Fuente:** <https://support.microsoft.com/windows/optimizations-for-windowed-games-in-windows-11-3f006843-2c7e-4ed0-9a5e-f9389e535952>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\DirectX\UserGpuPreferences\DirectXUserGlobalSettings`, solo su parte `SwapEffectUpgradeEnable` (string) | 1 | no existe |

#### Frecuencia variable en más juegos

*`windowed-vrr-on` · riesgo bajo · solo a mano · Windows 11 22H2 o posterior*

- **Qué hace:** Activa la frecuencia variable de Windows en juegos DirectX 11 que no la usan por su cuenta. Es el mismo interruptor de Configuración, Pantalla, Gráficos. Se nota al volver a abrir el juego.
- **Qué ganas:** Menos cortes y tirones de imagen cuando los FPS suben y bajan.
- **Qué pierdes:** Solo sirve con una pantalla G-Sync, FreeSync o de frecuencia variable. Alguna pantalla puede parpadear.
- **Fuente:** <https://devblogs.microsoft.com/directx/os-variable-refresh-rate/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\DirectX\UserGpuPreferences\DirectXUserGlobalSettings`, solo su parte `VRROptimizeEnable` (string) | 1 | no existe |

#### Modo Xbox

*`xbox-mode-on` · riesgo bajo · solo a mano · Windows 11 24H2 o posterior*

- **Qué hace:** Pone la app Xbox como pantalla principal de juego, a pantalla completa y pensada para mando. Es la opción Modo Xbox de Configuración, Juegos. Se entra con Win + F11.
- **Qué ganas:** Todos tus juegos en una pantalla que se maneja con el mando. Mientras estás dentro, Windows carga menos cosas del escritorio.
- **Qué pierdes:** Necesita la app Xbox y solo está en algunos países: en el resto no hace nada.
- **Fuente:** <https://www.elevenforum.com/t/enable-or-disable-xbox-mode-in-windows-11.42303/>, <https://blogs.windows.com/windowsexperience/2026/12/09/windows-pc-gaming-in-2026-more-playing-less-waiting/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\GamingConfiguration\GamingHomeApp` (string) | Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App | no existe |

### Energía (15)

#### AMD: gráfica integrada a máximo rendimiento

*`amd-graphics-performance` · riesgo bajo · perfil Competitivo y superiores · solo AMD · avisa en portátiles*

- **Qué hace:** Pone el ahorro de energía de la gráfica AMD (PowerPlay) en máximo rendimiento con el PC enchufado, si tu driver lo ofrece. Se aplica dentro de «OpTicXit Power plan».
- **Qué ganas:** La gráfica integrada mantiene mejor su frecuencia.
- **Qué pierdes:** Más calor, que comparte con el procesador.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-power-settings>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Ajuste de energía | `191f65b5-d45c-4a4f-8aae-1ab8bfd980e6`, enchufado (opcional: se salta si no existe) | 2 | 1 |

#### Procesador: priorizar el rendimiento

*`cpu-boost-epp` · riesgo bajo · perfil Competitivo y superiores · avisa en portátiles*

- **Qué hace:** Pone a 0 la preferencia de energía del procesador (EPP) para que priorice el rendimiento sobre el ahorro. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto.
- **Qué ganas:** El procesador sube antes de velocidad cuando el juego lo necesita.
- **Qué pierdes:** Más consumo y temperatura.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/customize/power-settings/options-for-perf-state-engine-perfenergypreference>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Ajuste de energía | Processor energy performance preference policy `36687f9e-e3a5-4dbf-b1dc-15eb381c6863`, enchufado | 0 | 45 |

#### Desactivar los estados de reposo del procesador

*`cpu-idle-off` · riesgo medio · perfil Torneo y superiores · desmarcada por defecto · solo sobremesa*

- **Qué hace:** El procesador nunca entra en reposo, así que atiende al instante las interrupciones de un ratón o teclado de alta frecuencia (como 8000 Hz). Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto. Viene desmarcado y no está disponible en portátiles.
- **Qué ganas:** Respuesta más constante con ratones y teclados de muy alta frecuencia.
- **Qué pierdes:** Más temperatura, ruido y consumo todo el tiempo, aunque no estés jugando. El Administrador de tareas puede mostrar el procesador siempre ocupado.
- **Fuente:** <https://learn.microsoft.com/previous-versions/mt422913(v=vs.85)>, <https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-processor-power-management-options>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Ajuste de energía | Processor idle disable `5d76a2ca-e8c0-402f-a133-2158492d58ad`, enchufado | 1 | 0 |

#### Mantener despiertos todos los núcleos del procesador

*`cpu-parking-off` · riesgo medio · perfil Competitivo y superiores · avisa en portátiles*

- **Qué hace:** Desactiva el estacionamiento de núcleos: todos los núcleos del procesador quedan siempre despiertos. Solo cambia el valor con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto.
- **Qué ganas:** Evita el pequeño retraso de despertar núcleos dormidos.
- **Qué pierdes:** Más consumo y temperatura en reposo. En los Ryzen X3D de dos bloques (7900X3D, 7950X3D, 9900X3D y 9950X3D), AMD recomienda el plan Equilibrado: su driver deja dormida la mitad de los núcleos al jugar.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/customize/power-settings/options-for-core-parking-cpmincores>, <https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-processor-power-management-options>, <https://www.notebookcheck.net/AMD-Ryzen-9-9950X3D-Review-Ryzen-7-9800X3D-levels-of-gaming-performance-and-power-efficiency-for-50-markup-over-the-Ryzen-9-9950X.976049.0.html>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Ajuste de energía | Processor performance core parking min cores `0cc5b647-c1df-4637-891a-dec35c318583`, enchufado | 100 | 4 |

#### Apagar el procesador de eventos de energía

*`event-processor-off` · riesgo medio · solo a mano · **experimental** · avisa en portátiles*

- **Qué hace:** Pone a 0 el valor EventProcessorEnabled, que viene en 1. Microsoft no explica qué hace. Necesita reiniciar.
- **Qué ganas:** Sin demostrar. Está aquí para que puedas medirlo, porque otros optimizadores lo venden.
- **Qué pierdes:** Puede afectar al ahorro de energía o a la suspensión. Si notas algo raro, deshazlo.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/design/device-experiences/modern-standby>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Power\EventProcessorEnabled` (dword) | 0 | 1 |

#### Desactivar la hibernación

*`hibernation-off` · riesgo bajo · perfil Competitivo y superiores · avisa en portátiles*

- **Qué hace:** Desactiva la hibernación, lo que puede liberar los varios GB de disco que ocupa el archivo de hibernación.
- **Qué ganas:** Recuperas varios GB de disco.
- **Qué pierdes:** No podrás hibernar el PC y se desactiva el inicio rápido. En portátiles, con la batería crítica el PC no podrá hibernar y puedes perder el trabajo sin guardar. Puede hacer falta reiniciar.
- **Fuente:** <https://learn.microsoft.com/troubleshoot/windows-client/setup-upgrade-and-drivers/disable-and-re-enable-hibernation>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Power\HibernateEnabled` (dword) | 0 | 1 |

#### Intel: gráfica integrada a máximo rendimiento

*`intel-graphics-performance` · riesgo bajo · perfil Competitivo y superiores · solo Intel · avisa en portátiles*

- **Qué hace:** Pone el plan de energía de la gráfica Intel en máximo rendimiento con el PC enchufado, si tu driver lo ofrece. «OpTicXit Power plan» ya lo trae así; aquí puedes quitarlo o volver a ponerlo.
- **Qué ganas:** La gráfica integrada mantiene mejor su frecuencia. No cambia nada en una gráfica dedicada.
- **Qué pierdes:** Más calor, que comparte con el procesador.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/customize/power-settings/configure-power-settings>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Ajuste de energía | Intel(R) Graphics Power Plan `3619c3f2-afb2-4afc-b0e9-e7fef372de36`, enchufado (opcional: se salta si no existe) | 2 | 1 |

#### Que el mantenimiento no despierte el PC

*`maintenance-wake-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** El mantenimiento automático de Windows ya no saca el equipo de la suspensión para trabajar de madrugada, así que no se enciende solo ni gasta batería.
- **Qué ganas:** El PC no se enciende solo de madrugada.
- **Qué pierdes:** El mantenimiento se hace cuando el PC está despierto y en reposo, y puede retrasarse si casi nunca lo dejas encendido sin usar.
- **Fuente:** <https://learn.microsoft.com/windows/win32/taskschd/task-maintenance>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Task Scheduler\Maintenance\WakeUp` (dword) | 0 | no existe |

#### Apagar la suspensión moderna

*`modern-standby-off` · riesgo alto · solo a mano · **experimental** · avisa en portátiles*

- **Qué hace:** Pide a Windows que deje la suspensión moderna (S0), en la que el equipo sigue conectado, y use la clásica (S3) si tu BIOS la tiene. Necesita reiniciar.
- **Qué ganas:** Un portátil puede dejar de calentarse o gastar batería dentro de la mochila. No da FPS.
- **Qué pierdes:** Si tu BIOS no tiene la clásica, la opción Suspender desaparece. Comprueba que el PC se duerme y despierta antes de fiarte.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/design/device-experiences/modern-standby>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Power\PlatformAoAcOverride` (dword) | 0 | no existe |

#### Quitar el reposo de los SSD NVMe

*`nvme-power-saving-off` · riesgo medio · perfil Extremo y superiores · avisa en portátiles*

- **Qué hace:** Con el PC enchufado, el SSD NVMe deja de pasar a sus estados de ahorro cuando está sin usar. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto.
- **Qué ganas:** El disco responde al momento tras estar parado: menos microtirones al cargar.
- **Qué pierdes:** El SSD se calienta más y gasta algo más. En algunos modelos cambiar estos tiempos causa cuelgues: si pasa, deshazlo.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/customize/power-settings/disk-settings-nvme-power-state-transition-latency-tolerance>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Ajuste de energía | Primary NVMe Idle Timeout `d639518a-e56d-4345-8af2-b9f32fb26109`, enchufado | 0 | 200 |
| Ajuste de energía | Secondary NVMe Idle Timeout `d3d55efd-c1ff-424e-9dc3-441be7833010`, enchufado | 0 | 2000 |

#### OpTicXit Power plan

*`opticx-power-plan` · riesgo bajo · perfil Seguro y superiores · deshace antes las otras de su grupo: `ultimate-performance-plan` · avisa en portátiles*

- **Qué hace:** Activa el plan «OpTicXit Power plan»: el procesador no baja de velocidad y usa el turbo agresivo. Solo cambia los valores con el PC enchufado. En la página Energía puedes aplicar la configuración completa del plan.
- **Qué ganas:** El procesador mantiene mejor su velocidad durante la partida.
- **Qué pierdes:** Más consumo y temperatura; en portátiles, menos batería. En los Ryzen X3D de dos bloques (7900X3D, 7950X3D, 9900X3D y 9950X3D), AMD recomienda el plan Equilibrado: su driver deja dormida la mitad de los núcleos al jugar.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options>, <https://www.notebookcheck.net/AMD-Ryzen-9-9950X3D-Review-Ryzen-7-9800X3D-levels-of-gaming-performance-and-power-efficiency-for-50-markup-over-the-Ryzen-9-9950X.976049.0.html>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Plan de energía | plan activo | OpTicXit Power plan | Equilibrado |
| Ajuste de energía | Minimum processor state `893dee8e-2bef-41e0-89c6-b55d0929964c`, enchufado | 100 | 5 |
| Ajuste de energía | Processor performance boost mode `be337238-0d82-4146-a960-4f3749d470c7`, enchufado (opcional: se salta si no existe) | 2 | 1 |

#### Mostrar las opciones de energía ocultas

*`power-hidden-visible` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Muestra en Opciones de energía, Configuración avanzada, todos los ajustes que Windows esconde. Solo cambia lo que se ve, no los valores.
- **Qué ganas:** Puedes ver y cambiar ajustes que Windows no enseña.
- **Qué pierdes:** No pierdes nada; esa ventana tendrá más opciones.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/powrprof/nf-powrprof-powerwritesettingattributes>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Visibilidad de energía | todos los ajustes de energía ocultos | visibles | como estaban |

#### No frenar los programas en segundo plano

*`power-throttling-off` · riesgo medio · perfil Extremo y superiores · avisa en portátiles*

- **Qué hace:** Apaga el ahorro que baja la velocidad a los programas que no estás usando (Power Throttling). Necesita reiniciar.
- **Qué ganas:** Discord, OBS o el navegador trabajan a su velocidad normal mientras juegas.
- **Qué pierdes:** Esos programas pueden quitarle más procesador al juego, y un portátil gasta más batería.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessinformation>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Power\PowerThrottling\PowerThrottlingOff` (dword) | 1 | no existe |

#### Plan «Máximo rendimiento» de Windows

*`ultimate-performance-plan` · riesgo medio · solo a mano · **experimental** · deshace antes las otras de su grupo: `opticx-power-plan` · avisa en portátiles*

- **Qué hace:** Activa una copia del plan oculto de Microsoft «Máximo rendimiento» (Ultimate Performance). Si usas el OpTicXit Power plan, OpTicX lo deshace antes: solo puede haber un plan activo. Al desactivarlo se borra la copia y vuelve el plan anterior.
- **Qué ganas:** Parecido al OpTicXit Power plan, que ya mantiene alto el procesador. No esperes más FPS que con él.
- **Qué pierdes:** Más consumo y calor; en portátiles, menos batería. Algunos equipos no lo permiten.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Plan de energía | plan activo | copia de Máximo rendimiento | Equilibrado |

#### Quitar el ahorro de energía de USB y PCIe

*`usb-pcie-power-off` · riesgo bajo · perfil Competitivo y superiores · avisa en portátiles*

- **Qué hace:** Quita la suspensión selectiva USB, la suspensión de los concentradores USB y el ahorro de enlace de USB 3 y de PCIe. Ayuda a evitar cortes del ratón, el teclado o el mando. Solo cambia los valores con el PC enchufado. Se aplica dentro del plan «OpTicXit Power plan» del perfil Seguro; si desmarcas ese plan, no tiene efecto.
- **Qué ganas:** Evita cortes del ratón, el teclado o el mando.
- **Qué pierdes:** Más consumo de energía.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/usbcon/usb-selective-suspend>, <https://learn.microsoft.com/windows-hardware/customize/power-settings/pci-express-settings-link-state-power-management>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Ajuste de energía | USB selective suspend setting `48e6b7a6-50f5-4782-a5d4-53bb8f07e226`, enchufado | 0 | 1 |
| Ajuste de energía | Hub Selective Suspend Timeout `0853a681-27c8-4100-a2fd-82013e970683`, enchufado | 0 | 50 |
| Ajuste de energía | USB 3 Link Power Mangement `d4e98f31-5ffe-4ce1-be31-1b38b384c009`, enchufado | 0 | 2 |
| Ajuste de energía | Link State Power Management `ee12f906-d277-404b-b6da-e5fa1a576df5`, enchufado | 0 | 2 |

### Entrada (6)

#### MouseHoverTime y ForegroundLockTimeout

*`input-myths-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** MouseHoverTime solo decide cuándo salen las descripciones al dejar el ratón quieto; no cambia el ratón en los juegos. ForegroundLockTimeout impide que otras ventanas te quiten el foco: bajarlo hace que una ventana emergente pueda sacarte del juego. OpTicX no los cambia.
- **Qué ganas:** Evitas un ajuste que puede sacarte del juego.
- **Qué pierdes:** Ninguno: es solo información, OpTicX no cambia nada.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa>

#### Repetición de teclas más rápida al escribir

*`keyboard-delay-short` · riesgo bajo · solo a mano*

- **Qué hace:** Acorta la espera antes de que una tecla mantenida se repita (de unos 500 ms a unos 250 ms). Solo cambia la sensación al escribir: los juegos leen la pulsación, no la repetición, así que no da FPS ni menos latencia. Se nota al volver a iniciar sesión.
- **Qué ganas:** Escribir y moverse por textos se siente más ágil.
- **Qué pierdes:** Es más fácil repetir una letra sin querer.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\Keyboard\KeyboardDelay` (string) | 0 | 1 |

#### Quitar la aceleración del ratón

*`mouse-accel-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Quita 'Mejorar la precisión del puntero': el puntero se mueve en proporción 1:1 con el ratón.
- **Qué ganas:** El mismo movimiento de la mano mueve siempre lo mismo el puntero: apuntas con más constancia.
- **Qué pierdes:** El ratón se siente distinto y hay que acostumbrarse.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\Mouse\MouseSpeed` (string) | 0 | 1 |
| Registro | `HKCU\Control Panel\Mouse\MouseThreshold1` (string) | 0 | 6 |
| Registro | `HKCU\Control Panel\Mouse\MouseThreshold2` (string) | 0 | 10 |

#### Quitar los atajos de Teclas especiales

*`sticky-keys-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Pulsar Mayús cinco veces, mantenerla ocho segundos o mantener Bloq Num ya no abre avisos en mitad del juego.
- **Qué ganas:** Nada te saca de la partida al pulsar Mayús.
- **Qué pierdes:** Son funciones de accesibilidad: si las necesitas, tendrás que activarlas desde Configuración.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-stickykeys>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\Accessibility\StickyKeys\Flags` (string) | 506 | 510 |
| Registro | `HKCU\Control Panel\Accessibility\Keyboard Response\Flags` (string) | 122 | 126 |
| Registro | `HKCU\Control Panel\Accessibility\ToggleKeys\Flags` (string) | 58 | 62 |

#### Quitar el ahorro de energía de cada dispositivo USB

*`usb-device-power-off` · riesgo bajo · perfil Torneo y superiores · avisa en portátiles*

- **Qué hace:** En los ratones, teclados y otros dispositivos de entrada USB (HID), quita la suspensión selectiva y el ahorro de energía del dispositivo. En los concentradores USB 3, desmarca «Permitir que el equipo apague este dispositivo para ahorrar energía». Ayuda a que un ratón o teclado de alta frecuencia (como 8000 Hz) no se duerma ni llegue tarde. Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Puede hacer falta reconectar el dispositivo o reiniciar.
- **Qué ganas:** Evita que el ratón o el teclado tarden en responder tras un rato sin usarlos.
- **Qué pierdes:** Algo más de consumo con el PC en reposo; en portátiles, menos batería.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/usbcon/usb-selective-suspend>, <https://learn.microsoft.com/windows-hardware/drivers/wdf/user-control-of-device-idle-and-wake-behavior>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `Device Parameters\EnhancedPowerManagementEnabled` (dword) en la clave del dispositivo; USB HidUsb, usbhub, USBHUB3 | 0 | 1 |
| Dispositivo | `Device Parameters\AllowIdleIrpInD3` (dword) en la clave del dispositivo; USB HidUsb, usbhub, USBHUB3 | 0 | 1 |
| Dispositivo | `Device Parameters\SelectiveSuspendEnabled` (binary) en la clave del dispositivo; USB HidUsb, usbhub, USBHUB3 | 00 | 01 |
| Dispositivo | `Device Parameters\WDF\IdleInWorkingState` (dword) en la clave del dispositivo; USB USBHUB3 | 0 | 1 |

#### Atender el controlador USB en otro núcleo

*`xhci-msi-affinity` · riesgo alto · perfil Torneo y superiores · desmarcada por defecto*

- **Qué hace:** Hace que las interrupciones del controlador USB (xHCI) las atienda otro núcleo en lugar del 0, que suele ser el más cargado. OpTicX mira tu procesador y elige un núcleo rápido que no comparte nada con el 0. No toca el modo MSI: casi todos los controladores xHCI ya lo traen activado. Puede reducir los tirones con un ratón de alta frecuencia (como 8000 Hz). Los Hz se eligen en el software del propio periférico; esto solo ayuda a que el PC los aguante. Necesita reiniciar. Viene desmarcado.
- **Qué ganas:** Puede reducir pequeños retrasos del ratón si el primer núcleo está muy cargado.
- **Qué pierdes:** Si algo falla, el USB (también el ratón y el teclado) puede dejar de funcionar hasta que reviertas el cambio, por ejemplo con un punto de restauración o en modo seguro.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/kernel/enabling-message-signaled-interrupts-in-the-registry>, <https://learn.microsoft.com/windows-hardware/drivers/kernel/interrupt-affinity-and-priority>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `Device Parameters\Interrupt Management\Affinity Policy\DevicePolicy` (dword) en la clave del dispositivo; PCI USBXHCI | 4 | no existe |
| Dispositivo | `Device Parameters\Interrupt Management\Affinity Policy\AssignmentSetOverride` (binary) en la clave del dispositivo; PCI USBXHCI | el primer núcleo rápido que no es el 0 | no existe |

### Red (22)

#### Desactivar el Bluetooth

*`bluetooth-off` · riesgo medio · solo a mano*

- **Qué hace:** Desactiva el servicio de compatibilidad con Bluetooth (bthserv): Windows deja de buscar y emparejar dispositivos Bluetooth. Solo es un interruptor de la app; ningún perfil lo aplica.
- **Qué ganas:** Un servicio menos si nunca usas Bluetooth.
- **Qué pierdes:** Los mandos, auriculares, ratones y teclados Bluetooth ya emparejados pueden dejar de funcionar, y no puedes emparejar otros, hasta volver a activarlo desde la app.
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `bthserv` | disabled | manual |

#### Rechazar desvíos de red no pedidos

*`icmp-hardening` · riesgo bajo · solo a mano · **experimental***

- **Qué hace:** Windows deja de aceptar avisos que le cambian la ruta (ICMP redirect) y descarta los paquetes que traen su propia ruta (source routing). Necesita reiniciar.
- **Qué ganas:** Es seguridad, no FPS ni ping: alguien de tu misma red lo tiene más difícil para desviar tu tráfico.
- **Qué pierdes:** En una red con varios routers, por ejemplo de empresa, algún destino puede ir por un camino más largo o dejar de responder.
- **Fuente:** <https://learn.microsoft.com/powershell/module/nettcpip/set-netipv4protocol>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\EnableICMPRedirect` (dword) | 0 | 1 |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\DisableIPSourceRouting` (dword) | 2 | no existe |

#### Desactivar el ayudante de IP

*`ip-helper-off` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Desactiva el servicio que crea túneles IPv6 y avisa a los programas de los cambios de red.
- **Qué ganas:** Un servicio menos en marcha. No está demostrado que baje el ping.
- **Qué pierdes:** Pueden fallar el chat de grupo de Xbox, algunas VPN y las redes de WSL.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `iphlpsvc` | disabled | auto |

#### Apagar LLMNR

*`llmnr-off` · riesgo bajo · solo a mano*

- **Qué hace:** Aplica la directiva oficial para que Windows no pregunte por nombres de equipos a toda la red local.
- **Qué ganas:** Cierra un truco conocido para robar contraseñas en redes compartidas. No da FPS.
- **Qué pierdes:** En alguna red de casa, un PC o disco de red puede no encontrarse por su nombre; por su IP sí.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-dnsclient>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient\EnableMulticast` (dword) | 0 | no existe |

#### No reaccionar a cortes breves del cable

*`media-sense-off` · riesgo medio · solo a mano · **experimental** · avisa en portátiles*

- **Qué hace:** Windows deja de renovar la dirección de red cada vez que detecta que el cable se ha soltado un momento (Media Sense). Necesita reiniciar.
- **Qué ganas:** Puede evitar una reconexión completa si tu cable o tu router pierden la señal un instante. Con una conexión estable no notarás nada.
- **Qué pierdes:** Si cambias de router o de red, Windows puede seguir con la dirección antigua y quedarse sin internet hasta que reconectes o reinicies. No lo uses en un portátil que cambia de red.
- **Fuente:** <https://learn.microsoft.com/troubleshoot/windows-server/networking/disable-media-sensing-feature-for-tcpip>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\DisableDHCPMediaSense` (dword) | 1 | no existe |

#### Desactivar el algoritmo de Nagle

*`nagle-off` · riesgo bajo · solo a mano · **retirada: solo se puede deshacer***

- **Qué hace:** Retirada: TCPNoDelay por tarjeta de red no está documentado para Windows actual; la parte documentada está ahora en «Confirmar al instante los paquetes TCP». Si la aplicaste antes, aquí puedes deshacerla. Hace que Windows envíe cada paquete TCP al momento y confirme cada uno recibido, en vez de agruparlos. Se aplica en cada tarjeta de red con dirección. Puede bajar algo el retardo en juegos antiguos; la mayoría de juegos actuales ya lo hacen por su cuenta.
- **Qué ganas:** Puede bajar algo el retardo en juegos antiguos que usan TCP.
- **Qué pierdes:** Más paquetes pequeños en la red; en descargas grandes no ganas nada. Un adaptador que conectes después no lo recibe hasta que vuelvas a aplicarlo.
- **Fuente:** <https://learn.microsoft.com/troubleshoot/windows-client/networking/tcpip-and-nbt-configuration-parameters>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Adaptador de red | `TcpAckFrequency` (dword) en cada adaptador | 1 | no existe |
| Adaptador de red | `TCPNoDelay` (dword) en cada adaptador | 1 | no existe |

#### Apagar el contador de uso de datos

*`ndu-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el driver que cuenta cuántos datos gasta cada programa (Ndu). No mejora los FPS ni el ping; sirve si sospechas que ese driver gasta memoria con tu tarjeta de red. Necesita reiniciar.
- **Qué ganas:** Un driver menos funcionando siempre.
- **Qué pierdes:** Configuración deja de mostrar el uso de datos y los límites de datos dejan de funcionar.
- **Fuente:** <https://learn.microsoft.com/answers/questions/2189851/memory-leak-on-win2022-domain-controllers-icp-nonp>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `Ndu` | disabled | auto |

#### TCPNoDelay y DefaultTTL

*`network-myths-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** Nagle lo desactiva cada juego en su propia conexión, no un valor del registro por tarjeta de red. DefaultTTL solo decide cuántos saltos aguanta un paquete y no cambia el ping. Además, casi todos los juegos competitivos usan UDP, donde ninguno de los dos actúa. OpTicX no los aplica.
- **Qué ganas:** Evitas ajustes de red que no cambian el ping.
- **Qué pierdes:** Ninguno: es solo información, OpTicX no cambia nada.
- **Fuente:** <https://learn.microsoft.com/windows/win32/winsock/ipproto-tcp-socket-options>

#### Ajustes de red que no te dan nada

*`network-placebo-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · **experimental***

- **Qué hace:** Otros programas cobran por esto y OpTicX no lo toca: «TCP Heuristics» ya está apagado en Windows actual; «Weak Host» es para servidores con varias redes; NDP y «Neighbor Cache» guardan direcciones de tu red local; y quitar las direcciones temporales de IPv6 solo te hace más fácil de rastrear.
- **Qué ganas:** Saber que ninguno baja el ping.
- **Qué pierdes:** Nada: solo es información. Para ver si algo mejora tu red, usa la prueba de la página Red antes y después.
- **Fuente:** <https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting>

#### Quitar el límite de red de Windows

*`network-throttling-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Quita el límite que Windows pone al tráfico de red solo mientras se reproduce audio o vídeo; puede ayudar a reducir el retardo en juegos en línea, aunque el efecto suele ser pequeño.
- **Qué ganas:** La red no se limita mientras suena música o vídeo.
- **Qué pierdes:** Puede aumentar un poco el uso de CPU mientras reproduces multimedia.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\NetworkThrottlingIndex` (dword) | 4294967295 | 10 |

#### Avisar de cada paquete de red al momento

*`nic-interrupt-moderation-off` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Apaga la moderación de interrupciones: la tarjeta deja de juntar varios paquetes antes de avisar al procesador. Solo en tarjetas que lo ofrecen. Reinicia el PC para que se note.
- **Qué ganas:** Puede quitar una fracción de milisegundo por cable.
- **Qué pierdes:** Más trabajo para el procesador, sobre todo al descargar: en uno justo puede costar FPS. No lo uses mientras emites.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/network/interrupt-moderation>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `*InterruptModeration` (string) en la clave del driver; PCI {4d36e972-e325-11ce-bfc1-08002be10318} (opcional: se salta si no existe) | 0 | 1 |

#### Quitar el ahorro de energía de la tarjeta de red

*`nic-power-off` · riesgo bajo · perfil Competitivo y superiores · avisa en portátiles*

- **Qué hace:** Impide que Windows apague la tarjeta de red para ahorrar energía y, si tu tarjeta los ofrece, desactiva también sus ahorros internos (como Ethernet de bajo consumo y la agrupación de DMA).
- **Qué ganas:** Evita cortes y picos de ping causados por el ahorro de la tarjeta de red.
- **Qué pierdes:** Más consumo de energía (también el de la tarjeta, que ya no baja la velocidad ni agrupa transferencias para ahorrar), y la tarjeta de red ya no podrá despertar el PC por red (Wake-on-LAN). Puede hacer falta reiniciar la tarjeta de red o el PC.
- **Fuente:** <https://learn.microsoft.com/answers/questions/1233821/how-to-turn-off-allow-this-computer-to-turn-off-th>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `PnPCapabilities` (dword) en la clave del driver; PCI {4d36e972-e325-11ce-bfc1-08002be10318} | 24 | no existe |
| Dispositivo | `AutoDisableGigabit` (dword) en la clave del driver; PCI {4d36e972-e325-11ce-bfc1-08002be10318} (opcional: se salta si no existe) | 0 | no existe |
| Dispositivo | `ApCompatMode` (dword) en la clave del driver; PCI {4d36e972-e325-11ce-bfc1-08002be10318} (opcional: se salta si no existe) | 0 | no existe |
| Dispositivo | `SipsEnabled` (dword) en la clave del driver; PCI {4d36e972-e325-11ce-bfc1-08002be10318} (opcional: se salta si no existe) | 0 | no existe |
| Dispositivo | `ReduceSpeedOnPowerDown` (dword) en la clave del driver; PCI {4d36e972-e325-11ce-bfc1-08002be10318} (opcional: se salta si no existe) | 0 | no existe |
| Dispositivo | `DMACoalescing` (dword) en la clave del driver; PCI {4d36e972-e325-11ce-bfc1-08002be10318} (opcional: se salta si no existe) | 0 | no existe |

#### Copiar más rápido desde un NAS

*`smb-throttling-off` · riesgo bajo · solo a mano*

- **Qué hace:** Quita el freno que Windows pone a las copias por red cuando la conexión tarda en responder. Necesita reiniciar.
- **Qué ganas:** Puede acelerar las copias grandes con otro PC o un NAS. No cambia el ping ni los FPS.
- **Qué pierdes:** Una copia grande puede ocupar toda la conexión mientras dura.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters\DisableBandwidthThrottling` (dword) | 1 | no existe |

#### Confirmar al instante los paquetes TCP

*`tcp-ack-immediate` · riesgo bajo · solo a mano*

- **Qué hace:** Hace que Windows confirme cada paquete TCP recibido sin esperar al siguiente. Solo cambia algo en juegos que usan TCP; la mayoría de shooters usan UDP y no lo notan.
- **Qué ganas:** Algo menos de espera en juegos y servicios que van por TCP.
- **Qué pierdes:** Un poco más de tráfico de confirmaciones. Microsoft no recomienda cambiarlo sin estudiar la red.
- **Fuente:** <https://learn.microsoft.com/troubleshoot/windows-server/networking/registry-entry-control-tcp-acknowledgment-behavior>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Adaptador de red | `TcpAckFrequency` (dword) en cada adaptador | 1 | no existe |

#### Fijar la ventana de descarga TCP

*`tcp-autotuning-off` · riesgo alto · solo a mano · **experimental***

- **Qué hace:** Impide que Windows amplíe la cantidad de datos que acepta de golpe en cada descarga (autotuning).
- **Qué ganas:** Ninguno en juegos: casi todos usan UDP y esto es TCP.
- **Qué pierdes:** Las descargas pueden caer mucho con una conexión rápida. No recomendado.
- **Fuente:** <https://learn.microsoft.com/windows-server/networking/technologies/network-subsystem/net-sub-performance-tuning-nics>, <https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| TCP de Windows | `AutoTuningLevelLocal` | Disabled | Normal |

#### Aviso de congestión de red (ECN)

*`tcp-ecn-on` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Permite que los routers avisen de que la red está llena antes de empezar a perder datos (ECN).
- **Qué ganas:** Menos datos perdidos en TCP cuando la red está saturada, si tu router y el servidor lo admiten.
- **Qué pierdes:** Con algún router antiguo, ciertas páginas o servicios pueden dejar de conectar. Si pasa, desactívalo.
- **Fuente:** <https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| TCP de Windows | `EcnCapability` | Enabled | Disabled |

#### TCP Chimney, un ajuste retirado

*`tcp-legacy-info` · riesgo bajo · solo a mano · solo informa, no cambia nada · **experimental***

- **Qué hace:** Microsoft retiró TCP Chimney y Windows lo trae apagado. Los programas que prometen optimizarlo apagan algo que ya está apagado, así que OpTicX no lo toca.
- **Qué ganas:** Saber que esa promesa no hace nada.
- **Qué pierdes:** Nada: solo es información.
- **Fuente:** <https://learn.microsoft.com/windows-server/networking/technologies/network-subsystem/net-sub-performance-tuning-nics>

#### No agrupar los datos recibidos (RSC)

*`tcp-rsc-off` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Windows deja de juntar varios paquetes TCP antes de procesarlos (RSC). Es un ajuste de Windows: no toca las funciones de la tarjeta de red.
- **Qué ganas:** Puede bajar un poco la espera en TCP. Los juegos que usan UDP no lo notan.
- **Qué pierdes:** Más trabajo para el procesador y descargas grandes algo más lentas.
- **Fuente:** <https://learn.microsoft.com/powershell/module/nettcpip/set-netoffloadglobalsetting>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| TCP de Windows | `ReceiveSegmentCoalescing` | Disabled | Enabled |

#### Marcas de tiempo TCP siempre activas

*`tcp-timestamps-on` · riesgo bajo · solo a mano · **experimental***

- **Qué hace:** Añade la hora a todos los paquetes TCP. De fábrica, Windows 11 solo las usa cuando las pide el otro equipo.
- **Qué ganas:** Mide mejor el retardo en descargas con pérdidas. En juegos no se nota.
- **Qué pierdes:** Unos bytes más por paquete, y el otro equipo puede estimar cuánto lleva encendido el PC.
- **Fuente:** <https://learn.microsoft.com/powershell/module/nettcpip/set-nettcpsetting>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| TCP de Windows | `Timestamps` | Enabled | Allowed |

#### Desactivar los túneles Teredo

*`teredo-off` · riesgo medio · solo a mano*

- **Qué hace:** Pone en desactivado Teredo, que mete tráfico IPv6 dentro de IPv4 para atravesar el router. Necesita reiniciar.
- **Qué ganas:** Una interfaz de red virtual menos. No está demostrado que baje el ping.
- **Qué pierdes:** El chat de grupo y algunas partidas de la app Xbox usan Teredo y pueden dejar de conectar.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\TCPIP\v6Transition\Teredo_State` (string) | Disabled | no existe |

#### No conectar a redes Wi-Fi sugeridas

*`wifi-hotspots-off` · riesgo bajo · solo a mano*

- **Qué hace:** Impide que Windows se conecte por su cuenta a redes Wi-Fi abiertas que Microsoft sugiere.
- **Qué ganas:** Más privacidad y ninguna conexión que no hayas elegido.
- **Qué pierdes:** Tendrás que elegir a mano las redes abiertas.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>, <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config\AutoConnectAllowedOEM` (dword) | 0 | no existe |

#### Desactivar el Wi-Fi

*`wifi-off` · riesgo medio · solo a mano*

- **Qué hace:** Desactiva el servicio Configuración automática de WLAN (WlanSvc): Windows deja de buscar y usar redes Wi-Fi. Solo es un interruptor de la app; ningún perfil lo aplica.
- **Qué ganas:** Un servicio menos si solo usas cable.
- **Qué pierdes:** Sin Wi-Fi: si el PC solo se conecta por Wi-Fi, te quedas sin internet hasta volver a activarlo desde la app. Tampoco puedes compartir la conexión como zona Wi-Fi.
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `WlanSvc` | disabled | auto |

### DNS (3)

#### Usar el DNS de Cloudflare

*`dns-cloudflare` · riesgo bajo · solo a mano*

- **Qué hace:** Cambia los servidores DNS (IPv4) de tus tarjetas de red conectadas a los de Cloudflare: 1.1.1.1 y 1.0.0.1. El DNS traduce los nombres de las webs a direcciones; uno más rápido puede acortar lo que tarda en empezar a cargar una página.
- **Qué ganas:** Puede abrir las webs un poco antes si el DNS de tu proveedor es lento. No cambia el ping.
- **Qué pierdes:** Cloudflare ve los nombres de las webs que visitas en vez de tu proveedor de internet. Si tu red usa nombres internos (empresa, NAS), pueden dejar de resolverse. Al revertir vuelves a lo que tenías.
- **Fuente:** <https://developers.cloudflare.com/1.1.1.1/>, <https://learn.microsoft.com/windows-server/networking/technologies/netsh/netsh-contexts>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| DNS | IPv4 de los adaptadores conectados | 1.1.1.1, 1.0.0.1 | lo que tenías |

#### Usar el DNS de Google

*`dns-google` · riesgo bajo · solo a mano*

- **Qué hace:** Cambia los servidores DNS (IPv4) de tus tarjetas de red conectadas a los de Google: 8.8.8.8 y 8.8.4.4. El DNS traduce los nombres de las webs a direcciones; uno más rápido puede acortar lo que tarda en empezar a cargar una página.
- **Qué ganas:** Puede abrir las webs un poco antes si el DNS de tu proveedor es lento. No cambia el ping.
- **Qué pierdes:** Google ve los nombres de las webs que visitas en vez de tu proveedor de internet. Si tu red usa nombres internos (empresa, NAS), pueden dejar de resolverse. Al revertir vuelves a lo que tenías.
- **Fuente:** <https://developers.google.com/speed/public-dns/docs/using>, <https://learn.microsoft.com/windows-server/networking/technologies/netsh/netsh-contexts>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| DNS | IPv4 de los adaptadores conectados | 8.8.8.8, 8.8.4.4 | lo que tenías |

#### Usar el DNS de Quad9

*`dns-quad9` · riesgo bajo · solo a mano*

- **Qué hace:** Cambia los servidores DNS (IPv4) de tus tarjetas de red conectadas a los de Quad9: 9.9.9.9 y 149.112.112.112. El DNS traduce los nombres de las webs a direcciones; uno más rápido puede acortar lo que tarda en empezar a cargar una página.
- **Qué ganas:** Bloquea muchas webs maliciosas conocidas antes de que se abran. No cambia el ping.
- **Qué pierdes:** Quad9 ve los nombres de las webs que visitas en vez de tu proveedor de internet. Si tu red usa nombres internos (empresa, NAS), pueden dejar de resolverse. Al revertir vuelves a lo que tenías.
- **Fuente:** <https://www.quad9.net/service/service-addresses-and-features>, <https://learn.microsoft.com/windows-server/networking/technologies/netsh/netsh-contexts>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| DNS | IPv4 de los adaptadores conectados | 9.9.9.9, 149.112.112.112 | lo que tenías |

### Sistema (70)

#### Quitar las animaciones de ventanas

*`animations-off` · riesgo bajo · perfil Extremo y superiores*

- **Qué hace:** Quita la animación al minimizar y maximizar y las de la barra de tareas. Se nota al cerrar sesión y volver a entrar.
- **Qué ganas:** Las ventanas aparecen al momento.
- **Qué pierdes:** Windows se ve menos fluido. No cambia los FPS.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-animationinfo>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\Desktop\WindowMetrics\MinAnimate` (string) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarAnimations` (dword) | 0 | 1 |

#### No bajar el sonido durante una llamada

*`audio-ducking-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Windows deja de bajar el volumen del juego y de los demás programas cuando detecta una llamada. Es la opción «No hacer nada» de Sonido, Comunicaciones. Puede hacer falta cerrar sesión.
- **Qué ganas:** El sonido del juego no baja solo mientras hablas, grabas o emites.
- **Qué pierdes:** En una llamada, el resto de sonidos ya no bajan para que oigas mejor.
- **Fuente:** <https://learn.microsoft.com/windows/win32/coreaudio/stream-attenuation>, <https://learn.microsoft.com/answers/questions/3777676/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Multimedia\Audio\UserDuckingPreference` (dword) | 3 | no existe |

#### Desactivar la reproducción automática

*`autoplay-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows no abre ni pregunta nada al conectar un USB, un disco o una tarjeta.
- **Qué ganas:** Ninguna ventana encima del juego al conectar algo, y más seguridad con USB ajenos.
- **Qué pierdes:** Tendrás que abrir el USB tú desde el Explorador.
- **Fuente:** <https://learn.microsoft.com/windows/win32/shell/autoplay-reg>, <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoDriveTypeAutoRun` (dword) | 255 | no existe |

#### Temporizador sin pausas en reposo

*`bcd-dynamic-tick-off` · riesgo alto · solo a mano · **experimental** · deshace antes las otras de su grupo: `bcd-platform-clock`, `bcd-platform-tick`, `devices-timers-off` · avisa en portátiles*

- **Qué hace:** Impide que Windows detenga su temporizador cuando el procesador descansa (disabledynamictick). Solo puede haber un ajuste de temporizador activo: si tenías otro, OpTicX lo deshace antes. Necesita reiniciar.
- **Qué ganas:** Sin demostrar en Windows 10 y 11. Hay quien nota fotogramas más constantes; mídelo en tu PC.
- **Qué pierdes:** Más consumo en reposo y menos batería; puede afectar a la suspensión. Si el PC no arrancara bien, en la consola de recuperación de Windows: bcdedit /deletevalue {default} disabledynamictick.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Arranque (BCD) | `disabledynamictick` | yes | no existe |

#### Usar el reloj de la placa (HPET)

*`bcd-platform-clock` · riesgo alto · solo a mano · **experimental** · deshace antes las otras de su grupo: `bcd-dynamic-tick-off`, `bcd-platform-tick`, `devices-timers-off`*

- **Qué hace:** Obliga a Windows a usar el reloj de la placa en lugar del que lleva el procesador (useplatformclock). Solo puede haber un ajuste de temporizador activo: si tenías otro, OpTicX lo deshace antes. Necesita reiniciar.
- **Qué ganas:** Solo podría ayudar en equipos antiguos con el reloj del procesador inestable.
- **Qué pierdes:** Lo esperable en un PC moderno es que vaya peor: leer ese reloj es más lento y puede bajar los FPS. No recomendado. Si el PC no arrancara bien, en la consola de recuperación de Windows: bcdedit /deletevalue {default} useplatformclock.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set>, <https://learn.microsoft.com/windows/win32/sysinfo/acquiring-high-resolution-time-stamps>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Arranque (BCD) | `useplatformclock` | yes | no existe |

#### Usar el pulso de la placa

*`bcd-platform-tick` · riesgo alto · solo a mano · **experimental** · deshace antes las otras de su grupo: `bcd-dynamic-tick-off`, `bcd-platform-clock`, `devices-timers-off`*

- **Qué hace:** Obliga a Windows a marcar su ritmo con el temporizador de la placa (useplatformtick). Solo puede haber un ajuste de temporizador activo: si tenías otro, OpTicX lo deshace antes. Necesita reiniciar.
- **Qué ganas:** Sin demostrar. Se ofrece para que lo midas, no porque lo recomendemos.
- **Qué pierdes:** Puede empeorar la fluidez o la precisión del temporizador; compruébalo en Diagnóstico antes y después. Si el PC no arrancara bien, en la consola de recuperación de Windows: bcdedit /deletevalue {default} useplatformtick.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Arranque (BCD) | `useplatformtick` | yes | no existe |

#### Desactivar Reanudar (seguir lo que hacías en el móvil)

*`cross-device-resume-off` · riesgo bajo · solo a mano · Windows 11 24H2 o posterior*

- **Qué hace:** Apaga el interruptor Reanudar de Configuración, Aplicaciones, que ofrece seguir en el PC lo que tenías abierto en el móvil.
- **Qué ganas:** Su proceso (CrossDeviceResume) no tiene que quedarse abierto. En el PC de desarrollo ocupaba 44 MB.
- **Qué pierdes:** No verás avisos para continuar en el PC archivos o canciones del móvil.
- **Fuente:** <https://support.microsoft.com/windows>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\CrossDeviceResume\Configuration\IsResumeAllowed` (dword) | 0 | 1 |

#### Ajustes peligrosos que otros venden

*`dangerous-tweaks-info` · riesgo alto · solo a mano · solo informa, no cambia nada · **experimental***

- **Qué hace:** OpTicX no hace esto a propósito: quitar el vaciado de la caché de escritura del disco, quitar la protección de TCP contra ataques, apagar la recuperación de la gráfica cuando se cuelga y ocultar los errores de hardware en la BIOS. Tampoco el «máximo de NVMe activos»: ese valor no existe en el driver NVMe de Windows.
- **Qué ganas:** Evitar un problema grave por una mejora que nadie ha demostrado.
- **Qué pierdes:** Si otro programa te los ha puesto: puedes perder archivos en un corte de luz, quedarte con la pantalla congelada o no ver que el hardware está fallando. Deshazlos con ese programa.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/display/timeout-detection-and-recovery>

#### Mantener la optimización semanal de los discos

*`defrag-schedule-on` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Vuelve a encender la tarea con la que Windows desfragmenta los discos duros y hace TRIM a los SSD una vez por semana. Windows la trae encendida: solo sirve si un programa o un Windows recortado la apagó.
- **Qué ganas:** Un HDD fragmentado lee mucho más lento; un SSD sin TRIM pierde velocidad de escritura con el tiempo.
- **Qué pierdes:** Mientras trabaja, el disco va algo más lento. Windows la lanza con el PC sin usar.
- **Fuente:** <https://learn.microsoft.com/windows-server/administration/windows-commands/defrag>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\Defrag\ScheduledDefrag` (opcional: se salta si no existe) | enabled | disabled |

#### Desactivar Delivery Optimization

*`delivery-optimization-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Windows descarga las actualizaciones solo desde los servidores de Microsoft y deja de compartirlas con otros PC por internet o por la red local, así no gasta tu subida.
- **Qué ganas:** Tu conexión no se usa para enviar actualizaciones a otros.
- **Qué pierdes:** Las actualizaciones ya no se pueden bajar de otros PC de tu red, así que pueden tardar más si tienes varios equipos con conexión lenta.
- **Fuente:** <https://learn.microsoft.com/windows/deployment/do/waas-delivery-optimization-reference>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization\DODownloadMode` (dword) | 0 | no existe |

#### No cifrar el disco automáticamente

*`device-encryption-off` · riesgo alto · solo a mano · avisa en portátiles*

- **Qué hace:** Evita que Windows active solo el cifrado del dispositivo (BitLocker). No descifra un disco que ya está cifrado.
- **Qué ganas:** Evita la pérdida de velocidad que el cifrado causa en algunos SSD.
- **Qué pierdes:** Si te roban el PC, pueden leer tus archivos. No recomendado en un portátil.
- **Fuente:** <https://learn.microsoft.com/windows/security/operating-system-security/data-protection/bitlocker/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\BitLocker\PreventDeviceEncryption` (dword) | 1 | no existe |

#### Desactivar temporizadores y controladores heredados

*`devices-timers-off` · riesgo alto · solo a mano · deshace antes las otras de su grupo: `bcd-dynamic-tick-off`, `bcd-platform-clock`, `bcd-platform-tick` · avisa en portátiles*

- **Qué hace:** Desactiva temporizadores y dispositivos heredados de la placa: el temporizador HPET, el temporizador del sistema, el reloj de tiempo real, el controlador DMA antiguo y el coprocesador matemático. Solo toca los que existan en tu equipo. Si tenías activo un ajuste de temporizador del arranque, OpTicX lo deshace antes. Es un interruptor de la app; ningún perfil lo aplica.
- **Qué ganas:** Beneficio no demostrado en equipos modernos; algunos usuarios notan menos latencia.
- **Qué pierdes:** Algunos equipos dependen de estos dispositivos: puede haber fallos de reloj, de suspensión o incluso que el sistema no arranque bien. Es más arriesgado en portátiles y equipos antiguos. Se revierte por completo: al desactivar el ajuste, la app vuelve a activar exactamente los dispositivos que desactivó.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/devtest/pnputil-command-syntax>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `ACPI\PNP0103`, `ACPI\PNP0100`, `ACPI\PNP0B00`, `ACPI\PNP0200`, `ACPI\PNP0C04` | desactivado | activado |

#### Desactivar dispositivos que casi nadie usa

*`devices-unused-off` · riesgo alto · solo a mano · avisa en portátiles*

- **Qué hace:** Desactiva dispositivos virtuales y controladores que la mayoría de equipos no usan: el adaptador de red de depuración, el bus compuesto, el altavoz interno del sistema (el pitido de la placa) y algunos controladores PCI de memoria y procesado de señal. Solo toca los que existan en tu equipo. Es un interruptor de la app; ningún perfil lo aplica.
- **Qué ganas:** Menos dispositivos que Windows tenga que gestionar. La mejora es muy pequeña.
- **Qué pierdes:** Si usas de verdad alguno de esos dispositivos, dejará de funcionar. Es más arriesgado en portátiles y equipos antiguos. Se revierte por completo: al desactivar el ajuste, la app vuelve a activar exactamente los dispositivos que desactivó.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/devtest/pnputil-command-syntax>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Dispositivo | `ROOT\KDNIC`, `ROOT\CompositeBus`, `ACPI\PNP0800`, `CC_0580`, `CC_0500`, `CC_1180` | desactivado | activado |

#### Mantener el núcleo de Windows en la RAM

*`disable-paging-executive` · riesgo medio · solo a mano · **experimental** · 16 GB de RAM o más*

- **Qué hace:** Evita que Windows lleve al disco partes del núcleo y de los controladores (DisablePagingExecutive). Solo con 16 GB de RAM o más. Necesita reiniciar.
- **Qué ganas:** Sin demostrar: con RAM libre, Windows casi nunca las mueve.
- **Qué pierdes:** Gasta más RAM. Microsoft lo documenta solo para diagnosticar, durante un rato.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/evntrace/ns-evntrace-enable_trace_parameters>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\DisablePagingExecutive` (dword) | 1 | 0 |

#### Mover ventanas solo con el borde

*`drag-outline-on` · riesgo bajo · solo a mano*

- **Qué hace:** Al arrastrar una ventana se ve solo su borde en vez de todo su contenido. Se ve al volver a iniciar sesión.
- **Qué ganas:** Mover ventanas va más suelto en un PC muy justo.
- **Qué pierdes:** La ventana no se ve entera mientras la mueves.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\Desktop\DragFullWindows` (string) | 0 | 1 |

#### Apagar la iluminación RGB de Windows

*`dynamic-lighting-off` · riesgo bajo · solo a mano · Windows 11 22H2 o posterior*

- **Qué hace:** Windows deja de controlar las luces del teclado, el ratón y otros dispositivos.
- **Qué ganas:** Evita que se pelee con iCUE, Synapse, OpenRGB o el programa de tu marca.
- **Qué pierdes:** Los dispositivos que solo controla Windows vuelven a su efecto de fábrica.
- **Fuente:** <https://support.microsoft.com/windows/control-dynamic-lighting-devices-in-windows-8e8f22e3-e820-476c-8f9d-9ffc7b6ffcd2>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Lighting\AmbientLightingEnabled` (dword) | 0 | no existe |

#### Apertura rápida del Explorador

*`explorer-fast-start-on` · riesgo medio · solo a mano · Windows 11 24H2 o posterior*

- **Qué hace:** Activa las mejoras de julio de 2026, que hacen que el Explorador de archivos arranque antes. Microsoft las reparte poco a poco. Necesita reiniciar.
- **Qué ganas:** Las carpetas se abren antes la primera vez.
- **Qué pierdes:** El interruptor no es oficial y activa todo el paquete de julio, con cambios que no son de rendimiento.
- **Fuente:** <https://allthings.how/vivetool-codes-for-hidden-windows-11-features/>, <https://www.techpowerup.com/350444/microsoft-improves-file-explorer-launch-speed-in-windows-11>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Función de Windows | `58989177` | activada | lo que decida Microsoft |

#### Tener el Explorador listo de antemano

*`explorer-preload-on` · riesgo bajo · solo a mano · Windows 11 24H2 o posterior*

- **Qué hace:** Windows deja el Explorador de archivos cargado en segundo plano para que aparezca al momento. Es la casilla de precarga de las Opciones de carpeta. En la versión 26H2 suele venir activada aunque aquí salga apagada.
- **Qué ganas:** La primera ventana de carpetas sale sin espera.
- **Qué pierdes:** Ocupa algo de RAM todo el tiempo. Con 8 GB o menos puede no compensar.
- **Fuente:** <https://www.askvg.com/how-to-enable-or-disable-file-explorer-preloading-in-windows-11/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ShouldPrelaunchFileExplorer` (dword) | 1 | no existe |

#### Explorador sin archivos recientes

*`explorer-recents-off` · riesgo bajo · solo a mano*

- **Qué hace:** Quita del Inicio del Explorador los archivos recientes, las carpetas frecuentes y los archivos de la nube.
- **Qué ganas:** Nadie ve lo último que abriste y el Explorador no consulta la nube al abrirse.
- **Qué pierdes:** Tendrás que ir a cada carpeta para encontrar tus archivos recientes.
- **Fuente:** <https://support.microsoft.com/windows/file-explorer-in-windows-ef370130-1cca-9dc5-e0df-2f7416fe1cb1>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\ShowRecent` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\ShowFrequent` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\ShowCloudFilesInQuickAccess` (dword) | 0 | no existe |

#### Abrir el Explorador en «Este equipo»

*`explorer-this-pc` · riesgo bajo · solo a mano*

- **Qué hace:** El Explorador empieza en los discos en vez de en Inicio.
- **Qué ganas:** Se abre antes cuando hay archivos recientes en la nube o en la red.
- **Qué pierdes:** No verás los archivos recientes al abrirlo.
- **Fuente:** <https://learn.microsoft.com/windows/win32/shell/app-registration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\LaunchTo` (dword) | 1 | no existe |

#### Cerrar rápido las apps colgadas al apagar

*`fast-shutdown` · riesgo alto · solo a mano*

- **Qué hace:** Al apagar o cerrar sesión, Windows no se queda esperando a las apps que no responden: las cierra él solo a los 2 segundos.
- **Qué ganas:** El PC se apaga antes.
- **Qué pierdes:** AutoEndTasks cierra los programas al apagar sin preguntar si quieres guardar: puedes perder trabajo sin guardar.
- **Fuente:** <https://learn.microsoft.com/previous-versions/windows/it-pro/windows-2000-server/cc978624(v=technet.10)>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\Desktop\AutoEndTasks` (string) | 1 | no existe |
| Registro | `HKCU\Control Panel\Desktop\HungAppTimeout` (string) | 1000 | no existe |
| Registro | `HKCU\Control Panel\Desktop\WaitToKillAppTimeout` (string) | 2000 | no existe |

#### Apagar de verdad (sin inicio rápido)

*`fast-startup-off` · riesgo bajo · solo a mano*

- **Qué hace:** Al apagar, Windows cierra también el núcleo y los drivers en vez de guardarlos en el disco. La hibernación sigue disponible.
- **Qué ganas:** Cada arranque empieza limpio: arregla fallos de drivers que solo se van al reiniciar.
- **Qué pierdes:** Encender tarda unos segundos más, sobre todo en disco duro.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/kernel/distinguishing-fast-startup-from-wake-from-hibernation>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power\HiberbootEnabled` (dword) | 0 | 1 |

#### Desactivar la impresión por Internet

*`feature-internet-printing-off` · riesgo bajo · solo a mano · no se ofrece con impresora instalada*

- **Qué hace:** Apaga el cliente que imprime en impresoras compartidas a través de una dirección web. No borra sus archivos, así que vuelve a activarse sin descargar nada.
- **Qué ganas:** Un componente menos que Windows mantiene y una vía de red menos abierta. No da más FPS.
- **Qué pierdes:** No podrás imprimir en impresoras que se añaden por una dirección http. Puede pedir reiniciar. Si tienes una impresora instalada, no se ofrece.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Característica opcional | `Printing-Foundation-InternetPrinting-Client` (DISM, sin /Remove) | desactivada | activada |

#### Quitar Imprimir en PDF

*`feature-print-pdf-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Apaga la impresora virtual que guarda documentos en PDF. Puede pedir reiniciar.
- **Qué ganas:** Un componente de impresión menos. No da FPS.
- **Qué pierdes:** Los programas no podrán guardar en PDF con «Imprimir». Los navegadores siguen pudiendo.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Característica opcional | `Printing-PrintToPDFServices-Features` (DISM, sin /Remove) | desactivada | activada |

#### Desactivar Carpetas de trabajo

*`feature-workfolders-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Apaga la característica de Windows que sincroniza archivos con el servidor de una empresa. No borra sus archivos, así que vuelve a activarse sin descargar nada.
- **Qué ganas:** Un componente menos que Windows mantiene y actualiza. No da más FPS: en casa casi nunca funciona.
- **Qué pierdes:** Si tu empresa usa Carpetas de trabajo, dejarás de sincronizar. Puede pedir reiniciar. No se ofrece en un PC del trabajo o del centro de estudios.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism>, <https://learn.microsoft.com/windows-server/storage/work-folders/work-folders-overview>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Característica opcional | `WorkFolders-Client` (DISM, sin /Remove) | desactivada | activada |

#### Quitar los documentos XPS

*`feature-xps-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Apaga la impresora virtual XPS, un formato antiguo de Microsoft parecido al PDF. Puede pedir reiniciar.
- **Qué ganas:** Un componente de impresión menos que casi nadie usa. No da FPS.
- **Qué pierdes:** No podrás crear documentos XPS, y alguna impresora que los necesite puede fallar.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Característica opcional | `Printing-XPSServices-Features` (DISM, sin /Remove) | desactivada | activada |

#### Ver las extensiones de los archivos

*`file-extensions-visible` · riesgo bajo · solo a mano*

- **Qué hace:** El Explorador enseña el final del nombre de cada archivo (.txt, .exe…).
- **Qué ganas:** Descubres antes un programa que se hace pasar por una foto o un documento.
- **Qué pierdes:** Al cambiar un nombre, cuidado con no borrar la extensión.
- **Fuente:** <https://learn.microsoft.com/windows/win32/shell/app-registration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\HideFileExt` (dword) | 0 | 1 |

#### Carpetas grandes sin espera

*`folder-type-fixed` · riesgo bajo · solo a mano*

- **Qué hace:** El Explorador deja de mirar qué hay dentro de cada carpeta para elegir su vista, y usa la general.
- **Qué ganas:** Las carpetas con muchas fotos, vídeos o descargas se abren antes.
- **Qué pierdes:** Las carpetas de fotos y música que no hayas abierto antes salen como una lista normal. Puedes cambiar cada una a mano.
- **Fuente:** <https://learn.microsoft.com/windows/win32/shell/how-to-implement-custom-verbs-for-folders-through-desktop-ini>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell\FolderType` (string) | NotSpecified | no existe |

#### Desactivar el Fault Tolerant Heap

*`fth-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Windows deja de aplicar parches automáticos de memoria a los programas que se han cerrado por error varias veces, parches que a veces restan rendimiento a juegos y apps.
- **Qué ganas:** Los programas que fallaron antes recuperan su velocidad normal.
- **Qué pierdes:** Un programa que falle a menudo ya no recibe esa ayuda y puede seguir cerrándose por el mismo error.
- **Fuente:** <https://learn.microsoft.com/windows/win32/win7appqual/fault-tolerant-heap>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\FTH\Enabled` (dword) | 0 | 1 |

#### Resolución del temporizador para todo el sistema

*`global-timer-resolution` · riesgo bajo · solo a mano · Windows 11 · **retirada: solo se puede deshacer***

- **Qué hace:** Retirada: Windows reparte la resolución del temporizador por programa desde la versión 2004, y forzarla para todo el sistema gasta más batería sin dar FPS. Si la aplicaste antes, aquí puedes deshacerla. En Windows 11, la resolución fina del temporizador que pide un juego vuelve a aplicarse a todo el sistema, como en versiones antiguas de Windows.
- **Qué ganas:** Fotogramas más regulares en juegos que limitan FPS con el temporizador de Windows.
- **Qué pierdes:** Algo más de consumo de energía.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/timeapi/nf-timeapi-timebeginperiod>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\kernel\GlobalTimerResolutionRequests` (dword) | 1 | no existe |

#### Desactivar el hipervisor de Windows

*`hypervisor-off` · riesgo medio · perfil Torneo y superiores*

- **Qué hace:** Impide que el hipervisor de Windows arranque con el sistema. Completa el apagado del aislamiento del núcleo (VBS). Necesita reiniciar.
- **Qué ganas:** Puede dar algo más de FPS al quitar una capa por debajo de Windows.
- **Qué pierdes:** Dejan de funcionar WSL 2, Docker Desktop, Windows Sandbox, las máquinas virtuales Hyper-V y el modo Hyper-V de emuladores como BlueStacks. Los anticheats que exigen VBS (como Vanguard o FACEIT) pueden no dejarte jugar.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/devtest/bcdedit--set>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Arranque (BCD) | `hypervisorlaunchtype` | off | no existe |

#### Quitar el tope de espera de los discos SATA

*`iolatencycap-off` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Pone a 0 el valor IoLatencyCap del driver SATA de Windows, que viene en 500. Microsoft no explica qué hace. No afecta a los discos NVMe ni a los que usan el driver de Intel. Necesita reiniciar.
- **Qué ganas:** Sin demostrar. Está aquí para que puedas medirlo, porque otros optimizadores lo venden.
- **Qué pierdes:** Por su nombre limita cuánto puede esperar una lectura; sin él, alguna podría tardar más con el disco muy ocupado. Si notas tirones, deshazlo.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/storage/registry-entries-for-scsi-miniport-drivers>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\storahci\Parameters\IoLatencyCap` (dword) | 0 | 500 |

#### Prioridad del reloj (IRQ8)

*`irq8-priority` · riesgo bajo · solo a mano · **experimental***

- **Qué hace:** Escribe el valor IRQ8Priority, que muchos optimizadores incluyen para dar prioridad al reloj del sistema. Microsoft no lo documenta en ninguna versión de Windows. Necesita reiniciar.
- **Qué ganas:** Ninguno esperable. Está aquí para que compruebes que no cambia nada.
- **Qué pierdes:** Nada conocido.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\PriorityControl\IRQ8Priority` (dword) | 1 | no existe |

#### Más hilos de trabajo del sistema

*`kernel-worker-threads` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Añade 16 hilos a los que Windows usa para trabajos internos. Es un ajuste pensado para servidores con muchos discos. Necesita reiniciar.
- **Qué ganas:** Ninguno demostrado en juegos. Está aquí porque otros optimizadores lo venden.
- **Qué pierdes:** Usa algo más de memoria del sistema y puede repartir peor el procesador.
- **Fuente:** <https://learn.microsoft.com/windows-server/administration/performance-tuning/role/file-server/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Executive\AdditionalCriticalWorkerThreads` (dword) | 16 | 0 |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Executive\AdditionalDelayedWorkerThreads` (dword) | 16 | 0 |

#### Caché de archivos grande

*`large-system-cache` · riesgo medio · solo a mano · **experimental** · 16 GB de RAM o más · **retirada: solo se puede deshacer***

- **Qué hace:** Retirada: es un ajuste para servidores de archivos y en juegos puede ir peor. Si la aplicaste antes, aquí puedes deshacerla. Da prioridad en la RAM a los archivos leídos antes que a los programas (LargeSystemCache). Es un ajuste para servidores de archivos. Solo con 16 GB de RAM o más. Necesita reiniciar.
- **Qué ganas:** Ninguno en juegos. Está aquí porque otros optimizadores lo venden.
- **Qué pierdes:** Puede quitar memoria al juego y causar tirones. No recomendado.
- **Fuente:** <https://learn.microsoft.com/previous-versions/windows/it-pro/windows-server-2003/cc784562(v=ws.10)>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\LargeSystemCache` (dword) | 1 | 0 |

#### Quitar efectos del Explorador

*`list-effects-off` · riesgo bajo · solo a mano*

- **Qué hace:** Quita el recuadro translúcido al seleccionar, la sombra de los nombres del escritorio y la vista previa del escritorio. Se ve al volver a iniciar sesión.
- **Qué ganas:** Menos dibujo en equipos con gráfica integrada o muy justos.
- **Qué pierdes:** Los nombres del escritorio se leen peor sobre un fondo claro.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ListviewAlphaSelect` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ListviewShadow` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\DWM\EnableAeroPeek` (dword) | 0 | 1 |

#### Quitar el desenfoque al iniciar sesión

*`logon-blur-off` · riesgo bajo · solo a mano*

- **Qué hace:** Muestra nítido el fondo de la pantalla de inicio de sesión, sin el efecto de cristal.
- **Qué ganas:** Un efecto menos que dibujar al encender. No cambia nada dentro de los juegos.
- **Qué pierdes:** El fondo se ve nítido al escribir la contraseña. Solo cambia el aspecto.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-logon>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\DisableAcrylicBackgroundOnLogon` (dword) | 1 | no existe |

#### Quitar el aviso de poco espacio

*`low-disk-warning-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows deja de avisar cuando a un disco le queda poco espacio.
- **Qué ganas:** Ningún aviso encima del juego si tienes un disco casi lleno a propósito. No da FPS.
- **Qué pierdes:** Puedes quedarte sin espacio sin enterarte, y Windows va mal con el disco lleno.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/shlobj_core/ne-shlobj_core-restrictions>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoLowDiskSpaceChecks` (dword) | 1 | no existe |

#### Baja latencia al abrir programas

*`low-latency-apps-on` · riesgo medio · solo a mano · Windows 11 24H2 o posterior*

- **Qué hace:** Lleva ese mismo impulso del procesador a cualquier programa que abras. Windows lo hace con todos: no deja elegir cuáles. Llegó con la actualización de agosto de 2026. Necesita reiniciar.
- **Qué ganas:** Los programas abren antes. Una vez abiertos, van igual que siempre.
- **Qué pierdes:** El interruptor no es oficial. Solo funciona si también tienes la baja latencia en Inicio y menús y la apertura rápida del Explorador.
- **Fuente:** <https://admin365.blog/2026/08/14/kb5121003-windows-11-low-latency-profile-now-boosts-every-app/>, <https://pureinfotech.com/windows-11-enable-low-latency-profile-cpu-boost-feature/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Función de Windows | `61391826` | activada | lo que decida Microsoft |

#### Baja latencia en Inicio y menús

*`low-latency-shell-on` · riesgo medio · solo a mano · Windows 11 24H2 o posterior*

- **Qué hace:** Activa el perfil de baja latencia de Windows 11: el procesador sube a su velocidad máxima de uno a tres segundos al abrir Inicio, la búsqueda o un menú, y luego vuelve a la normal. Microsoft lo reparte poco a poco desde junio de 2026. Necesita reiniciar.
- **Qué ganas:** Los menús se abren antes, sobre todo en PC modestos. No sube los FPS.
- **Qué pierdes:** El interruptor no es oficial y Microsoft puede cambiarlo. Trae también otras novedades de junio de 2026. En un portátil a batería gasta un poco más.
- **Fuente:** <https://pureinfotech.com/windows-11-enable-low-latency-profile-cpu-boost-feature/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Función de Windows | `58989092` | activada | lo que decida Microsoft |

#### Desactivar tareas de fondo poco útiles

*`maintenance-extra-tasks-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva seis tareas: uso del disco, aviso de programas al inicio, avisos de ubicación y de mapas, y dos de red móvil.
- **Qué ganas:** Menos trabajo de fondo cuando el PC está en reposo. No da FPS medibles.
- **Qué pierdes:** Windows deja de avisar cuando un programa nuevo se añade al inicio.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\DiskFootprint\Diagnostics` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Application Experience\StartupAppTask` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Location\WindowsActionDialog` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Maps\MapsToastTask` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Management\Provisioning\Cellular` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\WwanSvc\NotificationTask` (opcional: se salta si no existe) | disabled | enabled |

#### Apagar el diagnóstico automático de la RAM

*`memory-diagnostic-tasks-off` · riesgo bajo · solo a mano · **experimental***

- **Qué hace:** Desactiva las tareas con las que Windows propone o prepara una prueba de memoria después de un fallo. Puedes seguir haciendo la prueba a mano desde Arreglos.
- **Qué ganas:** Ninguno en FPS: casi nunca se ejecutan. Solo evita que Windows lance la prueba por su cuenta.
- **Qué pierdes:** Si tu RAM empieza a fallar, Windows no te avisará. No recomendado si haces overclock de memoria.
- **Fuente:** <https://learn.microsoft.com/windows/win32/taskschd/task-scheduler-start-page>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\MemoryDiagnostic\ProcessMemoryDiagnosticEvents` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\MemoryDiagnostic\AutomaticOfflineMemoryDiagnostic` (opcional: se salta si no existe) | disabled | enabled |

#### Ajustes de memoria antiguos o de servidor

*`memory-legacy-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** IoPageLockLimit y SecondLevelDataCache ya no hacen nada en Windows actual: el sistema calcula solo esos valores. LargeSystemCache está pensado para servidores de archivos y en juegos puede ir peor. Quitar la compresión de memoria hace que un PC con poca RAM use más el disco. OpTicX no los aplica.
- **Qué ganas:** Evitas ajustes de memoria que no hacen nada o van peor.
- **Qué pierdes:** Ninguno: es solo información, OpTicX no cambia nada.
- **Fuente:** <https://learn.microsoft.com/previous-versions/windows/it-pro/windows-server-2003/cc784562(v=ws.10)>, <https://learn.microsoft.com/powershell/module/mmagent/disable-mmagent>

#### Menús sin espera

*`menu-delay-short` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Los submenús se abren a los 50 ms en vez de a los 400. Cierra sesión para que se note.
- **Qué ganas:** Windows se siente más rápido. No da FPS.
- **Qué pierdes:** Un submenú puede abrirse sin querer al pasar el ratón.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfoa>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\Desktop\MenuShowDelay` (string) | 50 | 400 |

#### No crear nombres cortos 8.3 en NTFS

*`ntfs-8dot3-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Al crear archivos nuevos, Windows deja de generar además un nombre corto antiguo de 8 caracteres, lo que ahorra trabajo de disco en carpetas con muchos archivos.
- **Qué ganas:** Crear muchos archivos cuesta algo menos.
- **Qué pierdes:** Instaladores o programas muy antiguos de 16 bits que dependen de esos nombres cortos pueden fallar con los archivos nuevos; los ya existentes no cambian.
- **Fuente:** <https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-8dot3name>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsDisable8dot3NameCreation` (dword) | 1 | 2 |

#### No guardar la fecha de último acceso

*`ntfs-last-access-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** El disco deja de escribir la fecha de último acceso cada vez que se lee un archivo.
- **Qué ganas:** Menos escrituras en el disco.
- **Qué pierdes:** Algunos programas de copia o limpieza usan esa fecha.
- **Fuente:** <https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-behavior>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsDisableLastAccessUpdate` (dword) | 2147483649 | 2147483650 |

#### Dar más memoria al sistema de archivos

*`ntfs-memory-more` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Sube el límite de memoria que NTFS usa para recordar los archivos abiertos (valor 2). Necesita reiniciar.
- **Qué ganas:** Microsoft dice que puede ayudar si se abren y cierran muchos archivos. En juegos está sin demostrar: mídelo.
- **Qué pierdes:** Quita memoria a lo demás, y Microsoft avisa de que puede bajar el rendimiento general. No lo uses con 8 GB o menos.
- **Fuente:** <https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-behavior>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsMemoryUsage` (dword) | 2 | 0 |

#### No unir páginas de memoria iguales

*`page-combining-off` · riesgo bajo · solo a mano · **experimental** · 16 GB de RAM o más*

- **Qué hace:** Windows busca cada cierto tiempo trozos iguales en la RAM y los junta para ahorrar espacio. Esto apaga esa búsqueda. Solo con 16 GB de RAM o más. Puede necesitar un reinicio.
- **Qué ganas:** Un trabajo de fondo menos para el procesador. La diferencia en juegos está sin medir y será pequeña.
- **Qué pierdes:** Se usa algo más de RAM. Con poca memoria libre, perjudica.
- **Fuente:** <https://learn.microsoft.com/powershell/module/mmagent/disable-mmagent>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Memoria de Windows | `PageCombining` | False | True |

#### Desactivar la precarga de programas

*`prefetcher-off` · riesgo medio · solo a mano · **experimental***

- **Qué hace:** Impide que Windows aprenda qué archivos usa cada programa para abrirlo antes (EnablePrefetcher). No toca el servicio SysMain, que tiene su propia opción. Necesita reiniciar.
- **Qué ganas:** Casi nada en un SSD: algunas escrituras menos.
- **Qué pierdes:** Windows y los programas tardan más en abrirse, sobre todo con disco duro. No sube los FPS.
- **Fuente:** <https://learn.microsoft.com/previous-versions/windows/embedded/ms940847(v=winembedded.5)>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters\EnablePrefetcher` (dword) | 0 | 3 |

#### No iniciar sesión solo tras actualizar

*`reopen-after-update-off` · riesgo bajo · solo a mano*

- **Qué hace:** Tras reiniciar por una actualización, Windows espera a que entres tú en vez de abrir tu sesión por detrás.
- **Qué ganas:** Los programas de inicio no se cargan hasta que entras.
- **Qué pierdes:** La primera entrada después de actualizar tarda un poco más.
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-authentication/winlogon-automatic-restart-sign-on-arso>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\DisableAutomaticRestartSignOn` (dword) | 1 | no existe |

#### Desactivar el almacenamiento reservado

*`reserved-storage-off` · riesgo medio · perfil Torneo y superiores*

- **Qué hace:** Windows deja de apartar unos 7 GB de disco para sus actualizaciones y te los devuelve como espacio libre.
- **Qué ganas:** Recuperas unos 7 GB de disco.
- **Qué pierdes:** Si el disco está casi lleno, una actualización puede tener que liberar espacio por otro lado, tardar más o pedirte limpiar archivos antes de instalarse.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/manufacture/desktop/reserved-storage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Almacenamiento reservado | DISM | desactivado | activado |

#### Desactivar el diagnóstico programado

*`scheduled-diagnosis-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva la tarea que cada cierto tiempo busca y arregla problemas de Windows por su cuenta.
- **Qué ganas:** Menos trabajo de fondo cuando el PC está en reposo.
- **Qué pierdes:** Windows deja de quitar accesos rotos y de corregir la hora o los iconos en ese repaso.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\Diagnosis\Scheduled` (opcional: se salta si no existe) | disabled | enabled |

#### Win32PrioritySeparation

*`scheduler-quantum-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** Decide cuánto tiempo seguido usa el procesador cada programa y cuánto se favorece la ventana activa. En Windows de escritorio, el valor de fábrica (2) ya da turnos cortos, variables y el triple de tiempo a la ventana activa, lo mismo que el 38 que recomiendan muchas guías. Por eso OpTicX no lo cambia.
- **Qué ganas:** Te ahorras un cambio que no aporta nada en tu edición de Windows.
- **Qué pierdes:** Ninguno: es solo información, OpTicX no cambia nada.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities>

#### No buscar accesos directos rotos

*`shortcut-search-off` · riesgo bajo · solo a mano*

- **Qué hace:** Si un acceso directo no encuentra su programa, Windows no se pone a buscarlo por el disco ni por la red.
- **Qué ganas:** Un acceso directo roto responde al momento en vez de hacerte esperar.
- **Qué pierdes:** Los accesos directos de programas movidos no se arreglan solos.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-windowsexplorer>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-startmenu>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\LinkResolveIgnoreLinkInfo` (dword) | 1 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoResolveTrack` (dword) | 1 | no existe |

#### Tiempos de espera al apagar

*`shutdown-timeouts-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** WaitToKillServiceTimeout ya es de unos 5 segundos en Windows 10 y 11. Bajarlo más puede cortar servicios antes de que guarden. AutoEndTasks cierra los programas sin preguntarte si quieres guardar. OpTicX no los aplica desde los perfiles.
- **Qué ganas:** Evitas perder trabajo sin guardar al apagar.
- **Qué pierdes:** Ninguno: es solo información, OpTicX no cambia nada.
- **Fuente:** <https://learn.microsoft.com/windows/win32/shutdown/shutdown-changes-for-windows-vista>

#### Sin menús al arrastrar ventanas

*`snap-popups-off` · riesgo bajo · solo a mano · Windows 11*

- **Qué hace:** Quita el menú de diseños que sale al pasar por el botón de maximizar, la barra que baja al arrastrar una ventana arriba y la bandeja para compartir archivos.
- **Qué ganas:** No aparecen por accidente encima de un juego en ventana.
- **Qué pierdes:** Puedes seguir acoplando ventanas con Win + flechas o arrastrando a los bordes.
- **Fuente:** <https://support.microsoft.com/windows/snap-your-windows-885a9b1e-a983-a3b1-16cd-c531795e6241>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\EnableSnapAssistFlyout` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\EnableSnapBar` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\CDP\DragTrayEnabled` (dword) | 0 | no existe |

#### Quitar la espera de los programas de inicio

*`startup-delay-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Windows espera unos segundos tras entrar antes de abrir los programas de inicio. Esto quita esa espera.
- **Qué ganas:** Tus programas se abren antes.
- **Qué pierdes:** El escritorio puede ir más lento justo después de entrar, sobre todo con disco duro.
- **Fuente:** <https://learn.microsoft.com/windows/win32/setupapi/run-and-runonce-registry-keys>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize\StartupDelayInMSec` (dword) | 0 | no existe |

#### Desactivar el sensor de almacenamiento

*`storage-sense-off` · riesgo bajo · solo a mano*

- **Qué hace:** Impide que Windows borre archivos temporales y vacíe la papelera por su cuenta.
- **Qué ganas:** Ninguna limpieza a mitad de una partida: decides tú cuándo, en Limpieza.
- **Qué pierdes:** Si te queda poco espacio, tendrás que limpiar tú.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-storage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\StorageSense\AllowStorageSenseGlobal` (dword) | 0 | no existe |

#### Agrupar servicios en menos procesos svchost

*`svchost-split` · riesgo bajo · solo a mano · 16 GB de RAM o más*

- **Qué hace:** Con 16 GB de RAM o más, Windows reparte los servicios en muchos procesos svchost. Este ajuste hace que los agrupe en menos: menos procesos y algo menos de memoria. El beneficio es pequeño. Solo es un interruptor de la app; ningún perfil lo aplica.
- **Qué ganas:** Menos procesos y algo menos de memoria usada.
- **Qué pierdes:** Pierdes aislamiento: si un servicio falla, puede arrastrar a otros de su mismo grupo. Con 8 GB o menos no se ofrece, porque Windows ya los agrupa.
- **Fuente:** <https://learn.microsoft.com/windows/application-management/svchost-service-refactoring>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\SvcHostSplitThresholdInKB` (dword) | 67108864 | 3670016 |

#### Barra de tareas más limpia

*`taskbar-clean` · riesgo bajo · solo a mano · Windows 11*

- **Qué hace:** Quita el botón de Vista de tareas y deja el buscador como un icono.
- **Qué ganas:** Más sitio para tus programas.
- **Qué pierdes:** Vista de tareas sigue en Win + Tab.
- **Fuente:** <https://support.microsoft.com/windows/customize-the-taskbar-in-windows-0657a50f-0cc7-dbfd-ae6b-05020b195b07>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ShowTaskViewButton` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Search\SearchboxTaskbarMode` (dword) | 1 | no existe |

#### Cerrar programas colgados desde la barra de tareas

*`taskbar-end-task` · riesgo bajo · solo a mano · Windows 11 22H2 o posterior*

- **Qué hace:** Añade «Finalizar tarea» al clic derecho sobre un programa en la barra de tareas.
- **Qué ganas:** Cierras un juego colgado en dos clics, sin abrir el Administrador de tareas.
- **Qué pierdes:** Cierra el programa de golpe: se pierde lo que no hayas guardado.
- **Fuente:** <https://learn.microsoft.com/windows/advanced-settings/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings\TaskbarEndTask` (dword) | 1 | no existe |

#### Mostrar iconos en vez de miniaturas

*`thumbnails-off` · riesgo bajo · solo a mano*

- **Qué hace:** El Explorador enseña el icono del archivo en vez de crear una miniatura de cada foto y vídeo.
- **Qué ganas:** Las carpetas con muchas fotos o vídeos abren antes en discos lentos y con poca memoria.
- **Qué pierdes:** No verás el contenido de fotos y vídeos sin abrirlos.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\IconsOnly` (dword) | 1 | 0 |

#### Resolución del temporizador

*`timer-resolution-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** Desde Windows 10 2004, cada programa pide su propia resolución del temporizador y no afecta a los demás; desde Windows 11, un programa minimizado o tapado no la tiene garantizada. Los juegos que la necesitan ya la piden. Forzarla para todo el sistema gasta más batería y no da FPS. OpTicX no lo hace.
- **Qué ganas:** Entiendes por qué los juegos ya piden la resolución que necesitan.
- **Qué pierdes:** Ninguno: es solo información, OpTicX no cambia nada.
- **Fuente:** <https://learn.microsoft.com/windows/win32/api/timeapi/nf-timeapi-timebeginperiod>

#### Silenciar los avisos de consejos y de inicio

*`tip-notifications-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Apaga los avisos de «sugerencias» y los de «programa añadido al inicio». Los de seguridad y los de tus apps siguen saliendo.
- **Qué ganas:** Menos avisos que interrumpen.
- **Qué pierdes:** No sabrás al momento que un programa se ha puesto en el inicio.
- **Fuente:** <https://support.microsoft.com/windows>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\Windows.SystemToast.Suggested\Enabled` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\Windows.SystemToast.StartupApp\Enabled` (dword) | 0 | no existe |

#### Quitar la transparencia

*`transparency-off` · riesgo bajo · perfil Extremo y superiores*

- **Qué hace:** Las ventanas y la barra de tareas dejan de ser translúcidas.
- **Qué ganas:** Algo menos de trabajo para gráficas integradas.
- **Qué pierdes:** Solo cambia el aspecto. En una gráfica dedicada no se nota.
- **Fuente:** <https://support.microsoft.com/windows>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\EnableTransparency` (dword) | 0 | 1 |

#### Mantener activado TRIM

*`trim-on` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Fija el valor que deja a Windows avisar al SSD de los bloques borrados. Windows ya lo trae activado: solo sirve si un programa lo apagó.
- **Qué ganas:** El SSD mantiene su velocidad de escritura.
- **Qué pierdes:** Ninguno conocido. Si ya estaba activado, no cambia nada.
- **Fuente:** <https://learn.microsoft.com/windows-server/administration/windows-commands/fsutil-behavior>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\DisableDeleteNotification` (dword) | 0 | no existe |

#### Más CPU para el programa activo

*`win32-priority` · riesgo bajo · solo a mano · **retirada: solo se puede deshacer***

- **Qué hace:** Retirada: en Windows de escritorio, el valor de fábrica (2) ya da lo mismo que 38, así que no cambia nada. Si la aplicaste antes, aquí puedes deshacerla. Da más tiempo de CPU a la ventana activa, que normalmente es el juego.
- **Qué ganas:** El juego responde mejor cuando hay programas de fondo.
- **Qué pierdes:** Las descargas y otras tareas de fondo van algo más lentas mientras juegas.
- **Fuente:** <https://learn.microsoft.com/windows/win32/cimwin32prov/win32-operatingsystem>, <https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\PriorityControl\Win32PrioritySeparation` (dword) | 38 | 2 |

#### Windows Update solo a mano

*`wu-manual` · riesgo alto · perfil Torneo y superiores*

- **Qué hace:** Windows deja de descargar e instalar actualizaciones por su cuenta: actualizas desde Configuración cuando quieras. Además, Windows Update deja de instalar drivers, para que no sustituya tu driver de NVIDIA, AMD o Intel.
- **Qué ganas:** Las actualizaciones no interrumpen tus partidas.
- **Qué pierdes:** Los parches de seguridad no llegan solos: acuérdate de actualizar. Los drivers los actualizas tú desde la web del fabricante. En Windows Home estas directivas pueden no respetarse.
- **Fuente:** <https://learn.microsoft.com/windows/deployment/update/waas-wu-settings>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU\NoAutoUpdate` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\ExcludeWUDriversInQualityUpdate` (dword) | 1 | no existe |

#### Desactivar Windows Update por completo

*`wu-off` · riesgo alto · solo a mano*

- **Qué hace:** Desactiva los servicios Windows Update (wuauserv) y Orquestador de actualizaciones (UsoSvc), y pausa las actualizaciones hasta 2099. No busca, descarga ni instala nada, tampoco a mano. Necesita reiniciar.
- **Qué ganas:** Windows Update no usa la red ni el disco, ni reinicia el PC.
- **Qué pierdes:** No llega ningún parche, ni siquiera a mano, hasta que lo reviertas. La Tienda y Game Pass pueden dejar de instalar y actualizar juegos: si los usas, elige la otra opción, que los respeta. El servicio de reparación de Windows Update (WaaSMedicSvc) está protegido y no se toca: si Windows vuelve a activar los servicios, la app lo muestra como «Revertido por Windows»; para que ni así encuentre nada, activa también la opción que respeta la Tienda. En Recuperación tampoco funciona «Corregir problemas con Windows Update».
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>, <https://learn.microsoft.com/windows/deployment/update/waas-wu-settings>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `wuauserv` | disabled | manual |
| Servicio | `UsoSvc` | disabled | delayed-auto |
| Registro | `HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings\PauseUpdatesExpiryTime` (string) | 2099-12-31T00:00:00Z | no existe |
| Registro | `HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings\PauseFeatureUpdatesEndTime` (string) | 2099-12-31T00:00:00Z | no existe |
| Registro | `HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings\PauseQualityUpdatesEndTime` (string) | 2099-12-31T00:00:00Z | no existe |

#### Desactivar Windows Update sin tocar la Tienda ni Xbox

*`wu-off-keep-store` · riesgo alto · solo a mano*

- **Qué hace:** Windows busca sus actualizaciones en un servidor que no existe, así que no encuentra ni instala ninguna. No apaga ningún servicio: la Tienda, Xbox y Game Pass usan otra dirección y siguen instalando y actualizando. Necesita reiniciar.
- **Qué ganas:** Windows no se actualiza ni reinicia solo, y tus juegos de la Tienda y de Game Pass sí se actualizan.
- **Qué pierdes:** No llega ningún parche de seguridad de Windows hasta que lo reviertas. Las firmas de Defender pueden tardar más en llegar. Configuración dirá que tu organización gestiona las actualizaciones. En Windows Home puede no respetarse.
- **Fuente:** <https://learn.microsoft.com/windows/deployment/update/waas-wu-settings>, <https://learn.microsoft.com/windows/deployment/update/wufb-wsus>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\WUServer` (string) | http://127.0.0.1:8530 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\WUStatusServer` (string) | http://127.0.0.1:8530 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU\UseWUServer` (dword) | 1 | no existe |

### Servicios (25)

#### Desactivar la red móvil

*`cellular-off` · riesgo bajo · solo a mano · solo sobremesa*

- **Qué hace:** Desactiva los servicios de tarjeta SIM: conexión 4G/5G, mensajes SMS y hora por red móvil.
- **Qué ganas:** Tres servicios menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** Un módem USB 4G/5G dejará de conectar desde Windows.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `WwanSvc` | disabled | manual |
| Servicio | `SmsRouter` | disabled | manual |
| Servicio | `autotimesvc` | disabled | manual |

#### Desactivar los datos de contactos y mensajes

*`contacts-services-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva cuatro servicios que guardan contactos, calendario y mensajes para las apps de Windows. Se nota al volver a iniciar sesión.
- **Qué ganas:** Hasta cuatro servicios menos por cada usuario conectado. No da FPS.
- **Qué pierdes:** El correo, el calendario y los contactos de Windows pueden quedarse vacíos. Un programa de correo propio, como Thunderbird, no se ve afectado.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>, <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\PimIndexMaintenanceSvc\Start` (dword) | 4 | 3 |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\UnistoreSvc\Start` (dword) | 4 | 3 |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\UserDataSvc\Start` (dword) | 4 | 3 |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Services\MessagingService\Start` (dword) | 4 | 3 |

#### Dejar de compartir archivos en la red

*`file-sharing-off` · riesgo medio · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva los servicios que comparten carpetas e impresoras de este PC y lo anuncian a los demás equipos.
- **Qué ganas:** Menos tráfico y menos puertas abiertas en tu red local. No da FPS.
- **Qué pierdes:** Otros equipos no verán las carpetas ni las impresoras de este PC, y Red no mostrará algunos equipos. Entrar desde aquí a un NAS por su nombre puede fallar.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `LanmanServer` | disabled | auto |
| Servicio | `FDResPub` | disabled | manual |
| Servicio | `fdPHost` | disabled | manual |
| Servicio | `lltdsvc` | disabled | manual |
| Servicio | `lmhosts` | disabled | manual |

#### Desactivar la ubicación

*`geolocation-off` · riesgo bajo · solo a mano · avisa en portátiles*

- **Qué hace:** Desactiva el servicio que calcula dónde está el PC y se lo dice a las apps.
- **Qué ganas:** Un servicio menos y más privacidad.
- **Qué pierdes:** El tiempo, los mapas, Encontrar mi dispositivo y la zona horaria automática no sabrán dónde estás.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `lfsvc` | disabled | manual |

#### Desactivar el servicio Windows Insider

*`insider-service-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el servicio que ofrece versiones de prueba de Windows.
- **Qué ganas:** Un servicio menos si no pruebas versiones preliminares. No da FPS.
- **Qué pierdes:** No podrás entrar en el programa Insider ni recibir versiones de prueba.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `wisvc` | disabled | manual |

#### Desactivar el inventario de compatibilidad

*`inventory-service-off` · riesgo bajo · solo a mano · Windows 11 24H2 o posterior*

- **Qué hace:** Desactiva el servicio que hace la lista de tus programas y piezas para que Microsoft evalúe si son compatibles con versiones nuevas de Windows.
- **Qué ganas:** Un proceso menos: unos 12 MB en el PC de desarrollo.
- **Qué pierdes:** Windows puede avisarte peor de un programa incompatible antes de una versión nueva.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `InventorySvc` | disabled | auto |

#### Desactivar los discos iSCSI

*`iscsi-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva el servicio que conecta discos de un servidor a través de la red.
- **Qué ganas:** Un servicio menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** Los discos iSCSI de un NAS dejan de aparecer. Las carpetas compartidas normales siguen igual.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `MSiSCSI` | disabled | manual |

#### Desactivar el seguimiento de accesos directos

*`link-tracking-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva el servicio que apunta adónde se mueve cada archivo para arreglar los accesos directos rotos.
- **Qué ganas:** Un servicio menos en marcha desde que enciendes el PC.
- **Qué pierdes:** Si mueves un programa de carpeta, su acceso directo puede dejar de encontrarlo.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `TrkWks` | disabled | auto |

#### Desactivar la zona con cobertura móvil

*`mobile-hotspot-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el servicio que comparte la conexión de este PC con otros equipos por Wi-Fi.
- **Qué ganas:** Un servicio menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** No podrás usar el PC como punto Wi-Fi.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `icssvc` | disabled | manual |

#### Desactivar los pagos y el NFC

*`nfc-payments-off` · riesgo bajo · solo a mano · solo sobremesa*

- **Qué hace:** Desactiva el servicio de pagos por contacto, que solo usan los equipos con lector NFC.
- **Qué ganas:** Un servicio menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** No podrás usar un lector NFC con las apps de Windows.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `SEMgrSvc` | disabled | manual |

#### Desactivar los archivos sin conexión

*`offline-files-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva los servicios que guardan copias de carpetas de empresa y las reparten entre equipos (BranchCache).
- **Qué ganas:** Dos servicios menos que en casa no se usan. No da FPS.
- **Qué pierdes:** Las carpetas de red marcadas como sin conexión dejan de estar disponibles sin red.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>, <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `CscService` | disabled | manual |
| Servicio | `PeerDistSvc` | disabled | manual |

#### Desactivar el control parental

*`parental-controls-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva el servicio de control parental y las dos tareas que lo vigilan y sincronizan.
- **Qué ganas:** Dos tareas programadas menos. No da FPS.
- **Qué pierdes:** Los límites de Microsoft Family dejan de cumplirse en este PC. No lo uses en el PC de un menor.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>, <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `WpcMonSvc` | disabled | manual |
| Tarea programada | `\Microsoft\Windows\Shell\FamilySafetyMonitor` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Shell\FamilySafetyRefreshTask` (opcional: se salta si no existe) | disabled | enabled |

#### Desactivar el servicio de teléfono

*`phone-service-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el servicio que lleva las llamadas de telefonía dentro de Windows.
- **Qué ganas:** Un servicio menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** Las apps de llamadas que usen la telefonía de Windows y Enlace Móvil dejan de llamar.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `PhoneSvc` | disabled | manual |

#### Desactivar el servicio de impresión

*`print-spooler-off` · riesgo bajo · perfil Competitivo y superiores · no se ofrece con impresora instalada*

- **Qué hace:** Detiene el servicio de cola de impresión, que casi nadie usa mientras juega, y libera un poco de memoria.
- **Qué ganas:** Libera un poco de memoria si no tienes impresora.
- **Qué pierdes:** No podrás imprimir ni usar 'Imprimir a PDF'. Puedes volver a activarlo en cualquier momento desde el menú de OpTicXoptimizer. Si tienes una impresora instalada, no se ofrece.
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `Spooler` | disabled | auto |

#### Desactivar el asistente de compatibilidad

*`program-compat-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el servicio que vigila cada programa que abres para avisar de problemas con programas antiguos.
- **Qué ganas:** Un servicio menos en marcha al abrir programas.
- **Qué pierdes:** Windows deja de avisar y de proponer arreglos cuando un programa o un juego antiguo falla.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-appcompat>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `PcaSvc` | disabled | auto |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\AppCompat\DisablePCA` (dword) | 1 | no existe |

#### Desactivar la instalación de apps a distancia

*`remote-app-install-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el servicio que instala apps cuando lo pides desde la web de Microsoft Store en otro equipo.
- **Qué ganas:** Un servicio menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** Las apps de la Store solo se podrán instalar desde este PC.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `PushToInstall` | disabled | manual |

#### Desactivar los servicios de escáner

*`scanner-services-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva los servicios que hablan con escáneres y algunas cámaras de fotos.
- **Qué ganas:** Dos servicios menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** No podrás escanear ni importar fotos de algunas cámaras.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `stisvc` | disabled | manual |
| Servicio | `WiaRpc` | disabled | manual |

#### Desactivar los sensores

*`sensors-off` · riesgo bajo · solo a mano · solo sobremesa*

- **Qué hace:** Desactiva los servicios de sensores de giro, luz y presencia, que un PC de sobremesa no tiene.
- **Qué ganas:** Tres servicios menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** El brillo y el giro automáticos dejan de funcionar en una pantalla que los tenga.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `SensorService` | disabled | manual |
| Servicio | `SensrSvc` | disabled | manual |
| Servicio | `SensorDataService` | disabled | manual |

#### Desactivar servicios que no se usan para jugar

*`services-unused-off` · riesgo bajo · perfil Competitivo y superiores · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva los servicios de Fax, Mapas, el modo demo de tienda, los mensajes WAP y el informe de errores de Windows.
- **Qué ganas:** Menos servicios que Windows pueda arrancar sin que los uses.
- **Qué pierdes:** No podrás usar el fax ni los mapas sin conexión, y Windows deja de enviar informes de error a Microsoft. Si tu PC lo gestiona tu trabajo o centro de estudios (MDM, Intune), esa gestión puede fallar, así que en ese PC no se ofrece.
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `Fax` | disabled | manual |
| Servicio | `MapsBroker` | disabled | delayed-auto |
| Servicio | `RetailDemo` | disabled | manual |
| Servicio | `dmwappushservice` | disabled | manual |
| Servicio | `WerSvc` | disabled | manual |

#### Desactivar las tarjetas inteligentes

*`smart-card-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva los tres servicios que leen tarjetas con chip, como el DNI electrónico o una tarjeta de empresa.
- **Qué ganas:** Tres servicios menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** No podrás usar el DNI electrónico, certificados en tarjeta ni algunas llaves USB de firma.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `SCardSvr` | disabled | manual |
| Servicio | `ScDeviceEnum` | disabled | manual |
| Servicio | `SCPolicySvc` | disabled | manual |

#### Desactivar SysMain (Superfetch)

*`sysmain-off` · riesgo medio · perfil Extremo y superiores · no se ofrece si Windows está en un HDD*

- **Qué hace:** Desactiva el servicio SysMain: Windows deja de precargar en memoria las apps que más usas.
- **Qué ganas:** Menos lecturas de disco en segundo plano.
- **Qué pierdes:** En discos duros (HDD) y con poca RAM, las apps tardan más en abrir. En un SSD casi no se nota. Si Windows está en un HDD, OpTicX no lo ofrece.
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `SysMain` | disabled | auto |

#### Dejar de buscar aparatos en la red

*`upnp-discovery-off` · riesgo medio · solo a mano*

- **Qué hace:** Desactiva los servicios que buscan televisores, altavoces y otros aparatos UPnP de tu casa.
- **Qué ganas:** Menos avisos circulando por la red local.
- **Qué pierdes:** No podrás enviar vídeo a la tele desde Windows, y algún juego puede no abrir puertos en el router por su cuenta (NAT estricta).
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `SSDPSRV` | disabled | manual |
| Servicio | `upnphost` | disabled | manual |

#### Desactivar las pantallas inalámbricas

*`wireless-display-off` · riesgo bajo · solo a mano*

- **Qué hace:** Desactiva el servicio que conecta el PC con pantallas y bases por Wi-Fi (Miracast).
- **Qué ganas:** Un servicio menos que Windows pueda arrancar. No da FPS.
- **Qué pierdes:** No podrás enviar la pantalla a una tele por Miracast.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `WFDSConMgrSvc` | disabled | manual |

#### Desactivar la indexación de búsqueda

*`wsearch-off` · riesgo medio · perfil Extremo y superiores · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Desactiva el servicio Windows Search: el disco deja de indexar archivos en segundo plano.
- **Qué ganas:** El disco y el procesador no trabajan indexando archivos.
- **Qué pierdes:** La búsqueda en Inicio y en el Explorador es más lenta e incompleta, y también la de Outlook. No se ofrece en un PC del trabajo o del centro de estudios.
- **Fuente:** <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `WSearch` | disabled | delayed-auto |

#### Desactivar los servicios de Xbox

*`xbox-services-off` · riesgo medio · solo a mano*

- **Qué hace:** Desactiva los cuatro servicios de Xbox (cuenta, partidas guardadas, red y mandos) y la tarea que sube las partidas.
- **Qué ganas:** Cuatro servicios y una tarea menos si solo juegas en Steam, Epic u otras tiendas.
- **Qué pierdes:** Dejan de funcionar Game Pass, la app Xbox y los juegos que entran con cuenta de Xbox, como Minecraft o Forza. Algunos mandos de Xbox pierden funciones.
- **Fuente:** <https://learn.microsoft.com/windows/iot/iot-enterprise/optimize/services>, <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `XblAuthManager` | disabled | manual |
| Servicio | `XblGameSave` | disabled | manual |
| Servicio | `XboxNetApiSvc` | disabled | manual |
| Servicio | `XboxGipSvc` | disabled | manual |
| Tarea programada | `\Microsoft\XblGameSave\XblGameSaveTask` (opcional: se salta si no existe) | disabled | enabled |

### Privacidad (35)

#### No guardar el historial de actividad

*`activity-history-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Windows deja de guardar y enviar a Microsoft qué aplicaciones y archivos abres.
- **Qué ganas:** Más privacidad. No da FPS.
- **Qué pierdes:** No podrás seguir en otro PC lo que tenías abierto en este.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\EnableActivityFeed` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\PublishUserActivities` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\UploadUserActivities` (dword) | 0 | no existe |

#### Quitar los anuncios y las sugerencias de Windows

*`ads-suggestions-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Desactiva las sugerencias, las apps que Windows instala sin preguntar, las experiencias del consumidor y el ID de publicidad.
- **Qué ganas:** Menos anuncios y ninguna app instalada sin pedirla.
- **Qué pierdes:** Pierdes las sugerencias de Inicio y de Configuración y los fondos de Windows Spotlight en la pantalla de bloqueo.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy>, <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\ContentDeliveryAllowed` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\OemPreInstalledAppsEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\PreInstalledAppsEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\PreInstalledAppsEverEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SilentInstalledAppsEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SoftLandingEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SystemPaneSuggestionsEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\RotatingLockScreenEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\RotatingLockScreenOverlayEnabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SubscribedContent-310093Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SubscribedContent-338387Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SubscribedContent-338388Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SubscribedContent-338389Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SubscribedContent-338393Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SubscribedContent-353694Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\SubscribedContent-353696Enabled` (dword) | 0 | 1 |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo\Enabled` (dword) | 0 | 1 |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\CloudContent\DisableWindowsConsumerFeatures` (dword) | 1 | no existe |

#### Desactivar el inventario de programas

*`app-inventory-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows deja de hacer la lista de tus programas, archivos y drivers para enviarla a Microsoft.
- **Qué ganas:** Menos trabajo de fondo y más privacidad.
- **Qué pierdes:** Windows puede no avisarte de un programa incompatible antes de una versión nueva.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-appcompat>, <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\AppCompat\DisableInventory` (dword) | 1 | no existe |

#### No registrar qué programas usas

*`app-launch-tracking-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows deja de apuntar los programas y archivos que abres para ordenar menús y sugerencias.
- **Qué ganas:** Más privacidad y algo menos de escritura en disco. No da FPS.
- **Qué pierdes:** Inicio no mostrará tus programas más usados.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-startmenu>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoInstrumentation` (dword) | 1 | no existe |

#### Impedir que las apps se ejecuten en segundo plano

*`background-apps-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Las apps de la Tienda dejan de ejecutarse escondidas cuando no las usas.
- **Qué ganas:** Más memoria y procesador libres.
- **Qué pierdes:** Algunas apps, como Correo o Teams de la Tienda, no te avisarán mientras estén cerradas.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications\GlobalUserDisabled` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy\LetAppsRunInBackground` (dword) | 2 | no existe |

#### Desactivar el historial del portapapeles

*`clipboard-history-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows guarda solo lo último que copias, no la lista que sale con Win + V.
- **Qué ganas:** Contraseñas y textos copiados no se quedan guardados. No da FPS.
- **Qué pierdes:** Win + V deja de mostrar lo que copiaste antes.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\AllowClipboardHistory` (dword) | 0 | no existe |

#### Quitar la nube y los destacados del buscador

*`cloud-search-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** El buscador de Windows deja de mirar en OneDrive, Outlook y la cuenta de trabajo, y quita los dibujos y noticias del cuadro de búsqueda.
- **Qué ganas:** Búsquedas locales más limpias y con menos tráfico.
- **Qué pierdes:** Los archivos que solo están en la nube no aparecen al buscar en Inicio.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search\AllowCloudSearch` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search\EnableDynamicContentInWSB` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\SearchSettings\IsDeviceSearchHistoryEnabled` (dword) | 0 | no existe |

#### Desactivar Copilot, Chat, Cortana y la búsqueda web

*`copilot-cortana-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Aplica las directivas de Windows que desactivan Copilot, el Chat de Teams en la barra de tareas, Cortana y las sugerencias web en la búsqueda de Inicio.
- **Qué ganas:** Búsqueda de Inicio más limpia y menos procesos.
- **Qué pierdes:** Pierdes Copilot, el Chat de Teams en la barra de tareas y los resultados de Bing en Inicio. En Windows 11 24H2 o posterior puede que la app de Copilot siga instalada.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsai>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-windowsexplorer>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Policies\Microsoft\Windows\WindowsCopilot\TurnOffWindowsCopilot` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Chat\ChatIcon` (dword) | 3 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search\AllowCortana` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Policies\Microsoft\Windows\Explorer\DisableSearchBoxSuggestions` (dword) | 1 | no existe |

#### Desactivar seguir en otro dispositivo

*`cross-device-off` · riesgo bajo · solo a mano*

- **Qué hace:** Este PC deja de anunciarse a tus otros equipos para continuar una página o una app en ellos.
- **Qué ganas:** Menos conexiones de fondo con la nube.
- **Qué pierdes:** El uso compartido en proximidad y algunas funciones de Enlace Móvil pueden dejar de ir.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\EnableCdp` (dword) | 0 | no existe |

#### No descargar iconos y apps de aparatos

*`device-metadata-off` · riesgo bajo · solo a mano*

- **Qué hace:** Al conectar un aparato, Windows no baja de Internet su foto, su ficha ni la app del fabricante.
- **Qué ganas:** Evita que un ratón o un teclado instale su programa sin pedirlo.
- **Qué pierdes:** Verás iconos genéricos y tendrás que instalar tú el programa del fabricante.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-deviceinstallation>, <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Device Metadata\PreventDeviceMetadataFromNetwork` (dword) | 1 | no existe |

#### Desactivar el servicio de telemetría

*`diagtrack-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desactiva el servicio de telemetría de Windows (DiagTrack) y su registro de arranque.
- **Qué ganas:** Más privacidad y menos actividad de fondo.
- **Qué pierdes:** No pierdes ninguna función; Microsoft deja de recibir diagnósticos de este PC.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization>, <https://learn.microsoft.com/windows-server/security/windows-services/security-guidelines-for-disabling-system-services-in-windows-server>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `DiagTrack` | disabled | auto |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\WMI\Autologger\AutoLogger-Diagtrack-Listener\Start` (dword) | 0 | 1 |

#### Edge: no enviar datos de uso

*`edge-telemetry-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Edge deja de enviar a Microsoft datos de diagnóstico y de usar tu navegación para personalizar anuncios y noticias.
- **Qué ganas:** Más privacidad. No da FPS.
- **Qué pierdes:** Edge mostrará «Administrado por tu organización».
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\DiagnosticData` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\PersonalizationReportingEnabled` (dword) | 0 | no existe |

#### Desactivar los informes de error

*`error-reporting-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows no reúne ni envía informes cuando un programa se cierra solo, y se desactiva la tarea que los manda.
- **Qué ganas:** Si un juego se cierra solo, no hay espera ni disco ocupado creando el informe.
- **Qué pierdes:** Microsoft y el estudio no reciben el fallo, y será más difícil averiguar por qué se cerró.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting\Disabled` (dword) | 1 | no existe |
| Tarea programada | `\Microsoft\Windows\Windows Error Reporting\QueueReporting` (opcional: se salta si no existe) | disabled | enabled |

#### Desactivar los experimentos de Microsoft

*`experimentation-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Pide a Windows que no use este PC para probar configuraciones distintas. Algunas versiones de Windows no hacen caso a este valor.
- **Qué ganas:** Menos cambios inesperados en el comportamiento de Windows.
- **Qué pierdes:** Puedes recibir más tarde algunas funciones nuevas.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-system>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\PolicyManager\current\device\System\AllowExperimentation` (dword) | 0 | no existe |

#### Desactivar las encuestas de Windows

*`feedback-requests-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Aplica la directiva que impide a Windows pedirte opinión y apaga las dos tareas que preparan esas encuestas.
- **Qué ganas:** Menos avisos y menos tareas de fondo.
- **Qué pierdes:** Windows no te pedirá opinión. Puedes seguir enviándola a mano.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection\DoNotShowFeedbackNotifications` (dword) | 1 | no existe |
| Tarea programada | `\Microsoft\Windows\Feedback\Siuf\DmClient` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload` (opcional: se salta si no existe) | disabled | enabled |

#### No descargar fuentes de Internet

*`font-download-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows usa solo las fuentes instaladas y no consulta el catálogo de fuentes de Microsoft. Necesita reiniciar.
- **Qué ganas:** Una conexión de fondo menos.
- **Qué pierdes:** Un documento con una fuente que no tienes se verá con otra parecida.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>, <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\EnableFontProviders` (dword) | 0 | no existe |

#### Desactivar el seguimiento del Reproductor

*`media-player-usage-off` · riesgo bajo · solo a mano*

- **Qué hace:** El Reproductor de Windows Media clásico deja de enviar datos de uso a Microsoft.
- **Qué ganas:** Más privacidad al reproducir archivos locales.
- **Qué pierdes:** No pierdes nada. No afecta a la app nueva Reproductor multimedia.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\MediaPlayer\Preferences\UsageTracking` (dword) | 0 | no existe |

#### Office: no enviar datos de diagnóstico

*`office-telemetry-off` · riesgo bajo · solo a mano*

- **Qué hace:** Aplica la directiva oficial para que Word, Excel y los demás no envíen datos de diagnóstico a Microsoft.
- **Qué ganas:** Más privacidad y menos red de fondo. No da FPS.
- **Qué pierdes:** Office sigue enviando lo mínimo que necesita para funcionar.
- **Fuente:** <https://learn.microsoft.com/microsoft-365-apps/privacy/manage-privacy-controls>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Policies\Microsoft\office\common\clienttelemetry\sendtelemetry` (dword) | 3 | no existe |

#### No descargar ajustes remotos de Microsoft

*`onesettings-off` · riesgo bajo · solo a mano*

- **Qué hace:** Impide que Windows pida al servicio OneSettings cambios de configuración a distancia.
- **Qué ganas:** Menos conexiones de fondo y ningún cambio que no hayas hecho tú.
- **Qué pierdes:** Microsoft avisa de que las apps que usan ese servicio pueden dejar de funcionar.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-system>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection\DisableOneSettingsDownloads` (dword) | 1 | no existe |

#### Desactivar la voz en línea

*`online-speech-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Impide que Windows envíe tu voz a los servidores de Microsoft para reconocerla.
- **Qué ganas:** Tu voz no sale del PC.
- **Qué pierdes:** El dictado con Win+H deja de funcionar o pierde precisión.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\InputPersonalization\AllowInputPersonalization` (dword) | 0 | no existe |

#### Apagar las tareas de calidad y medición

*`quality-tasks-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Desactiva las tareas que miden el PC (WinSAT), las que envían el uso de funciones nuevas y el solucionador que se ejecuta solo. Solo toca las que existan en tu versión.
- **Qué ganas:** Menos trabajo de fondo con el PC en reposo.
- **Qué pierdes:** Windows no corregirá solo algunos problemas conocidos.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\PI\Sqm-Tasks` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Maintenance\WinSAT` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Diagnosis\RecommendedTroubleshootingScanner` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReporting` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataFlushing` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReceiver` (opcional: se salta si no existe) | disabled | enabled |

#### Desactivar la sincronización de ajustes

*`settings-sync-off` · riesgo bajo · perfil Extremo y superiores*

- **Qué hace:** Aplica la directiva de Windows que impide sincronizar tus ajustes con la cuenta de Microsoft.
- **Qué ganas:** Tus preferencias no salen de este PC.
- **Qué pierdes:** Si usas varios PC, temas, idioma y otros ajustes ya no pasan de uno a otro.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\SettingSync\DisableSettingSync` (dword) | 2 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\SettingSync\DisableSettingSyncUserOverride` (dword) | 1 | no existe |

#### Quitar «Terminar de configurar el PC»

*`setup-reminders-off` · riesgo bajo · solo a mano*

- **Qué hace:** Quita la pantalla que a veces sale al iniciar sesión para ofrecerte servicios de Microsoft.
- **Qué ganas:** Llegas al escritorio sin pantallas de por medio. No da FPS.
- **Qué pierdes:** Windows ya no te recuerda las opciones de Microsoft que dejaste sin configurar. Siguen en Configuración.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement\ScoobeSystemSettingEnabled` (dword) | 0 | no existe |

#### Apagar el registro de diagnóstico de energía (Sleep Study)

*`sleep-study-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Deja de escribir los registros de diagnóstico de suspensión y energía y desactiva la tarea que los analiza, para que no trabajen en segundo plano.
- **Qué ganas:** Menos escrituras de diagnóstico en segundo plano.
- **Qué pierdes:** Si algún día investigas por qué el equipo gasta batería al suspender o falla al dormir, no habrá datos de Sleep Study que consultar.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/design/device-experiences/modern-standby-sleep-study>, <https://learn.microsoft.com/windows/win32/wes/eventmanifestschema-channeltype-complextype>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem` (opcional: se salta si no existe) | disabled | enabled |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WINEVT\Channels\Microsoft-Windows-SleepStudy/Diagnostic\Enabled` (dword) | 0 | 1 |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WINEVT\Channels\Microsoft-Windows-Kernel-Processor-Power/Diagnostic\Enabled` (dword) | 0 | 1 |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WINEVT\Channels\Microsoft-Windows-UserModePowerService/Diagnostic\Enabled` (dword) | 0 | 1 |

#### No actualizar los modelos de voz

*`speech-updates-off` · riesgo bajo · solo a mano*

- **Qué hace:** Windows deja de descargar versiones nuevas de su reconocimiento y síntesis de voz.
- **Qué ganas:** Una descarga de fondo menos si no dictas al PC.
- **Qué pierdes:** El dictado y el Narrador se quedan con la versión que ya tienen.
- **Fuente:** <https://learn.microsoft.com/windows-server/remote/remote-desktop-services/remote-desktop-services-vdi-optimize-configuration>, <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Speech\AllowSpeechModelUpdate` (dword) | 0 | no existe |

#### Inicio y Explorador sin recomendaciones

*`start-recommendations-off` · riesgo bajo · solo a mano · Windows 11*

- **Qué hace:** Quita de Inicio las recomendaciones de consejos y apps y los avisos de la cuenta de Microsoft, y del Explorador los anuncios de OneDrive.
- **Qué ganas:** Menos publicidad dentro de Windows. No da FPS.
- **Qué pierdes:** El Explorador tampoco mostrará avisos útiles de programas de nube, como un fallo de sincronización.
- **Fuente:** <https://support.microsoft.com/windows/customize-the-windows-start-menu-9ea90c77-5bc6-43e2-a6b1-9b9d2ed8d2a9>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\Start_IrisRecommendations` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\Start_AccountNotifications` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ShowSyncProviderNotifications` (dword) | 0 | no existe |

#### Sin consejos basados en tus datos

*`tailored-experiences-off` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Windows deja de usar los datos de diagnóstico para enseñarte consejos, anuncios y recomendaciones.
- **Qué ganas:** Más privacidad y menos avisos. No da FPS.
- **Qué pierdes:** Las recomendaciones serán genéricas.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\Privacy\TailoredExperiencesWithDiagnosticDataEnabled` (dword) | 0 | 1 |

#### Telemetría al mínimo

*`telemetry-basic` · riesgo bajo · perfil Seguro y superiores*

- **Qué hace:** Reduce los datos de diagnóstico que Windows envía a Microsoft al nivel obligatorio (el mínimo en Home y Pro).
- **Qué ganas:** Microsoft recibe menos datos de tu PC.
- **Qué pierdes:** No pierdes ninguna función.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-system>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection\AllowTelemetry` (dword) | 1 | no existe |

#### Apagar las tareas de recopilación de datos

*`telemetry-tasks-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desactiva cuatro tareas programadas que reúnen datos de uso del equipo, del USB y del disco para enviarlos a Microsoft, y que se despiertan en segundo plano.
- **Qué ganas:** Menos tareas que despiertan el disco mientras usas el PC.
- **Qué pierdes:** Habrá menos datos de diagnóstico si algún día necesitas investigar un fallo del disco o informar de un problema a Microsoft.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\Customer Experience Improvement Program\Consolidator` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Autochk\Proxy` (opcional: se salta si no existe) | disabled | enabled |

#### Desactivar la recopilación de escritura

*`typing-data-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Windows deja de aprender de lo que escribes y de tus contactos, y de enviar muestras de escritura a Microsoft.
- **Qué ganas:** Lo que escribes no se guarda para personalizar.
- **Qué pierdes:** Las sugerencias del teclado táctil y la escritura a mano son menos precisas.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-textinput>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Software\Microsoft\InputPersonalization\RestrictImplicitTextCollection` (dword) | 1 | 0 |
| Registro | `HKCU\Software\Microsoft\InputPersonalization\RestrictImplicitInkCollection` (dword) | 1 | 0 |
| Registro | `HKCU\Software\Microsoft\InputPersonalization\TrainedDataStore\HarvestContacts` (dword) | 0 | 1 |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\TextInput\AllowLinguisticDataCollection` (dword) | 0 | no existe |

#### Desactivar Usage and Quality Insights

*`usage-insights-off` · riesgo bajo · perfil Seguro y superiores · Windows 11 24H2 o posterior*

- **Qué hace:** Desactiva el servicio que reúne datos de uso y calidad en las versiones recientes de Windows 11.
- **Qué ganas:** Microsoft recibe menos datos. El servicio ya está casi siempre parado, así que no notarás más velocidad.
- **Qué pierdes:** No se conoce ninguna función que dependa de él.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/configure-windows-diagnostic-data-in-your-organization>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `wuqisvc` | disabled | manual |

#### Desactivar la activación por voz

*`voice-activation-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Ninguna app de la Tienda puede quedarse escuchando una palabra clave, tampoco con la pantalla bloqueada.
- **Qué ganas:** El micrófono no queda en escucha.
- **Qué pierdes:** No puedes abrir asistentes hablando. El micrófono sigue funcionando en juegos y llamadas.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy\LetAppsActivateWithVoice` (dword) | 2 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy\LetAppsActivateWithVoiceAboveLock` (dword) | 2 | no existe |

#### No dar tu lista de idiomas a las webs

*`web-language-off` · riesgo bajo · solo a mano*

- **Qué hace:** Las páginas dejan de recibir la lista de idiomas de Windows.
- **Qué ganas:** Un dato menos para reconocerte. No da FPS.
- **Qué pierdes:** Alguna web puede abrirse en otro idioma. Los navegadores con su propia lista no cambian.
- **Fuente:** <https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKCU\Control Panel\International\User Profile\HttpAcceptLanguageOptOut` (dword) | 1 | no existe |

#### Quitar los widgets

*`widgets-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Apaga el panel de widgets y noticias de la barra de tareas para todos los usuarios. Se nota al reiniciar.
- **Qué ganas:** Cierra sus procesos de fondo y libera algo de RAM.
- **Qué pierdes:** No verás el tiempo ni las noticias en la barra.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-newsandinterests>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests` (dword) | 0 | no existe |

#### Apagar las funciones de IA de Windows

*`windows-ai-off` · riesgo bajo · perfil Competitivo y superiores · Windows 11 24H2 o posterior*

- **Qué hace:** Desactiva Recall, el análisis de tus datos con IA y Click to Do, para que Windows no guarde capturas de lo que haces ni gaste recursos en esas funciones.
- **Qué ganas:** No se guardan capturas de tu pantalla.
- **Qué pierdes:** Pierdes la búsqueda por historial de Recall y las acciones rápidas de Click to Do sobre lo que ves en pantalla.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/manage-recall>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\DisableAIDataAnalysis` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\AllowRecallEnablement` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsAI\DisableClickToDo` (dword) | 1 | no existe |

### Aplicaciones (41)

#### No archivar apps que usas poco

*`app-archiving-off` · riesgo bajo · solo a mano · Windows 11*

- **Qué hace:** Aplica la directiva oficial para que Windows no quite del disco las apps y juegos de la Tienda que llevas tiempo sin abrir.
- **Qué ganas:** No tienes que volver a bajar un juego justo cuando quieres jugar.
- **Qué pierdes:** Windows no recupera ese espacio por su cuenta.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-applicationmanagement>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Appx\AllowAutomaticAppArchiving` (dword) | 0 | no existe |

#### Quitar Clipchamp

*`appx-clipchamp` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Clipchamp para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Clipchamp. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Clipchamp.Clipchamp` | desinstalada para tu usuario | instalada |

#### Quitar Copilot

*`appx-copilot` · riesgo bajo · perfil Extremo y superiores*

- **Qué hace:** Desinstala Copilot para tu usuario. El asistente de Microsoft.
- **Qué ganas:** Una app menos que se actualiza o trabaja de fondo.
- **Qué pierdes:** No tendrás la app de Copilot; sigue en la web. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.Copilot` | desinstalada para tu usuario | instalada |

#### Quitar Dev Home

*`appx-devhome` · riesgo bajo · perfil Extremo y superiores*

- **Qué hace:** Desinstala Dev Home para tu usuario. Un panel para programadores que Microsoft ya retiró.
- **Qué ganas:** Una app menos que se actualiza o trabaja de fondo.
- **Qué pierdes:** Nada, salvo que lo uses para programar. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.Windows.DevHome` | desinstalada para tu usuario | instalada |

#### Quitar Microsoft Family

*`appx-family` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Microsoft Family para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Microsoft Family. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `MicrosoftCorporationII.MicrosoftFamily` | desinstalada para tu usuario | instalada |

#### Quitar Centro de opiniones

*`appx-feedback` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Centro de opiniones para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Centro de opiniones. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.WindowsFeedbackHub` | desinstalada para tu usuario | instalada |

#### Quitar LinkedIn

*`appx-linkedin` · riesgo bajo · perfil Extremo y superiores*

- **Qué hace:** Desinstala LinkedIn para tu usuario. La app de LinkedIn que instalan algunos equipos.
- **Qué ganas:** Una app menos que se actualiza o trabaja de fondo.
- **Qué pierdes:** No tendrás la app; sigue en la web. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `7EE7776C.LinkedInforWindows` | desinstalada para tu usuario | instalada |

#### Quitar Microsoft 365 Copilot

*`appx-m365-copilot` · riesgo bajo · solo a mano*

- **Qué hace:** Desinstala para tu usuario la app Microsoft 365 Copilot, que antes se llamaba Office.
- **Qué ganas:** Una app menos que se actualiza o trabaja de fondo.
- **Qué pierdes:** Pierdes el acceso rápido a tus documentos de Office. Word, Excel y PowerPoint siguen igual. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.MicrosoftOfficeHub` | desinstalada para tu usuario | instalada |

#### Quitar Mapas

*`appx-maps` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Mapas para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Mapas. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.WindowsMaps` | desinstalada para tu usuario | instalada |

#### Quitar Microsoft Noticias

*`appx-news` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Microsoft Noticias para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Microsoft Noticias. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.BingNews` | desinstalada para tu usuario | instalada |

#### Quitar Outlook (nuevo)

*`appx-outlook` · riesgo bajo · solo a mano*

- **Qué hace:** Desinstala Outlook (nuevo) para tu usuario. El correo y el calendario de Windows.
- **Qué ganas:** Una app menos que se actualiza o trabaja de fondo.
- **Qué pierdes:** No podrás leer el correo en esta app; tus mensajes siguen en tu cuenta. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.OutlookForWindows` | desinstalada para tu usuario | instalada |

#### Quitar Enlace Móvil

*`appx-phone-link` · riesgo bajo · solo a mano*

- **Qué hace:** Desinstala Enlace Móvil para tu usuario. Conecta el teléfono con el PC.
- **Qué ganas:** Una app menos que se actualiza o trabaja de fondo.
- **Qué pierdes:** No verás llamadas, mensajes ni fotos del móvil en el PC. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.YourPhone` | desinstalada para tu usuario | instalada |

#### Quitar Power Automate

*`appx-power-automate` · riesgo bajo · perfil Extremo y superiores*

- **Qué hace:** Desinstala Power Automate para tu usuario. Crea tareas automáticas.
- **Qué ganas:** Una app menos que se actualiza o trabaja de fondo.
- **Qué pierdes:** Tus automatizaciones dejarán de ejecutarse. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.PowerAutomateDesktop` | desinstalada para tu usuario | instalada |

#### Quitar Microsoft Solitaire Collection

*`appx-solitaire` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Microsoft Solitaire Collection para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Microsoft Solitaire Collection. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.MicrosoftSolitaireCollection` | desinstalada para tu usuario | instalada |

#### Quitar Microsoft Teams

*`appx-teams` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Microsoft Teams para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** Quita Teams, también el de trabajo o clase. Puedes reinstalarlo desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `MSTeams` | desinstalada para tu usuario | instalada |

#### Quitar Sugerencias

*`appx-tips` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Sugerencias para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Sugerencias. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.Getstarted` | desinstalada para tu usuario | instalada |

#### Quitar Microsoft To Do

*`appx-todo` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app Microsoft To Do para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás Microsoft To Do. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.Todos` | desinstalada para tu usuario | instalada |

#### Quitar El Tiempo

*`appx-weather` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Desinstala la app El Tiempo para tu usuario; no se usa para jugar.
- **Qué ganas:** Libera algo de disco y quita una app que puede actualizarse o avisar en segundo plano.
- **Qué pierdes:** No tendrás El Tiempo. Puedes reinstalarla desde la Tienda.
- **Fuente:** <https://learn.microsoft.com/powershell/module/appx/remove-appxpackage>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| App de Windows | `Microsoft.BingWeather` | desinstalada para tu usuario | instalada |

#### Brave: sin cartera, Rewards, VPN ni IA

*`brave-extras-off` · riesgo bajo · solo a mano*

- **Qué hace:** Con directivas de Brave, quita la cartera de criptomonedas, Rewards, la VPN, las noticias, Talk y el asistente Leo.
- **Qué ganas:** Queda solo el navegador: menos botones y menos procesos.
- **Qué pierdes:** Si usas la cartera o Rewards, guarda antes tu frase de recuperación. Brave dirá «administrado por tu organización».
- **Fuente:** <https://support.brave.app/hc/en-us/articles/360039248271-Group-Policy>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\BraveRewardsDisabled` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\BraveWalletDisabled` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\BraveVPNDisabled` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\BraveNewsDisabled` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\BraveTalkDisabled` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\BraveAIChatEnabled` (dword) | 0 | no existe |

#### Brave: quitar la aceleración por hardware

*`brave-gpu-off` · riesgo medio · solo a mano · da más calor*

- **Qué hace:** Aplica la directiva oficial para que Brave dibuje las páginas con el procesador en lugar de la gráfica.
- **Qué ganas:** La gráfica queda libre para el juego si dejas el navegador abierto. Puede evitar parpadeos.
- **Qué pierdes:** El vídeo usa mucho más procesador y batería, y puede dar tirones. El navegador mostrará «administrado por tu organización».
- **Fuente:** <https://support.brave.app/hc/en-us/articles/360039248271-Group-Policy>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\HardwareAccelerationModeEnabled` (dword) | 0 | no existe |

#### Navegadores: cerrar del todo al cerrarlos

*`browsers-background-off` · riesgo medio · perfil Extremo y superiores*

- **Qué hace:** Aplica las directivas oficiales de Edge, Chrome y Brave para que no sigan en segundo plano, y quita el arranque anticipado de Edge.
- **Qué ganas:** Más memoria libre mientras juegas.
- **Qué pierdes:** El navegador tarda algo más en abrir y sus webs no te avisan estando cerrado. Mostrará «administrado por tu organización».
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies>, <https://chromeenterprise.google/policies/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\BackgroundModeEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\StartupBoostEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Google\Chrome\BackgroundModeEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\BraveSoftware\Brave\BackgroundModeEnabled` (dword) | 0 | no existe |

#### No descargar el modelo de IA de Chrome

*`chrome-ai-model-off` · riesgo bajo · solo a mano*

- **Qué hace:** Impide que Chrome baje su modelo de IA al disco, y borra el que ya haya bajado.
- **Qué ganas:** Recupera el espacio que ocupa el modelo y evita una descarga grande de fondo.
- **Qué pierdes:** Las funciones de Chrome que usan ese modelo dejan de ir. Chrome dirá que lo gestiona tu organización.
- **Fuente:** <https://chromeenterprise.google/policies/gen-ai-local-foundational-model-settings/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Google\Chrome\GenAILocalFoundationalModelSettings` (dword) | 1 | no existe |

#### Chrome: quitar la aceleración por hardware

*`chrome-gpu-off` · riesgo medio · solo a mano · da más calor*

- **Qué hace:** Aplica la directiva oficial para que Chrome dibuje las páginas con el procesador en lugar de la gráfica.
- **Qué ganas:** La gráfica queda libre para el juego si dejas el navegador abierto. Puede evitar parpadeos.
- **Qué pierdes:** El vídeo usa mucho más procesador y batería, y puede dar tirones. El navegador mostrará «administrado por tu organización».
- **Fuente:** <https://chromeenterprise.google/policies/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Google\Chrome\HardwareAccelerationModeEnabled` (dword) | 0 | no existe |

#### Ahorro de memoria en Chrome

*`chrome-memory-saver-on` · riesgo bajo · solo a mano*

- **Qué hace:** Obliga a Chrome a descargar las pestañas de fondo cuando llevan un rato sin usarse.
- **Qué ganas:** Libera memoria si dejas Chrome abierto mientras juegas. Se nota sobre todo con 8 GB o menos.
- **Qué pierdes:** Una pestaña descargada se recarga al volver. Chrome dirá que lo gestiona tu organización.
- **Fuente:** <https://chromeenterprise.google/policies/high-efficiency-mode-enabled/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Google\Chrome\HighEfficiencyModeEnabled` (dword) | 1 | no existe |

#### Discord: quitar la aceleración por hardware

*`discord-gpu-off` · riesgo bajo · perfil Competitivo y superiores*

- **Qué hace:** Apaga la aceleración por hardware en el archivo de ajustes de Discord y guarda una copia. Cierra antes Discord del todo, también el icono junto al reloj.
- **Qué ganas:** Discord deja de usar la gráfica mientras juegas.
- **Qué pierdes:** Discord usa más procesador, y las llamadas con vídeo o compartir pantalla pueden ir peor.
- **Fuente:** <https://support.discord.com/>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Discord | `settings.json`, `enableHardwareAcceleration` | apagada | encendida |

#### Discord con prioridad baja

*`discord-low-priority` · riesgo medio · perfil Torneo y superiores*

- **Qué hace:** Windows abre Discord con prioridad de procesador por debajo de lo normal. Se nota al volver a abrirlo.
- **Qué ganas:** El juego pasa delante cuando el procesador está al límite.
- **Qué pierdes:** Con el procesador lleno, la voz de Discord puede cortarse.
- **Fuente:** <https://learn.microsoft.com/windows/win32/procthread/scheduling-priorities>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\Discord.exe\PerfOptions\CpuPriorityClass` (dword) | 5 | no existe |

#### Edge: sin IA en textos, historial ni webs

*`edge-ai-extras-off` · riesgo bajo · solo a mano*

- **Qué hace:** Con directivas oficiales, apaga en Edge la redacción con IA, la búsqueda con IA en el historial, los modelos de IA que pueden usar las webs y el envío del historial a Copilot.
- **Qué ganas:** Completa la opción «Edge: sin Copilot ni IA».
- **Qué pierdes:** El historial solo encuentra palabras exactas. Edge dirá que lo gestiona tu organización.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies/composeinlineenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/edgehistoryaisearchenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/builtinaiapisenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/sharebrowsinghistorywithcopilotsearchallowed>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\ComposeInlineEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\EdgeHistoryAISearchEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\BuiltInAIAPIsEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\ShareBrowsingHistoryWithCopilotSearchAllowed` (dword) | 0 | no existe |

#### Edge: sin Copilot ni IA

*`edge-copilot-off` · riesgo bajo · solo a mano*

- **Qué hace:** Con directivas oficiales, quita de Edge las sugerencias de Copilot en la barra de direcciones y en el clic derecho, impide que Copilot lea la página, apaga los temas creados con IA y borra el modelo de IA que Edge guarda en el disco.
- **Qué ganas:** Menos cosas en pantalla y más espacio libre si Edge había descargado el modelo.
- **Qué pierdes:** Edge dirá que lo gestiona tu organización. Si has iniciado sesión en Edge con una cuenta personal de Microsoft, Edge puede ignorar casi todas; la del modelo sí se cumple.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies/copilotaddressbarsuggestionsenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/commercialcopilotcontextmenuenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/copilotpagecontext>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/genailocalfoundationalmodelsettings>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\CopilotAddressBarSuggestionsEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\CommercialCopilotContextMenuEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\CopilotPageContext` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\EdgeEntraCopilotPageContext` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\CopilotNewTabPageEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\AIGenThemesEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\GenAILocalFoundationalModelSettings` (dword) | 1 | no existe |

#### Quitar los añadidos de Edge

*`edge-extras-off` · riesgo bajo · solo a mano*

- **Qué hace:** Quita de Edge la barra lateral, el ayudante de compras y la búsqueda por imagen.
- **Qué ganas:** Menos memoria y menos cosas en pantalla con Edge abierto.
- **Qué pierdes:** Pierdes cupones, comparación de precios y las apps de la barra. Edge dirá que lo gestiona tu organización.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies/hubssidebarenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-browser-policies/edgeshoppingassistantenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-browser-policies/visualsearchenabled>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\HubsSidebarEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\EdgeShoppingAssistantEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\VisualSearchEnabled` (dword) | 0 | no existe |

#### Edge: quitar la aceleración por hardware

*`edge-gpu-off` · riesgo medio · solo a mano · da más calor*

- **Qué hace:** Aplica la directiva oficial para que Edge dibuje las páginas con el procesador en lugar de la gráfica.
- **Qué ganas:** La gráfica queda libre para el juego si dejas el navegador abierto. Puede evitar parpadeos.
- **Qué pierdes:** El vídeo usa mucho más procesador y batería, y puede dar tirones. El navegador mostrará «administrado por tu organización».
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\HardwareAccelerationModeEnabled` (dword) | 0 | no existe |

#### Edge: menos conexiones por su cuenta

*`edge-network-less` · riesgo bajo · solo a mano*

- **Qué hace:** Edge deja de cargar por adelantado páginas que quizá no abras, de descargar extras, de agrupar pestañas con un servicio en la nube y de consultar a Microsoft cuando una página falla.
- **Qué ganas:** Menos red, memoria y procesador con Edge abierto.
- **Qué pierdes:** Algunas páginas tardan un poco más en abrir. Edge dirá que lo gestiona tu organización.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies/networkpredictionoptions>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/edgeassetdeliveryserviceenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/tabservicesenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/alternateerrorpagesenabled>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\NetworkPredictionOptions` (dword) | 2 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\EdgeAssetDeliveryServiceEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\TabServicesEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\AlternateErrorPagesEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\ResolveNavigationErrorsUseWebService` (dword) | 0 | no existe |

#### No precargar pestañas nuevas en Edge

*`edge-preload-off` · riesgo bajo · solo a mano*

- **Qué hace:** Edge deja de preparar por adelantado la página de nueva pestaña.
- **Qué ganas:** Algo menos de memoria con Edge abierto.
- **Qué pierdes:** La pestaña nueva tarda un poco más en aparecer. Edge dirá que lo gestiona tu organización.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies/NewTabPagePrerenderEnabled>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\NewTabPagePrerenderEnabled` (dword) | 0 | no existe |

#### Edge: sin noticias, recompensas ni sugerencias

*`edge-quiet` · riesgo bajo · solo a mano*

- **Qué hace:** Con directivas oficiales, quita de Edge las noticias de la pestaña nueva, Microsoft Rewards, las recomendaciones, los avisos para enviar comentarios, el botón de Copilot, la pantalla de bienvenida y la importación automática de otros navegadores.
- **Qué ganas:** La pestaña nueva abre casi vacía: menos memoria, menos red y menos avisos.
- **Qué pierdes:** No ganas puntos de Rewards ni ves noticias en Edge. Edge dirá que lo gestiona tu organización.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies/newtabpagecontentenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/showmicrosoftrewards>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/spotlightexperiencesandrecommendationsenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/showrecommendationsenabled>, <https://learn.microsoft.com/deployedge/microsoft-edge-policies/microsoft365copilotchaticonenabled>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\NewTabPageContentEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\ShowMicrosoftRewards` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\SpotlightExperiencesAndRecommendationsEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\ShowRecommendationsEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\UserFeedbackAllowed` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\Microsoft365CopilotChatIconEnabled` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\HideFirstRunExperience` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\ImportOnEachLaunch` (dword) | 0 | no existe |

#### Edge: dormir las pestañas a los 5 minutos

*`edge-sleeping-tabs-fast` · riesgo bajo · solo a mano*

- **Qué hace:** Las pestañas de fondo se duermen a los 5 minutos sin uso, en lugar de los 15 habituales.
- **Qué ganas:** Edge suelta antes la memoria de lo que no miras. Se nota con muchas pestañas abiertas.
- **Qué pierdes:** Al volver a una pestaña dormida tarda un momento. Edge dirá que lo gestiona tu organización.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-policies/sleepingtabstimeout>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\SleepingTabsTimeout` (dword) | 300 | no existe |

#### Dormir las pestañas de Edge que no usas

*`edge-sleeping-tabs-on` · riesgo bajo · solo a mano*

- **Qué hace:** Obliga a Edge a dormir las pestañas de fondo cuando llevan un rato sin usarse.
- **Qué ganas:** Libera memoria y procesador si dejas Edge abierto mientras juegas.
- **Qué pierdes:** Una pestaña dormida tarda un momento en volver. Edge dirá que lo gestiona tu organización.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-browser-policies/sleepingtabsenabled>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Edge\SleepingTabsEnabled` (dword) | 1 | no existe |

#### Edge: que EdgeUpdate no trabaje en segundo plano

*`edge-update-manual` · riesgo medio · solo a mano*

- **Qué hace:** El actualizador de Edge deja de conectarse cada pocas horas: se apagan sus tareas programadas y sus búsquedas automáticas. Para actualizar, abre Edge y entra en Ayuda, Acerca de Microsoft Edge.
- **Qué ganas:** Menos procesos, conexiones y disco de fondo.
- **Qué pierdes:** Edge y WebView2, el motor web que usan muchas apps, solo reciben arreglos de seguridad cuando los actualizas tú.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-update-policies>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\MicrosoftEdgeUpdateTaskMachine*` (opcional: se salta si no existe) | disabled | enabled |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\EdgeUpdate\AutoUpdateCheckPeriodMinutes` (dword) | 0 | no existe |

#### Edge: apagar los servicios de EdgeUpdate

*`edge-update-off` · riesgo alto · solo a mano*

- **Qué hace:** Desactiva los dos servicios de EdgeUpdate. Junto con «que EdgeUpdate no trabaje en segundo plano», queda apagado por completo. Edge no se actualiza ni a mano hasta que lo reviertas. El servicio de elevación de Edge no se toca, porque protege tus contraseñas y cookies.
- **Qué ganas:** EdgeUpdate no arranca con Windows.
- **Qué pierdes:** Edge y WebView2 se quedan sin arreglos de seguridad, y las apps que instalan WebView2 pueden fallar. Úsalo solo si navegas con otro navegador.
- **Fuente:** <https://learn.microsoft.com/deployedge/microsoft-edge-update-policies>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Servicio | `edgeupdate` | disabled | delayed-auto |
| Servicio | `edgeupdatem` | disabled | manual |

#### Bloc de notas y Paint sin IA

*`notepad-paint-ai-off` · riesgo bajo · solo a mano · Windows 11 22H2 o posterior*

- **Qué hace:** Apaga las funciones de IA del Bloc de notas (reescribir y resumir) y de Paint (Cocreator, crear imágenes y relleno generativo).
- **Qué ganas:** Desaparece Copilot de esas dos apps.
- **Qué pierdes:** No podrás usar esas funciones. Lo demás de las dos apps sigue igual.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/manage-notepad>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsai>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\WindowsNotepad\DisableAIFeatures` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint\DisableCocreator` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint\DisableGenerativeFill` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint\DisableImageCreator` (dword) | 1 | no existe |

#### Que OneDrive no arranque con Windows

*`onedrive-startup-off` · riesgo bajo · solo a mano*

- **Qué hace:** Apaga el inicio automático de OneDrive con la misma marca que usa el Administrador de tareas. OneDrive sigue instalado y tus archivos no se tocan. Solo aparece si OneDrive arranca con Windows.
- **Qué ganas:** Windows arranca un poco antes y OneDrive no sincroniza ni usa disco y red mientras juegas. No da más FPS por sí solo.
- **Qué pierdes:** Tus archivos dejan de sincronizarse hasta que abras OneDrive tú mismo. Las carpetas Escritorio o Documentos guardadas en OneDrive no suben cambios mientras esté cerrado.
- **Fuente:** <https://support.microsoft.com/office/turn-off-disable-or-uninstall-onedrive-f32a17ce-3336-40fe-9c38-6efb09f944b0>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Programa de inicio | `OneDrive` (marca del Administrador de tareas) | no arranca con Windows | arranca con Windows |

#### Opera GX: fondo y aceleración

*`opera-gx-info` · riesgo bajo · solo a mano · solo informa, no cambia nada*

- **Qué hace:** No conocemos una directiva oficial de Opera GX, así que se cambia en el navegador: Configuración, Avanzado, Sistema. GX Control, en la barra lateral, limita la memoria y el procesador que usa.
- **Qué ganas:** Más memoria libre si dejas el navegador abierto al jugar.
- **Qué pierdes:** Sin aceleración, el vídeo usa más procesador.
- **Fuente:** <https://help.opera.com/en/latest/>

#### Microsoft Store: sin actualizaciones automáticas

*`store-auto-update-off` · riesgo medio · solo a mano*

- **Qué hace:** Activa la directiva oficial que impide a la Tienda descargar e instalar actualizaciones de apps por su cuenta. La Tienda sigue abriendo e instalando, y puedes actualizar a mano desde su página de descargas.
- **Qué ganas:** Ninguna descarga de la Tienda empieza mientras juegas.
- **Qué pierdes:** Las apps y los juegos de la Tienda y Xbox se quedan en su versión, sin arreglos de seguridad, hasta que los actualices tú. Algún juego en línea puede pedir la versión nueva para entrar.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-applicationmanagement#allowappstoreautoupdate>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\WindowsStore\AutoDownload` (dword) | 2 | no existe |

### Seguridad (15)

#### Quitar las mitigaciones de Spectre y Meltdown

*`cpu-mitigations-off` · riesgo alto · perfil Extremo y superiores*

- **Qué hace:** Desactiva las protecciones del procesador contra Spectre (variante 2) y Meltdown. La ganancia es notable en Intel antiguos (hasta la 9.ª generación, más o menos) y casi nula en procesadores recientes. Necesita reiniciar.
- **Qué ganas:** Más rendimiento en procesadores Intel antiguos.
- **Qué pierdes:** Un programa malicioso que ya se ejecute en el PC podría leer la memoria de otros programas, por ejemplo contraseñas. Algunos anticheats (como Vanguard o FACEIT) pueden exigir estas protecciones o el aislamiento del núcleo: si juegas a esos, desmárcalo.
- **Fuente:** <https://support.microsoft.com/help/4073119>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\FeatureSettingsOverride` (dword) | 3 | no existe |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\FeatureSettingsOverrideMask` (dword) | 3 | no existe |

#### Excluir las carpetas de juegos del análisis de Defender

*`defender-game-exclusions` · riesgo medio · perfil Extremo y superiores*

- **Qué hace:** Defender sigue activo, pero deja de analizar las carpetas de Steam, Epic Games, EA, Ubisoft, Battle.net y Xbox (XboxGames). Puede reducir los tirones al cargar y al compilar shaders. Solo cubre las carpetas de instalación por defecto en el disco C. En Battle.net solo excluye la carpeta del lanzador: sus juegos se instalan en carpetas propias, que siguen analizándose.
- **Qué ganas:** Menos tirones al cargar juegos y compilar sombreadores.
- **Qué pierdes:** Un malware escondido en esas carpetas no se detectaría al leerlo ni al ejecutarlo.
- **Fuente:** <https://learn.microsoft.com/defender-endpoint/microsoft-defender-antivirus-exclusions-configure>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Exclusión de Defender | `C:\Program Files (x86)\Steam` | excluida | sin excluir |
| Exclusión de Defender | `C:\Program Files\Epic Games` | excluida | sin excluir |
| Exclusión de Defender | `C:\Program Files\EA Games` | excluida | sin excluir |
| Exclusión de Defender | `C:\Program Files (x86)\Ubisoft` | excluida | sin excluir |
| Exclusión de Defender | `C:\Program Files (x86)\Battle.net` | excluida | sin excluir |
| Exclusión de Defender | `C:\XboxGames` | excluida | sin excluir |

#### Desactivar la protección en tiempo real de Microsoft Defender

*`defender-realtime-off` · riesgo alto · solo a mano · necesita apagar a mano la Protección contra alteraciones*

- **Qué hace:** Con directivas, apaga la protección en tiempo real de Defender, la supervisión de comportamiento, el análisis de descargas y adjuntos, la protección en la nube y el envío de muestras a Microsoft. Menos uso de CPU y disco, sobre todo al cargar juegos. Solo se aplica si apagaste a mano la Protección contra alteraciones; si sigue encendida, se omite. Necesita reiniciar.
- **Qué ganas:** Menos uso de procesador y disco al abrir archivos.
- **Qué pierdes:** No hay antivirus en tiempo real: una descarga maliciosa se ejecuta sin freno. Ten otro antivirus o no uses este PC para banca ni descargas. Se omite si la Protección contra alteraciones sigue encendida, y Windows puede reactivar Defender tras una actualización grande.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-defender>, <https://learn.microsoft.com/defender-endpoint/tamper-protection-overview>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection\DisableRealtimeMonitoring` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection\DisableBehaviorMonitoring` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection\DisableOnAccessProtection` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection\DisableScanOnRealtimeEnable` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection\DisableIOAVProtection` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Spynet\SpynetReporting` (dword) | 0 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Spynet\SubmitSamplesConsent` (dword) | 2 | no existe |

#### Desactivar Microsoft Defender por completo

*`defender-remove` · riesgo alto · solo a mano · necesita apagar a mano la Protección contra alteraciones*

- **Qué hace:** Apaga Defender del todo: sus servicios y controladores (WinDefend, MDCoreSvc, WdNisSvc, WdNisDrv, WdFilter, WdBoot y Sense) y sus análisis programados. Antes tienes que apagar a mano la Protección contra alteraciones en Seguridad de Windows; mientras siga encendida, se omite. No borra nada y se deshace desde aquí. Necesita reiniciar.
- **Qué ganas:** Libera la memoria y el procesador que usa el antivirus.
- **Qué pierdes:** Te quedas sin antivirus: un archivo malicioso se ejecuta sin freno. Úsalo solo si tienes otro antivirus o si no usas este PC para banca, compras ni descargas. Algunos anticheats y Windows pueden avisarte, y una actualización grande puede volver a encenderlo.
- **Fuente:** <https://learn.microsoft.com/defender-endpoint/tamper-protection-overview>, <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-defender>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Tarea programada | `\Microsoft\Windows\Windows Defender\Windows Defender Cache Maintenance` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Windows Defender\Windows Defender Cleanup` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan` (opcional: se salta si no existe) | disabled | enabled |
| Tarea programada | `\Microsoft\Windows\Windows Defender\Windows Defender Verification` (opcional: se salta si no existe) | disabled | enabled |
| Servicio | `MDCoreSvc` (con TrustedInstaller) | disabled | auto |
| Servicio | `WdNisSvc` (con TrustedInstaller) | disabled | manual |
| Servicio | `WdNisDrv` (con TrustedInstaller) | disabled | manual |
| Servicio | `Sense` (con TrustedInstaller) | disabled | manual |
| Servicio | `WinDefend` (con TrustedInstaller) | disabled | auto |
| Servicio | `WdFilter` (con TrustedInstaller) | disabled | boot |
| Servicio | `WdBoot` (con TrustedInstaller) | disabled | boot |

#### Quitar los análisis programados de Defender

*`defender-scheduled-scans-off` · riesgo alto · solo a mano*

- **Qué hace:** Aplica las directivas que cancelan el análisis programado y los de recuperación. La protección en tiempo real sigue activa.
- **Qué ganas:** Defender no analiza el disco mientras juegas.
- **Qué pierdes:** Un archivo malicioso antiguo puede pasar meses sin detectarse. Haz un análisis a mano de vez en cuando.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-defender>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Scan\ScheduleDay` (dword) | 8 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Scan\DisableCatchupQuickScan` (dword) | 1 | no existe |
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Scan\DisableCatchupFullScan` (dword) | 1 | no existe |

#### Permitir siempre los dispositivos DMA externos

*`dma-protection-off` · riesgo alto · solo a mano*

- **Qué hace:** Cambia la directiva de protección DMA para aceptar cualquier dispositivo Thunderbolt o PCIe externo, aunque no sea seguro. Necesita reiniciar.
- **Qué ganas:** Hace funcionar capturadoras o cajas de gráfica externas que Windows bloquea. No mejora los FPS.
- **Qué pierdes:** Alguien con acceso al PC puede leer su memoria conectando un aparato preparado, incluso con la sesión bloqueada.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-dmaguard>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Kernel DMA Protection\DeviceEnumerationPolicy` (dword) | 2 | no existe |

#### Desactivar PowerShell 2.0

*`feature-powershell2-off` · riesgo bajo · solo a mano*

- **Qué hace:** Apaga la versión antigua de PowerShell, que Microsoft dejó de usar. La versión actual sigue funcionando igual. En Windows que ya no la traen, no aparece.
- **Qué ganas:** Más seguridad: un programa malicioso no puede usar la versión antigua para saltarse las protecciones de la actual. No da más FPS.
- **Qué pierdes:** Algún script o programa muy antiguo que exija PowerShell 2.0 dejará de funcionar. Puede pedir reiniciar.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/manufacture/desktop/enable-or-disable-windows-features-using-dism>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Característica opcional | `MicrosoftWindowsPowerShellV2Root` (DISM, sin /Remove) | desactivada | activada |

#### Desactivar la Asistencia remota

*`remote-assistance-off` · riesgo bajo · solo a mano · no se ofrece en un PC del trabajo o de estudios*

- **Qué hace:** Impide pedir ayuda a otra persona para que controle este PC con la Asistencia remota de Windows.
- **Qué ganas:** Una entrada menos a tu PC. No da FPS.
- **Qué pierdes:** Quien te ayude tendrá que usar otro programa, como Asistencia rápida.
- **Fuente:** <https://learn.microsoft.com/azure/governance/policy/samples/guest-configuration-baseline-windows-server-2025>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services\fAllowToGetHelp` (dword) | 0 | no existe |

#### Ocultar los avisos de Seguridad de Windows

*`security-notifications-off` · riesgo alto · solo a mano*

- **Qué hace:** Aplica la directiva que oculta todos los avisos de Seguridad de Windows, también los importantes.
- **Qué ganas:** Nada interrumpe la partida. No mejora el rendimiento.
- **Qué pierdes:** No te enterarás de que hay un virus o de que el antivirus está apagado.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsdefendersecuritycenter>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows Defender Security Center\Notifications\DisableNotifications` (dword) | 1 | no existe |

#### Ocultar Seguridad de Windows en Configuración

*`settings-hide-security` · riesgo alto · perfil Hardcore · desmarcada por defecto*

- **Qué hace:** Oculta la página Seguridad de Windows de la app Configuración (directiva SettingsPageVisibility). Lo que hay en ella no cambia; solo deja de verse. Recuperación sigue visible. Viene desmarcado.
- **Qué ganas:** Configuración muestra una página menos. No mejora el rendimiento.
- **Qué pierdes:** No ves en Configuración que el PC está desprotegido. No mejora el rendimiento.
- **Fuente:** <https://learn.microsoft.com/windows/client-management/mdm/policy-csp-settings>, <https://learn.microsoft.com/windows/apps/develop/launch/launch-settings-app>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\SettingsPageVisibility` (string) | hide:windowsdefender | no existe |

#### Desactivar SmartScreen

*`smartscreen-off` · riesgo alto · perfil Torneo y superiores*

- **Qué hace:** Desactiva SmartScreen al abrir archivos descargados desde el Explorador y en las webs que cargan las apps de la Tienda. No toca Edge, que mantiene sus propios avisos.
- **Qué ganas:** No pregunta al abrir programas descargados.
- **Qué pierdes:** Ya no avisa al abrir un programa descargado desconocido, ni de webs de phishing dentro de las apps de la Tienda. Edge sigue avisando de webs de phishing y descargas peligrosas.
- **Fuente:** <https://learn.microsoft.com/windows/security/operating-system-security/virus-and-threat-protection/microsoft-defender-smartscreen/available-settings>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\System\EnableSmartScreen` (dword) | 0 | no existe |
| Registro | `HKCU\Software\Microsoft\Windows\CurrentVersion\AppHost\EnableWebContentEvaluation` (dword) | 0 | no existe |

#### UAC sin avisos

*`uac-no-prompt` · riesgo alto · perfil Torneo y superiores*

- **Qué hace:** En cuentas de administrador, los programas que piden permisos de administrador los obtienen sin mostrar el aviso de UAC. UAC sigue activo, así que la Tienda y Game Pass funcionan.
- **Qué ganas:** Menos interrupciones al abrir programas de administrador.
- **Qué pierdes:** Cualquier programa que pida permisos de administrador los obtiene sin aviso, también un malware.
- **Fuente:** <https://learn.microsoft.com/windows/security/application-security/application-control/user-account-control/settings-and-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\ConsentPromptBehaviorAdmin` (dword) | 0 | 5 |
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\PromptOnSecureDesktop` (dword) | 0 | 1 |

#### Desactivar UAC por completo

*`uac-off` · riesgo alto · solo a mano*

- **Qué hace:** Desactiva el Control de cuentas de usuario (EnableLUA = 0): en una cuenta de administrador, todos los programas se ejecutan como administrador sin preguntar. Necesita reiniciar.
- **Qué ganas:** Ningún aviso de permisos. No mejora los FPS.
- **Qué pierdes:** Las apps de la Tienda (app Xbox, Game Pass, Calculadora, Fotos…) pueden negarse a abrir. Cualquier programa, también un malware, tiene control total del PC. No mejora el rendimiento en juegos.
- **Fuente:** <https://learn.microsoft.com/windows/security/application-security/application-control/user-account-control/settings-and-configuration>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\EnableLUA` (dword) | 0 | 1 |

#### Desactivar el aislamiento del núcleo (VBS) y la integridad de memoria (HVCI)

*`vbs-hvci-off` · riesgo alto · perfil Extremo y superiores · desmarcada por defecto*

- **Qué hace:** Apaga la seguridad basada en virtualización que protege el núcleo de Windows, y con ella la integridad de memoria. Microsoft reconoce que puede restar rendimiento en juegos. Necesita reiniciar.
- **Qué ganas:** Puede dar más FPS, sobre todo en procesadores sin aceleración para esta protección.
- **Qué pierdes:** Pierdes la protección frente a drivers maliciosos o vulnerables, y Seguridad de Windows mostrará un aviso. Algunos anticheats (como Vanguard o FACEIT) pueden exigir VBS/HVCI y no dejarte jugar sin ellos: si juegas a esos, desmárcalo.
- **Fuente:** <https://learn.microsoft.com/windows/security/hardware-security/enable-virtualization-based-protection-of-code-integrity>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\EnableVirtualizationBasedSecurity` (dword) | 0 | no existe |
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity\Enabled` (dword) | 0 | no existe |

#### Impedir que la placa instale programas

*`wpbt-off` · riesgo medio · solo a mano*

- **Qué hace:** Algunas placas meten su programa (Armoury Crate, por ejemplo) cada vez que arranca Windows, aunque lo borres. Esto hace que Windows no lo ejecute.
- **Qué ganas:** Un programa de fondo menos y Windows limpio tras reinstalar.
- **Qué pierdes:** Pierdes las funciones que dependan de él, como el antirrobo de algunos portátiles. No quita lo que ya esté instalado.
- **Fuente:** <https://learn.microsoft.com/windows-hardware/drivers/bringup/acpi-system-description-tables>

| Tipo | Qué modifica | OpTicX pone | De fábrica |
|---|---|---|---|
| Registro | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\DisableWpbtExecution` (dword) | 1 | no existe |

## 5. Energía

- **Recomendado de Windows:** pone cada ajuste en el valor de fábrica del plan Equilibrado.
- **OpTicXit Power plan:** escribe la tabla de abajo en su propio plan. Es igual en todos los PC, portátiles incluidos.
- **OpTicX Equilibrio:** plan propio, copia de Equilibrado, para portátil y escritorio. Turbo cuando hace falta y descanso cuando no. Es el único que también cambia los valores de batería.
- **OpTicX Ultra Max Performance:** plan propio, copia de Máximo rendimiento. Suma a OpTicXit Power plan el resto de directivas del procesador al límite. Si el procesador se calienta, o en un portátil sin medición, le deja entrar en reposo para que no pierda turbo.
- **Uno a uno:** todos los ajustes de Windows, también los ocultos, con valor enchufado y con batería, restablecer y mostrar u ocultar.
- **Límites:** salvo OpTicX Equilibrio, los planes solo cambian los valores con el PC enchufado, y se salta lo que el equipo no acepta. «Restaurar todo» lo deshace.

### Valores que escribe OpTicXit Power plan

| Ajuste (nombre de Windows en inglés) | Valor | Qué es | Riesgo |
|---|---|---|---|
| AHCI Link Power Management - HIPM/DIPM<br>`0b2d69d7-a2a1-449c-9680-f91c70521c60` | 0 (Active) | Ahorro en la conexión de los discos SATA. «Activo» la deja siempre despierta y evita pequeños tirones al leer. | bajo |
| Allow Throttle States<br>`3b04d4fd-1cc7-4f23-ab1c-d1337819c4bb` | 1 (On) | Permite al procesador bajar su ritmo de forma forzada, por ejemplo al calentarse. En automático es la protección de Windows. | bajo |
| Energy Saver Policy<br>`5c5bb349-ad29-4ee2-9d0b-2b25270f7a81` | 0 (User) | Cómo de fuerte recorta el ahorro de energía cuando se activa. En modo agresivo también frena el procesador. | bajo |
| GPU preference policy<br>`dd848b2a-8a5d-4451-9ae2-39cd41658f6c` | 0 (None) | Si Windows obliga a los programas a usar la gráfica de bajo consumo. «Ninguna» deja que cada juego use la gráfica que le toca. | bajo |
| Heterogeneous short running thread scheduling policy<br>`bae08b81-2d5e-4688-ad6a-13243356654b` | 5 (Automatic) | En procesadores híbridos, qué núcleos usan los procesos cortos. | bajo |
| Heterogeneous thread scheduling policy<br>`93b8b6dc-0698-4d1c-9ee4-0644e900c85d` | 2 (Prefer performant processors) | En procesadores híbridos, qué núcleos usan los procesos largos. «Automático» deja decidir a Windows y al procesador. | bajo |
| Intel(R) Graphics Power Plan<br>`3619c3f2-afb2-4afc-b0e9-e7fef372de36` | 2 (Maximum Performance) | Plan de energía de la gráfica integrada de Intel. | bajo |
| JavaScript Timer Frequency<br>`4c793e7d-a264-42e1-87d3-7a0d2f523ccd` | 1 (Maximum Performance) | Precisión de los temporizadores de las páginas web en programas que usan el motor antiguo de Internet Explorer. | bajo |
| Link State Power Management<br>`ee12f906-d277-404b-b6da-e5fa1a576df5` | 0 (Off) | Evita que los enlaces PCIe (tarjeta gráfica, SSD) entren en ahorro y luego tarden en despertar. Pierdes algo de ahorro, más consumo. | bajo |
| Maximum Power Level<br>`51dea550-bb38-4bc4-991b-eacf37be5ec8` | 100 | Límite de potencia del disco, en porcentaje. Menos de 100 lo frena para ahorrar. | bajo |
| Maximum processor frequency for Processor Power Efficiency Class 1<br>`75b0ae3f-bce0-45a7-8c89-c9611c25e101` | 0 | Lo mismo que «Frecuencia máxima del procesador», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | bajo |
| Maximum processor frequency for Processor Power Efficiency Class 2<br>`75b0ae3f-bce0-45a7-8c89-c9611c25e102` | 0 | Lo mismo que «Frecuencia máxima del procesador», pero para los núcleos de bajo consumo (clase 2) de algunos procesadores híbridos. En procesadores sin esos núcleos no hace nada. | bajo |
| Maximum processor frequency<br>`75b0ae3f-bce0-45a7-8c89-c9611c25e100` | 0 | Límite de frecuencia del procesador en MHz. 0 = sin límite. | bajo |
| Maximum processor state for Processor Power Efficiency Class 1<br>`bc5038f7-23e0-4960-96da-33abaf5935ed` | 100 | Lo mismo que «Estado máximo del procesador», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | bajo |
| Maximum processor state for Processor Power Efficiency Class 2<br>`bc5038f7-23e0-4960-96da-33abaf5935ee` | 100 | Lo mismo que «Estado máximo del procesador», pero para los núcleos de bajo consumo (clase 2) de algunos procesadores híbridos. En procesadores sin esos núcleos no hace nada. | bajo |
| Maximum processor state<br>`bc5038f7-23e0-4960-96da-33abaf5935ec` | 100 | Velocidad máxima que puede usar el procesador. Menos de 100 % lo limita. | bajo |
| Minimum processor state for Processor Power Efficiency Class 1<br>`893dee8e-2bef-41e0-89c6-b55d0929964d` | 100 | Lo mismo que «Estado mínimo del procesador», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | bajo |
| Minimum processor state for Processor Power Efficiency Class 2<br>`893dee8e-2bef-41e0-89c6-b55d0929964e` | 100 | Lo mismo que «Estado mínimo del procesador», pero para los núcleos de bajo consumo (clase 2) de algunos procesadores híbridos. En procesadores sin esos núcleos no hace nada. | bajo |
| Minimum processor state<br>`893dee8e-2bef-41e0-89c6-b55d0929964c` | 100 | Velocidad mínima del procesador. Al 100 % no baja de velocidad en reposo y responde al instante. | bajo |
| Power Saving Mode<br>`12bbebe6-58d6-4636-95bb-3217ef867c1a` | 0 (Maximum Performance) | Ahorro de energía del adaptador Wi-Fi. Con ahorro, el ping puede subir y dar picos. | bajo |
| Processor duty cycling<br>`4e4450b3-6179-4e91-b8f1-5bb9938f81a1` | 0 (Disabled) | Apaga y enciende el procesador a intervalos para ahorrar. Desactivado evita tirones. | bajo |
| Processor energy performance preference policy for Processor Power Efficiency Class 1<br>`36687f9e-e3a5-4dbf-b1dc-15eb381c6864` | 0 | Lo mismo que «Preferencia de rendimiento energético», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | bajo |
| Processor energy performance preference policy for Processor Power Efficiency Class 2<br>`36687f9e-e3a5-4dbf-b1dc-15eb381c6865` | 0 | Lo mismo que «Preferencia de rendimiento energético», pero para los núcleos de bajo consumo (clase 2) de algunos procesadores híbridos. En procesadores sin esos núcleos no hace nada. | bajo |
| Processor energy performance preference policy<br>`36687f9e-e3a5-4dbf-b1dc-15eb381c6863` | 0 | Le dice al procesador que priorice el rendimiento sobre el ahorro de energía (0 = todo rendimiento). Pierdes eficiencia, más consumo. | bajo |
| Processor idle demote threshold<br>`4b92d758-5a24-4851-a470-815d78aee119` | 50 | Uso por debajo del cual el procesador pasa a un reposo más ligero. | bajo |
| Processor idle disable<br>`5d76a2ca-e8c0-402f-a133-2158492d58ad` | 1 (Disable idle) | Impide que el procesador entre en estados de reposo, para la máxima respuesta posible. Pierdes mucho, con mucha más temperatura y consumo siempre. «OpTicXit Power plan» lo activa solo con el PC enchufado. Si tu PC se calienta, puede bajar el turbo: devuélvelo a «Reposo activado». | alto |
| Processor idle promote threshold<br>`7b224883-b3cc-4d79-819f-8374152cbe7c` | 60 | Uso por debajo del cual el procesador pasa a un reposo más profundo. | bajo |
| Processor performance boost mode<br>`be337238-0d82-4146-a960-4f3749d470c7` | 2 (Aggressive) | Hace que el procesador suba a su frecuencia máxima más rápido y más a menudo. Pierdes margen térmico, más temperatura. | medio |
| Processor performance boost policy<br>`45bcc044-d885-43e2-8605-ee0ec6e96b59` | 100 | Cuánto usa el procesador el turbo. 100 % es el máximo. | bajo |
| Processor performance core parking decrease policy<br>`71021b41-c749-4d21-be74-a00f335d582b` | 1 (Single core) | Cuántos núcleos estaciona Windows de golpe. | bajo |
| Processor performance core parking max cores for Processor Power Efficiency Class 1<br>`ea062031-0e34-4ff1-9b6d-eb1059334029` | 100 | Lo mismo que «Núcleos máximos sin estacionar», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | bajo |
| Processor performance core parking max cores<br>`ea062031-0e34-4ff1-9b6d-eb1059334028` | 100 | Máximo de núcleos que pueden estar despiertos. Menos de 100 % deja núcleos sin usar. | bajo |
| Processor performance core parking min cores for Processor Power Efficiency Class 1<br>`0cc5b647-c1df-4637-891a-dec35c318584` | 100 | Lo mismo que «Núcleos mínimos sin estacionar», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | bajo |
| Processor performance core parking min cores<br>`0cc5b647-c1df-4637-891a-dec35c318583` | 100 | Mantiene todos los núcleos del procesador activos para que el juego no espere a que despierten. Pierdes algo de ahorro, más consumo en reposo. | bajo |
| Processor performance core parking overutilization threshold<br>`943c8cb6-6f93-4227-ad87-e9a3feec08d1` | 95 | Uso a partir del cual un núcleo se considera sobrecargado. | bajo |
| Processor performance decrease policy<br>`40fbefc7-2e9d-4d25-a185-0cfd8574bac6` | 0 (Ideal) | Cómo baja la velocidad cuando hay menos trabajo. «Ideal» pasa a la velocidad justa; «Single» baja poco a poco. | bajo |
| Processor performance decrease threshold<br>`12a0ab44-fe28-4fa9-b3bd-4b64f44960a6` | 10 | Uso del procesador por debajo del cual Windows baja la velocidad. | bajo |
| Processor performance increase policy for Processor Power Efficiency Class 1<br>`465e1f50-b610-473a-ab58-00d1077dc419` | 3 (IdealAggressive) | Lo mismo que «Directiva de aumento de rendimiento», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | bajo |
| Processor performance increase policy<br>`465e1f50-b610-473a-ab58-00d1077dc418` | 2 (Rocket) | Cómo sube la velocidad cuando hay trabajo. «Rocket» sube directamente al máximo. | bajo |
| Processor performance increase threshold<br>`06cadf0e-64ed-448a-8927-ce7bf90eb35d` | 0 | Uso del procesador a partir del cual Windows sube la velocidad. | bajo |
| Processor performance increase time<br>`984cf492-3bed-4488-a8f9-4286c97bf5aa` | 1 | Intervalos que espera Windows antes de subir la velocidad. 1 = lo antes posible. | bajo |
| System cooling policy<br>`94d3a615-a899-4ac5-ae2b-e4d8f634367f` | 1 (Active) | «Activa» sube los ventiladores antes de bajar la velocidad del procesador; «Pasiva» lo frena primero. Activa da más rendimiento y protege igual. | bajo |
| Turn off hard disk after<br>`6738e2c4-e8a5-4a42-b16a-e040e769756e` | 0 | Tiempo sin uso tras el cual se para el disco. Al volver a usarlo hay una espera. 0 = nunca. | bajo |
| USB 3 Link Power Mangement<br>`d4e98f31-5ffe-4ce1-be31-1b38b384c009` | 0 (Off) | Mantiene los enlaces USB 3 siempre activos, lo que ayuda con ratones de 8000 Hz. Pierdes algo de ahorro, más consumo. | bajo |
| USB selective suspend setting<br>`48e6b7a6-50f5-4782-a5d4-53bb8f07e226` | 0 (Disabled) | Evita que Windows duerma los puertos USB, así el ratón y el teclado no tardan en responder. Pierdes algo de ahorro, más consumo. | bajo |
| Unparked time trigger<br>`d6ba4903-386f-4c2c-8adb-5c21b3328d25` | 0 | Tiempo que espera Windows antes de pasar interrupciones a un núcleo recién despertado. | bajo |
| Video playback quality bias<br>`10778347-1370-4ee0-8bbd-33bdacaade49` | 1 (Video playback performance bias) | Al reproducir vídeo, prioriza la calidad o el ahorro. | bajo |
| When playing video<br>`34c7b99f-9a6d-4b3c-8dc7-b6693b78cef4` | 0 (Optimize video quality) | Calidad de vídeo frente a batería: 0 optimiza la calidad, 1 equilibra, 2 ahorra energía. | bajo |

### Ajustes con nota que el plan no cambia

| Ajuste | Qué es | Consejo | Riesgo |
|---|---|---|---|
| A floor performance for Processor Power Efficiency Class 0 when there are Processor Power Efficiency Class 1 processors unparked | Velocidad mínima de los núcleos de rendimiento mientras hay núcleos de eficiencia despiertos. | Déjalo como está (valor de Windows) | bajo |
| AHCI Link Power Management - Adaptive | Tiempo que espera un disco SATA antes de ahorrar energía en su conexión. | Déjalo como está (valor de Windows) | bajo |
| Adaptive display | Apaga la pantalla según si estás delante (con sensor de presencia). | A tu gusto: no cambia el rendimiento | bajo |
| Advanced Color quality bias | Con HDR o color avanzado, elige entre mejor imagen o menos consumo. | A tu gusto: no cambia el rendimiento | bajo |
| Allow Away Mode Policy | Modo ausente: el PC parece apagado pero sigue grabando o compartiendo contenido. | A tu gusto: no cambia el rendimiento | bajo |
| Allow Standby States | Permite que el PC se suspenda. | A tu gusto: no cambia el rendimiento | bajo |
| Allow display required policy | Deja que programas como los reproductores de vídeo impidan que se apague la pantalla. | A tu gusto: no cambia el rendimiento | bajo |
| Allow hybrid sleep | Al suspender, guarda también la sesión en disco por si se va la luz. | A tu gusto: no cambia el rendimiento | bajo |
| Allow sleep with remote opens | Permite suspender aunque haya archivos abiertos desde otro equipo de la red. | A tu gusto: no cambia el rendimiento | bajo |
| Allow system required policy | Deja que los programas impidan la suspensión mientras trabajan (descargas, copias). | A tu gusto: no cambia el rendimiento | bajo |
| Allow wake timers | Deja que tareas programadas despierten el PC. | A tu gusto: no cambia el rendimiento | bajo |
| Charge level | Nivel de batería al que se activa solo el ahorro de energía. | A tu gusto: no cambia el rendimiento | bajo |
| Complex unpark policy | En qué orden despierta Windows los grupos de núcleos. | Déjalo como está (valor de Windows) | bajo |
| Console lock display off timeout | Con el PC bloqueado, tiempo tras el cual se apaga la pantalla. | A tu gusto: no cambia el rendimiento | bajo |
| Critical battery action | Qué hace el portátil al llegar a batería crítica: suspender, hibernar o apagar. Hibernar evita perder el trabajo. | A tu gusto: no cambia el rendimiento | bajo |
| Critical battery level | Porcentaje de batería a partir del cual Windows la considera crítica y hace la acción de batería crítica. | A tu gusto: no cambia el rendimiento | bajo |
| Critical battery notification | Avisa cuando la batería llega al nivel crítico. | A tu gusto: no cambia el rendimiento | bajo |
| Deep Sleep Enabled/Disabled | Permite el reposo profundo de la plataforma cuando no se usa. | Déjalo como está (valor de Windows) | bajo |
| Dim display after | Tiempo sin usar el PC tras el cual la pantalla baja el brillo. 0 = nunca. | A tu gusto: no cambia el rendimiento | bajo |
| Dimmed display brightness | Brillo que usa la pantalla cuando se atenúa. | A tu gusto: no cambia el rendimiento | bajo |
| Display brightness | Brillo de la pantalla del portátil. | A tu gusto: no cambia el rendimiento | bajo |
| Display brightness weight | Cuánto baja el brillo cuando el ahorro de energía está activado. | A tu gusto: no cambia el rendimiento | bajo |
| Efficiency containment zone important utility percentage | Ajuste interno de procesadores híbridos. | Déjalo como está (valor de Windows) | bajo |
| Enable adaptive brightness | Ajusta el brillo solo, según la luz de la habitación (si hay sensor). | A tu gusto: no cambia el rendimiento | bajo |
| Enable forced button/lid shutdown | Hace que el botón o la tapa actúen aunque haya programas que lo impidan. | A tu gusto: no cambia el rendimiento | bajo |
| Execution Required power request timeout | Cuánto tiempo puede un programa impedir la suspensión pidiendo que el PC siga trabajando. | Déjalo como está (valor de Windows) | bajo |
| Hard disk burst ignore time | Ignora ráfagas cortas de actividad del disco al decidir si está en reposo. | Déjalo como está (valor de Windows) | bajo |
| Hetero containment policy. | En procesadores híbridos, intenta mantener el trabajo ligero en los núcleos de eficiencia. | Déjalo como está (valor de Windows) | bajo |
| Heterogeneous policy in effect | Qué conjunto de reglas híbridas usa Windows. | Déjalo como está (valor de Windows) | bajo |
| Hibernate after | Tiempo en suspensión tras el cual el PC hiberna. 0 = nunca. | A tu gusto: no cambia el rendimiento | bajo |
| Hub Selective Suspend Timeout | Tiempo que espera un concentrador USB sin uso antes de suspenderse. 0 = nunca. Pierdes algo de ahorro, más consumo. | 0 (nunca) | bajo |
| Human Presence Sensor Adaptive Away Dim Timeout | Con sensor de presencia, tiempo tras el cual baja el brillo cuando te vas. | A tu gusto: no cambia el rendimiento | bajo |
| Human Presence Sensor Adaptive Away Display Timeout | Con sensor de presencia, tiempo tras el cual se apaga la pantalla cuando te vas. | A tu gusto: no cambia el rendimiento | bajo |
| Human Presence Sensor Adaptive Inattentive Dim Timeout | Con sensor de presencia, baja el brillo si no miras la pantalla. | A tu gusto: no cambia el rendimiento | bajo |
| Human Presence Sensor Adaptive Inattentive Display Timeout | Con sensor de presencia, apaga la pantalla si no la miras. | A tu gusto: no cambia el rendimiento | bajo |
| Hybrid containment zone important utility percentage | Ajuste interno de procesadores híbridos. | Déjalo como está (valor de Windows) | bajo |
| IO coalescing timeout | Agrupa lecturas y escrituras para despertar menos el hardware. | Déjalo como está (valor de Windows) | bajo |
| Initial performance for Processor Power Efficiency Class 1 when unparked | Velocidad inicial de un núcleo de eficiencia al despertarse. | Déjalo como está (valor de Windows) | bajo |
| Interrupt Steering Mode | Qué núcleos atienden las interrupciones del hardware (ratón, red, disco). Cambiarlo mal puede dar tirones. | Déjalo como está (valor de Windows) | medio |
| Latency sensitivity hint min unparked cores/packages | Núcleos que Windows despierta cuando un programa pide respuesta rápida. | Déjalo como está (valor de Windows) | bajo |
| Latency sensitivity hint min unparked cores/packages for Processor Power Efficiency Class 1 | Lo mismo que «Núcleos despiertos con sugerencia de latencia», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Latency sensitivity hint processor energy performance preference | Preferencia de rendimiento cuando un programa pide respuesta rápida. | Déjalo como está (valor de Windows) | bajo |
| Latency sensitivity hint processor energy performance preference for Processor Power Efficiency Class 1 | Lo mismo que «Preferencia con sugerencia de latencia», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Latency sensitivity hint processor energy performance preference for Processor Power Efficiency Class 2 | Lo mismo que «Preferencia con sugerencia de latencia», pero para los núcleos de bajo consumo (clase 2) de algunos procesadores híbridos. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Latency sensitivity hint processor performance | Velocidad que usa el procesador cuando un programa pide respuesta rápida. | Déjalo como está (valor de Windows) | bajo |
| Latency sensitivity hint processor performance for Processor Power Efficiency Class 1 | Lo mismo que «Rendimiento con sugerencia de latencia», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Latency sensitivity hint processor performance for Processor Power Efficiency Class 2 | Lo mismo que «Rendimiento con sugerencia de latencia», pero para los núcleos de bajo consumo (clase 2) de algunos procesadores híbridos. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Legacy RTC mitigations | Compatibilidad con el reloj antiguo del sistema para despertar el PC. | A tu gusto: no cambia el rendimiento | bajo |
| Lid close action | Qué pasa al cerrar la tapa del portátil. | A tu gusto: no cambia el rendimiento | bajo |
| Lid open action | Qué pasa al abrir la tapa del portátil. | A tu gusto: no cambia el rendimiento | bajo |
| Long running threads' processor architecture lower limit | Qué tipo de núcleo pueden usar como mínimo los procesos largos. | Déjalo como está (valor de Windows) | bajo |
| Long running threads' processor architecture upper limit | Qué tipo de núcleo pueden usar como máximo los procesos largos. | Déjalo como está (valor de Windows) | bajo |
| Low battery action | Qué hace el portátil al llegar a batería baja. | A tu gusto: no cambia el rendimiento | bajo |
| Low battery level | Porcentaje de batería a partir del cual Windows la considera baja. | A tu gusto: no cambia el rendimiento | bajo |
| Low battery notification | Avisa cuando la batería llega al nivel bajo. | A tu gusto: no cambia el rendimiento | bajo |
| Module unpark policy | En qué orden despierta Windows los módulos del procesador. | Déjalo como está (valor de Windows) | bajo |
| NVMe NOPPME | Modo de ahorro propio del SSD NVMe que Windows no controla. | Déjalo como está (valor de Windows) | bajo |
| Non-sensor Input Presence Timeout | Sin sensor de presencia, tiempo sin tocar teclado o ratón tras el cual Windows cree que te has ido. | A tu gusto: no cambia el rendimiento | bajo |
| Power button action | Qué pasa al pulsar el botón de encendido. | A tu gusto: no cambia el rendimiento | bajo |
| Primary NVMe Idle Timeout | Tiempo que espera un SSD NVMe antes de pasar a su primer nivel de ahorro. Cambiarlo puede causar cuelgues en algunos SSD. | Déjalo como está (valor de Windows) | medio |
| Primary NVMe Power State Transition Latency Tolerance | Retraso máximo aceptado al despertar un SSD NVMe del primer nivel de ahorro. | Déjalo como está (valor de Windows) | bajo |
| Processor Idle Resiliency Timer Resolution | Resolución de los temporizadores mientras el procesador está en reposo. | Déjalo como está (valor de Windows) | bajo |
| Processor Restriction Count | Limita cuántos procesadores lógicos usa Windows. 0 = todos. | Déjalo como está (valor de Windows) | bajo |
| Processor autonomous activity window | Ventana de tiempo que usa el procesador en modo autónomo para decidir su velocidad. | Déjalo como está (valor de Windows) | bajo |
| Processor efficiency containment concurrency threshold | Ajuste interno de procesadores híbridos. | Déjalo como está (valor de Windows) | bajo |
| Processor hybrid containment concurrency threshold | Ajuste interno de procesadores híbridos. | Déjalo como está (valor de Windows) | bajo |
| Processor idle state maximum | Reposo más profundo permitido. 0 = sin límite. | Déjalo como está (valor de Windows) | bajo |
| Processor idle threshold scaling | Ajusta los umbrales de reposo según la velocidad actual. | Déjalo como está (valor de Windows) | bajo |
| Processor idle time check | Cada cuánto revisa Windows el reposo del procesador. | Déjalo como está (valor de Windows) | bajo |
| Processor performance autonomous mode | Deja que el propio procesador decida su velocidad (más rápido que Windows en los modernos). | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking concurrency headroom threshold | Margen que deja Windows antes de despertar núcleos estacionados. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking concurrency threshold | Uso a partir del cual Windows despierta más núcleos estacionados. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking decrease time | Intervalos antes de estacionar núcleos. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking distribution threshold | Cómo reparte Windows el trabajo entre núcleos antes de estacionarlos. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking increase policy | Cuántos núcleos despierta Windows de golpe. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking increase time | Intervalos antes de despertar más núcleos. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking parked performance state | Velocidad que mantienen los núcleos estacionados. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking parked performance state for Processor Power Efficiency Class 1 | Lo mismo que «Estado de rendimiento de núcleos estacionados», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking soft park latency | Tiempo antes de usar un núcleo que está a punto de estacionarse. | Déjalo como está (valor de Windows) | bajo |
| Processor performance core parking utility distribution | Reparte el trabajo según la utilidad de cada núcleo antes de estacionar. | Déjalo como está (valor de Windows) | bajo |
| Processor performance decrease policy for Processor Power Efficiency Class 1 | Lo mismo que «Directiva de reducción de rendimiento», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor performance decrease threshold for Processor Power Efficiency Class 1 | Lo mismo que «Umbral de reducción de rendimiento», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor performance decrease time | Intervalos que espera Windows antes de bajar la velocidad. | Déjalo como está (valor de Windows) | bajo |
| Processor performance decrease time for Processor Power Efficiency Class 1 | Intervalos que esperan los núcleos de eficiencia antes de bajar la velocidad. | Déjalo como está (valor de Windows) | bajo |
| Processor performance decrease time for Processor Power Efficiency Class 1 | Lo mismo que «Tiempo de reducción de rendimiento», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor performance decrease time for a containment zone. | Ajuste interno de procesadores híbridos. | Déjalo como está (valor de Windows) | bajo |
| Processor performance history count | Cuántas revisiones pasadas mira Windows para decidir la velocidad. | Déjalo como está (valor de Windows) | bajo |
| Processor performance history count for Processor Power Efficiency Class 1 | Lo mismo que «Recuento de historial de rendimiento», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor performance increase threshold for Processor Power Efficiency Class 1 | Lo mismo que «Umbral de aumento de rendimiento», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor performance increase time for Processor Power Efficiency Class 1 | Intervalos que esperan los núcleos de eficiencia antes de subir la velocidad. | Déjalo como está (valor de Windows) | bajo |
| Processor performance increase time for Processor Power Efficiency Class 1 | Lo mismo que «Tiempo de aumento de rendimiento», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor performance increase time for a containment zone | Ajuste interno de procesadores híbridos. | Déjalo como está (valor de Windows) | bajo |
| Processor performance level decrease threshold for Processor Power Efficiency Class 1 processor count decrease | Cuándo estaciona Windows núcleos de eficiencia. | Déjalo como está (valor de Windows) | bajo |
| Processor performance level decrease threshold for Processor Power Efficiency Class 2 processor count decrease | Cuándo estaciona Windows núcleos de bajo consumo. | Déjalo como está (valor de Windows) | bajo |
| Processor performance level increase threshold for Processor Power Efficiency Class 1 processor count increase | Cuándo despierta Windows más núcleos de eficiencia. | Déjalo como está (valor de Windows) | bajo |
| Processor performance level increase threshold for Processor Power Efficiency Class 2 processor count increase | Cuándo despierta Windows más núcleos de bajo consumo. | Déjalo como está (valor de Windows) | bajo |
| Processor performance time check interval | Cada cuántos milisegundos revisa Windows si debe cambiar la velocidad. | Déjalo como está (valor de Windows) | bajo |
| Processor resource priority | Prioridad de reparto de recursos del procesador. | Déjalo como está (valor de Windows) | bajo |
| Processor resource priority for Processor Power Efficiency Class 1 | Lo mismo que «Prioridad de recursos del procesador», pero para los núcleos de eficiencia (clase 1) de los procesadores híbridos, como los E-cores de Intel. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Processor resource priority for Processor Power Efficiency Class 2 | Lo mismo que «Prioridad de recursos del procesador», pero para los núcleos de bajo consumo (clase 2) de algunos procesadores híbridos. En procesadores sin esos núcleos no hace nada. | Déjalo como está (valor de Windows) | bajo |
| Reserve battery level | Porcentaje de reserva: Windows avisa de nuevo para que guardes el trabajo antes del nivel crítico. | A tu gusto: no cambia el rendimiento | bajo |
| Secondary NVMe Idle Timeout | Tiempo que espera un SSD NVMe antes de pasar a su segundo nivel de ahorro. Cambiarlo puede causar cuelgues en algunos SSD. | Déjalo como está (valor de Windows) | medio |
| Secondary NVMe Power State Transition Latency Tolerance | Retraso máximo aceptado al despertar un SSD NVMe del segundo nivel de ahorro. | Déjalo como está (valor de Windows) | bajo |
| Setting IOC on all TDs | Ajuste interno del controlador USB sobre cuándo avisa de transferencias terminadas. | Déjalo como está (valor de Windows) | bajo |
| Short running threads' processor architecture lower limit | Qué tipo de núcleo pueden usar como mínimo los procesos cortos. | Déjalo como está (valor de Windows) | bajo |
| Short running threads' processor architecture upper limit | Qué tipo de núcleo pueden usar como máximo los procesos cortos. | Déjalo como está (valor de Windows) | bajo |
| Short vs. long running thread threshold | Duración que separa un proceso corto de uno largo. | Déjalo como está (valor de Windows) | bajo |
| Sleep after | Tiempo sin usar el PC tras el cual se suspende. 0 = nunca. | A tu gusto: no cambia el rendimiento | bajo |
| Sleep button action | Qué pasa al pulsar el botón de suspender. | A tu gusto: no cambia el rendimiento | bajo |
| Slide show | Si la presentación de fondos de escritorio sigue pasando imágenes o se pausa. | A tu gusto: no cambia el rendimiento | bajo |
| Smt threads unpark policy | En qué orden despierta Windows los hilos de cada núcleo. | Déjalo como está (valor de Windows) | bajo |
| Standby Budget Grace Period | Ajuste del presupuesto de batería en suspensión moderna. | A tu gusto: no cambia el rendimiento | bajo |
| Standby Budget Percent | Ajuste del presupuesto de batería en suspensión moderna. | A tu gusto: no cambia el rendimiento | bajo |
| Standby Budget Refresh Count | Ajuste del presupuesto de batería en suspensión moderna. | A tu gusto: no cambia el rendimiento | bajo |
| Standby Budget Refresh Interval | Ajuste del presupuesto de batería en suspensión moderna. | A tu gusto: no cambia el rendimiento | bajo |
| Standby Reserve Grace Period | Ajuste de la reserva de batería en suspensión moderna. | A tu gusto: no cambia el rendimiento | bajo |
| Standby Reserve Time | Batería que Windows reserva para que el portátil aguante en suspensión moderna. | A tu gusto: no cambia el rendimiento | bajo |
| Standby Reset Percentage | Ajuste del presupuesto de batería en suspensión moderna. | A tu gusto: no cambia el rendimiento | bajo |
| Start menu power button | Qué hace el botón de apagado del menú Inicio. | A tu gusto: no cambia el rendimiento | bajo |
| System unattended sleep timeout | Si el PC se despertó solo, tiempo tras el cual vuelve a suspenderse. | A tu gusto: no cambia el rendimiento | bajo |
| Target Load | Carga a partir de la cual Windows reparte las interrupciones a otro núcleo. | Déjalo como está (valor de Windows) | bajo |
| Turn off display after | Tiempo sin usar el PC tras el cual se apaga la pantalla. 0 = nunca. Apagarla alarga la vida del panel. | A tu gusto: no cambia el rendimiento | bajo |
| User Presence Prediction mode | Windows intenta adivinar cuándo vas a volver para preparar el equipo. | A tu gusto: no cambia el rendimiento | bajo |
| WPS minimum efficiency score for small cores | Ajuste interno de procesadores híbridos. | Déjalo como está (valor de Windows) | bajo |
| When sharing media | Si el PC puede suspenderse mientras comparte música o vídeo con otros equipos de la red. | A tu gusto: no cambia el rendimiento | bajo |

## 6. Servicios

La página lista todos los servicios del PC. Cada uno se puede poner en automático, automático con retraso, manual o desactivado, y volver al original. Avisa antes de apagar algo.

### Conjunto Básico

| Servicio que desactiva | Lo deja si… |
|---|---|
| `DiagTrack` | nunca |
| `dmwappushservice` | PC de trabajo |
| `wuqisvc` | nunca |
| `Fax` | nunca |
| `RetailDemo` | nunca |
| `MapsBroker` | nunca |
| `WMPNetworkSvc` | nunca |
| `AJRouter` | nunca |
| `WalletService` | nunca |
| `SEMgrSvc` | portátil |
| `RemoteRegistry` | PC de trabajo |

### Conjunto Avanzado (Básico y además)

| Servicio que desactiva | Lo deja si… |
|---|---|
| `WerSvc` | nunca |
| `PcaSvc` | nunca |
| `WSearch` | PC de trabajo |
| `TrkWks` | PC de trabajo |
| `lfsvc` | portátil |
| `Spooler` | hay impresora |
| `TermService` | Escritorio remoto activado o PC de trabajo |
| `SessionEnv` | Escritorio remoto activado o PC de trabajo |
| `UmRdpService` | Escritorio remoto activado o PC de trabajo |
| `LanmanServer` | PC de trabajo |
| `fdPHost` | PC de trabajo |
| `FDResPub` | PC de trabajo |
| `bthserv` | hay Bluetooth |
| `BTAGService` | hay Bluetooth |
| `BthAvctpSvc` | hay Bluetooth |
| `SensorService` | portátil |
| `SensrSvc` | portátil |
| `SensorDataService` | portátil |

### Con aviso de qué se pierde

| Servicio | Si lo apagas |
|---|---|
| `NgcSvc` | Sin él no puedes entrar con PIN ni con Windows Hello. |
| `NgcCtnrSvc` | Sin él no puedes entrar con PIN ni con Windows Hello. |
| `WbioSrvc` | Deja de funcionar la huella y el reconocimiento facial. |
| `hidserv` | Pueden dejar de responder las teclas de volumen y multimedia, y algunos touchpads. |
| `TabletInputService` | Puede dejar de funcionar escribir en el menú Inicio y en las apps. |
| `DeviceAssociationService` | No podrás emparejar mandos, auriculares ni otros dispositivos. |
| `bthserv` | Se apaga el Bluetooth: mandos, auriculares, teclados y ratones. |
| `BTAGService` | Los auriculares Bluetooth se quedan sin micrófono. |
| `BthAvctpSvc` | Dejan de funcionar los botones de los auriculares Bluetooth. |
| `WlanSvc` | Te quedas sin Wi-Fi. |
| `WwanSvc` | Te quedas sin datos móviles en equipos con SIM. |
| `dot3svc` | Puede fallar la red por cable en empresas y universidades. |
| `wuauserv` | Windows deja de actualizarse, también los arreglos de seguridad. |
| `UsoSvc` | Windows deja de buscar e instalar actualizaciones. |
| `BITS` | Fallan las descargas de Windows Update, la Store y algunos lanzadores. |
| `DoSvc` | Pueden fallar o ir lentas las descargas de la Store. |
| `InstallService` | No podrás instalar ni actualizar apps de la Store. |
| `ClipSVC` | Las apps y los juegos comprados en la Store pueden no abrirse. |
| `LicenseManager` | Las apps y los juegos comprados en la Store pueden no abrirse. |
| `wlidsvc` | No podrás usar tu cuenta de Microsoft en la Store ni en Xbox. |
| `TokenBroker` | Fallan los inicios de sesión de apps con cuenta de Microsoft. |
| `XblAuthManager` | No podrás entrar en Xbox ni en juegos que usan Xbox Live. |
| `XblGameSave` | Los juegos de Xbox dejan de guardar en la nube. |
| `XboxNetApiSvc` | Fallan el chat y el multijugador de algunos juegos de Xbox. |
| `XboxGipSvc` | Los mandos y accesorios de Xbox pueden no funcionar. |
| `GamingServices` | No se abren los juegos de Game Pass. |
| `GamingServicesNet` | No se abren los juegos de Game Pass. |
| `Spooler` | No podrás imprimir, ni a PDF. |
| `WSearch` | Buscar archivos será mucho más lento y Outlook puede no encontrar correos. |
| `SysMain` | Con disco duro o poca RAM, los programas tardan más en abrir. |
| `WerSvc` | No quedan informes de los cierres inesperados. |
| `W32Time` | El reloj se desajusta y pueden fallar webs e inicios de sesión. |
| `SENS` | Pueden fallar las notificaciones de red, suspensión e inicio de sesión. |
| `SensrSvc` | El brillo automático y el giro de pantalla dejan de funcionar. |
| `SensorService` | El brillo automático y el giro de pantalla dejan de funcionar. |
| `DisplayEnhancementService` | Puede dejar de funcionar el control de brillo. |
| `TermService` | No podrás conectarte a este PC por Escritorio remoto. |
| `LanmanServer` | Este PC deja de compartir carpetas e impresoras. |
| `iphlpsvc` | Puede fallar el multijugador de algunos juegos de Xbox. |
| `Wecsvc` | Solo importa en empresas que recogen eventos de varios PC. |
| `SDRSVC` | Fallan las copias de seguridad de Windows. |
| `BDESVC` | No podrás abrir unidades cifradas con BitLocker. |
| `EFS` | No podrás abrir archivos cifrados con Windows. |
| `PcaSvc` | Windows deja de ayudar con programas antiguos. |
| `stisvc` | Dejan de funcionar los escáneres y algunas cámaras. |
| `FrameServer` | La cámara web deja de funcionar en muchas apps. |
| `lfsvc` | Las apps dejan de saber tu ubicación y la zona horaria no se ajusta sola. |
| `vmcompute` | Dejan de funcionar WSL, Docker y el espacio aislado. |
| `vmms` | Dejan de funcionar las máquinas virtuales de Hyper-V. |
| `vgc` | Valorant y otros juegos de Riot no se abren sin Vanguard. |
| `EasyAntiCheat` | No se abren los juegos que usan Easy Anti-Cheat. |
| `EasyAntiCheat_EOS` | No se abren los juegos que usan Easy Anti-Cheat. |
| `BEService` | No se abren los juegos que usan BattlEye. |
| `FACEIT` | No podrás jugar en FACEIT. |
| `NVDisplay.ContainerLocalSystem` | El panel de control de NVIDIA deja de abrirse y se pierden sus ajustes. |
| `DiagTrack` | Windows deja de enviar datos de uso a Microsoft. |
| `dmwappushservice` | Deja de funcionar la gestión del equipo por parte de una empresa. |
| `wuqisvc` | Windows deja de reunir datos de uso y calidad. |
| `Fax` | No podrás enviar ni recibir faxes. |
| `RetailDemo` | Nada en casa: solo lo usan los PC de exposición de las tiendas. |
| `MapsBroker` | Dejan de actualizarse los mapas sin conexión. |
| `WMPNetworkSvc` | El Reproductor de Windows Media deja de compartir música y vídeos en la red. |
| `AJRouter` | Pueden fallar algunos dispositivos antiguos del hogar conectado. |
| `WalletService` | Deja de funcionar la cartera de Windows. |
| `SEMgrSvc` | Dejan de funcionar los pagos por NFC. |
| `RemoteRegistry` | Otros PC de la red no podrán cambiar el registro de este. |
| `TrkWks` | Los accesos directos no encuentran los archivos que muevas de sitio. |
| `SessionEnv` | No podrás conectarte a este PC por Escritorio remoto. |
| `UmRdpService` | No podrás conectarte a este PC por Escritorio remoto. |
| `fdPHost` | Windows deja de mostrar otros equipos y dispositivos de la red. |
| `FDResPub` | Otros equipos de la red dejan de ver este PC. |
| `SensorDataService` | El brillo automático y el giro de pantalla dejan de funcionar. |
| `AMD External Events Utility` | Puede dejar de funcionar FreeSync. |

También avisa en los servicios de fabricantes de portátiles (ventiladores, teclas especiales y carga).

### Bloqueados

**Vitales:** `RpcSs`, `RpcEptMapper`, `DcomLaunch`, `LSM`, `SamSs`, `PlugPlay`, `Power`, `ProfSvc`, `Schedule`, `EventLog`, `EventSystem`, `SystemEventsBroker`, `BrokerInfrastructure`, `CoreMessagingRegistrar`, `UserManager`, `gpsvc`, `CryptSvc`, `KeyIso`, `VaultSvc`, `Winmgmt`, `TrustedInstaller`, `msiserver`, `BFE`, `mpssvc`, `Dhcp`, `Dnscache`, `nsi`, `NlaSvc`, `netprofm`, `Netman`, `LanmanWorkstation`, `StateRepository`, `AppXSvc`, `camsvc`, `Themes`, `FontCache`, `AudioEndpointBuilder`, `Audiosrv`, `DeviceInstall`, `DsmSvc`, `ShellHWDetection`, `SgrmBroker`, `Appinfo`, `sppsvc`, `WdiServiceHost`, `WdiSystemHost`, `TextInputManagementService`, `DispBrokerDesktopSvc`, `Wcmsvc`, `StorSvc`, `VSS`, `swprv`, `vds`, `tiledatamodelsvc`, `CaptureService`, `webthreatdefsvc`, `UdkUserSvc`, `WpnUserService`, `cbdhsvc`, `CredentialEnrollmentManagerUserSvc`.

**Defender** (solo se cambian desde el catálogo): `WinDefend`, `WdNisSvc`, `WdNisDrv`, `WdFilter`, `WdBoot`, `Sense`, `SecurityHealthService`, `wscsvc`, `MDCoreSvc`, `webthreatdefusersvc`.

## 7. Páginas de la app

### Inicio

- CPU, gráfica, RAM y disco en vivo, datos del equipo, perfil actual y actividad reciente.
- «Por revisar» avisa de: procesador a 90 °C o más o gráfica a 85 °C o más durante 30 segundos, disco con menos del 10 % libre, RAM por debajo de su velocidad, dos módulos de RAM en el mismo canal, gráfica de sobremesa con menos carriles PCIe de los que admite (solo se compara el ancho, no la generación, que baja en reposo), fallos de la gráfica, apagados y errores de hardware de los últimos 7 días, y reinicio pendiente, y Modo de juego apagado (se recomienda encendido; se deshace en el Catálogo o en Configuración).
- «Primeros pasos»: una tarjeta corta con qué hace y qué no hace OpTicX, cómo aplicar un perfil, cómo deshacer, cómo medir FPS y qué significa cada riesgo. Se cierra una vez y no vuelve.
- Gestor de procesos: agrupa por programa según la memoria que usa y deja cerrarlo. Los de Windows no aparecen.
- **Modifica:** nada, salvo cerrar el programa que elijas.

### Perfiles

- Los cinco perfiles, con color, barra de seguridad frente a rendimiento y vista previa.
- **Modifica:** lo del apartado 3.

### Catálogo

- Todas las opciones con buscador, filtros por estado, categoría y perfil, y detalle de cada una.
- Filtro «Laboratorio»: las 28 experimentales. Son las que venden otros optimizadores sin demostrar que sirvan; ningún perfil las usa.
- Las de riesgo alto piden confirmación una por una.
- **Modifica:** lo del apartado 4.

### Energía

- Comparación entre lo que tienes, lo de Windows y lo de OpTicX, y una pestaña por grupo de ajustes: procesador, suspensión, pantalla, ahorro y otros.
- Cada ajuste dice si está «Bien», es «Mejorable» (con un botón para ponerlo) o no afecta a la velocidad. Los valores recomendados son los mismos en portátil y en sobremesa.
- **Buscar los mejores valores:** prueba en este PC los valores límite de cinco ajustes del procesador (turbo, preferencia de velocidad, velocidad mínima, núcleos despiertos y forma de acelerar), mide cada uno con una prueba propia y se queda solo con lo que gana más que la variación normal del PC (1,5 % como mínimo). Repite el antes y el después para descartar la suerte. Se para a 100 °C o sin corriente y deja todo como estaba.
- **Modifica:** lo del apartado 5.

### Red

- Adaptador, tipo, velocidad, IP local y DNS actual.
- Ping: 4 envíos a cada servidor DNS público, con media y pérdida.
- DNS: automático, Cloudflare, Google o Quad9.
- Vaciar la caché DNS y las opciones de red del catálogo.
- **Modifica:** los DNS IPv4 de los adaptadores conectados y esas opciones.

### Gráfica

- Detecta las gráficas del PC y dice si cada una es integrada o dedicada, según Direct3D. Enseña marca, memoria y versión del driver.
- Solo salen los ajustes de las marcas que tienes (NVIDIA, AMD o Intel), más los comunes y los programas que usan la gráfica. Las guías van al final.
- **NVIDIA:** cambia el perfil global del driver con su interfaz oficial. Deshacer devuelve el valor que tenías.
- **AMD:** dos ajustes, sin probar todavía en un PC con AMD. Lo demás se cambia en AMD Software y se explica en una guía.
- **Modifica:** lo que actives.

### Discos

- Detecta cada disco con el proveedor de almacenamiento de Windows: HDD, SSD SATA, NVMe o USB, con modelo, tamaño, letras y cuál tiene Windows. M.2 es una ranura, no un tipo: un SSD M.2 sale como NVMe o como SSD SATA según lo que sea.
- **Salud:** estado de Windows y, si el disco lo da, desgaste, temperatura, horas encendido y errores de lectura. Avisa de hacer copia si el disco falla o pasa del 90 % de desgaste.
- **Optimizar:** `defrag X: /O` desfragmenta un HDD o hace TRIM a un SSD, con confirmación.
- **Probar velocidad:** escribe y lee 256 MB sin la caché de Windows y lee bloques de 4 KB al azar durante 2 s; el archivo se borra siempre. En el disco de Windows usa la carpeta temporal y pide 1 GB libre.
- **Opciones:** para todos (OpTicXit Power plan, NTFS sin fecha de acceso ni nombres 8.3, optimización semanal), HDD (sin indexación), SSD (TRIM) y NVMe (sin reposo). Solo salen los grupos de los discos que tienes.
- **Si Windows está en un HDD**, la página lo dice y recomienda pasar a un SSD; «Desactivar SysMain» deja de ofrecerse y los perfiles lo dejan encendido.
- **Modifica:** lo que actives; Optimizar y Probar velocidad no cambian ajustes.

### Gráfica por juego

- Lista de juegos con su gráfica: Windows decide, ahorro o alto rendimiento. Es la misma lista de Configuración, Pantalla, Gráficos.
- **Modifica:** el valor de cada juego en `HKCU\Software\Microsoft\DirectX\UserGpuPreferences`. «Revertir todo» lo deshace.

### Medidor de FPS

- Mide un minuto de un juego antes y después de un cambio: FPS medios, 1 % bajo (media del 1 % de fotogramas más lentos), 0,1 % bajo, tiempo por fotograma medio, p95 y p99, y variación entre fotogramas. El resultado se decide con la media y el 1 % bajo; el resto informa.
- Compara la última pasada con los Hz de la pantalla: estable si el 1 % bajo llega a los Hz, con bajones si solo llega la media, por debajo si ni la media llega. Las medidas de antes de 0.9.8 se siguen leyendo, sin las métricas nuevas.
- Mide el momento en que el juego entrega cada fotograma a Windows; no es una medida del retraso completo de clic a pantalla.
- Lee los avisos que Windows ya publica con cada fotograma (DXGI, D3D9 y el núcleo gráfico, para Vulkan y OpenGL). No entra en el juego.
- Resultado: mejora, sin efecto, empeora o mixto. Solo cuenta una diferencia del 3 % o más, y más si las medidas varían más entre sí. Con menos de 3 medidas por lado sale como provisional.
- No cambia nada en Windows. Guarda las medidas en `%ProgramData%\OpTicXoptimizer\fps.txt` y no las envía.

### Grabar y emitir

- **Modo Directo** (emitir o grabar): activa `audio-ducking-off`, `gamedvr-off` y `opticx-power-plan`, al emitir también `delivery-optimization-off`, y quita `discord-low-priority`. Solo cambia lo que no estuviera ya así y lo devuelve al cerrar OBS, al cerrar OpTicX o con el botón. Apunta los cambios en `%ProgramData%\OpTicXoptimizer\live-session.txt`; si el PC se apaga a medias, los deshace al volver a abrir OpTicX. No toca nada de seguridad.
- Lee los registros que deja OBS Studio en `%APPDATA%\obs-studio\logs` y dice, de las últimas 6 sesiones de medio minuto o más, qué parte de los fotogramas se perdió en la gráfica, en el codificador y en la conexión, y qué cambiar. No se conecta a OBS ni pide contraseña. Usa los mismos límites que OBS: aviso por encima del 1 % y rojo por encima del 5 %.
- **Ajustes de OBS** del perfil en uso, con OBS cerrado: codificar con la gráfica (si ahora lo hace el procesador; elige NVENC, AMF o QuickSync según lo que OBS apuntó en su registro), preajuste P4 al emitir con NVENC, tasa de bits dinámica y filtro de reducción bilineal. **Modifica:** `StreamEncoder`, `RecEncoder`, `NVENCPreset2`, `DynamicBitrate` y `ScaleType` en `%APPDATA%\obs-studio\basic\profiles\<perfil>\basic.ini`. Antes de cada cambio deja el archivo anterior en `basic.ini.opticx.bak`. Cada ajuste se deshace por separado y «Revertir todo» los cubre. En modo Avanzado no toca el codificador.
- Reúne las opciones del catálogo que ayudan al grabar o emitir (sonido en llamadas, Game DVR, Delivery Optimization) y avisa de las activas que pueden quitarle procesador a OBS.
- **Modifica:** «Abrir OBS siempre como administrador» añade `RUNASADMIN` al valor de `obs64.exe` en `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers` y respeta lo que ya hubiera. «Revertir todo» lo deshace.

### Privacidad

- Las opciones de privacidad agrupadas: datos que se envían, buscador, voz y escritura, publicidad e IA.
- Un botón activa todas las de riesgo bajo.
- **Modifica:** las opciones de privacidad del apartado 4.

### Servicios

- Lo del apartado 6.

### Debloat

- 16 apps de Windows que se pueden quitar.
- Inicio automático: lee el registro (usuario, equipo y 32 bits) y las dos carpetas de Inicio. No lee tareas programadas.
- **Modifica:** la app de tu usuario, y la misma marca que usa el Administrador de tareas. No desinstala los programas.

### Programas

- Lo del apartado 9.

### Monitor en vivo

- Una lectura por segundo y gráficas de los últimos 5 minutos.
- CPU: uso, frecuencia y temperatura. El uso es el tiempo ocupado, como en Afterburner. La temperatura sale de MSI Afterburner si está abierto, del driver de AMD en los procesadores con gráfica integrada, o de la placa (aproximada); en un PC de sobremesa, el valor de la placa solo cuenta si cambia. Gráfica: uso, temperatura, punto caliente, frecuencias, consumo, ventilador y memoria. Discos: temperatura y desgaste.
- Fuentes: contadores de Windows, NVML (NVIDIA), ADL (AMD), MSI Afterburner y el almacenamiento de Windows. Sin driver propio.
- **Modifica:** nada.

### Análisis del PC

- Prueba corta: 30 segundos en reposo y 60 con el procesador y la gráfica a tope. «Mientras juego»: necesita 5 minutos de partida.
- Se para sola si el procesador llega a 100 °C, la gráfica a 99 °C o se desenchufa.
- Clasifica: procesador frío por debajo de 80 °C, templado de 80 a 89 y caliente desde 90 o si baja su velocidad. Gráfica: 75 y 83 °C.
- El resultado caduca a los 90 días o al cambiar el hardware.
- **Modifica:** nada. Solo decide los límites de overclock.

### Overclock

- **Gráfica,** a través de MSI Afterburner, que instala el usuario. Primero sube el límite de energía, solo en sobremesa y con la gráfica fría, y después el núcleo en pasos de 15 MHz y la memoria en pasos de 50 MHz (25 en portátil). Cada paso se prueba jugando y se marca como «Estable» o «Falló».
- **Límites calculados:** fría, +150 MHz de núcleo, +800 de memoria y energía al máximo; templada, +75 y +400; caliente, sin medir o con errores en 7 días, valores de fábrica. Se puede pasar del límite confirmándolo. El límite de temperatura nunca se sube.
- **Búsqueda automática:** hace esos mismos pasos sola. Carga la gráfica con cálculos de resultado conocido (Direct3D 11, sin instalar nada) y los compara: un resultado distinto, un reinicio del driver o una velocidad menor cuentan como fallo. Se queda un paso por debajo, hace una prueba larga de 90 segundos y, si no gana al menos un 1 %, lo devuelve todo. También vuelve atrás a 99 °C, sin corriente o al cancelar.
- **Si hay un cuelgue,** vuelve al valor anterior. Con batería no sube pasos.
- **Procesador:** dice si está desbloqueado y da guías de BIOS. No cambia nada.
- **RAM:** detecta si va por debajo de su velocidad, módulos mezclados, un solo módulo o, en sobremesa, dos módulos en el mismo canal (lo lee del nombre de la ranura; si la placa no dice el canal, no avisa). Con 8 GB o menos, también un archivo de paginación desactivado o pequeño y la compresión de memoria apagada; eso sí lo corrige. Un botón vacía la memoria en espera.
- **Pantalla:** sube los Hz al máximo que ofrece Windows. Vuelve sola a los 15 segundos si no pulsas «Mantener».
- **Modifica:** los relojes y el límite de energía de la gráfica, el archivo de paginación, la compresión de memoria y los Hz.

### Drivers

- Todos los drivers con versión, fecha y estado: en uso, de Windows, versión vieja o sin uso.
- Notas para 24 tipos de dispositivo, 30 marcas y 16 combinaciones.
- Borra solo los que no usa ningún dispositivo. Antes crea un punto de restauración y guarda una copia que se puede restaurar.
- Buscar versiones nuevas en internet está **pendiente**.
- **Modifica:** el almacén de drivers, con `pnputil`.

### Latencia de drivers

- Mide durante un minuto cuánto tiempo retiene el procesador cada driver (interrupciones y DPC) y ordena los 10 más lentos, con su archivo, su empresa y cuántas veces se pasó.
- Microsoft recomienda no pasar de 0,1 ms. OpTicX avisa a partir de 0,5 ms y marca en rojo a partir de 1 ms: son límites nuestros. Da un consejo según el tipo de driver.
- Lee los eventos del núcleo de Windows, sin driver propio. No cambia ni guarda nada.

### Hz USB

- Mandos, ratones y teclados USB conectados: los Hz de fábrica y los elegidos, de 125 a 8000 según la velocidad del dispositivo y el puerto.
- Usa hidusbf, de SweetLow. OpTicX lo descarga del GitHub de su autor cuando el usuario lo pide, o usa el ZIP que elija; no lo distribuye. Solo acepta versiones firmadas por Microsoft y las guarda en una carpeta de administrador.
- Escribe `LowerFilters` del dispositivo, `bInterval` en su clave de clase y el servicio `hidusbf`. El driver entra y arranca antes de tocar un dispositivo, y sale después del último.
- Los modos de 2000 a 8000 Hz en dispositivos de velocidad normal, y de más de 125 Hz en los lentos, modifican en memoria los drivers USB de Windows y exigen la Integridad de memoria desactivada. Mientras estén puestos, OpTicX no deja devolverla.
- Cada cambio vuelve atrás a los 20 segundos si no se conserva. Crea un punto de restauración antes de instalar o cambiar el driver.

### Interrupciones

- Gráfica, USB, red, sonido y discos: si cada dispositivo usa MSI o línea compartida, cuántas interrupciones tiene y qué núcleo lo atiende. Lee lo que Windows asignó al arrancar, sin driver propio.
- Activa MSI solo si el dispositivo lo admite y no lo usa ya. No permite apagarlo.
- Cambia de núcleo con los nombres reales del procesador: marca el sugerido y los de eficiencia, y deja fuera el 0. No lo ofrece en los discos ni si el driver trae su propio reparto.
- Cada cambio pide confirmación, crea antes un punto de restauración (si falla, no cambia nada) y necesita reiniciar. «Deshacer todos» y «Revertir todo» lo devuelven.
- **Modifica:** `MSISupported`, `DevicePolicy` y `AssignmentSetOverride` en la clave del dispositivo.

### Ratón

- Gaming: mide los Hz reales, el pico y la variación. Ajusta el puntero a velocidad 10 y sin aceleración, y se puede deshacer.
- Chequeo: prueba cada botón y la rueda, y detecta dobles clics por desgaste (menos de 25 ms).
- **Modifica:** la velocidad y la aceleración del puntero.

### BIOS

- Placa, versión, modo de arranque y arranque seguro, con los ajustes del apartado 8.
- Puede reiniciar directamente en la BIOS.
- **Modifica:** nada. La BIOS se cambia a mano.

### Limpieza y Arreglos

- Lo del apartado 10.

### Diagnóstico

- Errores de los últimos 30 días: gráfica que dejó de responder (4101), apagados (41), errores de hardware (WHEA), de disco y programas cerrados.
- Salud de los discos y dispositivos con problemas de driver.
- Superposiciones abiertas: Discord, Steam, NVIDIA, RivaTuner, Xbox Game Bar, Overwolf, Medal y Ubisoft Connect, con dónde apagar la de cada uno. Solo mira qué programas están abiertos; no lee sus ajustes ni toca sus archivos.
- Prueba del temporizador: cuánto dura de verdad una espera de 1 ms con cada resolución.
- Exporta un informe sin nombres, rutas personales, IP ni números de serie.
- **Modifica:** nada.

### Registro

- Cada cambio con su valor de antes y de después, buscador, filtros, deshacer y exportar.
- **Fotos del sistema:** «Tomar foto» guarda el tipo de inicio de los servicios, los programas de inicio y el estado de cada opción del catálogo en un archivo de texto (se guardan las 20 últimas, junto al registro). «Comparar» enseña qué cambió desde la última foto, y «Exportar» guarda esa comparación. Al aplicar un perfil se toma una foto sola, justo después del punto de restauración.
- **Modifica:** solo lo que deshagas.

### Ajustes

- Idioma, guía de 10 pasos, actualizaciones y fondo de pantalla de OpTicX, con copia del anterior.
- Abrir OpTicX al iniciar sesión, oculto junto al reloj. Solo con la app instalada en Archivos de programa: crea una tarea programada.
- Al cerrar, seguir junto al reloj; recordar el tamaño y la posición de la ventana; desactivar la aceleración por hardware de OpTicX. Todo viene apagado.
- Tema oscuro, claro o según Windows; arcoíris en movimiento; animaciones (se apagan también si Windows las tiene apagadas) y avisos emergentes (apagados, los errores se siguen mostrando). Los avisos se leen con lector de pantalla, y los anillos, gráficas y etiquetas dicen su valor.
- **Modifica:** el fondo de pantalla y, si activas el inicio, la tarea programada de OpTicX.

En cualquier página: buscador con Ctrl+K, avisos, «Revertir todo» y menú plegable.

## 8. BIOS y guías

OpTicX solo los explica; nunca escribe en la BIOS.

Si el fabricante publica la lista de ajustes de la BIOS (HP, Lenovo y Dell, por WMI, solo lectura), cada fila se compara con ella: si está, muestra su nombre real y su valor; si no, sale «No está en tu BIOS». Sin lista, en un portátil solo el arranque, el arranque seguro, la virtualización y la versión de la BIOS salen como disponibles; el resto sale «Tu portátil suele ocultarlo». Los estados de reposo del procesador, ASPM y LTR tienen un botón al ajuste parecido de Windows en el Catálogo. El modo de arranque se pregunta a Windows directamente cuando el registro no lo dice.

| Ajuste | Tema | Qué es | Consejo | Beneficio | Contras | Riesgo |
|---|---|---|---|---|---|---|
| Perfil de memoria (XMP / EXPO) | Memoria | Sin perfil, la RAM arranca a una velocidad segura y más baja que la que pone en el módulo. | Actívalo y elige el primer perfil. Suele ser la mejora más notable de la BIOS. Si el PC se vuelve inestable, prueba el segundo perfil o desactívalo. | Más FPS y menos tirones en juegos que dependen del procesador. | Es un overclock de fábrica: en algún equipo causa reinicios o errores. | medio |
| Arranque seguro y TPM 2.0 | Seguridad | El arranque seguro impide que arranque software no firmado antes que Windows; el TPM guarda claves de cifrado y de inicio de sesión. Windows 11 los necesita y algunos antitrampas de juegos en línea exigen tenerlos activados. | Déjalos activados. Si un juego se queja de que faltan, actívalos en la BIOS. El estado de esta fila solo comprueba el arranque seguro. | Protege el arranque y te deja jugar a juegos que lo exigen. | Algún Linux o driver antiguo sin firmar no arranca. | bajo |
| Modo de arranque UEFI | Arranque | El modo moderno de arranque. El modo heredado (CSM o Legacy) no permite el arranque seguro. | Usa UEFI. No cambies de modo con Windows ya instalado sin convertir antes el disco, porque dejaría de arrancar. | Arranque más rápido, y necesario para el arranque seguro y Resizable BAR. | Cambiarlo con Windows instalado en modo heredado deja el PC sin arrancar. | alto |
| Virtualización (VT-x / SVM) | Procesador | Permite máquinas virtuales. La usan WSL, el Subsistema de Android y funciones de seguridad de Windows. | Déjala activada. Desactivarla no da más FPS en un PC normal. | WSL, Docker, emuladores y la integridad de memoria funcionan. | Ninguno apreciable en juegos. | bajo |
| Resizable BAR / Above 4G Decoding | Gráfica | Deja que el procesador acceda a toda la memoria de la tarjeta gráfica a la vez. En algunos juegos da unos pocos FPS más. | Actívalo si tu gráfica y tu procesador lo admiten (en general, de 2020 en adelante). Necesita el modo UEFI. Windows no permite comprobarlo desde aquí. | Unos pocos FPS más en muchos juegos actuales. | Algún juego antiguo rinde algo peor. | bajo |
| Versión de la BIOS | Arranque | Las actualizaciones corrigen fallos, mejoran la compatibilidad con la memoria y a veces arreglan problemas de seguridad o de voltaje. | Si tu BIOS tiene más de dos años, mira si hay una más nueva en la web del fabricante de tu placa. No cortes la corriente mientras se actualiza. | Más compatibilidad, estabilidad y seguridad. | Un corte de luz a mitad puede dejar la placa inservible, y los ajustes vuelven a fábrica. | medio |
| Curva de ventiladores | Procesador | Decide a qué temperatura suben los ventiladores. | Sube los ventiladores antes si el procesador pasa de 85 °C jugando. | Menos calor y frecuencias más estables. | Más ruido. | bajo |
| Límites de potencia (PBO, PL1 y PL2) | Procesador | Marcan cuánta energía puede usar el procesador y durante cuánto tiempo. | Usa los valores oficiales de tu procesador. Súbelos solo si está frío en el análisis de OpTicX. | Más frecuencia sostenida con todos los núcleos trabajando. | Más calor y consumo; en juegos suele notarse poco. | medio |
| PROCHOT (protección por calor) | Procesador | Baja la velocidad del procesador cuando se calienta demasiado. | No lo desactives. Si tu PC va lento por PROCHOT, la solución es limpiarlo y mejorar la refrigeración. | Ninguno seguro: solo evita la bajada de velocidad. | El procesador puede apagarse de golpe o dañarse por calor. | alto |
| T-States (freno por temperatura) | Procesador | Pausan el procesador a ratos para que se enfríe. | Déjalo en automático | Ninguno si la temperatura es buena: entonces no actúan. | Quitas una protección contra el calor. | alto |
| C-States (reposo del procesador) | Procesador | Apagan partes del procesador cuando no hay trabajo. | Déjalos en automático. OpTicX tiene una opción parecida en el Catálogo, más fácil de deshacer. | Algo menos de latencia al despertar. | Más calor y consumo en reposo, y menos turbo con pocos núcleos: puede bajar los FPS. | medio |
| PEP y S0ix (suspensión moderna) | Energía | Dejan el equipo casi apagado al suspender, pero conectado. | Déjalo en automático | Puede evitar que un portátil se caliente suspendido dentro de la mochila. | La suspensión puede dejar de funcionar si Windows se instaló con ella. | medio |
| ASPM (ahorro de PCI Express) | Energía | Baja el consumo de la conexión de la gráfica, el SSD y la red cuando no se usan. | Déjalo en automático. En Energía puedes cambiarlo desde Windows. | Puede arreglar cortes de red o de sonido. | Más consumo; un portátil dura menos con batería. | medio |
| Power Gating (apagado por zonas) | Energía | Corta la energía a las partes del chip que no se usan. | Déjalo en automático | No hay una mejora demostrada en juegos. | Más calor y consumo en reposo. | medio |
| ECC (corrección de errores) | Memoria | Detecta y corrige errores de la RAM en módulos que lo admiten. | Si tu RAM es ECC, déjalo activado. Si no lo es, no hace nada. | Datos más seguros. | Pierde un poco de rendimiento. Desactivarlo quita esa protección. | medio |
| Memory Scrambler | Memoria | Mezcla los datos que viajan a la RAM para que la señal sea estable. | Déjalo en automático | No hay una mejora demostrada. | Puede causar errores de memoria y archivos dañados. | alto |
| Self Refresh de la RAM | Memoria | La RAM conserva sus datos sola mientras el equipo descansa. | Déjalo en automático | No hay una mejora demostrada en juegos. | Puede romper la suspensión y causar bloqueos. | alto |
| USB Type-C y Thunderbolt | USB | Activa esos puertos y lo que se conecta a ellos. | Apágalo solo si nunca los usas. | Un dispositivo menos que cargar; no da más FPS. | Dejan de funcionar pantallas, docks, discos y, en algún portátil, la carga. | medio |
| Legacy USB Support | USB | Permite usar teclado, ratón y memorias USB antes de que arranque Windows. | NO lo apagues. Sin él puedes quedarte sin teclado en la BIOS y sin poder formatear desde un USB. OpTicX nunca lo cambia. | Ninguno apreciable. | Puedes quedarte sin entrar en la BIOS ni arrancar desde USB. | alto |
| C1E (reposo ligero) | Procesador | Baja la frecuencia y el voltaje en cuanto un núcleo se queda sin trabajo. Según la placa se llama C1E o Enhanced Halt State. | Déjalo en automático. Si quieres probar sin él, mide antes y después. | El procesador despierta un poco antes. Rara vez se nota en juegos. | Más calor y consumo sin hacer nada. | bajo |
| C6, C7 y límite del paquete | Procesador | Son los reposos más profundos: apagan núcleos enteros y, en el caso del paquete (Package C-State), casi todo el procesador. | Déjalos en automático. Si buscas la mínima latencia en un sobremesa frío, limita primero solo el del paquete. | Menos tiempo en despertar desde el reposo. | Más calor en reposo y, con C6 apagado, menos turbo cuando trabajan pocos núcleos: puedes perder FPS. | medio |
| C-State Auto Demotion y Pre-Wake | Procesador | El procesador evita reposos profundos cuando prevé que lo vas a necesitar enseguida, y despierta antes de tiempo. | No los desactives. Quien los vende como mejora consigue lo contrario. | Ninguno por desactivarlos: ya están para despertar antes. | Sin ellos entra más en reposo profundo y tarda más en responder. | medio |
| Speed Shift / HWP | Procesador | En Intel, el procesador elige su propia frecuencia en vez de esperar a Windows. Incluye HwP Autonomous y Fast MSR. En AMD el equivalente es CPPC. | Déjalo activado, como viene de fábrica. | Sube de frecuencia antes cuando el juego lo pide. | Ninguno apreciable. Desactivarlo hace que responda más lento. | medio |
| Turbo y frecuencias de ahorro | Procesador | Energy Efficient Turbo, Energy Efficient P-State y Hardware Duty Cycling frenan un poco el procesador para gastar menos. No son una protección contra el calor. | Cámbialo mejor desde la página Energía de OpTicX, que se deshace con un clic. | El turbo sube antes y se mantiene más. | Más calor y consumo; un portátil dura menos con batería. | bajo |
| Multicore Enhancement y topes de frecuencia | Procesador | Enhanced Turbo o MCE pone todos los núcleos al turbo máximo. P-State Capping y Ring Down Bin bajan la frecuencia para no pasarse. Cambiarlos es overclock. | Solo con buena refrigeración. Haz antes el Análisis: si el procesador pasa de 85 °C, no lo toques. | Más frecuencia con todos los núcleos trabajando. | Mucho más calor y consumo, y posibles cuelgues. | alto |
| Hardware Prefetcher | Procesador | El procesador adelanta lecturas de la RAM que cree que va a necesitar. | Déjalo activado, como viene de fábrica. | Menos esperas a la memoria en casi todos los juegos. | Ninguno en un PC de juegos. | medio |
| C6DRAM, AP Threads y Boot Performance Mode | Procesador | C6DRAM decide dónde se guarda el estado del procesador al reposar. Los otros dos solo actúan mientras arranca el PC. | Déjalos como están. No cambian nada dentro de un juego. | Ninguno en juegos. | Ninguno apreciable. | bajo |
| Power Down de la RAM | Memoria | La RAM descansa en las pausas cortas. Aparece como Power Down Mode, Command Tristate, DDR PowerDown, LPMode o Max Power Savings. | En un sobremesa puedes desactivarlo y medir. En un portátil, déjalo en automático. | Algo menos de latencia de memoria. | Más calor y consumo. Con un perfil XMP justo puede volverlo inestable. | medio |
| Round Trip Latency | Memoria | En cada arranque la placa busca el menor tiempo de ida y vuelta con la RAM. Es parte del overclock de memoria. | Déjalo en automático salvo que ajustes la RAM a mano. Después pasa una prueba de memoria completa. | Algo menos de latencia de memoria. | El PC puede no arrancar o dañar archivos con errores que no ves. | alto |
| LTR y Clock Gating de PCI Express | Energía | LTR deja que cada dispositivo diga cuánto puede esperar; Clock Gating para su reloj cuando no trabaja. Ambos ahorran energía. | Déjalos en automático. Prueba antes el ahorro de PCI Express desde la página Energía. | Puede evitar cortes en algún dispositivo. No hay una mejora demostrada en FPS. | Más consumo en reposo, y en un portátil la suspensión puede gastar más batería. | medio |
| PTM y tamaño de paquete de PCI Express | Energía | PTM sincroniza los relojes de los dispositivos. Max Payload y Max Read Request fijan cuántos datos van en cada envío. | Deja PTM activado y los tamaños en automático: la placa usa el mayor que admiten los dos lados. | Subir los tamaños a mano casi nunca se nota. | Un valor que un dispositivo no admite puede causar errores o que no aparezca. | medio |
| Encendido por red, USB o alarma | Energía | Wake on LAN, PME, Wake from S5 y similares dejan que la red, el Wi-Fi, el Bluetooth o una alarma enciendan el PC. | Apágalos si el PC se enciende solo. No cambian los FPS. | El PC no se enciende sin que tú quieras. | No podrás encenderlo a distancia, con un mando o a una hora fija. | bajo |
| Spread Spectrum | Energía | Varía un poco los relojes para que el PC cause menos interferencias de radio. | Déjalo en automático. Solo se quita al subir el reloj base (BCLK) en un overclock. | Un reloj algo más estable al hacer overclock. | Más interferencias con radios o equipos cercanos. | bajo |
| Intel vPro / AMT | Seguridad | Permite a una empresa administrar o borrar el PC a distancia (Remote Platform Erase, USB Provisioning). Los PC domésticos no suelen tenerlo. | Si es de tu empresa, no lo toques. Si es tuyo y aparece, puedes apagarlo. | Una vía menos de acceso remoto. No da FPS. | En un PC de trabajo, tu empresa pierde el control del equipo. | bajo |
| Aviso de errores de hardware | Seguridad | AER, eDPC, PERR, SERR, SEFE, URR o Three Strike avisan a Windows cuando el hardware falla. | No los desactives. El fallo sigue ahí, pero dejas de verlo, y el Diagnóstico de OpTicX tampoco lo encuentra. | Ninguno demostrado. | Cuelgues sin explicación y archivos dañados sin aviso. | alto |
| Interfaces de depuración | Seguridad | Debug Interface, Processor Trace, PCH Trace Hub, USB3 debug o JTAG son herramientas para fabricantes. | Ya vienen apagadas. Comprueba que sigan así y no busques FPS aquí. | Ninguno en juegos. Apagadas, el PC es más seguro. | Ninguno para el usuario. | bajo |

**Guías paso a paso (22):** XMP y EXPO, y overclock de procesador Intel y AMD, para ASUS, MSI, Gigabyte, ASRock y una genérica. Además, RAM de portátil y procesador bloqueado.

**Números de pieza de RAM que reconoce:** Corsair, G.Skill, Kingston, Crucial, TeamGroup, ADATA/XPG.

## 9. Programas

Instala con winget, que comprueba cada descarga. Detecta lo que ya está instalado y enlaza la página oficial.

**Instalados.** La segunda pestaña lista todos los programas del PC: los clásicos (lista de desinstalación de Windows, 64 y 32 bits y del usuario) y las apps de la Store. «Desinstalar» abre el desinstalador del propio programa; al terminar, OpTicX busca sus restos (carpetas con su nombre o el de su editor, accesos directos que apuntan a su carpeta, claves del registro, servicios y tareas programadas) y los enseña con casillas antes de borrar nada. Las carpetas y accesos directos van a la Papelera; las claves, servicios y tareas se guardan antes en `C:\ProgramData\OpTicXoptimizer\uninstall`. Si el desinstalador falta o falla, el **borrado forzado** se lo salta y va directo a los restos, con un aviso de sus pros y contras. No se pueden quitar Visual C++, .NET, DirectX, Edge, WebView2, los controladores, OpTicX ni las apps de la Store que necesitan la Store, Xbox o Windows; nunca se propone una carpeta o clave del sistema.

| Grupo | Programa | Editor | Id. de winget | Para qué |
|---|---|---|---|---|
| Navegadores | Firefox | Mozilla | `Mozilla.Firefox` | Navegador independiente, con buena protección contra el rastreo. |
| Navegadores | Brave | Brave Software | `Brave.Brave` | Navegador basado en Chromium que bloquea anuncios de serie. |
| Navegadores | Chrome | Google | `Google.Chrome` | El navegador más usado; consume más memoria con muchas pestañas. |
| Navegadores | Opera GX | Opera | `Opera.OperaGX` | Navegador con límites de CPU, RAM y red. |
| Juegos | Steam | Valve | `Valve.Steam` | Tienda y lanzador de juegos. |
| Juegos | Epic Games | Epic Games | `EpicGames.EpicGamesLauncher` | Tienda y lanzador; regala juegos cada semana. |
| Juegos | GOG Galaxy | GOG | `GOG.Galaxy` | Juegos sin DRM y biblioteca única. |
| Juegos | EA app | Electronic Arts | `ElectronicArts.EADesktop` | Lanzador de los juegos de EA. |
| Juegos | Ubisoft Connect | Ubisoft | `Ubisoft.Connect` | Lanzador de los juegos de Ubisoft. |
| Comunicación | Discord | Discord | `Discord.Discord` | Voz, texto y pantalla compartida. |
| Comunicación | TeamSpeak | TeamSpeak Systems | `TeamSpeakSystems.TeamSpeakClient` | Voz con poco consumo y servidores propios. |
| Comunicación | Telegram | Telegram | `Telegram.TelegramDesktop` | Mensajería rápida, sincronizada con el móvil. |
| Utilidades | 7-Zip | Igor Pavlov | `7zip.7zip` | Abre y crea archivos comprimidos. |
| Utilidades | VLC | VideoLAN | `VideoLAN.VLC` | Reproduce casi cualquier vídeo o audio. |
| Utilidades | Notepad++ | Notepad++ Team | `Notepad++.Notepad++` | Editor de texto ligero. |
| Utilidades | OBS Studio | OBS Project | `OBSProject.OBSStudio` | Graba y emite la pantalla. |
| Utilidades | ShareX | ShareX Team | `ShareX.ShareX` | Capturas de pantalla y grabaciones cortas. |
| Utilidades | Everything | voidtools | `voidtools.Everything` | Encuentra archivos al instante por su nombre. |
| Utilidades | PowerToys | Microsoft | `Microsoft.PowerToys` | Utilidades de Microsoft para ventanas, teclas y archivos. |
| Utilidades | qBittorrent | The qBittorrent project | `qBittorrent.qBittorrent` | Cliente de torrents sin anuncios. |
| Hardware | CPU-Z | CPUID | `CPUID.CPU-Z` | Datos del procesador, la placa y la RAM. |
| Hardware | HWMonitor | CPUID | `CPUID.HWMonitor` | Temperaturas, voltajes y ventiladores. |
| Hardware | HWiNFO | REALiX | `REALiX.HWiNFO` | El lector de sensores más completo. |
| Hardware | GPU-Z | TechPowerUp | `TechPowerUp.GPU-Z` | Datos y sensores de la gráfica. |
| Hardware | CrystalDiskInfo | Crystal Dew World | `CrystalDewWorld.CrystalDiskInfo` | Salud y temperatura de los discos. |
| Hardware | MSI Afterburner | MSI | `Guru3D.Afterburner` | Ajusta la gráfica; la página Overclock de OpTicX lo usa. |
| Hardware | RivaTuner Statistics Server (RTSS) | Guru3D | `Guru3D.RTSS` | Limita los FPS y los muestra en pantalla. MSI Afterburner ya lo trae; algún anticheat puede bloquearlo. |
| Componentes para juegos y programas | Visual C++ 2015 o posterior (64 bits) | Microsoft | `Microsoft.VCRedist.2015+.x64` | Lo necesitan casi todos los juegos actuales. |
| Componentes para juegos y programas | Visual C++ 2015 o posterior (32 bits) | Microsoft | `Microsoft.VCRedist.2015+.x86` | Lo necesitan juegos y programas de 32 bits. |
| Componentes para juegos y programas | DirectX (componentes antiguos) | Microsoft | `Microsoft.DirectX` | Archivos de DirectX 9 a 11 que piden juegos antiguos. |
| Componentes para juegos y programas | .NET 8 para escritorio | Microsoft | `Microsoft.DotNet.DesktopRuntime.8` | Para programas hechos con .NET 8. |
| Componentes para juegos y programas | .NET 10 para escritorio | Microsoft | `Microsoft.DotNet.DesktopRuntime.10` | Para programas hechos con .NET 10. |
| Componentes para juegos y programas | WebView2 | Microsoft | `Microsoft.EdgeWebView2Runtime` | Lo usan lanzadores y apps para mostrar páginas web. |

## 10. Arreglos y limpieza

### Arreglos

| Arreglo | Qué hace | Qué ejecuta |
|---|---|---|
| Wi-Fi y red | Restablece la configuración de red y borra la caché de direcciones. Tus redes Wi-Fi guardadas se quedan; una IP fija o una VPN habrá que configurarla otra vez. | Activa `WlanSvc` y `Dhcp`; `netsh winsock reset`, `netsh int ip reset`, `ipconfig /flushdns` |
| Bluetooth | Vuelve a activar sus servicios y busca los dispositivos. | Activa `bthserv`, `BTAGService`, `BthAvctpSvc` y `DeviceAssociationService`; `pnputil /scan-devices` |
| Microsoft Store | Activa sus servicios y vacía su caché. La Store se abrirá al terminar. | Activa `InstallService`, `ClipSVC`, `LicenseManager`, `wuauserv` y `BITS`; `wsreset` |
| Windows Update | Quita los bloqueos, activa sus servicios y borra las descargas a medias. Windows volverá a buscar actualizaciones. | Borra las directivas de bloqueo, activa `wuauserv`, `UsoSvc`, `BITS` y `CryptSvc`, vacía `SoftwareDistribution\Download` y busca actualizaciones |
| Windows Defender | Quita lo que lo apaga y activa la protección en tiempo real. Si quitaste Defender con OpTicX, deshazlo en el Catálogo. | Borra las directivas que lo apagan, activa la protección en tiempo real y actualiza las firmas |
| Errores 2502 y 2503 al instalar | Devuelve los permisos de la carpeta temporal de Windows y registra otra vez el instalador. | Permisos de `Windows\Temp` con `icacls` y registra de nuevo `msiexec` |
| Temporizadores de Windows | Quita del arranque los tres ajustes de temporizador que cambian los optimizadores. No toca los dispositivos que desactivaras en el Catálogo. | Borra del arranque `disabledynamictick`, `useplatformclock` y `useplatformtick` con `bcdedit /deletevalue` |
| Ajustes TCP | Devuelve la ventana de descarga, ECN, las marcas de tiempo y RSC a como los trae Windows. No toca tu Wi-Fi ni tu IP. | `netsh int tcp set global`: autotuning normal, y ECN, marcas de tiempo y RSC de fábrica |
| Energía y suspensión | Devuelve los planes de energía de Windows a sus valores de fábrica. Se borran los planes creados por ti o por otros programas, también el de OpTicXit. | `powercfg /restoredefaultschemes` |
| Valorant y Vanguard | Activa CFG y DEP, que Vanguard exige, y devuelve la integridad de memoria si OpTicX la quitó. | Activa CFG, DEP (`nx OptIn`) y el hipervisor; devuelve la integridad de memoria si OpTicX la quitó |
| Archivos de Windows | Comprueba y repara los archivos de Windows con DISM y SFC. Necesita Internet. | `DISM /RestoreHealth` y `sfc /scannow` |
| Comprobar el disco | Busca errores en la unidad de Windows. Solo lee: no cambia nada. | `chkdsk` en solo lectura |
| Reparar el disco | Corrige los errores encontrados en la unidad de Windows. Copia antes tus archivos importantes. | `Repair-Volume -SpotFix` |
| Comprobar la RAM | Abre la prueba de memoria de Windows, que reinicia el PC cuando tú lo aceptes. | Abre `mdsched.exe` |

### Limpieza

Primero calcula y luego borra lo marcado. No toca Descargas, documentos ni datos del navegador. **No se puede deshacer.**

| Área | Qué borra | Marcada por defecto | Nota |
|---|---|---|---|
| Archivos temporales | Temp del usuario y `Windows\Temp`, más de un día | sí | De Windows y de las apps, con más de un día. |
| Informes de errores | Informes WER y `CrashDumps` | sí | Lo que Windows guardó cuando un programa se cerró solo. |
| Miniaturas | `thumbcache_*.db` | sí | Windows las vuelve a crear al abrir cada carpeta. |
| Descargas de Windows Update | `SoftwareDistribution\Download`, más de un día; bloqueado si hay un reinicio pendiente | sí | Instaladores ya usados. Si falta alguno, se descarga otra vez. |
| Papelera de reciclaje | Papelera | no | Todo lo que borraste y aún podías recuperar. |
| Caché de sombreadores | `D3DSCache` y cachés de NVIDIA (DX y GL) y AMD (Dx, Dxc y Vk) | no | Arregla tirones por una caché dañada. La primera partida de cada juego irá peor mientras se crea otra vez. |
| Versión anterior de Windows | `Windows.old`, con el limpiador de Windows | no | Pierdes la opción de volver a la versión anterior de Windows. |

## 11. Playbook, actualizaciones y archivos

### Playbook para AME Wizard

- Dos archivos, en español y en inglés. Se elige perfil y se desmarcan grupos (51 grupos).
- **Orden:** instala la app, corrige el arranque, crea el punto de restauración, aplica cada grupo, pone el fondo si se marcó y deja unas notas en el escritorio.
- **Corrección del arranque:** menú de arranque estándar, entorno de recuperación activado (`reagentc /enable`) y página de Recuperación visible. No se revierte.
- **Nunca** se salta la Protección contra alteraciones: si está activa, esas opciones se omiten.

### Órdenes de la consola

| Orden | Qué hace |
|---|---|
| `--install` | Copia la app a Archivos de programa, con accesos directos y desinstalador |
| `--begin`, `--prepare --profile <p>` | Empieza la sesión, crea el punto de restauración y guarda el perfil |
| `--apply-group <g> --profile <p>` | Aplica un grupo del perfil |
| `--want-wallpaper`, `--finish [--lang es\|en]` | Fondo de pantalla y notas finales |
| `--detect` | Estado de cada opción. Solo lee |
| `--revert-all` | Deshace Hz USB, energía, catálogo, gráfica por juego, OBS como administrador, ajustes de OBS, interrupciones, servicios y fondo |
| `--boot-guard` | Corrección del arranque |
| `--fan-guard <pid>` | Interno: espera a que la app se cierre y devuelve el ventilador de la gráfica a automático |
| `--self-update <carpeta> --wait <pid>` | Termina una actualización. Con `--wait -1`, la que cortó un apagón |
| `--macm-probe [--write]` | Prueba la conexión con Afterburner |

### Actualizaciones

- Consulta la última versión en GitHub y comprueba la firma y la huella del archivo antes de instalar.
- Pregunta primero a la página de GitHub, que muestra una versión nueva en cuanto se publica; la API, que puede tardar un minuto, queda de reserva.
- Cualquier versión pasa directamente a la última. Solo se cambia la carpeta del programa: tus opciones, perfiles y copias están en otras carpetas y no se tocan.
- Si se va la luz mientras se cambian los archivos, la tarea programada «OpTicXoptimizer update» termina la actualización al volver a encender el PC (al iniciar sesión, si usas el ZIP). Solo existe mientras dura el cambio.
- Una actualización importante vuelve a aplicar lo que tenías activado y reinicia el PC.

### Qué guarda en el PC

En `C:\ProgramData\OpTicXoptimizer`: valores originales, perfil, registro, actividad, análisis, estado del overclock, servicios cambiados por un conjunto y copias de drivers. Los originales de cada usuario y la copia de su fondo van en `%LOCALAPPDATA%\OpTicXoptimizer`. No envía nada: solo se conecta para buscar actualizaciones, hacer ping e instalar programas cuando lo pides.

Cada archivo se guarda entero en una copia aparte y luego sustituye al anterior: un corte de luz deja el de antes o el nuevo, no uno a medias.

## 12. Lo que OpTicX no hace, a propósito

| No hace | Motivo |
|---|---|
| Voltajes, escribir en la BIOS o incluir un driver del núcleo en la app | Puede dañar el equipo o activar los anticheats |
| Subir el límite de temperatura de la gráfica | Riesgo para el hardware |
| Desactivar todos los servicios | Rompe el inicio de sesión, la red o la instalación de programas |
| Borrar archivos del sistema o cambiar sus permisos | No se puede deshacer bien |
| Desactivar IPv6, RSS o las descargas de trabajo de la tarjeta de red | Empeora la red o rompe funciones |
| Meter `useplatformtick` o `LargeSystemCache` en un perfil | Sin beneficio demostrado. Solo a mano, en Laboratorio |
| Cambiar la prioridad de `csrss` o `EnableActiveProbing=0` | Cuelgues, o avisos falsos de que no hay internet |
| Copiar archivos dentro de un juego (DXVK, Special K) | Los anticheats pueden expulsar la cuenta. Solo se informa |
| Bajar `MouseDataQueueSize` | A 8000 Hz se pierden movimientos |
| Saltarse la Protección contra alteraciones | La apaga el usuario a mano |
| Apagar Defender desde un perfil | Decisión del 22/12/2026: se puede apagar por completo, pero solo a mano desde el Catálogo, con la Protección contra alteraciones apagada por el usuario. Ningún perfil lo hace |
| Romper la Tienda, Xbox, Game Pass o los anticheats desde un perfil | UAC completo y Windows Update desactivado quedan solo a mano; el aislamiento del núcleo viene desmarcado |
| Desbloquear el firmware de la gráfica o pedir que se apague el arranque seguro | Rompe anticheats y BitLocker |
| Limpiar el registro de eventos o el historial de Defender | Quita información para diagnosticar |
| Bloquear formatear o arrancar desde USB | Decisión fija del autor |
| Desactivar el vaciado de la caché de escritura del disco | Se pierden archivos en un corte de luz o un cuelgue |
| Quitar las protecciones de TCP (`netsh int tcp set security`) | Quita defensa contra ataques y no da nada en juegos |
| Apagar la recuperación de la gráfica cuando se cuelga | Un fallo del driver dejaría la pantalla congelada |
| Aconsejar que se oculten los errores de hardware en la BIOS (AER, SERR, URR…) | El fallo sigue y el Diagnóstico deja de verlo |

## 13. Qué falta: ideas para añadir

Ninguna de estas está hoy en OpTicX; se ha buscado en el catálogo y en el motor. El beneficio es una estimación: **hay que confirmarlo midiendo antes de meterlo en un perfil.** Los nombres técnicos sin fuente en el catálogo también hay que contrastarlos con la documentación oficial.

### Prioridad alta

| Idea | Por qué | Riesgo | Qué necesita |
|---|---|---|---|
| **Modo juego por partida** | Aplicar el plan de energía y la prioridad al abrir el juego y devolverlo al cerrarlo. Quita el calor y el consumo el resto del día | Medio | Código nuevo: la app tendría que quedarse en segundo plano |

### Prioridad media

| Idea | Por qué | Riesgo | Qué necesita |
|---|---|---|---|
| Evitar que Windows reinstale apps quitadas | Outlook nuevo y Dev Home pueden volver con las actualizaciones | Bajo | Comprobar qué claves usa cada versión |
| Tareas programadas de otros programas en Inicio automático | Muchos actualizadores arrancan por ahí y hoy no los vemos | Bajo | Ampliar el lector de inicio |
| Limpieza del almacén de componentes de Windows y de la caché de Optimización de distribución | Libera espacio | Bajo: no se pueden desinstalar actualizaciones viejas | Código corto con DISM |
| Avisar cuando Windows Update deshaga ajustes | El catálogo lo marca, pero el usuario tiene que abrir la app | Bajo | Una tarea tras cada actualización |
| Buscar versiones nuevas de drivers | La tarjeta ya existe, como pendiente | Bajo | Diseño y fuentes oficiales |
| Detectar Resizable BAR | Hoy solo se explica en BIOS; no se dice si está activo | Ninguno: solo lee | Código nuevo, según la marca |

### Prioridad baja o solo a mano

- Algoritmo de congestión de TCP: casi todos los juegos en línea usan UDP, así que no se notaría.
- Instalar DXVK desde la app: riesgo de expulsión en juegos en línea, y la detección de anticheats no cubre los que van dentro del juego.

### Opciones actuales que conviene revisar

Buscar mejoras también es comprobar que lo que ya hay no resta:

| Opción | Qué comprobar |
|---|---|
| Núcleos siempre despiertos y OpTicXit Power plan | En los Ryzen X3D con dos bloques de núcleos, el driver de AMD aparca uno para que el juego use el que tiene más caché. Dejarlos todos despiertos puede bajar los FPS. Hoy no se detecta ese caso |
| Desactivar el modo de juego | Ese mismo reparto de núcleos depende del modo de juego. Conviene avisar en esos procesadores |
| Reposo del procesador desactivado (en el plan) | Más calor puede significar menos turbo. Medir en portátiles y en equipos que ya van calientes |
| Optimizaciones de pantalla completa desactivadas (en Seguro) | Con DirectX 12 no suele aportar, y va en dirección contraria a la idea de juegos en ventana |
| MPO desactivado (en Seguro) | Corrige parpadeos, pero quien no los tiene puede perder latencia baja y sincronización variable en ventana. Comprobar también si sigue funcionando en 24H2 y posteriores. Quizá debería ser solo a mano |
| Algoritmo de Nagle | Solo afecta a TCP; la mayoría de juegos en línea usan UDP |

### Cómo añadir una opción

1. Buscar la fuente oficial y el valor de fábrica.
2. Crear su YAML en `catalog/<categoría>/`, con textos en español e inglés, riesgo, qué se pierde y cómo se deshace.
3. Dejarla sin perfil (`profiles: []`): entra solo en el catálogo hasta que el autor apruebe otra cosa.
4. Pasar las pruebas y regenerar `docs/catalogo-revision.md` (`OpTicX.Build.exe --review`), este documento (`--docs`), los playbooks (sin argumentos) y la web.
5. Medir el antes y el después en un PC real, y cambiar la evidencia de «pendiente» al resultado.
