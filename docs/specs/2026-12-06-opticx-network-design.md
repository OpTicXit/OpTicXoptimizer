# Página Red — diseño

Aprobado por el autor: alcance C (ajustes, estado, DNS y ping) y enfoque 1 (DNS como ajustes del catálogo).

## Intención
Red es la primera página «Próximamente» que se llena. Debe parecerse a las páginas de red de las referencias: estado de la conexión, ajustes de latencia, cambio de DNS y una prueba de ping. Todo lo que cambie el sistema tiene que deshacerse igual que el resto de la app: con su «Revertir», con «Revertir todo» y con la copia de seguridad.

## Objetivos
La página Red, de arriba abajo:

1. **Encabezado:** «Optimizar» · «Red», y un subtítulo.
2. **Tarjeta «Tu conexión»:** solo lee el sistema con `System.Net.NetworkInformation`.
   - **Adaptador activo:** el que está levantado, no es loopback ni túnel y tiene puerta de enlace. Si hay varios, el de menor métrica.
   - **Datos:** nombre, tipo («Cable», «Wi-Fi» u «Otro»), velocidad del enlace, IPv4 local y servidores DNS actuales.
   - **Sin conexión:** «Sin conexión de red».
   - **Actualización:** se lee al abrir la página y con un botón «Actualizar».
3. **Tarjeta «DNS»:** selector de una sola opción.
   - **Opciones:**
     - Automático (el de tu red)
     - Cloudflare: 1.1.1.1 y 1.0.0.1
     - Google: 8.8.8.8 y 8.8.4.4
     - Quad9: 9.9.9.9 y 149.112.112.112
   - **Al elegir un proveedor:** si ya hay otro aplicado, se revierte primero y después se aplica el nuevo. «Automático» revierte el que esté aplicado.
   - **Botón «Vaciar caché DNS»:** ejecuta `ipconfig /flushdns`. Es una acción suelta, no un ajuste.
4. **Tarjeta «Ping»:** el botón «Probar» envía 4 pings a 1.1.1.1, 8.8.8.8 y 9.9.9.9, uno tras otro.
   - **Resultado por destino:** media en ms y pérdida en %.
   - **Sin respuesta:** «Sin respuesta».
   - **Límites:** nada sale sin pulsar el botón y no se envía ningún dato del equipo.
5. **Tarjeta «Ajustes de red»:** las filas del catálogo de la categoría `network`. Son las mismas instancias de `TweakRowViewModel` que usa el Catálogo, así que el estado se comparte y siguen apareciendo también en el Catálogo.
   - Las 4 de hoy: Bluetooth, Wi-Fi, energía de la tarjeta y límite de red.
   - Una nueva: **«Desactivar el algoritmo de Nagle»**. Pone `TcpAckFrequency=1` y `TCPNoDelay=1` (DWORD) en `HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{guid}` de cada interfaz. Su valor por defecto es `<absent>`.

## Motor
- **Nuevo cambio `tcpip-interface`:** `{ name, kind, applied, default }`. Se expande en un `RegistryChange` por cada subclave de `...\Tcpip\Parameters\Interfaces` que tenga dirección (un valor `DhcpIPAddress` o `IPAddress` no vacío). Sigue el patrón de `ExpandDevice`: las claves sin permiso se saltan.
- **Nuevo cambio `dns`:** `{ servers: [ip, ip] }`. Se expande en un `DnsChange` por cada interfaz con dirección, igual que el anterior.
  - **Detect:** lee `NameServer` (REG_SZ) de la clave de la interfaz.
    - «applied» si coincide con los servidores (separados por comas o espacios).
    - «default» si está vacío o no existe (DHCP).
    - En cualquier otro caso, «other».
  - **Backup:** guarda el valor de `NameServer` anterior, incluido «vacío».
  - **Apply:** `netsh interface ipv4 set dnsservers name=<índice> source=static address=<ip1> register=primary validate=no`, y después `add dnsservers name=<índice> address=<ip2> index=2 validate=no`. El índice de la interfaz se saca del GUID.
  - **Revert:**
    - si lo guardado está vacío: `set dnsservers name=<índice> source=dhcp`;
    - si no: se vuelven a poner los servidores guardados, en orden.
  - Usa el `ICommandRunner` existente, así que en los tests va con un falso.
- **Tres ajustes nuevos:** `dns-cloudflare`, `dns-google` y `dns-quad9`.
  - Categoría nueva `dns`, `profiles: []` y riesgo bajo.
  - El Catálogo excluye la categoría `dns`: no aparece en sus chips ni en su lista. Así no se pueden encender dos a la vez desde allí.
  - «Revertir todo» los incluye, porque recorre todos los ajustes.

## No objetivos
- **IPv6:** el DNS de IPv6 no se toca.
- **DNS sobre HTTPS:** queda fuera.
- **Autoajuste de TCP:** no se incluye. Desactivarlo suele bajar la velocidad de descarga y Microsoft recomienda dejarlo en «normal».
- **Ping:** no hay ping a servidores de juegos ni a direcciones que escriba el usuario.
- **Perfiles:** ningún perfil aplica los ajustes de DNS ni el de Nagle.

## Antiobjetivos
- **Sin internet al revertir:** un adaptador que se queda sin DNS es un fallo grave. Por eso el Revert tiene que devolver exactamente lo guardado, y los tests lo comprueban.
- **Conexiones de fuera:** ninguna sale sin que el usuario pulse algo.

## Restricciones
- WPF net48, sin paquetes NuGet nuevos y con iconos Segoe MDL2.
- Textos es/en propios, con las mismas claves en los dos idiomas.
- Los tests no tocan el registro real ni ejecutan `netsh`, `ipconfig` ni pings reales. El ping y la lectura de red van detrás de interfaces que los tests sustituyen.
- La guía sigue sin pasar por Red.

## Enfoques
1. **Elegido: el DNS como ajustes del catálogo**, con un tipo de cambio `dns`. Entra solo en «Revertir todo», en la copia de seguridad y en el contador de la barra. La página se encarga de que no haya dos proveedores a la vez.
2. **Descartado: el DNS como función aparte con su propio guardado.** Quedaría fuera de «Revertir todo» y de los perfiles, y sería un segundo sistema de deshacer.

## Decisiones del constructor
- El DNS se detecta por el registro y se cambia con `netsh`. Escribir solo el registro no lo aplica hasta reiniciar el adaptador.
- Las interfaces se resuelven al aplicar. Un adaptador que aparezca después no queda incluido hasta el siguiente cambio, igual que pasa con `device`.
- El ajuste de Nagle no entra en ningún perfil: los juegos actuales ya desactivan Nagle por su cuenta y el beneficio es dudoso.
- En la tarjeta de estado, el tipo «Wi-Fi» corresponde a `Wireless80211`, «Cable» a `Ethernet` y `GigabitEthernet`, y el resto es «Otro».
- La velocidad se muestra como `Speed/1e6` Mb/s, o «—» si es 0 o -1.
