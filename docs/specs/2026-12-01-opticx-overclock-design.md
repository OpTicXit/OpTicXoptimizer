# OpTicXoptimizer: apartado Overclock — diseño

Fecha: 01/12/2026 · Estado: borrador, pendiente de aprobación del autor · Complementa `2026-11-23-opticxoptimizer-design.md`. Se construye después del apartado Drivers.

## 1. Qué es y por qué

Pantalla nueva en la app, **"Overclock"**, que:
- **detecta todos los componentes** del PC del usuario: procesador, placa base, RAM, gráfica, y si es portátil o sobremesa;
- **analiza** qué se puede subir en ese equipo y qué no, y por qué;
- **aplica la configuración recomendada** para ese equipo, con cuidado, para evitar inconvenientes peores (palabras del autor).

**Qué pidió el autor, parte por parte:**
- **Gráfica:** overclock directo, **a través de MSI Afterburner**. Los valores que pone OpTicX se ven en Afterburner si el usuario lo abre.
- **RAM:** opción **A**. Se analiza la RAM, se avisa si va más lenta de lo que puede, se da una guía de BIOS para XMP/EXPO y se aplican los ajustes de gestión de memoria de Windows que de verdad ayudan según la RAM que haya. El autor creía que la RAM se podía subir desde el registro; se le explicó que no (la frecuencia y las latencias las fija la placa desde la BIOS al arrancar) y eligió A.
- **Procesador:** el autor dejó la elección a Claude (ver §4).

**Para quién:** cualquier usuario y cualquier marca. El primer PC de prueba (4 GB de RAM, AMD Athlon Silver, probablemente portátil, gráfica integrada AMD) tiene casi todo bloqueado. La pantalla debe decirlo con claridad, sin dar errores.

## 2. Objetivos, no-objetivos y anti-objetivos

**Objetivos**
- Detectar procesador (modelo, núcleos, si está desbloqueado), placa (marca y modelo), RAM (módulos, capacidad, tipo DDR, velocidad actual y nominal, fabricante, número de pieza), gráficas (modelo, fabricante) y tipo de equipo.
- Gráfica: subir reloj del núcleo y de memoria, y los límites de energía y temperatura, a través de Afterburner, por pasos y con prueba de estabilidad. Todo visible en Afterburner.
- Volver siempre a los valores anteriores del usuario o a los de fábrica.

**No-objetivos**
- Cambiar multiplicador o voltaje del procesador desde Windows.
- Cambiar frecuencia o latencias de la RAM (no es posible desde Windows).
- Incluir Afterburner dentro de OpTicX ni descargarlo automáticamente.
- Pruebas de estrés propias (benchmark o carga sintética de GPU).

**Anti-objetivos (aunque "funcione", sería un fracaso)**
- **Tocar voltajes** (ni de núcleo ni de memoria) en ningún caso.
- Cargar un **driver del núcleo** propio o de terceros (WinRing0 y similares los marca Defender y los bloquean los anticheats).
- Dejar un overclock inestable que se reaplica solo al arrancar Windows.
- Pasar de los límites que el propio Afterburner y el fabricante permiten.
- Un PC que no arranca o pierde archivos por algo que aplicó OpTicX.

## 3. Restricciones

Las del spec principal §3 (C# .NET Framework 4.8 + WPF, sin dependencias nuevas de terceros, ES/EN, requiere administrador, registro de cambios). Además:
- Afterburner es de MSI (no es de código abierto). OpTicX no copia su código: implementa por su cuenta el formato de memoria compartida que documenta el SDK que trae Afterburner.
- La pantalla no es parte de la playbook ni de la CLI.
- No depende del apartado Drivers: Drivers lee el registro y aquí se lee el hardware por WMI. Lo único compartido es abrir enlaces oficiales en el navegador.

## 4. Enfoques considerados

**Gráfica** (el autor eligió Afterburner; falta cómo hablar con él):

| Enfoque | Cómo | Resultado |
|---|---|---|
| **A. Memoria compartida de control de Afterburner (elegido)** | Afterburner publica, mientras está abierto, una memoria compartida "MACM" (versión 2.0). Trae, para cada gráfica, el valor actual, el mínimo, el máximo y el de fábrica de cada ajuste. OpTicX escribe los valores nuevos y manda la orden "aplicar"; Afterburner los aplica y los muestra en su ventana | Comprobado en el SDK de Afterburner (`SDK/Include/MACMSharedMemory.h`, con un ejemplo en `SDK/Samples/SharedMemory/MACMSharedMemorySample`). Los límites los da Afterburner, así que OpTicX no puede pasarse de ellos |
| B. Escribir perfiles de Afterburner (`Profiles\*.cfg`) y lanzar `MSIAfterburner.exe -ProfileN` | Archivos de texto + línea de comandos | Formato sin documentar; obliga a reiniciar Afterburner |
| C. Sin Afterburner (NVAPI/ADLX directos) | APIs de NVIDIA y AMD | El autor pidió Afterburner; NVIDIA no publica una vía oficial de overclock para GeForce |

**Procesador** (elección de Claude):

| Enfoque | Resultado |
|---|---|
| Driver del núcleo (WinRing0 o propio) | Descartado: anti-objetivo (Defender, anticheats) y riesgo de corromper datos |
| Ryzen Master / Intel XTU | Descartado: no tienen una interfaz pública para que otro programa los controle |
| **Turbo máximo de fábrica desde Windows + guía de BIOS (elegido)** | Lo que se puede hacer con seguridad. El plan de energía OpTicX (ya existe) deja la CPU a su máximo turbo de fábrica. Si el procesador está desbloqueado, la guía explica cómo subirlo en la BIOS de esa placa |

## 5. Diseño

### 5.1 Detección y análisis

Se lee una vez al abrir la pantalla, en segundo plano, con un aviso de "Analizando tu PC…". Se puede volver a leer con **Actualizar**.

- **Procesador:** nombre, núcleos e hilos. **Desbloqueado** si es Intel con sufijo K/KF/KS (o serie X de sobremesa) o AMD Ryzen de sobremesa; bloqueado en el resto (Ryzen de portátil, Athlon, Intel sin K, Celeron/Pentium). La tabla de patrones queda en un archivo de datos, para poder ampliarla.
- **Placa:** fabricante y modelo (para la guía de BIOS: ASUS, MSI, Gigabyte, ASRock, y una genérica).
- **RAM:** por módulo: capacidad, tipo (DDR3/DDR4/DDR5), formato (DIMM / SO-DIMM), fabricante, número de pieza, velocidad nominal y velocidad configurada. Total de RAM.
- **Gráficas:** modelo y fabricante; si Afterburner está abierto, además lo que Afterburner puede controlar en cada una.
- **Tipo de equipo:** portátil o sobremesa (ya lo detecta `SystemInfo.IsLaptop`).

Se usa WMI (`Win32_Processor`, `Win32_BaseBoard`, `Win32_PhysicalMemory`, `Win32_VideoController`) una sola vez y en segundo plano. Aquí sí vale: es poca información y no bloquea la interfaz.

### 5.2 Gráfica (vía Afterburner)

**Estados de la sección:**
1. Afterburner no instalado: se explica qué es y se abre la página oficial de MSI en el navegador. El usuario lo instala él.
2. Instalado pero cerrado: botón **Abrir Afterburner**.
3. Abierto: se lee la memoria compartida. Si una gráfica no permite cambiar un ajuste (mínimo = máximo, o Afterburner no lo marca como disponible), ese ajuste sale como "no disponible en esta gráfica". Es lo esperado en muchas integradas, como la del Athlon.

**Qué toca y qué no:**
- **Sí:** reloj del núcleo, reloj de memoria (como desplazamiento sobre el de fábrica cuando Afterburner lo permite; si solo permite valor absoluto, se usa ese), límite de energía y límite de temperatura.
- **No:** voltajes (anti-objetivo). El ventilador queda en automático.

**Recomendación por pasos con prueba de estabilidad.** La prueba la hace el usuario jugando, no un test sintético:
1. **Paso de límites:** en sobremesa, el límite de energía y el de temperatura se suben al máximo que permite la gráfica. En portátil no se tocan (el calor y la batería mandan).
2. **Pasos de reloj:** se sube el núcleo en pasos pequeños y luego la memoria. Valores iniciales: +15 MHz en el núcleo y +50 MHz en la memoria; en portátil, el núcleo igual (NVIDIA mueve el núcleo en saltos de unos 15 MHz) y la memoria a la mitad, +25 MHz (pendientes de aprobación del autor).
3. Después de cada paso, el estado queda **"en prueba"**. El usuario juega una sesión (se recomiendan 30 minutos) y luego pulsa **Estable** o **Falló**.
4. Al abrir la app, si desde que se aplicó el paso hay en el registro de eventos de Windows un reinicio del driver de pantalla (evento `Display` 4101) o un apagado inesperado (`Kernel-Power` 41), ese paso se marca como fallido automáticamente. Se vuelve al último paso estable y no se proponen más subidas de ese ajuste.
5. Nunca se pasa del máximo que da Afterburner.

**Cómo se habla con Afterburner** *(decisiones mías, tras la revisión)*:
- El formato sale de `MACMSharedMemory.h`, que viene en la carpeta `SDK\Include` de la instalación de Afterburner. Antes de escribir nada, OpTicX comprueba la firma `MACM`, la versión 2.0 y los tamaños de cabecera y de entrada que la propia memoria declara. Si algo no cuadra, la sección queda en solo lectura con el aviso "versión de Afterburner no compatible".
- La orden "aplicar" (`FLUSH`) aplica los valores al hardware y Afterburner los vuelve a leer. No guarda perfiles.
- **La primera tarea del plan es una prueba en un PC con Afterburner y una gráfica compatible**: leer, escribir un cambio pequeño, ver que Afterburner lo muestra y volver a fábrica. Si falla, se para y se replantea esta sección antes de construir lo demás.

**Que no se reaplique un overclock inestable:** OpTicX nunca activa "aplicar al iniciar Windows" de Afterburner. Además, lee la configuración de Afterburner (solo lectura). Si esa opción ya está activada, no permite subir pasos hasta que el usuario la desactive, porque un paso malo volvería al reiniciar. Si no puede leerla, lo avisa antes de cada paso.

**Portátiles:** con batería no se suben pasos (solo con el cargador). Si se desenchufa durante la prueba, el paso queda "prueba interrumpida": no cuenta ni como estable ni como fallo.

**Dónde se guarda el estado:** en un archivo propio dentro de `%ProgramData%\OpTicXoptimizer` (carpeta segura del motor), por gráfica. Guarda:
- los valores originales del usuario;
- el paso actual y su hora;
- los pasos estables y los fallidos.

Sobrevive a reinicios. Si al volver atrás falta alguna gráfica, o Afterburner cambió de versión, se restauran solo las gráficas que coinciden. **Valores de fábrica** está siempre disponible. Si el PC se cuelga y se reinicia, la gráfica vuelve a fábrica sola. Cuando todo está estable, la app explica cómo activarlo en Afterburner (lo hace el usuario).

**Volver atrás:**
- **Volver a mis valores:** los que había en Afterburner antes del primer cambio de OpTicX, guardados con el mismo sistema de copias del motor.
- **Valores de fábrica:** los "por defecto" que da Afterburner.

Cada cambio queda en el registro de cambios.

### 5.3 Procesador

- Muestra el modelo, si está desbloqueado y si el plan de energía OpTicX está activo. Si no lo está, ofrece activarlo (enlace a Energía).
- **Desbloqueado:** guía de BIOS según la plataforma (Intel K de sobremesa; Ryzen de sobremesa AM4/AM5) y el fabricante de la placa, con los nombres de menú de esa marca. Solo explica opciones automáticas del fabricante: Precision Boost Overdrive en AMD, límites de potencia del fabricante en Intel. Nada de voltajes manuales.
- **Bloqueado:** "Este procesador viene bloqueado de fábrica: no se puede subir. OpTicX ya lo deja en su turbo máximo." Ese es el caso del Athlon Silver.

### 5.4 RAM (opción A)

**Análisis:**
- Si la velocidad configurada es menor que la nominal del módulo, o que la que indica su número de pieza (patrones de las marcas comunes: Corsair, G.Skill, Kingston Fury, Crucial, TeamGroup, ADATA/XPG), se avisa de que la RAM va más lenta de lo que puede.
- Se avisa también de módulos de distinto tamaño o velocidad, y de un solo módulo en sobremesa (sin doble canal).
- Si el número de pieza no se reconoce, solo se compara con la velocidad nominal.

**Guía de BIOS:** XMP (Intel) o EXPO/DOCP (AMD) según la placa y su fabricante, con el nombre del menú en esa marca. En portátil se explica que casi nunca existe esa opción.

**Ajustes de memoria de Windows según la RAM total.** Son funciones nuevas del catálogo (mismo motor, mismo revertir), con una condición nueva por cantidad de RAM. Contenido inicial, pendiente de fuentes y de aprobación del autor:

| RAM | Ajuste | Por qué |
|---|---|---|
| 8 GB o menos | Mantener la compresión de memoria activada (revertir si alguien la desactivó) | Con poca RAM, comprimir evita usar el disco |
| 8 GB o menos | Archivo de paginación administrado por Windows (si estaba desactivado o fijo y pequeño) | Sin paginación, con 4 GB, las apps y juegos se cierran por falta de memoria |
| 8 GB o menos | Aviso en "Desactivar SysMain" (Extremo y superiores) | Con poca RAM y disco duro, las apps tardan más en abrir |
| 16 GB o más | `SvcHostSplitThresholdInKB` igual a la RAM total | Menos procesos `svchost` |

Las funciones que no aplican a la RAM del equipo salen como "no aplica" (igual que `desktop-only` hoy).

*(Decisiones mías, tras la revisión):*
- **Con 8 GB o menos** no hay "funciones" nuevas: compresión activada y paginación administrada son lo que trae Windows. Son **comprobaciones**: si alguien las cambió, la pantalla lo avisa y ofrece **Volver a lo de Windows**, guardando antes el valor actual con el sistema de copias del motor, así que se puede revertir.
- **Con 16 GB o más**, `SvcHostSplitThresholdInKB` es una función normal del catálogo (categoría memoria). Es solo de la app, no entra en ningún perfil ni en la playbook. Lleva una condición nueva, `ram-min-gb`, que se añade en `Compatibility` igual que `desktop-only`. Sale también en la lista normal del catálogo.

### 5.5 Pantalla

```
Overclock                                                    [Actualizar]
Tu PC: Portátil · AMD Athlon Silver 3050U (2 núcleos) · 4 GB DDR4 · AMD Radeon Graphics
──────────────────────────────────────────────────────────────────────────
Gráfica   AMD Radeon Graphics (integrada)
          Afterburner: abierto
          Reloj del núcleo     no disponible en esta gráfica
          ...
Procesador  Bloqueado de fábrica. Turbo máximo: activo (plan OpTicX) ✓
RAM       4 GB DDR4-2400 (1 módulo SO-DIMM) · va a su velocidad nominal ✓
          Ajustes de memoria para 4 GB: [Volver a lo de Windows (recomendado)] [Deshacer (volver a como estaba)]
          Guía de BIOS: no disponible en portátiles
```

En un PC con gráfica compatible, la sección Gráfica muestra:
- cada ajuste con su valor actual, el de fábrica y el máximo;
- el paso en curso, con **Subir un paso**, **Estable** y **Falló**;
- **Volver a mis valores** y **Valores de fábrica**.

Antes del primer cambio de gráfica se pide confirmación con un aviso claro: overclock = más calor y consumo; si algo falla, se vuelve atrás.

## 6. Por verificar en el PC real (añadir a `docs/app-smoke-test.md`)

- Con Afterburner instalado: que la versión actual publica la memoria compartida MACM 2.0, que la orden "aplicar" cambia los valores y que la ventana de Afterburner los muestra.
- Qué reporta Afterburner para la gráfica integrada AMD del Athlon.
- Que "aplicar al iniciar" está desactivado por defecto en Afterburner, y que tras reiniciar la gráfica vuelve a fábrica.
- Que los eventos `Display` 4101 y `Kernel-Power` 41 se leen sin problema.
- Dónde guarda Afterburner "aplicar al iniciar Windows" y que OpTicX lo lee bien.
- Velocidad nominal frente a configurada que da `Win32_PhysicalMemory` en el Athlon.
- Tiempo del análisis en el Athlon.

## 7. Lo que se deja al constructor

- Nombres de clases y estructura interna, siguiendo los patrones del motor y de las vistas existentes.
- La tabla de patrones de procesadores y de números de pieza de RAM, y el texto de las guías de BIOS por marca (pendiente de la aprobación del autor, como todo el contenido).
- Cómo se guarda el estado "en prueba" de la gráfica.
- La función exacta de compresión de memoria y paginación, con fuentes oficiales.
