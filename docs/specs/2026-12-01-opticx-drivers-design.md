# OpTicXoptimizer: apartado Drivers — diseño

Fecha: 01/12/2026 · Estado: borrador, pendiente de aprobación del autor · Complementa `2026-11-23-opticxoptimizer-design.md`.

## 1. Qué es y por qué

Pantalla nueva en la app, **"Drivers"**, que:
- muestra **todos los drivers instalados en el PC**, de cualquier marca de placa, procesador o periférico;
- explica cada driver con **ventajas y desventajas para gaming, para portátiles y para PCs viejos**;
- permite **marcar drivers viejos que ya no usa ningún dispositivo y borrarlos**, guardando antes una copia para poder restaurarlos.

**Por qué (palabras del autor):** "esto no lo tiene ningún programa". Los limpiadores de drivers existentes borran sin explicar nada; los optimizadores no explican los drivers. Encaja con la diferencia del producto: transparencia y reversibilidad (spec principal §1).

**Para quién:** cualquier usuario, con cualquier marca. El primer PC de prueba es el del autor (4 GB de RAM, AMD Athlon Silver, probablemente portátil), así que la pantalla debe cargar rápido en hardware débil.

## 2. Objetivos, no-objetivos y anti-objetivos

**Objetivos**
- Listar los drivers de **todos** los dispositivos (incluidos los de Microsoft) y todos los paquetes de terceros guardados en el almacén de drivers, de cualquier fabricante.
- Cada driver muestra notas en tres columnas (gaming / portátil / PC viejo), cada una con ventajas y desventajas, en español e inglés. **Ningún driver se queda sin notas.**
- Borrar paquetes de terceros sin uso, con copia previa y restauración desde la app.
- Funciona en Windows 10 22H2 y Windows 11 (las mismas builds que el resto del producto).

**No-objetivos**
- Descargar, buscar o actualizar drivers desde internet. No hay una base de datos de "todos los drivers del mundo": se listan los que hay en este PC.
- Desinstalar drivers en uso o cambiar el driver de un dispositivo.
- Notas por versión concreta de un driver (salen versiones nuevas cada mes; las notas son por tipo y por marca).
- Nada de esto entra en la playbook de AME ni en la CLI: es solo de la app.

**Anti-objetivos (aunque "funcione", sería un fracaso)**
- Que un dispositivo deje de funcionar por algo que borró OpTicXoptimizer.
- Borrar algo sin copia, o con una copia que no se puede restaurar.
- Que la pantalla tarde muchos segundos en abrir en el Athlon.
- Notas que inventen cifras o afirmen cosas sin base (mismo criterio que el catálogo).

## 3. Restricciones

Las del spec principal §3 (C# .NET Framework 4.8 + WPF, sin dependencias nuevas de terceros, ES/EN, requiere administrador, registro en `%ProgramData%\OpTicXoptimizer\log.txt`). Además:
- No usar PowerShell ni WMI para listar (lentos en el Athlon).
- No interpretar la salida de texto de `pnputil` (está traducida al idioma de Windows, y `/format xml` no existe en Windows 10).

## 4. Enfoques considerados

| Enfoque | Cómo lista | Problema |
|---|---|---|
| **A. Registro + `pnputil` (elegido)** | Lee `HKLM\SYSTEM\DriverDatabase` y las claves de clase de los dispositivos. `pnputil` solo para exportar, borrar y restaurar | Formato binario de `Version` sin documentar oficialmente (se verifica en el PC real) |
| B. WMI + `pnputil /enum-drivers` | `Win32_PnPSignedDriver` y texto de `pnputil` | WMI tarda varios segundos en un PC débil; el texto de `pnputil` cambia con el idioma |
| C. PowerShell `Get-WindowsDriver` | DISM | Aún más lento (arranque de PowerShell + DISM) |

El autor dejó el "cómo" en mis manos; elegí **A** porque es lo más rápido, se prueba con el registro falso que ya usa el motor, y deja a `pnputil` (herramienta de Windows) las operaciones que cambian el sistema.

## 5. Diseño

### 5.1 Qué se lee

Comprobado en el PC del autor (Windows 11 26300):

- **Paquetes del almacén:** `HKLM\SYSTEM\DriverDatabase\DriverPackages\<id>` (p. ej. `alderlakepch-psystem.inf_amd64_c27bc8858e991c72`). Valores: `(Default)` = nombre publicado (`oem1.inf` en los de terceros; los de Windows no tienen `oemN`), `InfName` = nombre original, `Provider`, `SignerName`, `Version` (binario: GUID de clase en bytes 8–23, fecha FILETIME en 24–31, versión en 32–39 como cuatro enteros de 16 bits).
- **Qué paquete está activo para cada `oemN.inf`:** `HKLM\SYSTEM\DriverDatabase\DriverInfFiles\oemN.inf`, valor `Active`.
- **Dispositivos y el driver que usan:** cada subclave numérica de `HKLM\SYSTEM\CurrentControlSet\Control\Class\{GUID}\NNNN` trae `DriverDesc`, `ProviderName`, `DriverVersion`, `DriverDate`, `InfPath` (`oem91.inf` o un INF de Windows) y `MatchingDeviceId`. Incluye los dispositivos desconectados que siguen instalados.
- **Nombre del tipo:** la nota del tipo trae su nombre ES/EN; si no hay nota, el valor `(Default)` de `Control\Class\{GUID}`.

Se lee una vez al abrir la pantalla y con el botón **Actualizar**. Nada de esto escribe en el sistema.

### 5.2 Estado de cada driver

| Estado | Regla | ¿Se puede marcar? |
|---|---|---|
| **En uso** | Algún dispositivo (conectado o no) tiene ese `InfPath` | No |
| **De Windows** | Paquete sin nombre `oemN.inf` | No (no se muestran los de Windows sin uso: son cientos y no se pueden borrar) |
| **Versión vieja** | De terceros, sin uso, y su versión es **menor** que la de otro paquete con el mismo nombre original (`InfName`) | Sí |
| **Sin uso** | De terceros, sin uso, y no hay otra versión mayor (incluye una versión más nueva que nunca llegó a instalarse) | Sí, con aviso: "puede ser de un dispositivo que conectas a veces" |

Reglas de seguridad *(decisiones mías, tras la revisión)*:
- **Extensión**, **Componente de software**, **Impresora** y **Cola de impresión** no se reflejan en `InfPath` aunque se usen (las impresoras se usan por la cola, no por un dispositivo). Por eso solo se ofrecen como **Versión vieja**, nunca como **Sin uso**.
- **Comparar versiones:** primero la versión (cuatro números), y con versión igual, la fecha. Si no se pudo leer la versión de un paquete, ese paquete no se marca nunca como **Versión vieja**: queda como **Sin uso** si cumple esa regla, o sin casilla si es de los tipos de arriba.
- La última barrera en todos los casos es `pnputil`: se borra **sin `/force`**, y `pnputil` se niega si el paquete está en uso. **Si la prueba del PC real (§6) muestra que `pnputil` borra un paquete en uso, el estado Sin uso no se publica**: solo se podrán marcar las versiones viejas.

### 5.3 Borrar

Al pulsar **Borrar marcados (N)**:
1. Confirmación con la lista de lo que se borra.
2. Un punto de restauración del sistema (reutiliza `RestorePoint.TryCreate`; si falla, se avisa y se sigue, como en el resto de la app).
3. Por cada paquete:
   0. Si el disco del sistema no tiene libre el tamaño de la carpeta del paquete (`%windir%\System32\DriverStore\FileRepository\<id>`) más 1 GB, ese paquete no se borra y se dice por qué *(decisión mía: el Athlon tiene poco disco)*.
   1. `pnputil /export-driver oemN.inf <copia>` en `%ProgramData%\OpTicXoptimizer\driver-backups\<id-del-paquete>\`. Si el código de salida no es 0 o no aparece el `.inf` en la copia, **no se borra** y se informa.
   2. Junto a la copia se guarda un archivo con lo que se mostró (nombre, marca, versión, fecha, tipo, `oemN.inf` original y fecha de la copia).
   3. `pnputil /delete-driver oemN.inf` (sin `/force` ni `/uninstall`). Si falla, se borra la copia recién hecha (no cambió nada) y se informa del motivo: "en uso" u otro.
4. Resumen: borrados, no borrados y por qué. Cada paso queda en el registro de cambios.

Se ejecuta en segundo plano con progreso (no en el hilo de la interfaz).

### 5.4 Copias y restaurar

Una sección **Copias** en la misma pantalla lista lo que hay en `driver-backups`, con tamaño y fecha.
- **Restaurar:** `pnputil /add-driver <copia>\<inf>` (sin `/install`: deja el paquete guardado, como estaba). Si va bien, la copia se conserva hasta que el usuario la borre.
- Cada copia se identifica por el **id del paquete** (el nombre de su carpeta), no por `oemN.inf`: Windows puede darle otro `oemN` al restaurar. Se puede restaurar más de una vez; si el paquete ya está en el almacén, Windows no lo duplica.
- `pnputil` se llama siempre por ruta completa (`%windir%\System32\pnputil.exe`). La app corre en 64 bits (`Prefer32Bit` false), así que no hay redirección de WOW64.
- **Borrar copia:** borrado permanente, con confirmación ("no se podrá restaurar").
- Se avisa de que las copias ocupan espacio (los drivers de gráfica pueden pesar más de 1 GB), así que borrar drivers viejos no libera espacio hasta borrar su copia.

### 5.5 Notas

Archivo nuevo `catalog-notes/driver-notes.yml`, cargado como `power-notes.yml` (si falta o está mal, la pantalla funciona sin notas propias y muestra la nota genérica integrada).

Cada nota:
```yaml
name: { es: Tarjeta gráfica, en: Graphics card }
summary: { es: ..., en: ... }
gaming:  { pros: { es: ..., en: ... }, cons: { es: ..., en: ... } }
laptop:  { pros: ..., cons: ... }
old-pc:  { pros: ..., cons: ... }
```

**Búsqueda (de más concreta a más general), así ningún driver se queda sin notas:**
1. marca + tipo (p. ej. AMD + Pantalla);
2. tipo (por GUID de clase);
3. marca;
4. nota genérica "Otro dispositivo".

El tipo va antes que la marca porque una nota de marca es amplia (p. ej. Microsoft firma la batería, el teclado y el USB) y la del tipo describe mejor el dispositivo. Si la marca tiene nota y no es la elegida, la fila añade debajo del resumen una línea "Sobre {marca}: {resumen de la marca}".

Las marcas se reconocen por el `Provider`/`ProviderName` con una lista de alias por marca (p. ej. "Advanced Micro Devices", "AMD"). Cuando la nota elegida es la del tipo o la genérica, la pantalla indica "Notas generales del tipo".

**Contenido v1:**
- **Tipos:** pantalla/gráfica, audio, red cableada, Wi-Fi, Bluetooth, sistema/chipset, almacenamiento (controladoras SATA/NVMe/RAID), USB, ratón, teclado, HID, cámara, biométrico, batería, monitor, impresora, puertos/serie, sensores, firmware, extensión, componente de software, procesador.
- **Notas marca + tipo** solo donde cambian de verdad el consejo *(decisión mía, para que el volumen sea revisable)*: gráfica (AMD, NVIDIA, Intel), Wi-Fi (Intel, Realtek, MediaTek, Qualcomm/Killer, Broadcom), red cableada (Realtek, Intel, Killer), audio (Realtek, Conexant, Cirrus Logic) y chipset (AMD, Intel).
- **Marcas (unas 30, una nota general por marca):** AMD, Intel, NVIDIA, Realtek, MediaTek, Qualcomm/Atheros/Killer, Broadcom, Marvell/Aquantia, Synaptics, ELAN, Conexant, Cirrus Logic, VIA, ASMedia, Logitech, Razer, Corsair, SteelSeries, HP, Dell, Lenovo, ASUS, MSI, Gigabyte, Acer, Samsung, Western Digital/SanDisk, Micron/Crucial, Kingston, Microsoft.

Las notas siguen las reglas de texto del catálogo:
- frases cortas y concretas;
- sin cifras inventadas;
- cuando algo depende del equipo, se dice.

Ejemplo de tono: *Wi-Fi en portátil — ventaja: el ahorro de energía alarga la batería; desventaja: puede subir el ping en juegos online.*

**Aprobación (spec §5.8):** `CatalogReview` añade una sección con todas las notas de drivers a `docs/catalogo-revision.md` para que el autor las apruebe antes de publicar.

### 5.6 Pantalla

Entrada nueva **Drivers** en el menú lateral, entre Energía avanzada y Probador de ratón.

```
Drivers                       [Buscar...]  Mostrar: (Todos | Viejos y sin uso)   [Actualizar]
▼ Tarjeta gráfica (3)
    AMD Radeon Graphics        AMD   31.0.21921.1000   03/2025   En uso
      Gaming: + ... − ...   Portátil: + ... − ...   PC viejo: + ... − ...
  ☐ AMD Radeon Graphics        AMD   30.0.13044.1000   06/2023   Versión vieja
▼ Audio (2)
    Realtek High Definition Audio ...
──────────────────────────────────────────────────────────────────────────────
Copias (1)   amdfendr.inf · 30.0.13044 · 1,2 GB · 01/12/2026   [Restaurar] [Borrar copia]
                                                               [Borrar marcados (1)]
```

- Agrupado por tipo, con el número de drivers.
- Notas plegadas por defecto: se abren al pulsar la fila.
- Casilla solo en filas que se pueden marcar.
- Los textos de la interfaz van en `Strings.es.xaml` / `Strings.en.xaml`.
- Estilo visual: el mismo de las demás pantallas.

## 6. Por verificar en el PC real (añadir a `docs/app-smoke-test.md`)

- Formato binario de `Version` (fecha y versión) en Windows 10 22H2 y 11; si no coincide, mostrar los valores del dispositivo (`DriverVersion`/`DriverDate`) y "desconocida" en paquetes sin uso.
- Que `pnputil /delete-driver` sin `/force` se niega con paquetes en uso, incluidos los de tipo Extensión.
- Que exportar y luego `/add-driver` deja el paquete igual que estaba (mismo `oemN.inf` o uno nuevo: se acepta cualquiera de los dos).
- Tiempo de carga de la pantalla en el Athlon.

## 7. Lo que se deja al constructor

- Nombres de clases y estructura interna (siguiendo el patrón de `PowerNotes` y las vistas existentes).
- Formato del archivo de datos de cada copia.
- La redacción de las notas, siguiendo las reglas de §5.5 y pendiente de la aprobación del autor.
- Cómo se ve el progreso del borrado.
