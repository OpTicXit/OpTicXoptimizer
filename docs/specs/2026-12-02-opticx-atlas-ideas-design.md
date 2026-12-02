# Ideas de Atlas 0.6.2 en el catálogo (plan 7): diseño

Fecha: 2026-12-02. Origen: análisis estático de Atlas 0.6.2 (`analisis/atlas-0.6.2.md`), con la aprobación del autor ("agrégalo todo") y su petición de llevar también "desactivar dispositivos" y "quitar Defender del todo" al catálogo.

## Intención
Añadir al catálogo los ajustes de Atlas que nos faltan y que ayudan al juego o a la privacidad. Se escriben con nuestro código y nuestros textos: Atlas es GPL-3, así que usamos sus ideas y valores, nunca sus scripts ni sus textos. Todo debe seguir siendo reversible desde la app, igual que el resto del catálogo.

## Objetivos
1. Nueve funciones nuevas o ampliadas, repartidas en perfiles:

| id | Perfil | Cambio |
|---|---|---|
| `nic-power-off` (ampliada) | el suyo de ahora | Además de `PnPCapabilities`, pone a 0 `AutoDisableGigabit`, `ApCompatMode`, `SipsEnabled`, `ReduceSpeedOnPowerDown` y `DMACoalescing` en la clave del driver de cada adaptador PCI de red, **solo si el valor ya existe** |
| `fth-off` | Competitivo | `HKLM\SOFTWARE\Microsoft\FTH\Enabled=0` |
| `ntfs-8dot3-off` | Competitivo | `HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsDisable8dot3NameCreation=1` (solo archivos nuevos) |
| `maintenance-wake-off` | Seguro | `HKLM\SOFTWARE\Policies\Microsoft\Windows\Task Scheduler\Maintenance\WakeUp=0` |
| `sleep-study-off` | Competitivo | Tarea `\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem` desactivada, y `Enabled=0` en `WINEVT\Channels` para `Microsoft-Windows-SleepStudy/Diagnostic`, `Microsoft-Windows-Kernel-Processor-Power/Diagnostic` y `Microsoft-Windows-UserModePowerService/Diagnostic` |
| `telemetry-tasks-off` | Competitivo | Tareas CEIP `Consolidator` y `UsbCeip`, `DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector`, `Flighting\FeatureConfig\UsageDataReporting` y `Autochk\Proxy` desactivadas |
| `delivery-optimization-off` | Competitivo | Directiva `DeliveryOptimization\DODownloadMode=0` |
| `windows-ai-off` | Competitivo | Directivas de Recall (`DisableAIDataAnalysis=1`, `AllowRecallEnablement=0`) y Click to Do (`DisableClickToDo=1`), solo en 24H2 o posterior |
| `reserved-storage-off` | Torneo | `dism /Online /Set-ReservedStorageState /State:Disabled`, leído con `/Get-ReservedStorageState` |

2. Dos funciones **solo de la app** (`profiles: []`), de riesgo alto, que pidió el autor:
   - **`devices-unused-off`**: desactiva dispositivos que la mayoría de PCs no usan. Se buscan por **ID de hardware**, no por nombre: Atlas busca nombres en inglés y en un Windows en español no encuentra nada. Grupo 1, "sin uso": adaptador de red de depuración del kernel (`ROOT\KDNIC`), enumerador de bus compuesto (`ROOT\CompositeBus`), altavoz del sistema (`ACPI\PNP0800`), SMBus de Intel (`PCI\VEN_8086&CC_0C05`), Intel Management Engine (`PCI\VEN_8086&CC_0780`), controladores PCI de memoria y RAM (`CC_0580`, `CC_0500`) y de adquisición de datos (`CC_1180`). Grupo 2, "temporizadores", en otra función (`devices-timers-off`): HPET (`ACPI\PNP0103`), temporizador del sistema (`ACPI\PNP0100`), reloj CMOS (`ACPI\PNP0B00`), controlador DMA (`ACPI\PNP0200`) y coprocesador numérico (`ACPI\PNP0C04`). Las dos llevan `laptop-warn`. Al revertir se vuelven a activar exactamente los dispositivos que se desactivaron.
   - **`defender-remove`**: Defender apagado del todo. Lleva las directivas de `defender-realtime-off` y además pone en `disabled` los servicios `WinDefend`, `WdNisSvc`, `WdNisDrv`, `WdFilter`, `WdBoot` y `Sense`. Condición `tamper-off`: con la Protección contra alteraciones encendida se omite, igual que hoy. Al revertir vuelven los valores originales. Necesita reiniciar.

## Restricciones
- Todo reversible: se guarda el valor original antes de cambiarlo (TweakEngine/BackupStore). Funciona en español y en inglés y con Windows 19045 o posterior.
- **Cambio en la especificación principal §5.4 ("Defender en Torneo y Hardcore")**: "Los servicios de Defender no se tocan" pasa a ser "solo los toca `defender-remove`, una función de la app que el usuario elige a mano". Se mantiene que no se usan trucos para saltarse la Protección contra alteraciones.
- Los servicios de Defender están protegidos: ni un administrador puede cambiar su `Start`. Hace falta ejecutar `sc.exe` como **TrustedInstaller**: el motor arranca el servicio TrustedInstaller y lanza el proceso con su identidad. Es lo mismo que hacen Atlas y AME. Solo se usa para los servicios que pida la función y nunca para algo que llegue desde fuera.

## Enfoques considerados
- **Defender**:
  - (a) Servicios como TrustedInstaller desde la app. **Elegido**: reversible y funciona desde la app.
  - (b) El paquete CBS "NoDefender" de Atlas. Descartado: es binario y GPL, y para instalarlo hay que manipular la confianza de CBS.
  - (c) Modo seguro. Descartado: obliga a reiniciar dos veces y es frágil.
- **Dispositivos**:
  - Por ID de hardware. **Elegido**: no depende del idioma.
  - Por nombre, como Atlas. Descartado: en español no encuentra nada.
- **8.3, Sleep Study, FTH**: por registro, que el motor ya sabe guardar y revertir, en vez de `fsutil`, `wevtutil` y `rundll32`. Solo el almacenamiento reservado necesita un comando nuevo (`dism`).

## Lo que construye el plan
- Dos tipos de cambio nuevos en el motor: `pnp-device` (desactivar y activar por ID de hardware con `pnputil /disable-device` y `/enable-device`, guardando qué instancias se tocaron) y `reserved-storage` (dism).
- Un ejecutor TrustedInstaller y la opción `trusted-installer: true` en `service:`.
- Si `device:` no admite ya "solo si existe", una opción `only-if-present`.
- Textos de la app y del playbook, notas de revisión del catálogo y pruebas en tests y en `docs/app-smoke-test.md`.

## No objetivos
- No se copian: borrar puntos de restauración, el menú de arranque antiguo ni la comprobación de deriva tras Windows Update (esta queda como idea aparte).
