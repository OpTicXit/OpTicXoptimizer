# OpTicX: nuevo estilo (referencias) y guía para usuarios nuevos

Fecha: 2026-12-07. Sigue al rediseño del plan 9 (`2026-12-05-opticx-redesign-design.md`). La estructura de páginas no cambia; cambia el aspecto de todas y se añade una guía.

## Por qué

El usuario mandó 8 referencias (IQON, LaunchNext, driver de ratón, JINSHI Overclocker, JINSHI Tweaks, G-Helper, Adamx, Simply Tweaks+) de cómo quiere que se vean el menú y todas las opciones. También pidió una guía completa para quien abre la app por primera vez.

## Objetivos

1. **Base visual.** Fondo casi negro con un toque violeta y el violeta como acento principal. Tarjetas redondeadas con un borde fino, y textos con más contraste en títulos y etiquetas en mayúsculas pequeñas (estilo JINSHI). Todo sale de `Theme/Colors.xaml` y `Theme/Theme.xaml`, así que las vistas cambian sin tocarlas una a una.
   - Fondo `#0B0A12`, barra lateral `#100E1A`, tarjeta `#15131F`, tarjeta elevada `#1C1A29`.
   - Borde `#2A2640`.
   - Acento `#7C5CFF` y acento claro `#A18BFF`.
   - Texto `#F3F1FA` y texto secundario `#9A96AE`.
   - Los colores de estado no cambian.
   - El degradado de marca queda solo en el logo y en el medidor.
2. **Barra lateral por secciones** (JINSHI), con una etiqueta pequeña en mayúsculas sobre cada grupo:
   - GENERAL: Inicio, Perfiles.
   - OPTIMIZAR: Catálogo, Energía, Drivers.
   - HARDWARE: Overclock, Ratón.
   - Abajo del todo: Ajustes y «Buscar actualizaciones».
   - La fila activa tiene un fondo violeta suave y una barra a la izquierda. En modo compacto se ocultan las etiquetas de sección.
3. **Inicio** (IQON y JINSHI):
   - CPU, GPU, RAM y disco en tarjetas con un arco de rayitas que se colorea según el valor: temperatura cuando la hay y, si no, el uso.
   - A la derecha, un panel «Tu equipo» con procesador, gráfica, RAM y Windows.
   - Las 4 herramientas (limpieza, procesos, inicio y temperatura) siguen debajo.
4. **Catálogo y Energía** (Adamx y Simply Tweaks): cada ajuste en una fila con título, descripción, etiqueta de riesgo e interruptor a la derecha. Las cabeceras de grupo van en mayúsculas pequeñas con icono.
5. **Perfiles** (G-Helper y JINSHI Tweaks): botones grandes con icono por perfil, y el perfil activo con borde violeta.
6. **Drivers** (G-Helper): tabla con tipo, nombre, fecha y versión, y la versión en color según su estado (verde, ámbar o rojo), con una leyenda abajo.
7. **Ratón** (driver de ratón):
   - Un ratón dibujado en vector con sus botones numerados y líneas que llevan a cada uno. Al pulsar un botón en la prueba, su número se ilumina.
   - Un anillo de Hz con 125, 250, 500 y 1000 Hz, o más, que marca la frecuencia medida.
   - Barras de DPI solo como referencia visual de la sensibilidad actual de Windows. No se escriben DPI en el ratón.
8. **Guía para usuarios nuevos.**
   - Un recorrido de unos 10 pasos que se abre solo la primera vez que se arranca la app: después de la bienvenida del playbook si esta aparece, o directamente si no.
   - Cada paso abre la página real y muestra una tarjeta abajo a la derecha con un título y 2 o 3 frases, el contador «3 de 10» y los botones «Atrás», «Siguiente» y «Saltar guía».
   - Al terminar o saltarla, se guarda que ya se vio. En Ajustes, «Ver la guía otra vez» la vuelve a abrir.
   - Los pasos son: bienvenida, Inicio, Perfiles, Catálogo, Energía, Drivers, Overclock, Ratón, deshacer (Restaurar todo y el registro), y Ajustes y actualizaciones.
   - Todos los textos en español y en inglés, escritos por nosotros.

## No objetivos

- No hay páginas nuevas ni funciones nuevas. No cambia nada del motor, del catálogo ni del playbook.
- No se añaden sensores nuevos: el arco usa lo que ya leen los sensores, y sin dato muestra el uso.
- No se añaden paquetes NuGet ni fuentes externas. Los iconos son de Segoe Fluent o MDL2, que trae Windows.

## Anti-objetivos

- Que una vista deje de funcionar o pierda un botón: el smoke test y los 1110 tests tienen que seguir pasando.
- Que la guía bloquee la app: siempre se puede saltar y nunca aplica nada.
- Copiar logos, nombres o arte de las referencias: solo se toma la idea de cómo se reparte la pantalla.

## Enfoques considerados

- **A. Tema central más retoques por vista (elegido).** Se cambian los colores y estilos compartidos, y después cada vista donde la referencia pide otra disposición (Inicio, Ratón, Perfiles, barra lateral). Es el menor cambio que llega a todas las pantallas.
- B. Rehacer cada vista desde cero. Da más control, pero es mucho más código y más riesgo de perder funciones ya probadas.
- C. Solo cambiar los colores. Es barato, pero no da las secciones, los arcos, el ratón dibujado ni los botones grandes que piden las referencias.

## Cómo se construye (decidido)

- La guía es un `GuideViewModel` con una lista de pasos (página, clave del título, clave del texto) y los comandos Next, Back y Skip. Se marca como vista con un archivo en la carpeta de datos de la app, igual que el marcador de bienvenida, y se prueba con tests xUnit.
- La tarjeta de la guía es un overlay en `MainWindow`, igual que la bienvenida.
- El arco de rayitas sale del `RingGauge` actual, con un modo de rayitas: no se crea otro control.
- El ratón es un `Path` de XAML dentro de `MouseTestView`.

## A criterio de quien lo construye

Los tamaños exactos, los iconos de cada sección, los colores del arco según el valor y el texto final de la guía, siempre dentro de las reglas de arriba.
