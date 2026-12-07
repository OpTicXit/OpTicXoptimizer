# Restyle (referencias) y guía — plan

> Ejecución: nativa (executing-plans), un revisor final.

**Goal:** aplicar el estilo de las 8 referencias a todas las pantallas y añadir la guía de primer arranque.
**Spec:** docs/specs/2026-12-07-opticx-restyle-guide-design.md
**Tech:** C# net48 WPF MVVM, xUnit. Tests: `dotnet test tests/OpTicX.Engine.Tests`. Capturas: `OPTICX_SCREENSHOTS=1 dotnet test --filter ScreenshotRender` → docs/redesign-screens.

## Global Constraints
- Sin paquetes NuGet nuevos; iconos Segoe Fluent/MDL2.
- Ningún botón ni función existente desaparece: los smoke tests de MainWindow siguen pasando.
- Textos es/en propios en Strings.es.xaml / Strings.en.xaml.
- Paleta: fondo #0B0A12, barra #100E1A, tarjeta #15131F, elevada #1C1A29, borde #2A2640, acento #7C5CFF, acento claro #A18BFF, texto #F3F1FA, secundario #9A96AE.

## Review Focus
- Ventana a 1024x640: barra lateral con secciones no se corta (scroll) y las páginas no se solapan.
- Modo compacto de la barra: etiquetas de sección ocultas, iconos alineados.
- Guía con la app sin catálogo cargado (IsLoaded=false): no navega a páginas que no existen; se puede saltar.
- Guía en curso y el usuario navega a mano: la tarjeta sigue y «Siguiente» continúa.
- Marcador de guía vista no escribible: la app no falla.

### Task 1: Paleta y estilos base
Files: Theme/Colors.xaml, Theme/Theme.xaml, Theme/Controls.xaml, Theme/Components.xaml.
- Cambiar valores a la paleta; AccentBrush = acento claro; AccentBackgroundBrush = acento 18 %; Border.Subtle = #2A2640; Card.Fill/Border planos con resalte superior sutil.
- Estilo `SectionLabel` (TextBlock 11px, mayúsculas, espaciado, secundario).
- ThemeTests ajustados a los nuevos valores. Capturas.

### Task 2: Barra lateral por secciones
Files: MainWindow.xaml, Strings.*.xaml (Nav.Section.General/Optimize/Hardware).
- Orden: GENERAL(Inicio, Perfiles) · OPTIMIZAR(Catálogo, Energía, Drivers) · HARDWARE(Overclock, Ratón); Ajustes al pie sobre «Buscar actualizaciones».
- Etiquetas ocultas en compacto; lista en ScrollViewer. Capturas.

### Task 3: Inicio con arcos y panel «Tu equipo»
Files: Controls/RingGauge.cs (propiedad `Ticks` int, 0 = anillo actual), Views/HomeView.xaml.
- Test en ControlsTests: RingGauge con Ticks=40 renderiza sin error y Value se limita a 0–100.
- Tarjetas CPU/GPU/RAM/Disco con arco de rayitas; panel lateral con hardware (datos que HomeViewModel ya expone).

### Task 4: Catálogo, Energía, Perfiles, Drivers
Files: Views/CatalogView.xaml, PowerView.xaml, ProfilesView.xaml, DriversView.xaml.
- Filas título+descripción+riesgo+interruptor; cabeceras de grupo en SectionLabel; perfiles como botones grandes con icono y borde acento en el activo; drivers con versión coloreada y leyenda.

### Task 5: Ratón dibujado
Files: Views/MouseTestView.xaml (+ viewmodel solo si falta una propiedad para el botón pulsado).
- Path vectorial del ratón con 5 marcas numeradas; la marca del último botón pulsado se ilumina; anillo de Hz con segmentos 125/250/500/1000+.

### Task 6: Guía
Files: ViewModels/GuideViewModel.cs (nuevo), MainViewModel.cs, MainWindow.xaml, SettingsView.xaml, SettingsViewModel.cs, Strings.*.xaml, tests/…/App/GuideViewModelTests.cs.
- `GuideViewModel(string markerFile, Action<Page> go, Func<bool> loaded)`; `Steps` (10: Welcome, Home, Profiles, Catalog, Power, Drivers, Overclock, Mouse, Undo→Catalog, Settings); `Index`, `Title`, `Body`, `Counter` ("3 / 10"), `Next`, `Back`, `Skip`, `IsOpen`; `static bool ShouldShow(markerFile)`; terminar/saltar escribe el marcador (errores IO ignorados).
- Tests: abre si no hay marcador; Next navega a la página del paso; Back en el 1º no hace nada; Skip escribe marcador y cierra; con loaded=false no navega salvo Settings; marcador en ruta inválida no lanza.
- MainViewModel: `Guide` se abre al cargar si ShouldShow y no hay Welcome (o al cerrar Welcome). Ajustes: botón «Ver la guía otra vez».

### Task 7: Revisión final, capturas, commit
