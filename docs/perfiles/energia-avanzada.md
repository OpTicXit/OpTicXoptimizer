# Energía avanzada: opciones ocultas del plan de energía

[← Comparativa](README.md)

> **Estado:** aprobado el 30/11/2026 (diseño, secciones 5.2, 5.4 y 5.6). Es a la vez un punto del perfil Competitivo y una pantalla nueva de la app.

## Qué son

Windows tiene **más de 100 ajustes de energía**: procesador, USB, PCIe, disco, gráficos, suspensión, batería… La mayoría están **ocultos**. Cada ajuste tiene en el registro un valor `Attributes`, y si vale `1`, no aparece en "Opciones de energía → Configuración avanzada".

`HKLM\SYSTEM\CurrentControlSet\Control\Power\PowerSettings\<grupo>\<ajuste>`

Hacerlos visibles no cambia nada del funcionamiento. Solo permite verlos y cambiarlos.

## Tres partes

### 1. En el perfil Competitivo (y superiores): mostrar todos

- **Qué hace:** pone `Attributes=2` en todos los ajustes ocultos.
- **Cómo se revierte:** el motor guarda el valor original de cada uno.
- **Riesgo:** ninguno. Solo cambia lo que se ve.

### 2. En los perfiles: configurar **solo** los que importan para jugar

No se configuran **todos**, a propósito:
- Muchos dependen del procesador (Intel o AMD, núcleos P y E), de si es portátil y del fabricante.
- Un valor "de internet" puede **dejar la CPU frenada** a baja frecuencia o **calentarla** sin ganar nada.
- Otros (brillo, tapa, batería crítica) no tienen que ver con jugar.

#### Ajustes que configuran los perfiles

Seguro activa el plan "OpTicX Alto rendimiento" (copia de Alto rendimiento, o de Equilibrado si falta). Los ajustes de esta tabla se escriben en ese plan, no en el plan del usuario.

| Ajuste (nombre en Windows) | Valor | Perfil | Qué pierdes |
|---|---|---|---|
| Estacionamiento de núcleos, mínimo de núcleos (`CPMINCORES`) | 100 % | Competitivo | Más consumo en reposo |
| Preferencia de rendimiento energético (`PERFEPP`) | 0 (máximo rendimiento) | Competitivo | Más consumo |
| Configuración de suspensión selectiva USB | Deshabilitado | Competitivo | Más consumo |
| Tiempo de espera de suspensión selectiva del concentrador USB | 0 (nunca) | Competitivo | Más consumo |
| Administración de energía de vínculos de USB 3 | Desactivado | Competitivo | Más consumo. Ayuda con ratones de 8000 Hz |
| Administración de energía de estado de vínculo (PCIe) | Desactivado | Competitivo | Más consumo |
| Deshabilitar inactividad del procesador (`IDLEDISABLE`) | Sí, **desmarcado por defecto** | Torneo | Mucha más temperatura y consumo siempre |

- **Página Energía (2026-12-13):** «OpTicXit Power plan» aplica además la configuración completa del autor (`catalog-notes/power-notes.yml`), igual en portátiles: sin reposo del procesador, umbrales 0 %/10 %, núcleos de rendimiento primero. Los perfiles no desactivan el reposo, salvo la opción desmarcada de Torneo.
- **En portátiles solo se cambian los valores "enchufado" (AC).** Los de batería (DC) quedan como estaban, salvo que el usuario los cambie en la app.
- Antes de publicar: probar cada valor en Intel, AMD y en un procesador híbrido (núcleos P y E).

### 3. En la app: pantalla "Energía avanzada"

Para ver, cambiar e investigar **todos** los ajustes, no solo los de los perfiles.

```
Energía avanzada                         Plan: OpTicX Alto rendimiento ▾
[Buscar: usb                ]   [x] Mostrar ocultos   [ ] Solo los que usa OpTicX

▾ Configuración USB
  Suspensión selectiva USB                  Enchufado: [Deshabilitado ▾]  Batería: [Habilitado ▾]
    Windows: "Permite que el controlador USB apague puertos sin uso."
    OpTicX:  Desactivado evita cortes de ratón y mando. Pierdes: más consumo.   Riesgo: bajo
    Por defecto: Habilitado          [Restablecer]   [Ocultar de nuevo]
  Administración de energía de vínculos de USB 3   Enchufado: [Desactivado ▾]  ...
▸ Procesador (34)
▸ PCI Express (1)
▸ Disco duro (3)
```

**Qué muestra cada ajuste:**
- **El nombre y la descripción que da el propio Windows**, en el idioma del sistema. Se leen con la API de energía (`PowerReadFriendlyName`, `PowerReadDescription`), así que no hay que traducir más de 100 textos a mano.
- **Una nota de OpTicX** (ES/EN), solo en los ajustes que conocemos: para qué sirve en juegos, valor recomendado, qué pierdes y riesgo. Es el "indagar más" que pide el usuario.
- Valor actual **enchufado** y **con batería**. Los valores posibles salen de Windows: lista de opciones, o mínimo, máximo y unidad.
- **Valor por defecto** y un botón **Restablecer**.
- Si el ajuste está **oculto**, con opción de mostrarlo u ocultarlo uno a uno.

**Seguridad:**
- Antes del primer cambio, el motor guarda el valor original, igual que con el resto de funciones.
- "Restaurar todo" devuelve todos los ajustes de energía tocados.
- Los ajustes de la tabla anterior llevan el aviso de riesgo; los demás, una etiqueta "Sin nota de OpTicX: cámbialo bajo tu responsabilidad".

## Qué necesita el motor

- **Leer todos los ajustes:** enumerarlos con la API de energía (`PowerEnumerate`), con su nombre, descripción, rango, valores AC/DC y atributo oculto.
- **Cambio "mostrar ocultos":**
  - recorre los ajustes en lugar de usar una clave fija;
  - guarda en la copia de seguridad el `Attributes` original de cada uno;
  - para revertir, vuelve a poner cada `Attributes` como estaba.
- **Valores:** el tipo `PowerSettingChange` que ya existe sirve para los de los perfiles. La pantalla de la app lo usa también para los cambios manuales.
