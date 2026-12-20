# 3. Extremo

> **Cambio del 20/12/2026 (decisión del autor):** el aislamiento del núcleo (VBS/HVCI) viene desmarcado, porque algunos anticheats lo exigen.

> **Cambio del 20/12/2026 (revisión del registro):** se retiran las opciones que, según la documentación de Microsoft, no hacen nada o pueden perder datos: el cierre rápido al apagar (AutoEndTasks cierra sin preguntar si guardar; sigue en el Catálogo, solo a mano y con riesgo alto). Quien las tenga aplicadas puede deshacerlas en el Catálogo. Detalle en [Comparativa](README.md).

[← Competitivo](2-competitivo.md) · [Comparativa](README.md) · Siguiente: [Torneo →](4-torneo.md)

**Para quién:** el jugador competitivo que quiere cada FPS y entiende lo que cede.
**Idea:** todo lo de **Competitivo**, más quitar las **protecciones del procesador y del núcleo que cuestan rendimiento**. El antivirus, los avisos y las actualizaciones siguen funcionando.
**¿Uso diario?** Sí, con cuidado: no ejecutes programas de origen dudoso.
**Pantalla de aviso propia** en el playbook (ya en el diseño).

## Qué añade a Competitivo

Origen: **D** = ya en el diseño · **M** = visto en MiniOS · **N** = nuevo (propuesta).

| Grupo | Qué hace | Qué pierdes | Riesgo | Origen |
|---|---|---|---|---|
| Mitigaciones de CPU (Spectre, Meltdown y similares) | Desactiva los parches del procesador (`FeatureSettingsOverride=3`, `FeatureSettingsOverrideMask=3`). Requiere reinicio. | Protección frente a programas maliciosos que leen la memoria de otros procesos. **La ganancia es grande en Intel antiguos (hasta ~9.ª gen.) y casi nula en CPUs recientes.** | Alto | D |
| Aislamiento del núcleo (VBS) e integridad de memoria (HVCI) | Apaga la virtualización que protege el núcleo de Windows. Microsoft reconoce que afecta a los juegos y sugiere apagarla si se prioriza el rendimiento. Requiere reinicio. | Protección frente a drivers maliciosos o vulnerables. **Hay que comprobar con los anticheats** (Vanguard, FACEIT, EAC, BattlEye) antes de publicar. | Alto | D |
| Exclusiones de Defender para juegos | Defender **sigue activo**, pero deja de escanear las carpetas de Steam, Epic, EA, Ubisoft, Battle.net y Xbox. Menos tirones al cargar y al compilar shaders. | Un malware escondido en esas carpetas no se detectaría al leerlo. | Medio | N |
| Indexación de búsqueda | Desactiva `WSearch`: el disco deja de indexar en segundo plano. | La búsqueda en Inicio y en el Explorador es más lenta e incompleta. Afecta a Outlook. | Medio | M |
| SysMain (Superfetch) | Deja de precargar en memoria las apps más usadas. | En discos duros (HDD), las apps tardan más en abrir. En SSD casi no se nota. | Medio | N |

## Qué **no** toca

Defender (solo exclusiones), SmartScreen, UAC, Windows Update, la Tienda y Game Pass.
