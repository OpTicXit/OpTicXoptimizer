# Perfiles de OpTicXoptimizer

> **Estado:** aprobado por el autor el 30/11/2026 y recogido en el diseño (`docs/specs/2026-11-23-opticxoptimizer-design.md`, sección 5.4). Estas fichas son la referencia para escribir el catálogo. Antes de publicar, el autor revisa la lista final de funciones y sus textos ES/EN.

## La escalera

Cada perfil incluye **todo lo del anterior** y añade un escalón. En cualquier perfil, el usuario puede desmarcar lo que no quiera antes de aplicar.

| # | Perfil (ES / EN) | Para quién | Qué añade | Qué pierdes (resumen) | ¿Para uso diario? |
|---|---|---|---|---|---|
| 1 | [Seguro / Safe](1-seguro.md) | Cualquiera, también portátiles y PCs de trabajo | Ajustes de juego sin pérdidas: Game DVR, MMCSS, red, energía, anuncios | Casi nada: grabar clips con la Barra de juegos y las sugerencias de Windows | Sí |
| 2 | [Competitivo / Competitive](2-competitivo.md) | PC gaming que también se usa para todo lo demás | Quita servicios, apps y ahorros de energía que no sirven para jugar. Muestra las opciones de energía ocultas | Imprimir, fax, mapas, algunas apps, hibernación, Copilot | Sí |
| 3 | [Extremo / Extreme](3-extremo.md) | Jugador competitivo que quiere cada FPS | Quita protecciones del procesador y del núcleo que cuestan rendimiento | Protección frente a ataques avanzados (Spectre/Meltdown, drivers maliciosos), búsqueda rápida | Sí, con cuidado |
| 4 | [Torneo / Tournament](4-torneo.md) | PC dedicado sobre todo a jugar; el usuario no ejecuta cosas raras | Quita las capas de seguridad que gastan recursos: Defender, SmartScreen, avisos de UAC, actualizaciones automáticas. Prepara el PC para periféricos a 8000 Hz | El antivirus y los avisos de seguridad. Windows ya no se actualiza solo. **Tienda y Game Pass siguen funcionando** | Solo si sabes lo que haces |
| 5 | [Hardcore](5-hardcore.md) | PC para benchmarks, LAN u offline, para experimentar | Todo lo que se puede quitar, aunque rompa cosas o no dé rendimiento | UAC completo y Windows Update entero. **La Tienda y Game Pass pueden dejar de funcionar** | No |

Además: [Energía avanzada](energia-avanzada.md), es decir, las opciones de energía ocultas (desde Competitivo) y la pantalla de la app para verlas e investigarlas.

## Si ya tenías otra playbook

OpTicX se instala encima. Corrige el menú de arranque (lo deja en modo estándar y activa el entorno de recuperación de Windows; ese arreglo no se revierte) y al terminar deja unas notas en el escritorio. Al revertir, el PC vuelve a como estaba antes de OpTicX; los cambios de la otra playbook se quedan.

Streaming y edición en el mismo PC → Competitivo (desmarca Clipchamp si lo usas).

## Qué separa Torneo de Hardcore

Pregunta para elegir: **¿Este PC necesita la Tienda o Game Pass, o actualizarse alguna vez?** Sí → Torneo. No → Hardcore.

- **Torneo** quita las protecciones que **consumen recursos**, pero deja el PC **entero**:
  - la Tienda, la app Xbox y Game Pass siguen abriendo;
  - Windows se puede actualizar a mano.
- **Hardcore** quita también lo que **no da rendimiento** o **rompe cosas**: UAC completo, Windows Update entero, páginas de Configuración, lectura de DVD. Es para quien quiere el sistema "pelado" como MiniOS y acepta las consecuencias.
- **Ambos se revierten desde la app.** Muchos cambios necesitan reiniciar para volver: Defender, VBS, mitigaciones, hipervisor y UAC.

## Lo que ningún perfil hace

- Desactivar todos los servicios.
- Borrar registros de eventos o el historial de Defender.
- `useplatformtick`, `EnableActiveProbing=0`, `DisabledComponents=255` (IPv6), `LargeSystemCache`, `MouseDataQueueSize` bajo, prioridad de `csrss`. `useplatformtick` y `LargeSystemCache` están en el catálogo como experimentales, solo a mano.
- Borrar archivos del sistema o cambiar dueños y permisos de carpetas de Windows.
- Desactivar RSS u offloads de red.
- Saltarse la Protección contra alteraciones de Defender: la apaga el usuario a mano.
- Desbloqueos de firmware de GPU (como gpu-unlock), aplicaciones UEFI, o cualquier cosa que exija desactivar Secure Boot. Rompen los anticheats que lo exigen y pueden hacer que BitLocker pida la clave de recuperación.
- **Wi-Fi y Bluetooth:** solo en la app, como interruptores. Nunca en un perfil.
