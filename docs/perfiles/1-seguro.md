# 1. Seguro

> **Cambio del 20/12/2026 (revisión del registro):** se retiran las opciones que, según la documentación de Microsoft, no hacen nada o pueden perder datos: la prioridad MMCSS de la tarea «Games» (SFIO Priority no se usa y Priority se ignora con la categoría High). Quien las tenga aplicadas puede deshacerlas en el Catálogo. Detalle en [Comparativa](README.md).

[← Comparativa](README.md) · Siguiente: [Competitivo →](2-competitivo.md)

**Para quién:** cualquiera, también portátiles y PCs de trabajo.
**Idea:** solo ajustes que mejoran los juegos **sin quitar nada que se use**. Si dudas, este.
**¿Uso diario?** Sí.

## Qué incluye

Origen: **D** = ya en el diseño · **C** = ya en el catálogo · **M** = visto en MiniOS · **N** = nuevo (propuesta).

| Grupo | Qué hace | Qué pierdes | Riesgo | Origen |
|---|---|---|---|---|
| Game DVR y captura en segundo plano | Desactiva la grabación continua de la Barra de juegos (`AppCaptureEnabled=0`, `GameDVR_Enabled=0`, directiva `AllowGameDVR=0`). | Grabar clips con Win+Alt+G/R. La Barra de juegos sigue abriendo. | Bajo | D, C, M |
| Optimizaciones de pantalla completa (FSO) | Los juegos usan pantalla completa "de verdad" (`GameDVR_FSEBehaviorMode=2`). Menos latencia en algunos juegos. | Alt+Tab puede tardar un poco más; las notificaciones no aparecen encima del juego. | Bajo | D, M |
| MPO (superposiciones de varios planos) | Desactiva MPO, la causa de parpadeos y tirones en algunas GPU. | En portátiles, algo más de consumo al reproducir vídeo. | Bajo | D |
| Limitación de red multimedia | `NetworkThrottlingIndex=0xFFFFFFFF`: Windows deja de frenar la red mientras suena audio o vídeo. | Nada. | Bajo | D, C, M |
| Reserva para tareas de fondo | `SystemResponsiveness=10` (por defecto 20): menos CPU reservada para tareas en segundo plano. | El audio o el streaming de fondo puede ir algo peor mientras juegas. | Bajo | D, M |
| HAGS (programación de GPU por hardware) | La GPU gestiona su propia memoria (`HwSchMode=2`). Solo si la GPU y el driver lo admiten. Requiere reinicio. | En algunos drivers antiguos puede dar tirones; se revierte. | Bajo | D, M |
| Plan de energía de alto rendimiento | Activa el plan "OpTicX Alto rendimiento", una copia de Alto rendimiento (o de Equilibrado si falta). La CPU no baja de frecuencia tan rápido. Los ajustes de energía seleccionados de los demás perfiles se escriben en este plan. | Más consumo. **En portátiles, aviso.** | Bajo | D |
| Apps en segundo plano | Las apps de la Tienda no se ejecutan escondidas. | Algunas apps (Correo, Teams de la Tienda) no avisan si están cerradas. | Bajo | D |
| Telemetría básica | Telemetría al mínimo que permite la edición (`AllowTelemetry=1` en Home/Pro). | Nada funcional. | Bajo | D, M |
| Anuncios y sugerencias | `ContentDeliveryManager` completo (todas las `SubscribedContent-*`, apps instaladas en silencio, sugerencias), "experiencias del consumidor", ID de publicidad. | Sugerencias de Inicio y de Configuración, fondos de Spotlight en la pantalla de bloqueo. | Bajo | M, N |

## Qué **no** toca

Seguridad, servicios, apps instaladas y nada que quite funciones.
