# Lista de comprobación del playbook (PC real)

Se prueba en el PC real del autor: un equipo de 4 GB con AMD Athlon Silver. Antes de nada, crea un punto de restauración o una imagen. Marca cada punto y anota las diferencias.

## Carga y páginas

- [ ] El playbook (`.apbx` o carpeta) carga en AME Wizard y las páginas se ven.
- [ ] Orden de los hijos de `CheckboxPage`: TopLine, Options, BottomLine. Se muestran en ese orden.
- [ ] Cuántas casillas caben por página sin desplazarse (el generador usa 6).
- [ ] Los textos largos de `RadioOption` (unos 190 caracteres) se ven completos.
- [ ] `!writeStatus` se acepta, también con `option:`.
- [ ] `log` es un valor válido de `handleExitCodes`.
- [ ] El enlace `windowsdefender://threatsettings` abre la página de Seguridad de Windows.

## Casillas de páginas saltadas

- [ ] Elige un perfil y mira el log del motor: para los otros perfiles debe aparecer `skip | group … | profile … not prepared`.
- [ ] Las casillas de páginas saltadas no aplican nada.

## Instalación y desinstalación

- [ ] Se crea el acceso directo "OpTicXoptimizer menu" en el menú Inicio.
- [ ] Aparece la entrada en "Desinstalar programas".
- [ ] Desinstalar ofrece revertir todo: probar Sí, No y Cancelar.
- [ ] Tras desinstalar desaparece `C:\Program Files\OpTicXoptimizer`; `%ProgramData%\OpTicXoptimizer` sigue.
- [ ] Los cambios en `HKCU` llegan al usuario correcto (`currentUserElevated`).
- [ ] Reinstalar conserva las copias de los valores originales.

## Pendientes de la prueba manual de la app

- [ ] Los puntos abiertos de `docs/app-smoke-test.md`.
