# Estructura según las referencias — plan

> Ejecución: nativa, un revisor final.

**Spec:** docs/specs/2026-12-08-opticx-structure-design.md

**Tech:** C# net48 WPF MVVM, xUnit.
- Tests: `dotnet test tests/OpTicX.Engine.Tests`.
- Capturas: `OPTICX_SCREENSHOTS=1 dotnet test --filter ScreenshotRender`.

## Restricciones globales
- Ningún botón existente desaparece, salvo la fila de navegación «Herramientas» de Inicio, que repite el menú.
- Textos en Strings.es.xaml y Strings.en.xaml con las mismas claves.

## Foco de la revisión
- Ventana de 1024x640: el menú, ahora más largo, hace scroll y el pie no tapa las entradas.
- Menú plegado a mano y luego ventana ancha: sigue plegado hasta que el usuario lo despliegue.
- Catálogo sin cargar (IsLoaded=false): las páginas «Próximamente» no abren; la barra de estado no falla.
- «Revertir todo» desde la barra de estado pide confirmación; cancelar no hace nada.
- Cambio de idioma en una página «Próximamente»: los textos cambian.

### Task 1: Menú y páginas «Próximamente»
- `Page` gana Network, Privacy, Services, Debloat, Monitor, Bios, Cleanup, Diagnostics, Log.
- Nuevo `SoonViewModel(Page page)` con `Section`, `Title` y `Body` desde las claves `Soon.<Page>.*` y `Nav.Section.*`; nueva vista `SoonView`.
- `MainViewModel.CurrentContent` devuelve un `SoonViewModel` en caché para esas páginas.
- Etiqueta «PRONTO» en el menú.
- Botón de plegar: `MainWindow.UserCompact` alterna; `IsCompact = UserCompact || ancho < 1200`.
- Tests:
  - todas las páginas «Próximamente» dan un SoonViewModel;
  - el smoke test encuentra las nuevas entradas.

### Task 2: Encabezado, barra de estado y tarjeta del menú
- Estilo `PageEyebrow`, puesto encima de cada `PageTitle`.
- `MainViewModel`:
  - `AppliedCount`, `TotalCount` y `StatusText`, que se recalculan cuando cambia el estado de una fila;
  - `ActiveProfileText`;
  - `RevertAll`, que delega en `Settings.RevertAll`.
- Barra de estado como fila nueva de la columna derecha.
- Tests: StatusText con 0 y con N aplicados.

### Task 3: Catálogo
- Grupos como una sola tarjeta con filas y separadores.
- Filtros en una fila: el buscador, un ComboBox ligado a `Filter`, el perfil y los botones existentes compactados.

### Task 4: Inicio y Perfiles
- Inicio: se quita la fila de navegación de Herramientas y «Tu equipo» pasa a franja «Sistema» con 4 celdas.
- Perfiles: UniformGrid de 2 columnas, botón grande por tarjeta y panel del equipo a la derecha.

### Task 5: Resto de páginas, capturas, revisión y commit
