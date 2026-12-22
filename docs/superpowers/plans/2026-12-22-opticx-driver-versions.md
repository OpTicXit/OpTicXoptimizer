# Plan: comparar versiones de drivers

Fecha: 22/12/2026 · Estado: pendiente de aprobación del autor · Versión prevista: 0.9.12

## Qué verá el usuario

En Drivers, arriba, una tarjeta por cada gráfica: versión instalada, versión recomendada y el porqué en una frase. Al abrirla, una tabla:

| Columna | Contenido |
|---|---|
| Versión | Número, fecha y tipo (Game Ready, Studio, hotfix) |
| Estado | Instalada, Recomendada, Más nueva, Evitar |
| Ventajas | Juegos, funciones y rendimiento medido |
| Contras | Lo que pierdes frente a las otras |
| Fallos | Separados: **confirmados por el fabricante** y **avisos de usuarios** |
| Seguridad | Si tiene los últimos parches |
| Fuentes | Enlaces |

Botones: «Descargar de la web oficial» (abre el navegador) y «Me va bien, no avisar». La app no descarga ni instala drivers.

## Decisiones

1. **Los datos los preparamos nosotros; la app no busca por la web.** Una lista revisada, `catalog-notes/driver-versions.yml`, va dentro de la app. La app puede bajar una copia más nueva de nuestro GitHub.
   - Motivo: el 22/12/2026, desde el PC de desarrollo, el servicio de consulta de NVIDIA no respondió, la página de AMD tampoco y los avisos de seguridad de NVIDIA dieron error 403. Una app que dependa de leer esas webs fallará a menudo.
   - Además, qué versión «va mejor» no lo publica ninguna web en un formato fiable: hay que leerlo y contrastarlo.
2. **Nada sale del PC.** Se descarga la lista entera y se compara en el PC. No se envían la gráfica ni la versión.
3. **Cada dato lleva fuente y fecha.** Sin fuente no entra. Un aviso de usuarios nunca se presenta como confirmado.
4. **«No hay datos» es una respuesta válida.** Si la versión instalada no está en la lista, se dice, sin inventar ventajas ni fallos.
5. **La lista caduca.** Con más de 45 días, la app muestra la fecha y deja de recomendar cambios.
6. **Seguridad de la copia descargada:** solo texto, con límite de tamaño y validada. Solo admite enlaces a dominios de una lista fija; los de descarga, solo a nvidia.com, amd.com e intel.com. Si falla algo, se usa la que trae la app. No va firmada, para poder actualizarla sin las llaves del autor. Riesgo que se acepta: quien controlara el GitHub podría cambiar los textos, pero no hacer que la app ejecute nada.

## Cómo recomienda

Por orden; gana la primera regla que se cumple:

1. **Fallo grave confirmado** en la versión instalada que afecta a esa gráfica → la versión más cercana que lo arregla.
2. **Faltan parches de seguridad** → la versión más estable de su rama que los tenga.
3. **Muchos avisos en la más nueva** y la instalada va bien → quedarse.
4. **Juego nuevo instalado** que pide una versión concreta → esa versión, con sus contras.
5. **En los demás casos** → quedarse. No se cambia un driver que funciona solo por ser antiguo.

Nunca se recomienda una versión que no admite la gráfica, una anterior a los parches de seguridad vigentes o una beta. En portátiles se avisa de que el driver del fabricante puede llevar ajustes propios.

## Alcance

- **Primera entrega:** NVIDIA GeForce (serie GTX 16 y RTX). Unas 10 versiones: la última de cada rama reciente y las que la gente usa para volver atrás.
- **Segunda:** AMD Radeon y gráficas Intel.
- **Después, si compensa:** red, Wi-Fi y audio. Dependen del modelo de placa o portátil y casi no hay comparaciones publicadas. Hasta entonces conservan las notas generales y la comparación entre las copias guardadas en el PC.

## Tareas

1. **Versión comercial.** Convertir la de Windows en la del fabricante: `32.0.16.1091` → `610.91`. AMD e Intel necesitan su propia regla. Con pruebas.
2. **Formato y validador.** Marca, versión, rama, fecha, gráficas, ventajas, contras, fallos (confirmado o avisos, a quién afecta, dónde se arregla), seguridad y fuentes, en español e inglés. La compilación falla si falta una fuente.
3. **Investigar las versiones de NVIDIA** y rellenar la lista. El autor la revisa antes de publicar.
4. **Motor de recomendación** con las cinco reglas. Pruebas para cada regla, versión desconocida, lista caducada, portátil y dos gráficas.
5. **Descarga de la lista:** como mucho una vez al día, al abrir Drivers. Sin internet, la que haya.
6. **Pantalla:** tarjeta y tabla, textos en 5 idiomas, tres temas y ventana estrecha.
7. **Volver atrás:** guía corta para instalar una versión anterior. Reutiliza la copia de drivers que ya existe.
8. **Revisión:** pruebas completas, capturas y comprobación en un PC con NVIDIA.
9. **AMD e Intel:** repetir 1, 3 y 8.

## Mantenimiento

NVIDIA publicó 22 versiones Game Ready y 6 hotfix en 2026. La lista hay que revisarla unas dos veces al mes y tras cada aviso de seguridad. Sin ese trabajo la función caduca sola (decisión 5), pero no engaña.

## Datos ya encontrados

Sirven de punto de partida; la tarea 3 los comprueba en las notas oficiales.

| Versión | Fecha | Lo encontrado |
|---|---|---|
| 621.47 | 01/12/2026 | Rama con mejor rendimiento medido de 2026. La prensa recoge cierres con trazado de rayos y pantallas negras, sin confirmar por NVIDIA |
| 621.01 | 21/10/2026 | Vídeo en blanco en algunas RTX 50, arreglado en 621.14. Escritura excesiva en disco: arreglo anunciado en 621.35 y 621.40; hay quejas posteriores |
| 616.56 | 26/08/2026 | Primera de su rama con los parches de seguridad de septiembre |
| 610.88 | 28/07/2026 | Trae los parches de seguridad de septiembre en la rama 610 |
| 610.47 | 26/05/2026 | Bajón de rendimiento medido en varios juegos, entre las ramas 595 y 610 |
| 566.36 | sin comprobar | Muchos la usan para volver atrás. Es anterior a los parches vigentes |

No se encontró ninguna versión 588.51 ni 575.50 de GeForce. La tarea 3 confirma si existen antes de citarlas.

Fuentes: [comparativa de The FPS Review](https://www.thefpsreview.com/2026/12/05/nvidia-geforce-game-ready-driver-2026-performance-review/5/), [aviso de seguridad de septiembre](https://nvidia.custhelp.com/app/answers/detail/a_id/5861) (leído a través del buscador), [fallos por versión](https://nvidiaupdates.com/drivers/known-issues/), [avisos sobre la 621.47](https://news.instant-gaming.com/en/articles/23324-the-latest-nvidia-drivers-621-47-appear-to-be-causing-plenty-of-problems) (leído a través del buscador), [610.88](https://www.techpowerup.com/351150/nvidia-releases-geforce-610-88-whql-game-ready-drivers), [566.36](https://nvidiareview.com/566-36-nvidia-driver/).
