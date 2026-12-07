# Página Red — plan

> Ejecución: nativa, un revisor final.

**Objetivo:** llenar la página Red con 4 tarjetas: estado de la conexión, DNS, ping y ajustes de red.

**Arquitectura:**
- **Ajustes:** dos tipos de cambio nuevos en el motor, `tcpip-interface` y `dns`, que se expanden por interfaz como `device`.
- **DNS:** los 3 proveedores son ajustes del catálogo (categoría `dns`) que el Catálogo oculta.
- **Página:** `NetworkViewModel` comparte las filas de `MainViewModel.Catalog.Rows`. El estado y el ping van detrás de interfaces que los tests sustituyen.

**Tech:** C# net48 WPF MVVM, xUnit.
- Tests: `dotnet test tests/OpTicX.Engine.Tests`
- Capturas: `OPTICX_SCREENSHOTS=1 dotnet test --filter ScreenshotRender`

**Spec:** docs/specs/2026-12-06-opticx-network-design.md

## Restricciones globales
- Sin paquetes NuGet nuevos. Textos es/en con las mismas claves.
- Los tests no tocan el registro real ni ejecutan `netsh`, `ipconfig` ni pings reales.
- Raíz de las interfaces: `HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{guid}`.
- Nombre de la conexión: `HKLM\SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}\{guid}\Connection`, valor `Name`.
- Proveedores DNS:
  - Cloudflare: `1.1.1.1,1.0.0.1`
  - Google: `8.8.8.8,8.8.4.4`
  - Quad9: `9.9.9.9,149.112.112.112`
- Destinos del ping: 1.1.1.1, 8.8.8.8 y 9.9.9.9, con 4 envíos cada uno.

## Foco de la revisión
- **Revertir el DNS en un adaptador que estaba en DHCP:** vuelve a `source=dhcp`, sin dejar servidores puestos.
- **Revertir el DNS en un adaptador con servidores fijos propios:** vuelve exactamente a esos servidores, en su orden.
- **Pasar de Cloudflare a Google en la página:** primero se revierte Cloudflare y luego se aplica Google, así que la copia guardada sigue siendo la original.
- **Equipo sin interfaces con dirección:** los ajustes de DNS y Nagle salen «No compatible» (sin cambios) y la página no falla.
- **Ping sin red o con tiempo agotado:** muestra «Sin respuesta» y no lanza excepción.

### Task 1: Motor — `tcpip-interface` y `dns`
**Archivos:**
- `Catalog/TweakDefinition.cs`: `TcpipInterfaceSpec { Name, Kind, Applied, Default }` y `DnsSpec { List<string> Servers }`.
- `ChangeSpec`: propiedades `TcpipInterface` y `Dns`.
- `Changes/DnsChange.cs`.
- `ChangeFactory`: `ExpandInterfaces()`, que comparten los dos tipos.
- `CatalogValidator`:
  - las dos ramas nuevas;
  - `dns`: servidores IPv4 válidos, de 1 a 2, con applied = join(",") y default `<absent>`;
  - `tcpip-interface`: kind `dword`.
- Tests en `tests/OpTicX.Engine.Tests/NetworkChangeTests.cs`.

**Pasos:**

1. **`ExpandInterfaces`:** subclaves de la raíz, ordenadas, que tengan un `DhcpIPAddress` no vacío y distinto de `0.0.0.0`, o un `IPAddress` (string[]) con alguna dirección distinta de `0.0.0.0`. Las claves sin permiso se saltan.
   - `tcpip-interface` da un `RegistryChange(new RegistrySpec{Path=raíz\guid,…})` por interfaz.
   - `dns` da un `DnsChange(guid, servers, reg, runner)` por interfaz que tenga nombre de conexión.
2. **`DnsChange : IChange`:**
   - Key `dns:{guid}`; AppliedValue `string.Join(",", servers)`; DefaultValue `Values.Absent`; TargetExists `true`.
   - **ReadCurrent:** `NameServer` vacío o nulo → `Values.Absent`. Si no, se parte por `,` o espacio y se une con `,`.
   - **Write(Absent):** `netsh.exe interface ipv4 set dnsservers name="<Name>" source=dhcp`.
   - **Write(lista):**
     1. `… set dnsservers name="<Name>" source=static address=<ip1> register=primary validate=no`;
     2. por cada ip siguiente: `… add dnsservers name="<Name>" address=<ip> index=<n> validate=no`.
   - Un ExitCode distinto de 0 lanza `InvalidOperationException`. Antes de escribir, cada ip se valida con `IPAddress.TryParse` (IPv4); si falla, `ArgumentException`.
3. **Tests**, con el registro falso y el runner falso que ya existen:
   - `Dns_Expands_OnlyInterfacesWithAddressAndName`
   - `Dns_ReadCurrent_EmptyIsAbsent_AndNormalisesSeparators` (`"1.1.1.1 1.0.0.1"` → `"1.1.1.1,1.0.0.1"`)
   - `Dns_Write_Absent_RunsDhcp`
   - `Dns_Write_List_RunsSetThenAdd` (comandos exactos)
   - `Dns_Write_BadIp_Throws`
   - `Dns_ApplyThenRevert_RestoresOriginalStatic`: va por `TweakEngine` con un registro falso que actualiza `NameServer` cuando el runner falso recibe netsh, y comprueba que el último comando vuelve a poner los servidores originales.
   - `TcpipInterface_Expands_PerInterfaceRegistryChange`
   - `Validator_RejectsBadDnsServer`
4. Ejecutar los tests, que deben pasar, y hacer commit `feat(engine): dns and tcpip-interface change types`.

### Task 2: Catálogo
**Archivos:** `catalog/network/nagle-off.yml`, `catalog/dns/dns-cloudflare.yml`, `catalog/dns/dns-google.yml`, `catalog/dns/dns-quad9.yml`.
- **`nagle-off`:**
  - grupo `nagle`, `profiles: []`, riesgo bajo, `windows: { min: 19045 }`;
  - 2 cambios `tcpip-interface`: `TcpAckFrequency` y `TCPNoDelay`, dword, applied `'1'` y default `<absent>`;
  - fuente: la documentación de Microsoft sobre TCP/IP o `TcpAckFrequency`.
- **`dns-*`:**
  - `category: dns`, grupo con su id, riesgo bajo, `profiles: []`;
  - un cambio `dns: { servers: [...] }`;
  - textos propios;
  - fuentes: la página oficial de cada proveedor y la de netsh.
- **Comprobación:** pasan los tests que ya cargan y validan el catálogo real. Si un test cuenta los ajustes, se actualiza. Commit.

### Task 3: App — lectura de red y ping
**Archivos:** `src/OpTicX.App/Network/NetworkStatus.cs`.
- `interface INetworkReader { NetworkSnapshot Read(); }`, con `NetworkSnapshot { Name, Kind ("cable"|"wifi"|"other"), SpeedMbps (long, 0 = desconocida), Ipv4, Dns (string) }`. Devuelve `null` si no hay conexión.
- `WindowsNetworkReader`:
  - usa `NetworkInterface.GetAllNetworkInterfaces()`, con estado Up, sin Loopback ni Tunnel y con puerta de enlace IPv4;
  - si hay varias, la de menor `GetIPv4Properties().Index`.
- `interface IPinger { PingResult Ping(string host, int count); }`, con `PingResult { AvgMs (double?), LossPct (int) }`.
- `WindowsPinger`: `System.Net.NetworkInformation.Ping`, con 1000 ms de tiempo de espera. Las excepciones cuentan como pérdida.

### Task 4: App — `NetworkViewModel` y vista
**Archivos:** `ViewModels/NetworkViewModel.cs`, `Views/NetworkView.xaml(.cs)`, `MainViewModel`, `MainWindow.xaml` (DataTemplate), `SoonViewModel` (quitar Network), `CatalogViewModel` (ocultar `dns`), Strings es/en.

- **Constructor:** `NetworkViewModel(IEnumerable<TweakRowViewModel> rows, CliContext ctx, OperationRunner runner, Localizer loc, INetworkReader reader, IPinger pinger, ICommandRunner commands)`.
- **Estado:** `Snapshot`, `HasConnection`, `Refresh` (ICommand). La lectura va por `Task.Run` y vuelve por el SynchronizationContext, como en Perfiles.
- **DNS:**
  - `DnsOptions`: una lista de `DnsOption { Id (null = automático), Label, IsSelected }`. Lo seleccionado sale de la fila `IsOn`, o «Automático» si no hay ninguna.
  - `SelectDns(string id)`: si es el mismo, no hace nada; si no, revierte la fila encendida (`ToggleAsync` sobre ella) y después, si `id != null`, aplica la nueva.
  - `FlushDns`: `ipconfig.exe /flushdns`; avisa con un toast si falla.
- **Ping:** `PingResults` (lista de `{ Host, Text }`) y `RunPing`. El ping va en `Task.Run` y está desactivado mientras se ejecuta. El texto es «{0} ms · {1}% pérdida» o `Net.NoReply`.
- **Filas:** `Rows`, las filas de categoría `network`, ordenadas por nombre.
- **`MainViewModel`:**
  - la rama `Page.Network && IsLoaded` crea `NetworkViewModel(Catalog.Rows, …, new WindowsNetworkReader(), new WindowsPinger(), Context.Commands)`;
  - `SoonViewModel.IsSoon(Network)` pasa a ser `false`;
  - en el menú se quita la etiqueta PRONTO de Red: la fila usa el estilo normal.
- **`CatalogViewModel`:** `Matches` y `Categories` excluyen `dns`.
- **Vista:** el encabezado (Optimizar · Red · subtítulo) y las 4 tarjetas, con los estilos `Card`/`SectionLabel` existentes. Las filas usan la misma plantilla que el Catálogo; si es un recurso del Catálogo, se mueve a Components.xaml.
- **Tests:**
  - `Network_SelectDns_RevertsPreviousThenApplies`, con un engine falso de ajustes encendidos;
  - `Network_NoConnection_ShowsNoConnection`;
  - `Network_PingNoReply_ShowsNoReply`;
  - `Catalog_HidesDnsCategory`;
  - `Main_NetworkPage_IsNotSoon`;
  - el smoke test sigue pasando.
- Captura «red» añadida a ScreenshotRender. Commit.

### Task 5: Capturas, revisor final y commit
