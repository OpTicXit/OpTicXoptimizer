# 2. Competitivo

[← Seguro](1-seguro.md) · [Comparativa](README.md) · Siguiente: [Extremo →](3-extremo.md)

**Para quién:** un PC gaming que también se usa para navegar, estudiar o trabajar.
**Idea:** todo lo de **Seguro**, más quitar **servicios, apps y ahorros de energía que no sirven para jugar**. Se pierden funciones, pero ninguna de seguridad.
**¿Uso diario?** Sí.

## Qué añade a Seguro

Origen: **D** = ya en el diseño · **C** = ya en el catálogo · **M** = visto en MiniOS · **N** = nuevo (propuesta).

| Grupo | Qué hace | Qué pierdes | Riesgo | Origen |
|---|---|---|---|---|
| Impresión | Desactiva la cola de impresión (`Spooler`). | **No podrás imprimir** ni usar "Imprimir en PDF". | Bajo | D, C |
| Servicios que no se usan para jugar | Fax, Mapas (`MapsBroker`), modo demo de tienda (`RetailDemo`), mensajes WAP (`dmwappushservice`), informe de errores (`WerSvc`). | Fax, mapas sin conexión, enviar informes de error a Microsoft. | Bajo | D, N |
| Telemetría completa | Desactiva el servicio de telemetría (`DiagTrack`) y su registro de arranque. | Nada funcional. Microsoft deja de recibir diagnósticos. | Bajo | M |
| Ahorro de energía de CPU | Núcleos siempre despiertos (sin *core parking*). | Más consumo y temperatura en reposo. **Aviso en portátiles.** | Medio | D |
| Ahorro de energía USB y PCIe | Sin suspensión selectiva USB ni ahorro de enlace PCIe. Evita cortes de ratón, teclado o mando. | Más consumo. **Aviso en portátiles.** | Bajo | D |
| Ahorro de energía de red | La tarjeta de red no entra en ahorro. | Más consumo. **Aviso en portátiles.** | Bajo | D |
| Prioridad del programa activo | `Win32PrioritySeparation=0x26`: más tiempo de CPU para la ventana activa (el juego). | Descargas y otras tareas de fondo van algo más lentas mientras juegas. | Bajo | D |
| Resolución del temporizador | `GlobalTimerResolutionRequests=1`: en Windows 11, el temporizador fino que pide un juego vuelve a valer para todo el sistema. | Algo más de consumo. | Bajo | D, M |
| Opciones de energía ocultas, visibles | Muestra en "Opciones de energía → Configuración avanzada" **todos** los ajustes que Windows esconde (atributo `Attributes=2`, como `powercfg -attributes … -ATTRIB_HIDE`). Solo cambia la visibilidad, no los valores. Detalle en [Energía avanzada](energia-avanzada.md). | Nada. Esa ventana tiene más opciones. | Bajo | N |
| Ajustes de energía avanzados (seleccionados) | Configura solo los que importan para jugar (ver la lista en [Energía avanzada](energia-avanzada.md#ajustes-que-configuran-los-perfiles)): impulso del procesador, preferencia de rendimiento, USB 3 sin ahorro de enlace, hubs USB sin suspensión. **En portátiles solo se tocan los valores "enchufado"**; los de batería quedan como estaban. | Más consumo y temperatura. **Aviso en portátiles.** | Bajo–medio | N |
| Hibernación | `powercfg /h off`: libera varios GB de disco. | Hibernar y el **inicio rápido**. **Aviso en portátiles.** | Bajo | M |
| Aceleración del ratón | Quita "mejorar la precisión del puntero" (`MouseSpeed=0`, umbrales a 0). Movimiento 1:1. | Cambia la sensación del ratón; hay que acostumbrarse. | Bajo | M |
| Último acceso NTFS | `NtfsDisableLastAccessUpdate=1`: el disco no escribe la fecha de último acceso en cada lectura. | Algunos programas de copia o limpieza usan esa fecha. | Bajo | M |
| Copilot, Chat, Cortana y búsqueda web | Directivas `TurnOffWindowsCopilot`, `ChatIcon=3`, `AllowCortana=0`, sin sugerencias web en Inicio. | Copilot, Chat de Teams en la barra y resultados de Bing en Inicio. | Bajo | M |
| Apps preinstaladas | Quita Clipchamp, Noticias, Tiempo, Solitario, Sugerencias, Centro de opiniones, Mapas, To Do, Teams personal, Family. **Mantiene** la Tienda, Xbox, Game Pass, Fotos, Calculadora, Bloc de notas, Paint, Terminal y Recortes. | Esas apps. Se reinstalan desde la Tienda. | Bajo | D |

## Qué **no** toca

Defender, SmartScreen, UAC, Windows Update, las protecciones del procesador, Xbox y Game Pass, Wi-Fi y Bluetooth.
