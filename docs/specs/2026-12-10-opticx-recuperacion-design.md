# OpTicX 0.6.4: volver a habilitar Recuperación (primera micro actualización)

## Por qué
Un amigo del autor formateaba desde Configuración › Windows Update › Opciones avanzadas › **Recuperación** («Restablecer este PC»). Después de instalar Atlas no pudo volver a entrar. OpTicX no debe dejar nunca a nadie sin esa salida, y esta versión tiene que arreglarlo también en los PC que ya tienen la app.

## Qué puede bloquear Recuperación (diagnóstico)
1. **La página está oculta** por la directiva `SettingsPageVisibility` (en HKLM o HKCU, `...\Policies\Explorer`). El enlace de Windows Update deja de hacer nada. Atlas usa esta directiva y nuestra función de Hardcore `settings-hide-security` también (`hide:windowsdefender;recovery`).
2. **WinRE está desactivado**: «Restablecer este PC» falla. La playbook ya ejecuta `reagentc /enable` (BootGuard), pero la app no lo hace al aplicar un perfil.
3. **Windows Update está desactivado** (`wu-off`, solo Hardcore): falla «Corregir problemas con Windows Update».

No está confirmado cuál le afectó a él: en Atlas 0.6.2 no aparece que oculte `recovery`. Se pueden comprobar los dos primeros puntos, solo leyendo, con `reagentc /info` y el valor `SettingsPageVisibility`.

## Qué se hace
- **El guardián de arranque (BootGuard) también arregla Recuperación.**
  - **Qué hace:** además del menú de arranque y de WinRE, quita `recovery` de `SettingsPageVisibility` en HKLM y HKCU.
    - Con `hide:`, si la lista queda vacía se borra el valor.
    - Con `showonly:`, si falta `recovery` se añade.
    - Las demás páginas no se tocan.
  - **Cuándo se ejecuta:** en la playbook, como hasta ahora, y además cada vez que la app aplica un perfil.
- **`settings-hide-security` pasa a ocultar solo Seguridad de Windows** (`hide:windowsdefender`). Cambian su nombre y sus textos. Recuperación no se vuelve a ocultar nunca.
- **`wu-off`:** su texto de riesgo avisa de que también afecta a Recuperación. El cambio en sí no varía.
- **Actualización importante: el perfil se vuelve a aplicar automáticamente y el equipo se reinicia** (decisión del autor).
  - **Cuándo:** al abrir la app, si hay perfil guardado (`profile.txt`) y la última versión que lo aplicó es anterior a la marcada como importante. Para esta actualización, la versión importante es 0.6.4.
  - **Qué hace:**
    1. vuelve a aplicar las funciones que el usuario tiene puestas (las que tienen un original guardado), sin encender lo que dejó desmarcado;
    2. ejecuta el BootGuard;
    3. anota la versión;
    4. reinicia el equipo.
  - **El aviso:** un mensaje en pantalla mientras se aplica, y después `shutdown /r /t 5` con un texto que lo explica. Los 5 s son los mismos que en BIOS, para que Windows avise del reinicio (decisión de Claude, que el autor puede cambiar a 0).

## Reglas
- **La versión se anota antes de reiniciar,** aunque algo falle, para que nunca haya un bucle de reinicios. Los fallos quedan en el registro (log) y en la Actividad.
- **Si no hay `profile.txt`,** no se hace nada automático. El arreglo se aplica la próxima vez que el usuario aplique un perfil.
- **Cuando se aplica un perfil** desde la app o desde la playbook (`--finish`), también se anota la versión. Así, una instalación nueva no reaplica ni reinicia.
- **Las versiones importantes** se marcan en el código con una constante (`ProfileReapply.RequiredSince`). La próxima actualización importante solo tiene que subirla.

## Fuera de alcance
- No se toca la partición de recuperación ni `winre.wim`. Si falta, BootGuard lo anota como fallo, igual que ahora.
- No se deshace `wu-off`: el usuario de Hardcore lo eligió.

## Enfoques considerados
- **Aviso con un botón:** se descartó; el autor quiere que sea automático.
- **Marcar «importante» en `update.json`:** se descartó. Habría que leer el manifiesto en el arranque, y una constante en el código cubre los saltos de versión (0.6.2 → 0.6.7) sin depender de la red.
