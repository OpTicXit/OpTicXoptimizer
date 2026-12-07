# OpTicX: siguientes fases (sesión del sábado 12/12/2026, 19:00)

Estado de partida: v0.6.3 publicada. Hardware está completo (Overclock, Drivers, Ratón, Monitor en vivo y BIOS), igual que Red, la intro animada y el aviso de actualización. Quedan en «Próximamente»: **Privacidad, Servicios, Debloat, Limpieza, Diagnóstico y Registro**.

El autor trae material nuevo:
- imágenes de Windows (ISO);
- playbooks;
- más optimizaciones;
- programas para añadir.

## Fase 1: recepción y análisis del material (sábado)
1. **Entrega.** El autor deja todo en `analisis/entrada/2026-12-12/`, una carpeta por elemento. `analisis/` no se sube nunca a git.
2. **Solo análisis estático.** Nada se ejecuta ni se instala:
   - **ISO:** se montan en solo lectura. Se comparan sus paquetes WIM, servicios, tareas y colmenas del registro con una ISO original.
   - **Playbooks (.apbx):** se descomprimen y se leen sus YAML y scripts.
   - **Optimizaciones:** se leen los `.reg`, `.bat`, `.ps1` y `.exe`; de los `.exe`, solo las cadenas y la firma.
   - **Programas:** origen, firma, licencia y si tienen instalación silenciosa.
3. **Informe por elemento** en `analisis/`. Para cada uno:
   - qué hace;
   - qué se puede aprovechar;
   - riesgo;
   - licencia: si es GPL, solo se toman ideas;
   - si ya está en el catálogo.
4. **Tabla de veredictos:**
   - **Usar:** se asigna a Seguro, Competitivo, Extremo o solo menú.
   - **Duplicado.**
   - **Arriesgado.**
   - **Descartar.**

   Con esta tabla, el autor elige qué entra.

## Fase 2: añadir optimizaciones al catálogo
- Cada cambio nuevo entra en el YAML del catálogo con:
  - su reversión;
  - evidencia;
  - el rango de compilaciones de Windows donde aplica;
  - textos propios en español e inglés.
- Se valida con `CatalogValidator`, con tests y regenerando los playbooks ES/EN.
- Los perfiles Seguro, Competitivo y Extremo solo cambian con la aprobación del autor.

## Fase 3: programas para añadir (decidir el sábado)
Hay que preguntar al autor cómo quiere que funcione.
- **Opciones:**
  - una página «Programas» con una lista curada que se instala con winget;
  - descargas desde la web oficial con comprobación de hash y firma;
  - solo enlaces.
- **Regla:** nunca se descargan ni ejecutan instaladores sin firma o sin hash verificado.
- **Antes de implementar:** se escribe el diseño y se aprueba.

## Fase 4: secciones «Próximamente»
Se ordenan según lo que aporte el material. Lo previsible:
1. Privacidad
2. Servicios
3. Debloat
4. Limpieza
5. Diagnóstico
6. Registro

Cada sección sigue este proceso:
1. diseño;
2. plan;
3. implementación nativa con un revisor final;
4. fusión en main y versión nueva, que se publica cuando el autor lo pida.

## Fase 5: pruebas en un PC real (PC de pruebas de 4 GB con AMD Athlon)
Comprobar:
- la actualización desde la app de 0.6.x a la última;
- la intro con el anillo de carga;
- el aviso de actualización en cualquier página;
- Monitor en vivo y BIOS: lecturas WMI y `shutdown /r /fw`;
- el playbook en AME Wizard.

## Pendientes pequeños
- Drivers: «Buscar actualizaciones» sigue siendo una tarjeta pendiente.
- Las versiones v0.2.0 y v0.2.1 en GitHub tienen archivos con el nombre de usuario. Hay que ofrecer borrarlos.
- `RelayCommand` no está enganchado a `CommandManager`; afecta a la página Red.
- Los aplazados de Hardware: GPUs con el mismo nombre, «—» sin motivo, y la fecha de la BIOS en la cultura de Windows y no en el idioma de la app.

## Reglas que siguen vigentes
- Nada de datos personales en commits ni archivos.
- Confirmar antes de subir a GitHub, publicar o descargar.
- Ningún paquete NuGet nuevo.
- Los tests nunca tocan el registro real ni ejecutan la app, la CLI o el playbook.
