# Estructura según las referencias — diseño

Aprobado por el autor (opción A: secciones futuras visibles como «Próximamente»).

## Intención
Los colores ya están bien; ahora la app debe tener la estructura de las referencias (JINSHI Overclocker/Tweaks, Adamx, IQON, Simply Tweaks, G-Helper): marco fijo de ventana, encabezado de página uniforme, páginas agrupadas en tarjetas con filas. Las funciones nuevas de las referencias llegan después, encima de esta base.

## Objetivos
- Menú lateral completo:
  - GENERAL: Inicio, Perfiles
  - OPTIMIZAR: Catálogo, Energía, Red*, Privacidad*, Servicios*, Debloat*
  - HARDWARE: Monitor en vivo*, Overclock, Drivers, Ratón, BIOS*
  - SISTEMA: Limpieza*, Diagnóstico*, Registro*
  - Pie: Ajustes, «Buscar actualizaciones» y un botón para plegar el menú.
- Las entradas con * llevan la etiqueta «PRONTO». Su página muestra el encabezado, un párrafo con lo que hará y nada pulsable. La guía no pasa por ellas.
- Encabezado de página: etiqueta de sección (acento claro, versalitas), título y subtítulo. La acción principal de la página va arriba a la derecha cuando existe.
- Barra de estado al pie del contenido:
  - a la izquierda, el estado: «Sin cambios aplicados» / «N ajustes aplicados»;
  - a la derecha, «Revertir todo» en rojo, con la confirmación existente.
- Tarjeta de estado al pie del menú.
- Catálogo: una tarjeta por grupo con filas separadas por línea fina, y los filtros en una fila (buscador, desplegable de estado, perfil).
- Inicio: se mantienen los arcos; debajo, una franja «Sistema» con procesador, gráficos, memoria y Windows. Se quita la fila de botones «Herramientas» que repite el menú.
- Perfiles: cuadrícula 2×2 con un botón grande por tarjeta y el panel del equipo a la derecha.
- Energía, Drivers, Overclock, Ratón y Ajustes: solo cambian al encabezado nuevo.

## No objetivos
- Ninguna función nueva detrás de las páginas «Próximamente».
- No se quita ningún botón ni función existente; los smoke tests siguen pasando.

## Restricciones
- WPF net48, sin paquetes NuGet nuevos, iconos Segoe MDL2.
- Textos es/en propios.
- Las páginas «Próximamente» no leen ni cambian nada del sistema.

## Enfoques
1. **Elegido:** extender el enum `Page`, con una vista `SoonView` compartida y un estilo `PageEyebrow` añadido a cada vista. La barra de estado y la tarjeta van en MainWindow. Es el cambio más pequeño y conserva el patrón actual.
2. Descartado: un control `PageHeader` que el marco pinte por página. Obliga a mover la lógica de cada cabecera (el saludo de Inicio, las acciones) al marco, y no aporta nada visible.

## Decisiones del constructor
- La tarjeta del pie del menú muestra lo que el marco ya sabe: el perfil activo, los ajustes aplicados («N de M») y el estado del sistema.
  - El overclock y el plan de energía necesitan lecturas que hoy solo hacen sus páginas; quedan para cuando exista «Monitor en vivo».
