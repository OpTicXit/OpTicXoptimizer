# 5. Hardcore

> **Cambio del 20/12/2026 (decisión del autor):** ningún perfil rompe la Tienda, Xbox, Game Pass ni los anticheats, y Defender sigue activo. «UAC completo» y «Windows Update desactivado» salieron del perfil (siguen en el catálogo, solo a mano). Hardcore queda como Torneo más «Ocultar Seguridad de Windows» (desmarcada). El resto de esta hoja es el diseño original.

[← Torneo](4-torneo.md) · [Comparativa](README.md)

**Para quién:** un PC para benchmarks, LAN, juego offline o para experimentar. No es para navegar, ni para banca, ni para trabajar.
**Idea:** todo lo de **Torneo**, más **todo lo que se puede quitar**, aunque no dé rendimiento o rompa cosas. Es el sistema "pelado" al estilo MiniOS, pero **reversible desde la app**.
**Lo que lo separa del 4:** aquí **se aceptan roturas**:
- la Tienda, la app Xbox y Game Pass pueden dejar de abrir o de instalar juegos;
- Windows no se actualiza ni a mano hasta revertir;
- algunos ajustes solo sirven para "dejarlo limpio", sin ganancia de rendimiento.

**¿Uso diario?** No.

## Requisitos y avisos

- Los mismos que el perfil 4: Protección contra alteraciones apagada a mano. Defender se desactiva solo con directivas, sin tocar sus servicios, y se omite si la protección sigue encendida.
- **Doble confirmación:**
  - en el playbook, una página de aviso propia más otra de "¿Seguro?";
  - en la app, escribir el nombre del perfil para confirmar.
- Muchos puntos piden reinicio.

## Qué añade a Torneo

Origen: **M** = visto en MiniOS · **N** = nuevo (propuesta).
**Rendimiento:** cuánto aporta a los juegos, según mi criterio.

| Grupo | Qué hace | Qué pierdes | Rendimiento | Riesgo | Origen |
|---|---|---|---|---|---|
| UAC completo | `EnableLUA=0`: desaparece UAC. Todo corre como administrador. Requiere reinicio. | **Las apps de la Tienda (app Xbox, Game Pass, Calculadora, Fotos…) pueden negarse a abrir.** Cualquier programa tiene control total del PC. | Ninguno | Muy alto | M |
| Windows Update desactivado | Desactiva `wuauserv` y `UsoSvc` y fija la pausa hasta 2099, como MiniOS. `WaaSMedicSvc` está protegido y no se toca: Windows puede reactivarlos (la app lo muestra como "revertido por Windows"). | Ningún parche ni a mano. **La Tienda y Game Pass pueden fallar al instalar o actualizar juegos.** | Mínimo | Muy alto | M |
| Ocultar Seguridad de Windows en Configuración | `SettingsPageVisibility="hide:windowsdefender"`. Recuperación sigue visible. | No ves en Configuración que estás desprotegido. | Ninguno | Alto | M |

### Marcados por defecto (decidido)

- **UAC completo** y **Windows Update desactivado:** marcados. Es lo que define el perfil.
- **Ocultar Seguridad/Recuperación:** **desmarcado**, con la etiqueta "Rendimiento: ninguno" visible. Quien lo quiera lo marca a sabiendas.

La lectura de CD, DVD y UDF (`cdfs`/`udfs`) se quitó: Windows ya los trae desactivados por defecto, así que no cambiaba nada.

## Lo que ni siquiera este perfil hace

La lista de "Lo que ningún perfil hace" de la [comparativa](README.md): borrar archivos del sistema, desactivar todos los servicios, IPv6, `csrss`, etc. Esos ajustes rompen Windows o no son reversibles, no solo "quitan cosas".
