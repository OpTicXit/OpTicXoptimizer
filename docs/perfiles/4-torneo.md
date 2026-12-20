# 4. Torneo (Tournament)

> **Cambio del 20/12/2026 (decisión del autor):** Defender ya no se desactiva. «Desactivar la protección en tiempo real» salió del perfil y quedó retirada (solo se puede deshacer). El resto de esta hoja es el diseño original.

[← Extremo](3-extremo.md) · [Comparativa](README.md) · Siguiente: [Hardcore →](5-hardcore.md)

**Para quién:** un PC dedicado sobre todo a jugar, de alguien que no descarga ni ejecuta cosas de origen dudoso.
**Idea:** todo lo de **Extremo**, más quitar las **capas de seguridad que gastan recursos**: el antivirus, SmartScreen, los avisos de UAC y las actualizaciones automáticas.
**Lo que lo separa del 5:** **el PC sigue entero**. La Tienda, la app Xbox y Game Pass funcionan, Windows se puede actualizar a mano, y todo se deshace desde la app. Defender, VBS, mitigaciones e hipervisor necesitan reiniciar para volver.
**¿Uso diario?** Solo si sabes lo que haces. Navegar y descargar sin antivirus es tu responsabilidad.

## Requisitos y avisos

- **Protección contra alteraciones:** el usuario debe apagarla a mano en Seguridad de Windows antes de aplicar. El playbook y la app lo explican y abren la página correcta. Si sigue encendida, se aplica todo lo demás y Defender se salta (aparece en el log y en la app).
- **Pantalla de aviso propia** en el playbook, con cada punto desmarcable.
- Recomendación en el aviso: tener otro antivirus o no usar este PC para banca ni para descargas.

## Qué añade a Extremo

Origen: **M** = visto en MiniOS · **N** = nuevo (propuesta).

| Grupo | Qué hace | Qué pierdes | Riesgo | Origen |
|---|---|---|---|---|
| Microsoft Defender | Solo con directivas: apaga la protección en tiempo real, la supervisión de comportamiento, el análisis de descargas, la protección en la nube y el envío de muestras. Los servicios de Defender no se tocan. Se omite mientras la Protección contra alteraciones siga encendida. Menos uso de CPU y disco, sobre todo al cargar juegos. Requiere reinicio. | **No hay antivirus en tiempo real.** Una descarga maliciosa se ejecuta sin freno. Windows puede reactivarlo tras una actualización grande; la app lo mostrará como "revertido por Windows". | Alto | M |
| SmartScreen | Desactiva SmartScreen en el Explorador, en las apps y en la Tienda. | Ya no avisa al abrir un `.exe` descargado desconocido ni de webs de phishing en Edge. | Alto | M |
| UAC sin preguntas | `ConsentPromptBehaviorAdmin=0`, `PromptOnSecureDesktop=0`. **UAC sigue activo** (`EnableLUA=1`), así que la Tienda y Game Pass funcionan. | Cualquier programa que pida permisos de administrador los obtiene **sin aviso**, incluido un malware. | Alto | M (variante) |
| Windows Update manual | Directiva `NoAutoUpdate=1`: no descarga ni instala nada solo; el usuario actualiza desde Configuración cuando quiera. También deja de instalar drivers por Windows Update (`ExcludeWUDriversInQualityUpdate=1`), para que no sustituya tu driver de NVIDIA, AMD o Intel. | Los parches de seguridad no llegan solos. **En Windows Home estas directivas pueden no respetarse.** | Alto | N |
| Hipervisor de Windows | `bcdedit /set hypervisorlaunchtype off`. Completa el apagado de VBS. | WSL 2, Docker Desktop, Windows Sandbox, máquinas Hyper-V y el modo Hyper-V de emuladores como BlueStacks. | Medio | M |

## Periféricos a 8000 Hz (ratón y teclado de alta frecuencia)

**Qué se puede y qué no:**
- **Los Hz los elige el periférico, no Windows.** Los 8000 Hz se activan en el software del fabricante (Razer Synapse, Logitech G HUB, Wooting, etc.), y el periférico tiene que admitirlos (USB de alta velocidad). Ningún ajuste de Windows sube un ratón de 1000 Hz a 8000.
- **Lo que sí hace Windows:** que el PC **aguante** 8000 Hz sin tirones, saltos ni picos de CPU. Un ratón a 8000 Hz manda 8000 interrupciones por segundo. Si la CPU duerme o el puerto USB ahorra energía, llegan agrupadas o tarde.
- **"Retraso nulo" no existe, pero:**
  - A 1000 Hz el ratón informa cada 1 ms; a 8000 Hz, cada 0,125 ms. **Se ganan menos de 0,9 ms.**
  - Lo que más se nota es **menos variación** (*jitter*): el movimiento es más uniforme.
  - El retraso total (juego + render + monitor) suele ser de 10–30 ms, así que también cuentan los FPS, NVIDIA Reflex / AMD Anti-Lag y los Hz del monitor.

**Qué añade Torneo para esto** (Competitivo ya trae sin ahorro de energía USB/PCIe, sin *core parking*, temporizador y ratón 1:1):

| Grupo | Qué hace | Qué pierdes | Riesgo | Origen |
|---|---|---|---|---|
| Ahorro de energía de cada dispositivo USB | Desmarca "Permitir que el equipo apague este dispositivo" en cada ratón, teclado, mando, receptor inalámbrico y hub USB (`EnhancedPowerManagementEnabled=0`, `SelectiveSuspendEnabled=0`, `AllowIdleIrpInD3=0`). | Más consumo con el PC en reposo. **Aviso en portátiles.** | Bajo | N |
| Estados de reposo de la CPU | Procesador al 100 % mínimo y sin reposo profundo (`IDLEDISABLE=1` en el plan de energía). Las interrupciones se atienden al instante. | **Más temperatura, ruido y consumo** siempre, aunque no juegues. **Desmarcado por defecto**; en portátiles, no disponible. | Medio | N |
| Interrupciones del controlador USB | Atiende el controlador USB (xHCI) con un núcleo distinto del 0 (el más cargado). No toca el modo MSI, que casi todos traen ya activado. Menos tirones con 8000 Hz. | Nada visible si va bien. Un valor erróneo puede dejar el USB sin funcionar hasta revertir; hay punto de restauración. **Desmarcado por defecto.** | Alto | N |
| Probador de ratón (en la app) | Mide los Hz reales que llegan a Windows y su variación mientras mueves el ratón. Así ves si los 8000 Hz se cumplen de verdad. | Nada. | — | N |

**Consejos que la app muestra** (no se aplican; son físicos):
- Conecta el ratón o su receptor **directamente a un puerto USB trasero de la placa**, nunca a un hub ni al frontal.
- Si puedes, un solo dispositivo de 8000 Hz por controlador USB.
- En inalámbrico, deja el receptor cerca del ratón con el alargador del fabricante.
- Si un juego da tirones a 8000 Hz, prueba 4000 o 2000 Hz. Algunos motores no aguantan 8000.

**Lo que no se hace, a propósito:** bajar `MouseDataQueueSize`. Ya está en "Lo que ningún perfil hace", y a 8000 Hz es peor todavía: la cola se llena y **se pierden movimientos**.

## Qué **no** toca

- UAC completo (`EnableLUA`).
- Los servicios de Windows Update.
- Las páginas de Configuración.
- La Tienda, la app Xbox y Game Pass.
- Lectura de CD/DVD.
