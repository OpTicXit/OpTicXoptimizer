# Cambio de las llaves de firma

**Motivo:** el contenido de las llaves privadas quedó en un chat. Se tratan como filtradas las dos, la principal y la de reserva.

**Riesgo real:** la app solo busca actualizaciones en los Releases de este repositorio. Con las llaves no basta: habría que poder publicar también en GitHub. Por eso la cuenta de GitHub debe tener la verificación en dos pasos.

## Cómo funciona

Desde la 0.9.10 cada versión lleva dos firmas del mismo `update.json`:

| Archivo | Llave | Quién la lee |
|---|---|---|
| `update.json.sig` | antigua (`update-private.xml`) | 0.9.9 y anteriores |
| `update.json.sig2` | nueva (`update-private-2.xml`) | 0.9.10 y posteriores |

La app nueva no contiene las llaves antiguas y no lee su firma.

**Quien se salte versiones:** no hay versión intermedia obligatoria. Una app antigua siempre va directa a la última, y la última siempre lleva su firma. Funciona igual si pasa de la 0.9.9 a la 0.9.10 o a una muy posterior.

**Cuánto dura:** hay que seguir firmando también con la antigua mientras quieras que la 0.9.9 y anteriores se actualicen solas. Si se deja de hacer, esas apps no verán la actualización y habrá que descargarla de la web. Hasta que alguien actualiza, su app sigue confiando en las llaves antiguas; eso no se puede cambiar a distancia.

## Pasos

1. **Una sola vez, el dueño:** `OpTicX.Build.exe --make-update-key`. Crea las dos llaves nuevas en `%USERPROFILE%\.opticx`, no toca las antiguas y escribe la parte pública en el código.
2. Copiar las dos nuevas a un USB. No abrirlas ni pegarlas en ningún chat.
3. Recompilar en Release y ejecutar `OpTicX.Build.exe --release`: crea el ZIP y `update.json` sin firmar, con las notas de `docs/releases`.
4. **El dueño:** `OpTicX.Build.exe --sign`. Pone las dos firmas. Se niega si la app aún confía en las llaves antiguas, si no confía en la nueva, si la antigua no es la de la 0.9.9 o si el ZIP cambió.
5. Subir a GitHub el ZIP, `update.json`, `update.json.sig`, `update.json.sig2` y los dos `.apbx`. Si falta `.sig2`, la 0.9.10 y posteriores no verán la versión; si falta `.sig`, no la verán las antiguas.
