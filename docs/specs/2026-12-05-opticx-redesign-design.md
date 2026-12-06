# Rediseño de OpTicX: identidad visual, interfaz y fondo de pantalla (planes 9–11)

Fecha: 2026-12-05. Origen: el documento del autor "Rediseño completo de OpTicX — premium PC optimizer" (secciones 1–15), sus cuatro imágenes de referencia y la conversación del 2026-12-05.

## Intención
OpTicX ya funciona: el motor, el catálogo, los perfiles y la playbook están probados (868 tests y una primera instalación real en el Athlon Silver 3050U). Lo que falta es que **parezca un programa comercial de pago**, con una identidad propia y reconocible en la app, en el instalador y en el escritorio. El autor lo pide así: "una versión completamente renovada", "no ocho pantallas idénticas con diferentes títulos", y sin perder ni simular ninguna función.

## Objetivos
1. **Sistema visual:** paleta, tipografía, espaciado, sombras, animaciones y componentes reutilizables, todo en el tema de la app.
2. **Las 8 pantallas rediseñadas**, cada una distribuida según su función, sobre la lógica que ya existe.
3. **Marca propia:** el isotipo "Cristal X", el logotipo, sus variantes y el icono de Windows.
4. **Fondo de pantalla oficial** en 4K, QHD y Full HD.
5. **El fondo en la playbook**, reversible, con "Restaurar mi fondo anterior" y una sección "Personalización de Windows" en Ajustes.
6. **Experiencia de bienvenida:** pantalla de carga con el logo y "¡Bienvenido a OpTicX!" la primera vez que se abre la app tras la playbook.

## No objetivos
- No se construyen funciones nuevas de optimización: limpieza de archivos, gestor de procesos, gestor de inicio, ajustes del puntero del ratón, búsqueda de actualizaciones de drivers, lectura de temperaturas. Su interfaz aparece marcada como **"Pendiente"** (sección 7 del autor) y no hace nada. Construirlas sería otro plan.
- No se cambian el motor, el catálogo, los perfiles ni la lógica de la playbook, salvo lo que exige el objetivo 5 y el lector de lecturas en vivo (ver "Decisiones tras la revisión del constructor").
- No hay cuenta de usuario ni inicio de sesión.
- No hay tema claro en la app. El autor pide oscuro; "Apariencia" en Ajustes muestra el tema oscuro como el único disponible.

## Anti-objetivos (fallaría aunque funcione)
- Cualquier número, porcentaje, temperatura o resultado que no salga de una medida real. Por ejemplo, el "92 % de rendimiento" o "memoria liberada 2,8 GB" de las referencias.
- Que el Athlon de 4 GB vaya peor por culpa de la interfaz: animaciones infinitas, desenfoques en vivo o redibujos constantes.
- Perder la accesibilidad actual: `AutomationProperties`, foco con teclado, contraste.
- Usar recursos de terceros en la marca: logos de generadores como ailogomaker.io, fuentes con licencia que no permita su uso en un logotipo, imágenes ajenas.

## Restricciones
- WPF con .NET Framework 4.8 y MVVM. No se añaden dependencias de NuGet para la interfaz.
- Windows 10 19045 y Windows 11, en español y en inglés. Todo texto nuevo va en `Strings.es.xaml` y en `Strings.en.xaml`, redactado por el proyecto.
- Nombre: **OpTicX**, como en el código, la playbook y el instalador. El documento del autor escribe "OpTiCX"; el autor no lo ha cambiado.
- Fuentes del sistema: Segoe UI para el texto y Segoe MDL2 Assets para los iconos, que existen en Windows 10 y 11. No se incluyen archivos de fuentes.
- Las restricciones de los planes anteriores siguen en pie:
  - nada de Atlas se copia;
  - las pruebas nunca tocan el registro real ni el escritorio;
  - las reversiones en bloque solo tocan lo que tiene original guardado;
  - el arreglo del arranque no se revierte.
- Límites de AME Wizard: 4 opciones por página de radio, 2 casillas con línea arriba y abajo, nombre corto y versión de 3 partes.

## Enfoques considerados
- **(1) Cambiar la piel de la app actual. Elegido por el autor.** Tema nuevo con plantillas de controles y componentes reutilizables; cada vista se rediseña sobre su ViewModel. Sin dependencias; el motor y los tests no cambian.
- (2) Biblioteca de interfaz, como WPF-UI o ModernWpf. Descartado: aspecto Fluent genérico, Mica no existe en Windows 10 y añade una dependencia.
- (3) Rehacer la interfaz desde cero. Descartado: arriesga enlaces de datos, accesibilidad y comportamiento ya probados sin ganar nada.
- **Logo:** se presentaron tres conceptos (A Cristal X, B Hexágono veloz, C Anillo OX). **El autor eligió A.**
- **Origen de las imágenes:** dibujadas en vectores por Claude, a elección del autor. No hay herramienta de imágenes generadas, así que el fondo será abstracto y geométrico, no fotorrealista.

## 1. Sistema visual

### Paleta (del autor, literal)
| Uso | Color |
|---|---|
| Fondo principal | `#080D1B` |
| Fondo secundario (barra lateral, barra superior) | `#0D1630` |
| Tarjetas | `#111B32` |
| Superficies elevadas (hover, menús, diálogos) | `#172442` |
| Azul principal | `#168BFF` |
| Cian | `#08C9F5` |
| Violeta | `#7655F7` |
| Éxito | `#16D995` |
| Advertencia | `#FFC857` |
| Error | `#FF5575` |
| Texto principal | `#F4F7FF` |
| Texto secundario | `#9EABC7` |

- Degradado de marca: cian → azul → violeta, en diagonal. Se usa en el botón principal, el medidor circular, el indicador de sección activa y el logo. Nunca en fondos grandes.
- "Cristal": las tarjetas son `#111B32` al 85–90 % de opacidad, con un borde de 1 px de azul al 25 % y un brillo de 1 px más claro en el borde superior. Llevan un degradado muy suave de `#172442` a `#111B32` de arriba abajo. No hay desenfoque en vivo, porque WPF no lo tiene barato.
- Sombras: `DropShadowEffect` solo en elementos elevados (diálogos, menús, notificaciones), nunca en listas largas.

### Tipografía y medidas
- Segoe UI. Títulos de página de 24 px semibold, títulos de tarjeta de 16 px semibold, texto de 13–14 px y textos secundarios de 12 px.
- Espaciado en múltiplos de 4. Radio de 12 en tarjetas y de 8 en controles.

### Componentes reutilizables (estilos o `UserControl` en `OpTicX.App`)
- Tarjeta.
- Botón principal (con degradado), secundario (con borde) y de peligro.
- Interruptor, deslizador, casilla, radio, lista desplegable y caja de texto con buscador.
- Barra de desplazamiento fina.
- Etiqueta de estado: Aplicada (verde), No aplicada (gris), Parcial (amarillo), Revertida por Windows (amarillo), No compatible (gris tenue), Error (rojo).
- Insignia de riesgo: bajo, medio o alto, con color y también texto, nunca solo color.
- Medidor circular animado.
- Barra de progreso.
- Mini gráfica de línea, para valores en vivo que ya se midan.
- Panel de información.
- Alerta en línea.
- Diálogo de confirmación, que sustituye a los `MessageBox` actuales con el mismo comportamiento.
- Tooltip.
- Notificación emergente (toast) dentro de la app.
- Marca **"Pendiente"**: tarjeta atenuada con la etiqueta, sin comando, con `AutomationProperties.Name` que lo diga.

### Animaciones
- Cambio de página: fundido con un pequeño desplazamiento de unos 150 ms. Las tarjetas aparecen con un escalonado corto.
- Hover y pulsación en botones y tarjetas, de unos 100 ms.
- El medidor y las barras se animan solo cuando cambia su valor.
- Al aplicar o revertir, la etiqueta cambia con una transición corta y sale un toast con el resultado real.
- **Nada se anima en bucle.** Si Windows tiene las animaciones desactivadas (`SystemParameters.ClientAreaAnimation`), la app no anima.

## 2. Estructura global

### Ventana
- Marco propio con `WindowChrome`: barra de título integrada y botones de minimizar, maximizar y cerrar con el estilo nuevo.
- Se conserva arrastrar, encajar a los lados y el doble clic para maximizar.
- Tamaño inicial de 1280×760 y tamaño mínimo de 1024×640, que caben en 1366×768 con la barra de tareas.

### Barra lateral
- Arriba, el isotipo y "OpTicX".
- Las 8 entradas de siempre (Inicio, Catálogo, Perfiles, Energía, Drivers, Overclock, Ratón, Ajustes), cada una con un icono de Segoe MDL2. La entrada activa lleva una barra con el degradado a la izquierda y un fondo suave.
- Abajo, la versión.
- Por debajo de 1200 px de ancho se pliega a solo iconos, con tooltip.

### Barra superior
- **Buscador:** busca funciones del catálogo por nombre. Al pulsar Intro o elegir un resultado, abre Catálogo con ese texto en su filtro.
- **Estado del sistema:**
  - "Estable" (verde) si no hay errores ni funciones revertidas por Windows;
  - "Revisar" (amarillo) si Windows revirtió alguna;
  - "Error" (rojo) si alguna está en error.
  - Sale de los recuentos que ya calcula Inicio.
- **Notificaciones:** campana con el número de funciones revertidas por Windows y de errores. Al pulsarla, abre Catálogo con ese filtro. No hay notificaciones inventadas.
- **Engranaje:** abre Ajustes.
- No hay perfil de usuario, porque esa función no existe.

## 3. Pantallas
Cada pantalla tiene su propia distribución. Lo que ya existe se conserva con la misma lógica y solo se reorganiza.

### Inicio
- **Saludo:** "¡Hola, {nombre}!" con el nombre de la cuenta de Windows, y debajo una frase según el estado (estable, revisar o error).
- **Tarjeta principal:**
  - El medidor circular muestra **las funciones del perfil actual que están aplicadas: X de Y**, como fracción y porcentaje. Esa es la única fórmula real disponible, y la tarjeta dice qué mide.
  - Al lado, los recuentos que ya existen: aplicadas, no aplicadas y revertidas por Windows.
  - El botón **"Optimizar ahora"** abre la revisión del perfil actual. Es el `ReviewViewModel` que ya existe: aplica lo que falta, con confirmación y casillas.
  - Si no hay perfil, el botón lleva a Perfiles.
- **Información del sistema:**
  - edición, versión y build de Windows;
  - procesador (`CpuInfo`: nombre y núcleos) con su uso en vivo y mini gráfica;
  - RAM total y disponible en vivo, con mini gráfica;
  - tarjeta gráfica (nombre por WMI) con su uso en vivo si Windows lo publica;
  - unidad C: con espacio usado y libre.
  - La temperatura aparece como "Pendiente".
- **Herramientas:** accesos a Catálogo, Perfiles, Energía, Drivers, Overclock y Ratón. Limpieza de archivos, gestor de procesos y gestor de inicio aparecen como "Pendiente".
- **Almacenamiento:** anillo o barra de C: (usado y libre), más la lista de las demás unidades fijas.
- **Actividad reciente:** las últimas 5 operaciones de la app (aplicar, revertir, cambio de perfil, instalación) con fecha, hora y resultado, leídas del registro propio de la app. Si no hay ninguna, lo dice.
- **Pie:** el plan de energía activo y "Todo en orden" o el estado real.

### Catálogo: "Centro de optimización"
- Encabezado con título y descripción del autor.
- Buscador, filtros (Todas, Aplicadas, No aplicadas, Riesgo alto, más "Revertidas por Windows" y "Error", que usan la campana y el estado) y selector de categorías.
- Las categorías son **las 9 reales del catálogo** (Aplicaciones, Gaming, Entrada, Red, Energía, Privacidad, Seguridad, Servicios, Sistema), cada una con su icono. No se inventan las 6 de la propuesta.
- Cada función es una tarjeta con:
  - nombre, descripción, icono de su categoría, etiqueta de estado e insignia de riesgo;
  - botón Aplicar o Revertir y "Más información" (qué hace, desventaja, evidencia, como ahora).
  - La confirmación es la de siempre para las funciones de riesgo.
- Las acciones en bloque que ya existan conservan su sitio.

### Perfiles: "Perfiles de rendimiento"
- Los **5 perfiles reales**: Seguro, Competitivo, Extremo, Torneo y Hardcore. Los 4 que propone el documento no existen y no se crean.
- Cada perfil es una tarjeta con:
  - icono propio, descripción, beneficios y número de funciones;
  - la etiqueta "Activo" si es el actual;
  - **"Activar perfil"**, que abre la revisión;
  - **"Personalizar"**, que abre la misma revisión con todas las casillas visibles para desmarcar.
- Debajo, la sección "Qué cambiará". Al seleccionar un perfil lista sus funciones por categoría, con las que se aplicarán y las que se revertirán respecto al perfil actual, calculadas con la misma lógica que la revisión.

### Energía: "Administración de energía"
- **Plan actual:** nombre, estado y si es el plan OpTicX.
- **Planes disponibles**, como tarjetas para cambiar entre ellos: Equilibrado, Alto rendimiento, Máximo rendimiento (si existe), Ahorro y el plan OpTicX. Son los mismos datos que hoy.
- **Configuración avanzada:** la lista actual de ajustes de energía, agrupada (suspensión, procesador, pantalla, ahorro) y con los mismos controles reestilizados.
- **Estado de alimentación:** batería o corriente, con lo que `PowerStatus` ya lee.
- Recomendaciones con las notas que ya existen (`PowerNotes`). No hay porcentajes de ahorro.

### Drivers: "Centro de controladores"
- Tarjetas resumen con el número de drivers por estado.
- Lista agrupada por las categorías que ya calcula `DriverClassifier`.
- Cada driver muestra dispositivo, fabricante, versión, fecha, tipo y estado, con los estados reales: En uso, de Windows, Versión antigua y Sin usar.
- No hay estado "Disponible para actualizar", porque no se buscan actualizaciones. "Buscar actualizaciones" aparece como "Pendiente".
- Las acciones que ya existen (copia de seguridad, quitar paquetes sin usar, notas por tipo y marca) se conservan con el estilo nuevo.
- "Abrir ubicación del controlador" se añade solo si la ruta del paquete ya se lee. Si no, se omite.

### Overclock: "Control avanzado de hardware"
- **Paneles de procesador, gráfica y memoria** con lo que ya se lee (modelo, núcleos, capacidad y velocidad de la RAM) y las lecturas en vivo (uso de CPU y GPU, RAM disponible), con mini gráficas.
- Las temperaturas y las frecuencias actuales aparecen como "Pendiente". Los valores de reloj que muestra el control de Afterburner son sus ajustes, no lecturas en vivo.
- **El control de la GPU vía Afterburner sigue tal cual**, con sus advertencias, comprobaciones y confirmación, y la guía de BIOS y las comprobaciones de memoria también. Esta sección sí tiene funciones reales, así que no se convierte en solo monitoreo.

### Ratón: "Centro de configuración del ratón"
- Tarjeta principal con un dibujo de ratón en vectores y la **prueba de frecuencia de sondeo que ya existe**.
- Velocidad del puntero, precisión, líneas por movimiento de rueda e intercambio de botones aparecen como tarjetas "Pendiente". Hoy no se leen ni se escriben.

### Ajustes
- **General:** idioma. "Inicio de la aplicación" y "Comportamiento de la ventana" aparecen como "Pendiente".
- **Apariencia:** tema oscuro (el único). El acento es fijo, el de la marca.
- **Aplicación:** versión, "Acerca de OpTicX" y el registro de diagnóstico (el `OpenLog` actual). "Buscar actualizaciones" aparece como "Pendiente".
- **Seguridad:** cómo funcionan las confirmaciones y advertencias de riesgo (informativo), y "Revertir todo" y la desinstalación, si ya viven aquí o en Catálogo.
- **Sistema:** si la app corre como administrador, la build de Windows y las carpetas de datos.
- **Personalización de Windows** (plan 11, sección 5).

## 4. Marca (plan 10)

### Isotipo "Cristal X"
- Un rombo dividido por las líneas que unen los puntos medios de lados opuestos, lo que da **cuatro rombos más pequeños**. Cada uno se encoge hacia su propio centro (factor de unos 0,86), y el hueco entre ellos forma una X.
- Facetas:
  - arriba, cian `#08C9F5`;
  - derecha, azul `#168BFF`;
  - abajo, violeta `#7655F7`;
  - izquierda, azul profundo `#1F5FE0`.
- En la versión principal, cada faceta lleva un bisel: el borde superior más claro y el inferior más oscuro, para dar sensación de cristal. En tamaños de 24 px o menos se usa la versión plana, sin biseles.

### Logotipo
- El isotipo a la izquierda y **"OpTicX"** a la derecha.
- Las letras se dibujan como trazados propios, geométricos y de grosor uniforme, sin usar ninguna fuente, para que no haya dudas de licencia.
- La "X" final lleva el degradado de marca; el resto va en texto principal o en `#080D1B` sobre fondo claro.

### Variantes y archivos (`assets/brand/`)
- Variantes: logo principal, isotipo, monocromo (blanco y negro), versión para fondo oscuro y versión para fondo claro.
- Original en XAML vectorial (`Geometry` y `DrawingImage`) y SVG equivalente.
- **Las herramientas de build generan los PNG desde ese mismo original**, con fondo transparente y en 16, 24, 32, 48, 64, 128, 256 y 512 px, más el **`OpTicX.ico`** multitamaño (16, 20, 24, 32, 40, 48, 64 y 256).
- Un `README` en esa carpeta documenta dónde se usa cada archivo.

### Dónde se usa
- Barra lateral.
- Icono de la ventana y de la app (`ApplicationIcon`).
- Accesos directos que crea el instalador: usan el icono del ejecutable.
- Pantalla de carga: `SplashScreen` de WPF con el PNG del logo.
- Bienvenida y diálogos propios.
- La playbook, si `playbook.conf` admite un logo o icono; lo comprueba quien lo construya.

## 5. Fondo de pantalla (planes 10 y 11)

### Diseño
- Fondo `#080D1B` con un degradado radial muy suave de `#0D1630` hacia abajo a la izquierda.
- A la derecha, ocupando el tercio derecho y algo más, **facetas de cristal grandes** derivadas del isotipo: rombos y triángulos en los tonos de la marca, con poca opacidad, biseles de luz y alguna arista fina de luz cian.
- Unas pocas partículas y líneas de energía muy tenues que convergen hacia las facetas.
- **El centro y la mitad izquierda quedan oscuros y tranquilos** para que se lean los iconos del escritorio. Sin texto, sin logotipo y sin marcas de agua.
- Composición pensada en 16:9 pero segura en 16:10 y 21:9: lo importante queda dentro del área central de 4:3 desplazada a la derecha.

### Producción
- Se dibuja una vez en XAML vectorial (`assets/brand/wallpaper.xaml`).
- Las herramientas de build lo renderizan con `RenderTargetBitmap` a 3840×2160, 2560×1440 y 1920×1080, en PNG o JPEG de calidad 95, lo que pese menos sin bandas visibles.
- Desenfoques y brillos se calculan en el render, no en vivo.

### En la playbook (plan 11)
- **Opción:** casilla "Poner el fondo de OpTicX", marcada por defecto, en una página de la playbook que respete el límite de 2 casillas.
- **Cuándo:** solo en `--finish`, es decir, cuando la instalación terminó. Si alguna acción anterior se detuvo con error, AME Wizard no llega a `--finish`, así que el fondo no cambia.
- **Copia del fondo anterior** (antes de cambiar nada):
  - los valores de `HKCU\Control Panel\Desktop` (`WallPaper`, `WallpaperStyle`, `TileWallpaper`);
  - **una copia del archivo de imagen en uso** (`TranscodedWallpaper`) en la carpeta de datos de OpTicX, porque el original puede borrarse.
  - Si el fondo anterior era una presentación de diapositivas o Windows Spotlight, se guarda lo que se pueda y la restauración lo avisa.
- **Aplicar:**
  1. Copiar los tres tamaños a la carpeta de datos de OpTicX, que las actualizaciones de la app no tocan.
  2. Elegir el tamaño que iguale o supere la resolución de la pantalla principal (si ninguno la alcanza, el 4K).
  3. Ponerlo con `SystemParametersInfo(SPI_SETDESKWALLPAPER)` en modo Rellenar (`WallpaperStyle=10`).
- **Si falta el archivo o algo falla:** no se cambia el fondo, se anota en el registro y las notas del escritorio lo dicen. Nunca se informa de éxito si falló.
- **Las notas del escritorio** ganan una línea: fondo aplicado, no aplicado (casilla desmarcada) o error.
- **Persistencia:** el fondo vive en la carpeta de datos y Windows lo recuerda tras reiniciar.
- **Revertir todo y la desinstalación restauran el fondo anterior** si hay copia, igual que el resto de cambios con original guardado. El fondo se guarda como original con el mismo mecanismo de copias de seguridad que ya existe.

### En la app: Ajustes → "Personalización de Windows"
- Vista previa del fondo oficial.
- Estado: fondo de OpTicX activo, otro fondo o copia anterior disponible.
- Resolución de la pantalla y tamaño que se usaría.
- **"Aplicar fondo de OpTicX"**, con la misma lógica que la playbook (copia antes y luego aplica).
- **"Restaurar mi fondo anterior"**, desactivado si no hay copia.
- **"Conservar mi fondo personalizado"**: si está activa, ni la app ni una nueva ejecución de `--finish` cambian el fondo. Se guarda en la configuración de la app y la CLI la respeta.

## 6. Bienvenida (plan 11)
- **Pantalla de carga:** el logo (`SplashScreen`) mientras la app arranca.
- `--finish` deja una marca en la carpeta de datos. **La primera vez que se abre la app** con esa marca, se muestra un panel "¡Bienvenido a OpTicX!" con:
  - el perfil instalado;
  - el resultado real (funciones aplicadas, omitidas y errores; arreglo del arranque; fondo);
  - accesos a Explorar optimizaciones (Catálogo), Personalizar Windows (Ajustes), Estado del sistema (Inicio) y Ver notas de instalación.
- Luego la marca se borra.
- **Si hubo errores o el arreglo del arranque falló,** el panel no dice "tu sistema está optimizado". Dice lo que pasó y dónde verlo.
- AME Wizard dibuja sus propias pantallas: lo único que se personaliza ahí es lo que admita `playbook.conf` (nombre, descripción, logo). No se promete una pantalla de instalación propia.

## 7. Distribución y resoluciones
- Se prioriza 1920×1080, 1600×900 y 1366×768, y también la ventana mínima de 1024×640.
- Las rejillas se recolocan por ancho (por ejemplo, 3 → 2 → 1 columnas) con paneles que se adaptan, sin cortes, solapes ni barras de desplazamiento horizontales.
- El desplazamiento vertical solo se usa en el contenido de la página, nunca en la barra lateral ni en la superior.
- Escalado de Windows del 100 %, 125 % y 150 %: WPF ya escala, pero se comprueba.

## 8. Pruebas
- Los 868 tests siguen pasando sin cambios en el motor.
- Tests nuevos para la lógica nueva, con datos falsos:
  - el cálculo del medidor (X de Y del perfil);
  - el lector en vivo con contadores falsos: valores, contador que no existe y parada al ocultar la pantalla;
  - el estado global (estable, revisar, error) y el recuento de la campana;
  - la lectura de la actividad reciente;
  - el formato de la información del sistema y del almacenamiento;
  - la búsqueda que abre Catálogo filtrado;
  - "Qué cambiará" en Perfiles, que coincide con la revisión;
  - fondo: copia, aplicación, restauración, "conservar mi fondo", archivo que falta y error de `SystemParametersInfo`, siempre con registro, sistema de archivos y llamada de sistema falsos;
  - la marca de bienvenida y su texto según haya errores o no;
  - la generación de PNG e ICO (tamaños presentes, fondo transparente).
- Las pruebas **nunca** cambian el fondo real, el registro real ni el escritorio.
- **Comprobación visual:** capturas de las 8 pantallas a 1920×1080, 1600×900, 1366×768 y 1024×640, con la app abierta en la máquina de desarrollo solo para mirar, sin aplicar nada.
- **En el PC real:** se añade a `docs/app-smoke-test.md`:
  - instalar la playbook y ver el fondo aplicado y la copia guardada;
  - restaurar el fondo anterior;
  - "Conservar mi fondo";
  - reiniciar y ver que el fondo sigue;
  - la bienvenida;
  - la fluidez en el Athlon.

## 9. Reparto en planes
- **Plan 9: sistema visual y las 8 pantallas.** Incluye la ventana, la barra lateral, la barra superior, los componentes y las tarjetas "Pendiente". Usa un isotipo provisional (el boceto del concepto A) hasta el plan 10.
- **Plan 10: marca y fondo.** Original vectorial, logotipo, variantes, PNG, ICO, `ApplicationIcon`, `SplashScreen`, fondo en 3 tamaños y `assets/brand/README.md`.
- **Plan 11: el fondo en la playbook y la bienvenida.** Casilla de la playbook, `--finish`, copia y restauración, Personalización de Windows, revertir todo y desinstalación, notas y panel de bienvenida.

## Decisiones tras la revisión del constructor
- **Lecturas en vivo (elegido por el autor):**
  - se añade un lector pequeño, solo de lectura, en el motor (`LiveReadings`), con los contadores de rendimiento de Windows y las API que ya se usan: uso de CPU, RAM disponible (`GlobalMemoryStatusEx`), espacio de las unidades fijas (`DriveInfo`) y uso de la GPU (contadores "GPU Engine", si existen; si no, "Pendiente");
  - lee una vez por segundo y **solo mientras Inicio u Overclock estén visibles**; se para al cambiar de pantalla o minimizar;
  - hoy la app solo conoce del procesador el nombre y los núcleos, y de la GPU el nombre: no se muestran frecuencia base ni frecuencia actual;
  - las temperaturas siguen como "Pendiente", porque sin un driver de núcleo no hay una fuente fiable;
  - las mini gráficas guardan los últimos 60 segundos en memoria, sin escribir nada.
- **Dónde vive el fondo** (decisión de Claude):
  - la copia del fondo anterior, su estado y la preferencia "Conservar mi fondo" van en la carpeta **por usuario** (`%LocalAppData%\OpTicXoptimizer`), no en ProgramData, porque son archivos privados del usuario. `--finish` corre como el usuario que instala, así que escribe en su carpeta;
  - los tres fondos oficiales, que no son privados, se copian también ahí;
  - es un mecanismo propio y pequeño (`WallpaperStore`), no `BackupStore`, que guarda valores de registro y no archivos;
  - `--revert-all` y la desinstalación aprenden a restaurarlo.
- **Recursos generados** (decisión de Claude):
  - se **suben al repositorio** los PNG, el ICO y los fondos, ya generados, para que la app compile sin depender del orden de build;
  - `OpTicX.Build` gana un comando `--render-brand` (con WPF y un hilo STA) que los regenera desde el original vectorial, y un test comprueba que lo subido coincide con lo que genera;
  - los fondos van en JPEG de calidad 95 para no inflar la playbook.
- **Casilla del fondo en la playbook** (decisión de Claude):
  - va en una página propia, independiente del perfil, con una sola casilla;
  - `--finish` recibe `--wallpaper` solo si está marcada: dos acciones de `--finish`, cada una condicionada a la opción, sin archivos de marca.
- **"Revertir todo" en la app** (decisión de Claude): se añade un botón en Ajustes → Seguridad que llama a la misma lógica que `--revert-all`, con confirmación. Hoy solo existe en la CLI y en la desinstalación.
- **Actividad reciente** (decisión de Claude):
  - un archivo nuevo, pequeño y solo de añadir (`activity.txt`, una línea por operación con fecha, tipo, función o perfil y resultado), en la carpeta de datos compartida;
  - lo escriben la app y la CLI, así que incluye también las instalaciones de la playbook;
  - `log.txt` no se toca.
- **Marca de bienvenida** (decisión de Claude): va en la carpeta por usuario de quien instaló. Solo ese usuario ve la bienvenida.
- **Medidor de Inicio** (decisión de Claude): Y no cuenta las funciones No compatibles con este equipo.
- **Ajustes compartidos con la CLI** (decisión de Claude): `settings.txt` por usuario, con líneas `clave=valor` (de momento solo `keep-wallpaper`), que leen la app y la CLI.

## Lo que queda a quien lo construya
- Iconos concretos de Segoe MDL2 para cada sección, categoría y perfil.
- Si `playbook.conf` admite logo o icono, y en qué formato.
- PNG o JPEG para el fondo, según el peso sin bandas.
- Las proporciones finas del logotipo y los biseles, dentro de lo descrito.
