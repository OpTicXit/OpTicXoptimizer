# Lista de comprobación del playbook (PC real)

Se prueba en el PC real del autor: un equipo de 4 GB con AMD Athlon Silver. Antes de nada, crea un punto de restauración o una imagen. Marca cada punto y anota las diferencias.

## Carga y páginas

- [ ] El playbook (`.apbx` o carpeta) carga en AME Wizard y las páginas se ven.
- [ ] Orden de los hijos de `CheckboxPage`: TopLine, Options, BottomLine. Se muestran en ese orden.
- [ ] Cuántas casillas caben por página sin desplazarse (el generador usa 6).
- [ ] Los textos largos de `RadioOption` (unos 190 caracteres) se ven completos.
- [ ] `!writeStatus` se acepta, también con `option:`.
- [ ] `log` es un valor válido de `handleExitCodes`.
- [ ] `'!0': halt` es un valor válido de `handleExitCodes` (lo usa `--install`).
- [ ] Qué hace AME cuando `--begin` o `--prepare` (sin `handleExitCodes`) salen con un código distinto de 0: ¿sigue o se detiene?
- [ ] El enlace `windowsdefender://threatsettings` abre la página de Seguridad de Windows.

## Casillas de páginas saltadas

- [ ] Elige un perfil y mira el log del motor: para los otros perfiles debe aparecer `skip | group … | profile … not prepared`.
- [ ] Las casillas de páginas saltadas no aplican nada.
- [ ] Marca Hardcore y la casilla `hc-confirm`, vuelve atrás y elige Seguro: el log muestra solo `seguro` preparado y nada de Hardcore aplicado.

## Instalación y desinstalación

- [ ] Se crea el acceso directo "OpTicXoptimizer menu" en el menú Inicio.
- [ ] Aparece la entrada en "Desinstalar programas".
- [ ] Desinstalar ofrece revertir todo: probar Sí, No y Cancelar.
- [ ] Tras desinstalar desaparece `C:\Program Files\OpTicXoptimizer`; `%ProgramData%\OpTicXoptimizer` sigue.
- [ ] Los cambios en `HKCU` llegan al usuario correcto (`currentUserElevated`).
- [ ] Reinstalar conserva las copias de los valores originales.
- [ ] Reinstalar con la app abierta: `--install` sale con 1 y el playbook se detiene.
- [ ] Desinstalar y dejar abierto el mensaje final más de 10 s: al cerrarlo, la carpeta desaparece igualmente.

## Pendientes de la prueba manual de la app

- [ ] Los puntos abiertos de `docs/app-smoke-test.md`.
