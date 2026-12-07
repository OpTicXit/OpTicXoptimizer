# Hardware: Monitor en vivo y BIOS — diseño

Pendiente de aprobación por el autor. Petición: «Hardware, empieza a escribir el plan de todas sus funciones». En Hardware quedan dos páginas «Próximamente»: **Monitor en vivo** y **BIOS**. Overclock, Drivers y Ratón ya están hechas.

## Intención
Terminar la sección Hardware con las dos páginas que muestran las apps de referencia:
- un monitor de sensores a pantalla completa;
- una página de la placa base que dice qué ajustes de la BIOS importan y cuáles ya están bien.

Las dos solo leen el sistema. Lo único que actúa es «Reiniciar en la BIOS», y pide confirmación.

## Lo que ya existe y se reutiliza
- **`LiveReadings`** (motor): una sola instancia por app, de la que es dueño `MainViewModel`. Toma una muestra por segundo con CPU %, GPU %, RAM libre y `SensorSnapshot`:
  - reloj y temperatura de la CPU;
  - por GPU (NVML/ADL): temperatura, punto caliente, ventilador, vatios, frecuencias, carga y VRAM;
  - discos: temperatura y desgaste.
  - Guarda 60 muestras y se para cuando no la mira ninguna página.
- **`SensorLines`**: explica por qué falta una lectura en vez de mostrar un número inventado.
- **Controles `Sparkline` y `RingGauge`.**
- **`WmiHardwareSource`**: placa (fabricante y modelo), RAM y CPU. **`RamAnalysis`** sabe si la RAM va por debajo de su velocidad (XMP/EXPO apagado).
- **`catalog-notes/overclock.yml`**: guías de XMP/EXPO por fabricante de placa, que Overclock ya enseña.

## Página Monitor en vivo
De arriba abajo:
1. **Encabezado:** «Hardware» · «Monitor en vivo», y un subtítulo.
2. **Cuatro tarjetas en rejilla de 2×2: CPU, GPU, Memoria y Discos.** Cada métrica lleva su valor actual en grande, una gráfica de los **últimos 5 minutos** y el **máximo** de esa ventana.
   - **CPU:** carga %, frecuencia MHz y temperatura °C.
   - **GPU:** una sección por cada GPU que lean los sensores. Muestra carga %, temperatura y punto caliente, frecuencia del núcleo y de la memoria, vatios, ventilador y VRAM usada/total. Si no hay sensores de GPU, solo la carga % del contador de Windows.
   - **Memoria:** usada/total en GB y %.
   - **Discos:** por disco, temperatura, desgaste y espacio libre de cada unidad.
3. **Una lectura que falta** muestra «—» y su motivo, con los mismos textos `Live.*` que Home y Overclock.
4. **Sin cambios en el sistema.** La página arranca `LiveReadings` al entrar y la para al salir, como Home y Overclock.

## Página BIOS
De arriba abajo:
1. **Encabezado:** «Hardware» · «BIOS», y un subtítulo.
2. **Tarjeta «Tu placa»**, solo lectura:
   - fabricante y modelo de la placa;
   - fabricante, versión y fecha de la BIOS (`Win32_BIOS`);
   - modo de arranque: UEFI o heredado;
   - Arranque seguro: activado, desactivado o desconocido.
3. **Tarjeta «Ajustes que importan»:** una lista fija de ajustes. Cada uno tiene un nombre, qué hace, qué conviene y dónde suele estar en la BIOS. Cuando se puede detectar, lleva además una etiqueta de estado (Bien / Revisar / No se puede saber):
   - **XMP / EXPO:** «Revisar» si `RamAnalysis` da `BelowRated` o `BelowPartNumber`. El botón «Ver guía» lleva a Overclock, donde ya está la guía de su placa.
   - **Arranque seguro y TPM 2.0:** los piden Windows 11 y algunos antitrampas. El estado sale del registro (`SecureBoot\State\UEFISecureBootEnabled`).
   - **Modo UEFI:** el estado sale de `PEFirmwareType`.
   - **Virtualización (VT-x / SVM):** la usan WSL y la seguridad de Windows; se recomienda dejarla activada. El estado sale de `Win32_Processor.VirtualizationFirmwareEnabled`.
   - **Resizable BAR / Above 4G Decoding:** sin estado («No se puede saber»). Se explica cuándo ayuda.
   - **Actualizar la BIOS:** sin estado. Se muestra la fecha de la BIOS y la advertencia de no cortar la corriente.
4. **Botón «Reiniciar en la BIOS»:** pide confirmación y ejecuta `shutdown.exe /r /fw /t 5`. Solo está activo en modo UEFI. Si falla, un aviso con el motivo.

## No objetivos
- **Cambiar ajustes de la BIOS:** nunca se cambia nada desde Windows; solo se explica.
- **Flashear la BIOS:** no se descarga ni se instala ninguna actualización.
- **Sensores que requieren un controlador del kernel:** consumo o voltaje de la CPU y ventiladores de la placa. Quedan fuera porque no se añaden controladores ni paquetes NuGet.
- **Registro a archivo, superposición en juegos o alertas** de temperatura.
- **Lectura del TPM:** `Win32_Tpm`. Solo se explica.

## Antiobjetivos
- **Un número inventado:** un número que no sale de un sensor real es peor que un «—».
- **Un reinicio sin confirmación o sin aviso previo:** el reinicio espera 5 s tras confirmar.
- **Textos copiados:** todos los textos es/en son propios del proyecto.

## Restricciones
- WPF net48, sin paquetes NuGet nuevos y con iconos Segoe MDL2.
- Textos es/en con las mismas claves.
- Los tests no leen WMI ni el registro real, ni ejecutan `shutdown`. Las fuentes van detrás de interfaces.
- La guía de primeros pasos sigue sin pasar por estas páginas.

## Enfoques
1. **Elegido: reutilizar `LiveReadings`** y ampliar su historial de 60 a 300 muestras. Home y Overclock siguen pintando solo las 60 últimas. Un solo muestreador para toda la app.
2. **Descartado: un muestreador propio del Monitor.** Duplicaría contadores y lecturas de NVML/ADL, y dos temporizadores leerían a la vez.
3. **Para BIOS, elegido: el contenido en `catalog-notes/bios.yml`**, como las guías de Overclock, para corregir textos sin tocar código. Descartado: los textos en Strings, que mezclaría contenido largo con la interfaz.

## Decisiones del constructor (revísalas)
- Historial de 5 minutos: 300 muestras de unos 15 valores cada una, menos de 1 MB.
- El máximo se calcula sobre la ventana visible, no desde que se abrió la app.
- La gráfica de cada métrica se normaliza:
  - % y temperatura: 0–100;
  - MHz: hasta el máximo de la ventana;
  - vatios: hasta el máximo de la ventana.
- `shutdown /r /fw` necesita permisos de administrador; la app ya va elevada.
- Fecha de la BIOS: si tiene más de 2 años, el ajuste «Actualizar la BIOS» sale como «Revisar».
