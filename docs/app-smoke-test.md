# Prueba manual de la app (VM)

Comprobaciones a mano en una máquina virtual Windows limpia, con la app compilada. Cada paso indica el resultado esperado. Haz una captura o toma nota de cualquier diferencia.

Preparación: toma un snapshot de la VM antes de empezar para poder volver atrás.

## 1. Abrir (pide permisos de administrador)

1. Ejecuta `OpTicX.App.exe` con doble clic.
   - Esperado: Windows muestra el aviso de control de cuentas (UAC). Sin aceptarlo, la app no abre.
2. Acepta el aviso.
   - Esperado: se abre la ventana con el menú lateral (Inicio, Catálogo, Perfiles, Ajustes) y la página Inicio. Se ve el perfil actual y los tres contadores (Aplicadas, No aplicadas, Revertidas por Windows).

## 2. Catálogo inválido

1. Cierra la app. Estropea un archivo del catálogo (por ejemplo, borra una llave `}` de un JSON de `catalog`).
2. Abre la app.
   - Esperado: no hay menú de páginas útil; se muestra la pantalla de error de carga en color de aviso con la lista de errores. La app no se cierra ni se cuelga.
3. Restaura el archivo y vuelve a abrir.
   - Esperado: carga normal.

## 3. Cambiar de idioma

1. Ve a Ajustes. El botón del idioma activo aparece resaltado (fondo de acento).
2. Pulsa el otro idioma.
   - Esperado: todos los textos del menú y de la página cambian al instante; el resaltado pasa al otro botón.
3. Ve a Catálogo, Perfiles e Inicio.
   - Esperado: nombres, descripciones y etiquetas de perfil están en el nuevo idioma. Los botones ES/EN del catálogo muestran el mismo resaltado.
4. Cierra y reabre la app.
   - Esperado: se conserva el idioma elegido.

## 4. Aplicar, revertir y restaurar una función

1. En Catálogo, elige una función con riesgo bajo y estado "No aplicada". Pulsa su interruptor.
   - Esperado: el estado pasa a "Aplicada" (pastilla de acento) y el contador de Inicio sube.
2. Despliega la función (botón de detalles).
   - Esperado: se ven "Qué hace" y, si existe, el compromiso en color de aviso.
3. Pulsa "Revertir al original".
   - Esperado: vuelve a "No aplicada" y el valor del registro es el que había antes de aplicar.
4. Aplica de nuevo y pulsa "Valor por defecto de Windows".
   - Esperado: la función queda como en Windows por defecto y el estado se actualiza.
5. En una función de tipo acción, pulsa "Ejecutar".
   - Esperado: se ejecuta sin errores; si falla, aparece el mensaje de error bajo la fila.

## 5. Cambiar de perfil con una función desmarcada

1. Ve a Perfiles y elige un perfil normal (por ejemplo, Equilibrado).
   - Esperado: se abre la pantalla de revisión con las funciones agrupadas por categoría y todas marcadas, salvo las opt-in.
2. Desmarca una función y pulsa Aplicar.
   - Esperado: el resultado muestra cuántas se aplicaron y revirtieron. La función desmarcada no cambia.
3. Ve a Inicio.
   - Esperado: perfil actual correcto y contadores acordes; aparece como personalizado.

## 6. Avisos de Extremo y Torneo, Hardcore y opt-in

1. En Perfiles, elige Extremo.
   - Esperado: aparece una tarjeta de aviso (fondo y texto de aviso) con "Entendido" y "Cancelar". "Entendido" continúa a la revisión; "Cancelar" vuelve a las tarjetas.
2. Repite con Torneo.
   - Esperado: mismo aviso, con su propio texto.
3. Elige Hardcore.
   - Esperado: el aviso incluye un cuadro de texto. Con el cuadro vacío o con otro texto, "Entendido" no avanza. Solo al escribir exactamente el nombre del perfil se puede confirmar.
4. En la revisión de cualquier perfil, localiza una función opt-in.
   - Esperado: aparece desmarcada por defecto.

## 7. Revertido por Windows

1. Aplica una función que escriba una clave de registro.
2. Abre `regedit`, localiza esa clave y cambia el valor a mano a uno distinto del aplicado.
3. Vuelve a la app y abre Catálogo (o reabre la app).
   - Esperado: la función muestra "Revertida por Windows" en color de aviso; en Inicio, el contador de revertidas sube y el de aplicadas baja.

## 8. Teclado sin ratón

Sin tocar el ratón:

1. Con Tab recorre la ventana.
   - Esperado: el foco pasa primero por el menú lateral y luego por el contenido, en orden visual (búsqueda, filtros, perfil, idioma, filas). Siempre se ve el contorno de foco claro en botones e interruptores.
2. Enter sobre una entrada del menú.
   - Esperado: cambia de página.
3. En una fila del catálogo: Espacio sobre el interruptor aplica o revierte; Espacio sobre el botón de detalles despliega.
   - Esperado: ambos responden igual que con el ratón.
4. En Perfiles: Enter sobre una tarjeta; en la revisión, Espacio marca o desmarca; Tab hasta Aplicar y Enter.
   - Esperado: se completa el flujo completo sin ratón. Shift+Tab recorre en orden inverso.
5. Opcional: con Narrador activo, cada control anuncia un nombre propio (los interruptores y los botones de detalles de una misma fila se distinguen).
