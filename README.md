<div align="center">

# ⚡ OpTicXoptimizer

**Optimización de Windows para gaming, transparente y 100 % reversible.**

Cada cambio explica qué hace y qué pierdes. Cada cambio se puede deshacer al valor que tenías.
Nada que te deje el PC inseguro sin avisarte. **Es gratis**: sin pagos, sin suscripción y sin cuenta.

![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)
![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)
![AME Wizard](https://img.shields.io/badge/instalaci%C3%B3n-AME%20Wizard-ff6b35)
![Estado](https://img.shields.io/badge/estado-en%20desarrollo-yellow)
![Tests](https://img.shields.io/badge/tests-1528%20pasando-brightgreen)
![Idiomas](https://img.shields.io/badge/idiomas-ES%20%7C%20EN-blue)

**Español** · [English](README.en.md)

</div>

---

## ¿Qué es?

OpTicXoptimizer tiene dos partes:

1. **Un playbook para AME Wizard**, como los de AtlasOS o ReviOS. Aplica uno de cinco perfiles: **Seguro**, **Competitivo**, **Extremo**, **Torneo** o **Hardcore**.
2. **OpTicXoptimizer menu**, una app que queda instalada. Muestra el **catálogo completo** de optimizaciones, **detecta cuáles están aplicadas** y te deja activar o revertir cada una cuando quieras. Incluye pantallas para la **energía avanzada**, el **probador de ratón**, los **drivers** (ver y borrar los viejos que ningún dispositivo usa, con copia de seguridad) y el **overclock** (guías para procesador y RAM, ajustes de memoria y subida por pasos de la gráfica con MSI Afterburner). Cada función del Catálogo dice qué ganas y qué pierdes.

   También analiza tu PC para calcular sus límites de energía, y tiene páginas de **privacidad**, **servicios**, **debloat**, **programas** (con winget), **limpieza**, **arreglos**, **diagnóstico** y **registro** para deshacer cada cambio. La página **Gráfica** enseña solo los ajustes de tu tarjeta; el **medidor de FPS** y la **latencia de drivers** te dicen si un cambio ha servido. **Hz USB** sube la frecuencia de lectura de mandos, ratones y teclados con un driver de terceros que OpTicX descarga de la página de su autor.

## Por qué es diferente

| | Packs de tweaks típicos | OpTicXoptimizer |
|---|---|---|
| Explica cada cambio | Rara vez | ✅ Qué hace y qué pierdes, en español e inglés |
| Revertir | A un valor "por defecto" inventado, o nada | ✅ Al **valor exacto que tenías antes** |
| Detecta lo aplicado | ❌ | ✅ Estado real de cada función |
| Seguridad (Defender, mitigaciones, VBS) | Se desactiva sin avisar | ✅ Nunca sin tu permiso explícito |
| Pedir apagar el antivirus para instalar | Habitual | ✅ No hace falta |
| Cambios irreversibles (borrar componentes) | Frecuentes | ✅ Ninguno; solo la limpieza borra archivos, y pregunta antes |

## Perfiles

| Perfil | Para quién | Qué incluye |
|---|---|---|
| 🟢 **Seguro** | Todo el mundo | Ajustes que no te quitan nada: Game DVR, MMCSS, límite de red, HAGS, plan de energía… |
| 🟡 **Competitivo** | Jugadores que quieren más | Seguro + servicios que un PC de gaming no usa, ahorro de energía de USB/CPU/red… |
| 🟠 **Extremo** | Quien acepta el riesgo | Competitivo + mitigaciones de CPU y aislamiento del núcleo, con aviso específico |
| 🔴 **Torneo** | PC dedicado a jugar | Extremo + sin SmartScreen ni avisos de UAC, actualizaciones manuales, listo para periféricos a 8000 Hz. Defender, la Tienda y Game Pass siguen funcionando |
| ☠️ **Hardcore** | Benchmarks, LAN, offline | Torneo + ajustes que no dan rendimiento (ocultar Seguridad de Windows, desmarcado). Defender, la Tienda y Game Pass siguen funcionando |

Antes de aplicar ves **la lista de cambios agrupada, con sus avisos**, y puedes desmarcar lo que no quieras.
Ningún perfil desactiva Defender: **Extremo** solo le añade exclusiones para las carpetas de juegos. Ningún perfil rompe la Tienda, la app Xbox, Game Pass ni los anticheats: el aislamiento del núcleo viene desmarcado porque algunos anticheats lo exigen. Windows Update pasa a manual en Torneo. Pausarlo desde la app con cualquier perfil está planeado. Cada uno tiene su aviso y todo se puede revertir desde la app.

## Cómo funciona

```mermaid
flowchart LR
    A[catalog/*.yml<br/>una función por archivo] --> B[Validador]
    B --> C[Motor]
    C -->|guarda el valor original| D[(Copias de seguridad)]
    C --> E[Registro · Servicios · Tareas<br/>bcdedit · Energía]
    F[Playbook AME] -->|OpTicX.Cli| C
    G[OpTicXoptimizer menu] --> C
```

- **Catálogo:** cada optimización es un archivo YAML con sus textos ES/EN, nivel de riesgo, valor aplicado, **valor de fábrica de Windows** y fuentes.
- **Motor:** detecta, aplica y revierte. Antes de cambiar nada guarda el valor que había, y nunca escribe sin haberlo guardado primero.
- **Seguridad del propio programa:** llama a los ejecutables de Windows siempre con ruta completa y desde carpetas protegidas, protege su carpeta de datos contra usuarios sin permisos y valida el catálogo antes de tocar nada.

## Estado del proyecto

- [x] Diseño y análisis de packs existentes
- [x] **Motor** (detectar / aplicar / revertir, copias de seguridad, línea de comandos)
- [ ] App **OpTicXoptimizer menu** (WPF, español/inglés)
- [ ] **Playbook** de AME Wizard (ES y EN) + pruebas en máquina virtual
- [ ] **Catálogo completo** con valores medidos
- [ ] Web de presentación

## Compilar y probar

Requisitos: Windows 10/11, [.NET SDK](https://dotnet.microsoft.com/download) 8 o superior (para compilar) y .NET Framework 4.8 (viene con Windows).

```powershell
dotnet build OpTicX.sln
dotnet test tests/OpTicX.Engine.Tests
```

Las pruebas **no modifican tu sistema**: usan dobles en memoria y carpetas temporales.

> ⚠️ `OpTicX.Cli.exe` pide permisos de administrador y **sí cambia el sistema**. Pruébalo solo en una máquina virtual.

```powershell
OpTicX.Cli.exe --catalog .\catalog --detect
OpTicX.Cli.exe --begin
OpTicX.Cli.exe --catalog .\catalog --prepare --profile competitivo
OpTicX.Cli.exe --catalog .\catalog --apply-group network --profile competitivo
OpTicX.Cli.exe --finish
OpTicX.Cli.exe --catalog .\catalog --revert-all
```

- `--install` copia la app a `C:\Program Files\OpTicXoptimizer` y la registra en Aplicaciones instaladas (lo usa el playbook).
- `--begin` y `--finish` abren y cierran una sesión del playbook. `--prepare` guarda en ella el perfil elegido.
- `--apply-group` sin un `--prepare` del mismo perfil en la sesión no cambia nada: escribe `skip` y sale con `0`.

Códigos de salida: `0` todo bien · `1` alguna función falló · `2` error de uso · `3` catálogo inválido o error inesperado.

## Construir el playbook

```powershell
dotnet build OpTicX.sln -c Release
dotnet run --project tools/OpTicX.Build -c Release
```

El resultado queda en `out/` (`playbook-es/`, `playbook-en/` y, si hay 7-Zip, `OpTicXoptimizer-ES.apbx` y `-EN.apbx`). Para crear el `.apbx` hace falta 7-Zip; la contraseña `malte` es la pública de AME. El `.apbx` no está firmado.

## Estructura

```
catalog/                 una optimización por archivo YAML
src/OpTicX.Engine/       motor: catálogo, cambios, copias, compatibilidad, CLI
src/OpTicX.Cli/          ejecutable que llama el playbook
tests/                   pruebas automáticas (xUnit)
docs/                    diseño y plan de construcción
```

## Aviso

OpTicXoptimizer modifica la configuración de Windows. Crea un punto de restauración y guarda tus valores originales antes de cada cambio, pero úsalo bajo tu responsabilidad y, mientras esté en desarrollo, **solo en máquinas de prueba**.

## Licencia

Todos los derechos reservados. Puedes leer el código, pero no copiarlo, modificarlo ni redistribuirlo sin permiso por escrito del autor. Ver [LICENSE](LICENSE).

Las fuentes Inter, JetBrains Mono y Plus Jakarta Sans son de sus autores y se incluyen con la licencia SIL Open Font License 1.1 (ver [sus textos](src/OpTicX.App/Fonts)).

Los paisajes para el fondo de pantalla son fotos CC0 (dominio público) y las pinturas de fantasía y anime son de David Revoy ([peppercarrot.com](https://www.peppercarrot.com), CC BY 4.0, una de ellas CC BY-SA 4.0). Los detalles están en [CREDITS.txt](assets/wallpapers/CREDITS.txt).

## Actualizaciones

La app busca versiones nuevas en los Releases de este repositorio al abrirse y con el botón «Buscar actualizaciones». Solo instala paquetes firmados con la clave de OpTicX.
