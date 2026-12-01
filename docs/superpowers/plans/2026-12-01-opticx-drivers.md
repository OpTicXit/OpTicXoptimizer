# Apartado Drivers (plan 5): plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** una pantalla "Drivers" en la app que lista todos los drivers del PC con notas para gaming, portátil y PC viejo, y que borra drivers viejos sin uso guardando antes una copia restaurable.

**Architecture:**
- **Motor** (`src/OpTicX.Engine/Drivers/`):
  - un lector del registro (`DriverStoreReader`) saca los paquetes del almacén y los dispositivos;
  - un clasificador (`DriverClassifier`) decide el estado de cada uno;
  - un buscador de notas (`DriverNotes`) da la nota más concreta;
  - un limpiador (`DriverCleaner`) exporta, borra y restaura con `pnputil`.
- **App:** `DriversViewModel`/`DriversView` siguen el patrón de Energía avanzada: carga en segundo plano con `OperationRunner`, agrupación con `ListCollectionView`, textos en `Strings.*.xaml`.
- **Contenido:** `catalog-notes/driver-notes.yml`. La herramienta de build añade una sección con esas notas a `docs/catalogo-revision.md`, para que el autor las apruebe.

**Tech Stack:** C# (LangVersion latest), .NET Framework 4.8, WPF, xUnit, YamlDotNet. Sin paquetes nuevos.

**Spec:** `docs/specs/2026-12-01-opticx-drivers-design.md`, que complementa `docs/specs/2026-11-23-opticxoptimizer-design.md`.

**Fuera de este plan:**
- La aprobación de las notas por el autor (spec principal 5.8). Este plan genera el documento para hacerla.
- La prueba en el PC real: los puntos de spec §6 pasan a `docs/app-smoke-test.md` (Task 7).

## Global Constraints

- net48, `Prefer32Bit` false, sin paquetes NuGet nuevos; `dotnet build OpTicX.sln` con 0 advertencias y todos los tests en verde.
- Nada de PowerShell ni WMI para listar. No se interpreta el texto de salida de `pnputil` (va traducido): solo su código de salida y los archivos que deja.
- `pnputil` siempre por ruta completa: `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe")`.
- Borrar **sin `/force` y sin `/uninstall`**. Restaurar **sin `/install`**. Códigos de salida 0 y 3010 = éxito.
- Copias en `%ProgramData%\OpTicXoptimizer\driver-backups\<id-del-paquete>\`. La carpeta se crea con `SecureDataDirectory.Ensure`.
- Validación en la frontera:
  - nombre publicado: `\Aoem\d{1,5}\.inf\z` (sin distinguir mayúsculas);
  - id de paquete: `\A[A-Za-z0-9_.\-]{1,200}\z`;
  - nombre original del INF: `\A[A-Za-z0-9_.\-]{1,100}\.inf\z`.
  
  Lo que no cumple, no se toca y se registra.
- Todo texto visible en ES y EN. Las notas siguen las reglas del catálogo: frases cortas, sin cifras inventadas; cuando algo depende del equipo, se dice.
- Cada operación que cambia el sistema (exportar, borrar, restaurar, borrar copia) queda en el registro de cambios (`CliContext.Log`).
- La pantalla no entra en la playbook ni en la CLI.

## Review Focus

1. **`Version` binario ausente, corto o raro:** el paquete se muestra con versión "desconocida", nunca es **Versión vieja** y no rompe la carga. Test en Task 1 y Task 2.
2. **Dos o más paquetes con el mismo INF original y ninguno en uso:** solo los de versión menor son **Versión vieja**; el mayor queda **Sin uso**. Test en Task 2.
3. **`pnputil /export-driver` devuelve 0 pero no aparece el `.inf` en la copia:** no se borra. Test en Task 5.
4. **Falla el borrado de un paquete en medio de una tanda:** se borra su copia recién hecha y se sigue con el siguiente. El resumen dice cuál falló. Test en Task 5.
5. **Una clave del registro con acceso denegado** (p. ej. `Control\Class\{GUID}\Properties`): se salta y la lista carga igual. Test en Task 1.

---

### Task 1: Lector del almacén de drivers

**Files:**
- Create: `src/OpTicX.Engine/Drivers/DriverPackage.cs`, `src/OpTicX.Engine/Drivers/DriverDevice.cs`, `src/OpTicX.Engine/Drivers/DriverVersionBlob.cs`, `src/OpTicX.Engine/Drivers/DriverStoreReader.cs`
- Test: `tests/OpTicX.Engine.Tests/DriverStoreReaderTests.cs`

**Interfaces:**
- Produces:
  - `class DriverPackage { string Id; string PublishedName /* "oem12.inf", null si es de Windows */; string OriginalInf; string Provider; Guid ClassGuid; DateTime? Date; Version Version /* null si no se pudo leer */; bool IsThirdParty => PublishedName != null; }`
  - `class DriverDevice { string Key /* ruta completa de la clave NNNN */; Guid ClassGuid; string Description; string Provider; string Version; DateTime? Date; string InfPath; }`
  - `static class DriverVersionBlob { static bool TryParse(byte[] data, out Guid classGuid, out DateTime? date, out Version version); }`
  - `class DriverStoreReader { DriverStoreReader(IRegistry reg); IReadOnlyList<DriverPackage> ReadPackages(); IReadOnlyList<DriverDevice> ReadDevices(); IReadOnlyDictionary<Guid,string> ReadClassNames(); }`

Rutas (spec §5.1):
- **Paquetes:** `HKLM\SYSTEM\DriverDatabase\DriverPackages\<id>`, con los valores `(Default)` (nombre publicado; solo cuenta si cumple el patrón `oemN.inf`), `InfName`, `Provider` y `Version`.
- **Dispositivos:** `HKLM\SYSTEM\CurrentControlSet\Control\Class\{GUID}\NNNN` (solo subclaves de 4 dígitos), con `DriverDesc`, `ProviderName`, `DriverVersion`, `DriverDate` (formato `M-d-yyyy`, cultura invariante) e `InfPath`. Una subclave sin `InfPath` no es un dispositivo con driver y se omite.
- **Nombres de clase:** el valor `(Default)` de `Control\Class\{GUID}` y, si falta, el valor `Class`.

`Version` binario (comprobado en el PC del autor):
- bytes 8–23: GUID de clase (`new Guid(byte[16])`);
- bytes 24–31: FILETIME UTC; `0` → `null`;
- bytes 32–39: un `ulong` little-endian. La versión es mayor = bits 48–63, menor = 32–47, compilación = 16–31, revisión = 0–15.

`TryParse` devuelve false si `data` es null o tiene menos de 40 bytes. Cualquier clave que lance excepción al leerse se salta.

- [ ] **Step 1: Write the failing tests**

```csharp
// Muestra real (Intel AlderLakePCH-PSystem.inf, oem1.inf)
const string Hex = "00FF0900000000007DE9364D25E3CE11BFC108002BE1031800807BB1D20F9C010700240001000A000000000000000000";

[Fact] public void VersionBlob_parses_real_sample() {
    Assert.True(DriverVersionBlob.TryParse(FromHex(Hex), out var cls, out var date, out var ver));
    Assert.Equal(new Guid("4d36e97d-e325-11ce-bfc1-08002be10318"), cls);
    Assert.Equal(new Version(10, 1, 36, 7), ver);
    Assert.Equal(new DateTime(1968, 7, 18), date.Value.Date);
}
[Fact] public void VersionBlob_rejects_short_or_null() { /* null y 39 bytes → false */ }
[Fact] public void ReadPackages_reads_third_party_and_inbox() {
    // FakeRegistry: paquete "alderlakepch-psystem.inf_amd64_c27b" con (Default)="oem1.inf", InfName, Provider="INTEL", Version=FromHex(Hex)
    // y paquete "display.inf_amd64_aaaa" sin (Default) → IsThirdParty false
    // Assert: PublishedName "oem1.inf", OriginalInf "AlderLakePCH-PSystem.inf", Version 10.1.36.7, ClassGuid System
}
[Fact] public void ReadPackages_bad_blob_gives_null_version() { /* Version = new byte[3] → paquete presente, Version null, Date null, ClassGuid Guid.Empty */ }
[Fact] public void ReadPackages_ignores_default_that_is_not_oem() { /* (Default)="..\\evil.inf" → PublishedName null */ }
[Fact] public void ReadDevices_reads_numbered_subkeys_only() {
    // Control\Class\{4d36e968-...}\0000 con DriverDesc "NVIDIA GeForce RTX 3050 Laptop GPU", ProviderName "NVIDIA",
    // DriverVersion "32.0.16.1714", DriverDate "9-17-2026", InfPath "oem91.inf"; y una subclave "Properties" y una "0001" sin InfPath
    // Assert: un solo dispositivo, Date 2026-09-17, InfPath "oem91.inf"
}
[Fact] public void ReadDevices_skips_denied_keys() { /* FakeRegistry.Denied contiene ...\{GUID}\Properties y ...\{GUID2} → no lanza, devuelve los demás */ }
[Fact] public void ReadClassNames_prefers_default_then_class() { }
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~DriverStoreReaderTests`
Expected: FAIL, porque los tipos aún no existen.

- [ ] **Step 3: Implement the four types in `src/OpTicX.Engine/Drivers/`** with the signatures above.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~DriverStoreReaderTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/OpTicX.Engine/Drivers tests/OpTicX.Engine.Tests/DriverStoreReaderTests.cs
git commit -m "feat(drivers): read driver packages and devices from the registry"
```

### Task 2: Estado de cada driver

**Files:**
- Create: `src/OpTicX.Engine/Drivers/DriverEntry.cs`, `src/OpTicX.Engine/Drivers/DriverClassifier.cs`
- Test: `tests/OpTicX.Engine.Tests/DriverClassifierTests.cs`

**Interfaces:**
- Consumes: `DriverPackage`, `DriverDevice` (Task 1).
- Produces:
  - `enum DriverStatus { InUse, Windows, OldVersion, Unused }`
  - `class DriverEntry { string Name; string Provider; Guid ClassGuid; string VersionText; DateTime? Date; DriverStatus Status; bool CanMark; bool CannotTellUse; string PublishedName; string OriginalInf; string PackageId; bool IsDevice; }`
  - `static class DriverClassifier { static IReadOnlyList<DriverEntry> Classify(IReadOnlyList<DriverPackage> packages, IReadOnlyList<DriverDevice> devices); static readonly IReadOnlyCollection<Guid> HiddenUseClasses; }`

Reglas (spec §5.2):
- **Una fila por dispositivo:** `IsDevice` true, `Name = Description` y versión/fecha del dispositivo. El estado es `InUse` si su `InfPath` es `oemN.inf`, y `Windows` si es otro INF. `CanMark` es false.
- **Una fila por paquete de terceros que ningún dispositivo usa:** en uso = algún `InfPath` igual a su `PublishedName`, sin distinguir mayúsculas. `Name = OriginalInf`, versión y fecha del paquete, `VersionText` = `Version.ToString()` o null.
  - **OldVersion** si existe otro paquete (de terceros o de Windows) con el mismo `OriginalInf` y es mayor. "Mayor" compara `Version` y, si son iguales, `Date`. Si la versión de cualquiera de los dos es null, no se compara.
  - **Unused** en el resto de casos.
- Los paquetes de Windows sin uso **no generan fila**.
- `HiddenUseClasses` contiene Extension `e2f84ce7-8efa-411c-aa69-97454ca4cb57`, SoftwareComponent `5c4c3332-344d-483c-8739-259e934c9cc8`, Printer `4d36e979-e325-11ce-bfc1-08002be10318` y PrintQueue `1ed2bbf9-11f0-4084-b21f-ad83a8e6dcdc`. En esas clases, un paquete `Unused` lleva `CanMark` false y `CannotTellUse` true. `OldVersion` sí se puede marcar.
- `CanMark` es true para `OldVersion` y para `Unused` fuera de `HiddenUseClasses`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Device_with_oem_inf_is_in_use_and_not_markable() { }
[Fact] public void Device_with_windows_inf_is_windows() { }
[Fact] public void Used_package_gets_no_extra_row() { /* oem91.inf usado por un dispositivo → 1 fila (la del dispositivo) */ }
[Fact] public void Unused_inbox_package_is_hidden() { }
[Fact] public void Lower_version_of_same_inf_is_old_and_markable() {
    // oem5 amdfendr.inf 30.0.13044.1000 (sin uso) y oem7 amdfendr.inf 31.0.21921.1000 (en uso)
    // Assert: fila de oem5 Status OldVersion, CanMark true
}
[Fact] public void Newer_unused_version_is_unused_not_old() {
    // oem7 31.x sin uso, oem5 30.x en uso → oem7 Unused
}
[Fact] public void Three_unused_same_inf_only_lower_two_are_old() { }   // Review Focus 2
[Fact] public void Equal_version_compares_date() { }
[Fact] public void Null_version_is_never_old() { }                      // Review Focus 1
[Fact] public void Extension_unused_cannot_be_marked() {
    // clase Extension, sin otra versión → Unused, CanMark false, CannotTellUse true
}
[Fact] public void Extension_old_version_can_be_marked() { }
[Fact] public void InfPath_match_ignores_case() { /* "OEM5.INF" frente a "oem5.inf" */ }
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~DriverClassifierTests`
Expected: FAIL.

- [ ] **Step 3: Implement `DriverEntry`, `DriverStatus` and `DriverClassifier.Classify`**

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~DriverClassifierTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/OpTicX.Engine/Drivers tests/OpTicX.Engine.Tests/DriverClassifierTests.cs
git commit -m "feat(drivers): classify drivers as in use, old or unused"
```

### Task 3: Modelo y búsqueda de notas

**Files:**
- Create: `src/OpTicX.Engine/Drivers/DriverNotes.cs`, `src/OpTicX.Engine/Drivers/DriverTypeKey.cs`
- Test: `tests/OpTicX.Engine.Tests/DriverNotesTests.cs`

**Interfaces:**
- Consumes: `LocalizedText` (`OpTicX.Engine.Catalog`).
- Produces:
  - `class DriverNoteSide { LocalizedText Pros; LocalizedText Cons; }`
  - `class DriverNote { LocalizedText Name; LocalizedText Summary; DriverNoteSide Gaming; DriverNoteSide Laptop; DriverNoteSide OldPc; }`. En YAML: `name`, `summary`, `gaming`, `laptop`, `old-pc`, con `pros`/`cons` y `es`/`en`.
  - `class DriverVendor { List<string> Aliases; DriverNote Note; }`
  - `class DriverNotesData { Dictionary<string, DriverVendor> Vendors; Dictionary<string, DriverNote> Classes; Dictionary<string, DriverNote> VendorClasses; DriverNote Generic; }`. En YAML: `vendors`, `classes`, `vendor-classes`, `generic`.
  - `enum DriverNoteLevel { VendorClass, Vendor, Class, Generic }`
  - `class DriverNoteMatch { DriverNote Note; DriverNoteLevel Level; }`
  - `class DriverNotes { static DriverNotes Load(string file); static DriverNotes From(DriverNotesData data); DriverNotesData Data { get; } string VendorOf(string provider); DriverNoteMatch Find(string provider, string typeKey); DriverNote ClassNote(string typeKey); static readonly DriverNote BuiltInGeneric; }`
  - `static class DriverTypeKey { const string Wifi = "wifi"; static string For(Guid classGuid, string name); }`

Comportamiento:
- **Claves de tipo** (`typeKey`): el GUID de clase en minúsculas con llaves (`"{4d36e968-e325-11ce-bfc1-08002be10318}"`), o `"wifi"`. `DriverTypeKey.For` devuelve `"wifi"` cuando la clase es Net `4d36e972-e325-11ce-bfc1-08002be10318` y el nombre cumple `(?i)wi-?fi|wireless|wlan|802\.11|\Anetwtw|\Anetwlv|rtwlan|mtkwl|\Aathw|bcmwl|qcamain`. En los demás casos devuelve el GUID.
- **`VendorOf`:** devuelve la clave de la primera marca con un alias que aparezca en `provider` como palabra completa, sin distinguir mayúsculas. El alias se escapa con `Regex.Escape` y se envuelve en `(?<![A-Za-z0-9])…(?![A-Za-z0-9])`. Devuelve null si ninguna coincide.
- **`Find`:** busca en este orden y devuelve la primera nota que encuentre (spec §5.5):
  1. `VendorClasses["<marca>|<typeKey>"]`;
  2. `Vendors[marca].Note`;
  3. `Classes[typeKey]`;
  4. `Generic`;
  5. `BuiltInGeneric`.
- **`ClassNote(typeKey)`:** `Classes[typeKey]` o null. La app lo usa para el nombre del grupo.
- **`Load`:** igual que `PowerNotes.Load`, con YamlDotNet y `HyphenatedNamingConvention`. Si el archivo falta o es inválido, devuelve notas vacías (solo `BuiltInGeneric`) y nunca lanza excepción. Las claves de los diccionarios no distinguen mayúsculas.
- **`BuiltInGeneric`:** `Name` = "Otro dispositivo"/"Other device"; `Summary` = "Driver de un dispositivo sin notas propias de OpTicX."/"Driver for a device OpTicX has no specific notes for.". Los seis lados dicen "Sin notas para este caso."/"No notes for this case.".

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Find_prefers_vendor_class_then_vendor_then_class_then_generic() { /* DriverNotesData en memoria con las cuatro capas; quitar una a una */ }
[Fact] public void VendorOf_matches_whole_words_only() {
    // aliases amd: ["AMD", "Advanced Micro Devices"] → "Advanced Micro Devices, Inc." = amd; "AMD" = amd; "Samdisk" = null
}
[Fact] public void Unknown_vendor_uses_class_note() { /* Level == Class */ }
[Fact] public void Missing_file_gives_builtin_generic() { /* Load("no-existe.yml").Find("x", "{...}").Level == Generic, Note == BuiltInGeneric */ }
[Fact] public void Invalid_yaml_gives_builtin_generic() { }
[Fact] public void TypeKey_detects_wifi_by_name_or_inf() {
    // Net + "Intel(R) Wi-Fi 6 AX201 160MHz" → "wifi"; Net + "netwtw10.inf" → "wifi"; Net + "Realtek PCIe GbE Family Controller" → GUID Net
    // Display + "Wireless Display" → GUID Display (solo Net se divide)
}
[Fact] public void Load_reads_hyphenated_yaml() { /* archivo temporal con vendor-classes y old-pc */ }
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~DriverNotesTests`
Expected: FAIL.

- [ ] **Step 3: Implement `DriverNotes` and `DriverTypeKey`**

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~DriverNotesTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/OpTicX.Engine/Drivers tests/OpTicX.Engine.Tests/DriverNotesTests.cs
git commit -m "feat(drivers): driver notes model with vendor and type fallback"
```

### Task 4: Contenido de las notas y su revisión

**Files:**
- Create: `catalog-notes/driver-notes.yml`
- Modify: `tools/OpTicX.Build/CatalogReview.cs`, `tools/OpTicX.Build/Program.cs` (añadir la sección al documento de revisión)
- Regenerate: `docs/catalogo-revision.md`
- Test: `tests/OpTicX.Engine.Tests/RealDriverNotesTests.cs`, `tests/OpTicX.Engine.Tests/CatalogReviewTests.cs`

**Interfaces:**
- Consumes: `DriverNotes`, `DriverNotesData` (Task 3).
- Produces: `static string CatalogReview.RenderDriverNotes(DriverNotesData data)`, que devuelve Markdown con una sección `## Notas de drivers`. `Program` añade su salida al final de `docs/catalogo-revision.md` cuando genera la revisión (`--review`).

**Contenido obligatorio** (spec §5.5). Cada nota trae `summary` y los seis lados en ES y EN; las de `classes` y `vendors` traen también `name`.

- **`classes`** (24 claves). Antes de escribirlas, compara los GUID con la página de Microsoft "System-Defined Device Setup Classes Available to Vendors".

  | Tipo | GUID |
  |---|---|
  | Display | `4d36e968-e325-11ce-bfc1-08002be10318` |
  | Media (audio) | `4d36e96c-e325-11ce-bfc1-08002be10318` |
  | Net (red cableada) | `4d36e972-e325-11ce-bfc1-08002be10318` |
  | Wi-Fi | `wifi` |
  | Bluetooth | `e0cbf06c-cd8b-4647-bb8a-263b43f0f974` |
  | System (chipset) | `4d36e97d-e325-11ce-bfc1-08002be10318` |
  | HDC (SATA) | `4d36e96a-e325-11ce-bfc1-08002be10318` |
  | SCSIAdapter (NVMe/RAID) | `4d36e97b-e325-11ce-bfc1-08002be10318` |
  | USB | `36fc9e60-c465-11cf-8056-444553540000` |
  | Mouse | `4d36e96f-e325-11ce-bfc1-08002be10318` |
  | Keyboard | `4d36e96b-e325-11ce-bfc1-08002be10318` |
  | HIDClass | `745a17a0-74d3-11d0-b6fe-00a0c90f57da` |
  | Camera | `ca3e7ab9-b4c3-4ae6-8251-579ef933890f` |
  | Image | `6bdd1fc6-810f-11d0-bec7-08002be2092f` |
  | Biometric | `53d29ef7-377c-4d14-864b-eb3a85769359` |
  | Battery | `72631e54-78a4-11d0-bcf7-00aa00b7b32a` |
  | Monitor | `4d36e96e-e325-11ce-bfc1-08002be10318` |
  | Printer | `4d36e979-e325-11ce-bfc1-08002be10318` |
  | Ports | `4d36e978-e325-11ce-bfc1-08002be10318` |
  | Sensor | `5175d334-c371-4806-b3ba-71fd53c9258d` |
  | Firmware | `f2e7dd72-6468-4e36-b6f1-6488f42c1b52` |
  | Extension | `e2f84ce7-8efa-411c-aa69-97454ca4cb57` |
  | SoftwareComponent | `5c4c3332-344d-483c-8739-259e934c9cc8` |
  | Processor | `50127dc3-0f36-415e-a6cc-4cb3be910b65` |

- **`vendors`** (30 claves, cada una con alias):
  - `amd` (AMD, Advanced Micro Devices, ATI Technologies)
  - `intel`
  - `nvidia`
  - `realtek`
  - `mediatek`
  - `qualcomm` (Qualcomm, Atheros, Killer, Rivet Networks)
  - `broadcom`
  - `marvell` (Marvell, Aquantia)
  - `synaptics`
  - `elan` (ELAN, ELANTECH)
  - `conexant`
  - `cirrus-logic`
  - `via`
  - `asmedia`
  - `logitech`
  - `razer`
  - `corsair`
  - `steelseries`
  - `hp` (HP, Hewlett-Packard)
  - `dell`
  - `lenovo`
  - `asus` (ASUS, ASUSTeK)
  - `msi` (MSI, Micro-Star)
  - `gigabyte`
  - `acer`
  - `samsung`
  - `western-digital` (Western Digital, SanDisk)
  - `micron` (Micron, Crucial)
  - `kingston`
  - `microsoft`
- **`vendor-classes`** (16 claves, formato `marca|tipo`):
  - Display: `amd`, `nvidia`, `intel`
  - `wifi`: `intel`, `realtek`, `mediatek`, `qualcomm`, `broadcom`
  - Net: `realtek`, `intel`, `qualcomm`
  - Media: `realtek`, `conexant`, `cirrus-logic`
  - System: `amd`, `intel`
- **`generic`:** la nota "Otro dispositivo".

**Reglas de texto:**
- Las de `catalog-notes/power-notes.yml`: frases cortas y concretas, sin cifras inventadas, y "depende del equipo" cuando sea así.
- Tono de ejemplo (spec): *Wi-Fi en portátil — ventaja: el ahorro de energía alarga la batería; desventaja: puede subir el ping en juegos online.*
- Ninguna nota recomienda descargar drivers de webs que no sean del fabricante, ni herramientas de terceros.

- [ ] **Step 1: Write the failing tests**

```csharp
// RealDriverNotesTests: carga ../../catalog-notes/driver-notes.yml (misma forma de localizar el repo que RealCatalogTests)
[Fact] public void File_loads_and_has_generic() { }
[Fact] public void Every_required_class_is_present() { /* las 24 claves de la tabla */ }
[Fact] public void Every_required_vendor_is_present_with_aliases() { /* las 30 claves */ }
[Fact] public void Every_required_vendor_class_is_present() { /* las 16 claves */ }
[Fact] public void Every_note_is_complete_in_both_languages() { /* summary + 6 lados, es y en no vacíos; name en classes y vendors */ }
[Fact] public void Every_class_key_is_guid_or_wifi_and_vendor_class_refers_to_known_vendor() { }
// CatalogReviewTests
[Fact] public void RenderDriverNotes_lists_every_class_and_vendor() { /* contiene "## Notas de drivers" y el name.es de cada nota */ }
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~RealDriverNotesTests|FullyQualifiedName~CatalogReviewTests"`
Expected: FAIL.

- [ ] **Step 3: Write `catalog-notes/driver-notes.yml` and `CatalogReview.RenderDriverNotes`; wire it in `Program`**

- [ ] **Step 4: Run the tests to verify they pass, and regenerate the review**

Run: `dotnet test --filter "FullyQualifiedName~RealDriverNotesTests|FullyQualifiedName~CatalogReviewTests"` → PASS.
Run: `dotnet run --project tools/OpTicX.Build -- --review` → `docs/catalogo-revision.md` termina con la sección `## Notas de drivers`.

- [ ] **Step 5: Commit**

```bash
git add catalog-notes/driver-notes.yml tools/OpTicX.Build docs/catalogo-revision.md tests/OpTicX.Engine.Tests
git commit -m "feat(drivers): driver notes for gaming, laptops and old PCs"
```

### Task 5: Borrar, copiar y restaurar

**Files:**
- Create: `src/OpTicX.Engine/Drivers/DriverCleaner.cs`, `src/OpTicX.Engine/Drivers/DriverBackup.cs`
- Test: `tests/OpTicX.Engine.Tests/DriverCleanerTests.cs`

**Interfaces:**
- Consumes: `DriverEntry` (Task 2), `ICommandRunner`, `SecureDataDirectory.Ensure`.
- Produces:
  - `class DriverBackup { string PackageId; string Name; string Provider; string VersionText; DateTime? Date; string ClassName; string PublishedName; string OriginalInf; DateTime BackupDate; long SizeBytes; string Folder; }`. Se guarda como `backup.yml` dentro de la carpeta de la copia; `SizeBytes` y `Folder` se calculan al leer.
  - `enum DriverRemoval { Removed, NoSpace, ExportFailed, DeleteFailed, Invalid }`
  - `class DriverRemovalResult { bool RestorePointCreated; IReadOnlyList<KeyValuePair<DriverEntry, DriverRemoval>> Items; }`
  - `class DriverCleaner`, con:
    - constructor `DriverCleaner(ICommandRunner commands, string backupRoot, Func<string, Action<string>, bool> createRestorePoint, Action<string> log, Func<string, long> folderSize = null, Func<long> freeBytes = null, Action<string> ensureDir = null)`;
    - `DriverRemovalResult Remove(IReadOnlyList<DriverEntry> entries, Func<Guid, string> className, Action<int, int> progress = null)`;
    - `IReadOnlyList<DriverBackup> ListBackups()`;
    - `bool Restore(DriverBackup backup)`;
    - `void DeleteBackup(DriverBackup backup)`;
    - `static readonly string DefaultBackupRoot` = `%ProgramData%\OpTicXoptimizer\driver-backups`.

Pasos de `Remove` (spec §5.3):
1. Si la lista está vacía, no hace nada: tampoco crea punto de restauración.
2. Llama una vez a `createRestorePoint("OpTicXoptimizer: borrar drivers", log)` y guarda el resultado en `RestorePointCreated`.
3. Por cada entrada, en orden:
   1. **Validación:** si `CanMark` es false o falla cualquiera de los patrones de Global Constraints, el resultado es `Invalid` y no se ejecuta nada.
   2. **Espacio:** si `freeBytes() < folderSize(<System32>\DriverStore\FileRepository\<PackageId>) + 1 GiB`, el resultado es `NoSpace`.
   3. **Exportar:** `pnputil /export-driver <oemN.inf> "<backupRoot>\<PackageId>"`. Si el código no es 0 ni 3010, o no existe `<carpeta>\<OriginalInf>`, borra la carpeta y el resultado es `ExportFailed`.
   4. **Ficha:** escribe `backup.yml`.
   5. **Borrar:** `pnputil /delete-driver <oemN.inf>`. Si el código no es 0 ni 3010, borra la carpeta de la copia y el resultado es `DeleteFailed`. Si sale bien, `Removed`.
   6. Registra el paso en el log, con el código de salida.
   7. Llama a `progress(i+1, total)`.

El resto de métodos:
- **`Restore`:** `pnputil /add-driver "<Folder>\<OriginalInf>"` (sin `/install`). Devuelve true con 0 o 3010. Lo registra. La copia se conserva.
- **`DeleteBackup`:** borra la carpeta solo si cuelga directamente de `backupRoot` y su nombre cumple el patrón de id. Lo registra.
- **`ListBackups`:** solo lee las carpetas con un `backup.yml` válido. Las demás las ignora.
- **Por defecto:**
  - `folderSize` suma recursivamente los archivos de la carpeta, o da 0 si no existe;
  - `freeBytes` es el espacio libre de la unidad de Windows;
  - `ensureDir` es `SecureDataDirectory.Ensure` aplicado a `backupRoot`.

- [ ] **Step 1: Write the failing tests** (usan `FakeCommandRunner`, una carpeta temporal como `backupRoot`, y un `Results` que, al "exportar", crea el `.inf` en la carpeta mediante un `FakeCommandRunner` derivado con callback)

```csharp
[Fact] public void Remove_exports_then_deletes_and_writes_backup_yml() {
    // Calls: [0] = pnputil "/export-driver oem5.inf \"<root>\\amdfendr.inf_amd64_x\""; [1] = "/delete-driver oem5.inf"
    // exe == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe")
    // Ningún argumento contiene "/force", "/uninstall"
}
[Fact] public void Remove_creates_one_restore_point_per_batch() { }
[Fact] public void Remove_empty_list_does_nothing() { }
[Fact] public void Remove_continues_when_restore_point_fails() { /* RestorePointCreated false, Items[0] Removed */ }
[Fact] public void Export_ok_but_inf_missing_does_not_delete() { }                     // Review Focus 3
[Fact] public void Delete_failure_removes_new_backup_and_continues() {                // Review Focus 4
    // dos entradas; la primera devuelve 1 al borrar → DeleteFailed, carpeta borrada; la segunda Removed
}
[Fact] public void Exit_3010_counts_as_success() { }
[Fact] public void Low_space_skips_package() { /* freeBytes = 100 MiB → NoSpace, sin llamadas a pnputil */ }
[Fact] public void Invalid_names_are_refused() {
    // PublishedName "oem5.inf & calc", PackageId "..\\x", OriginalInf "a b.inf", CanMark false → Invalid, sin llamadas
}
[Fact] public void Restore_adds_without_install() { /* "/add-driver \"<root>\\id\\amdfendr.inf\"" sin "/install" */ }
[Fact] public void ListBackups_reads_yml_and_ignores_other_folders() { }
[Fact] public void DeleteBackup_refuses_folder_outside_root() { }
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test --filter FullyQualifiedName~DriverCleanerTests`
Expected: FAIL.

- [ ] **Step 3: Implement `DriverBackup`, `DriverRemoval`, `DriverRemovalResult` and `DriverCleaner`**

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test --filter FullyQualifiedName~DriverCleanerTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/OpTicX.Engine/Drivers tests/OpTicX.Engine.Tests/DriverCleanerTests.cs
git commit -m "feat(drivers): remove old drivers with an exported backup, restore backups"
```

### Task 6: ViewModel de la pantalla Drivers

**Files:**
- Modify: `src/OpTicX.Engine/Cli/Cli.cs` (`CliContext`: `DriverStore`, `DriverNotes`, `DriverCleaner`, cableados en `CreateDefault`)
- Create: `src/OpTicX.App/ViewModels/DriversViewModel.cs`, `src/OpTicX.App/ViewModels/DriverRowViewModel.cs`, `src/OpTicX.App/ViewModels/DriverBackupRowViewModel.cs`
- Modify: `src/OpTicX.App/ViewModels/MainViewModel.cs` (`Page.Drivers`), `src/OpTicX.App/Strings/Strings.es.xaml`, `src/OpTicX.App/Strings/Strings.en.xaml`
- Test: `tests/OpTicX.Engine.Tests/App/DriversViewModelTests.cs`, `tests/OpTicX.Engine.Tests/App/MainViewModelTests.cs`

**Interfaces:**
- Consumes: `DriverStoreReader`, `DriverClassifier`, `DriverNotes`, `DriverTypeKey`, `DriverCleaner` (Tasks 1–5); `OperationRunner`, `Localizer`, `RelayCommand`.
- Produces:
  - `CliContext.DriverStore` (`DriverStoreReader`), `CliContext.DriverNotes` (`DriverNotes`, cargadas de `catalog-notes/driver-notes.yml` igual que `PowerNotes`), `CliContext.DriverCleaner` (`DriverCleaner` con `CreateRestorePoint` y `Log`).
  - `enum Page { Home, Catalog, Profiles, Power, Drivers, Mouse, Settings }`
  - `class DriversViewModel`, con:
    - constructor `DriversViewModel(DriverStoreReader reader, DriverNotes notes, DriverCleaner cleaner, OperationRunner runner, Localizer loc, Func<string, bool> confirm)`;
    - propiedades `ICollectionView Rows` (agrupada por `DriverRowViewModel.GroupName`), `ObservableCollection<DriverBackupRowViewModel> Backups`, `string Search`, `bool OnlyOldAndUnused`, `int MarkedCount`, `string Summary`, `string ProgressText` (vacío fuera del borrado) y `bool IsLoading`;
    - comandos `ICommand Reload`, `ICommand DeleteMarked`, `ICommand Restore` (parámetro: la fila de copia) y `ICommand DeleteBackup` (parámetro: la fila de copia).
  - `class DriverRowViewModel` con `Name`, `Provider`, `VersionText` (null → `Drivers.UnknownVersion`), `DateText` (`MM/yyyy`), `StatusText`, `CanMark`, `IsMarked`, `GroupName`, `IsExpanded`, `NotesLevelText` (`Drivers.GeneralNotes` cuando el nivel es Class o Generic, si no ""), `Summary`, `GamingPros`, `GamingCons`, `LaptopPros`, `LaptopCons`, `OldPcPros`, `OldPcCons` y `WarningText`. `WarningText` es `Drivers.UnusedWarning` si la fila es `Unused` y se puede marcar, `Drivers.CannotTellUse` si `CannotTellUse`, y "" en el resto.
  - `class DriverBackupRowViewModel` con `Name`, `VersionText`, `SizeText` (MB o GB con un decimal), `DateText` (`dd/MM/yyyy`) y `Backup`.

Comportamiento:
- **Carga:** en segundo plano, con `runner`, como `PowerViewModel`. Se lee, se clasifica, y se busca la nota de cada fila con `DriverTypeKey.For(ClassGuid, Name)` y `VendorOf(Provider)`.
- **`GroupName`:** `notes.ClassNote(typeKey).Name`, o el nombre de Windows (`ReadClassNames`), o `Drivers.OtherGroup`.
- **Idioma:** al cambiarlo, se refrescan los textos sin volver a leer el registro.
- **Filtro:** `OnlyOldAndUnused` deja solo `OldVersion` y `Unused`. `Search` filtra por nombre o fabricante, sin distinguir mayúsculas.
- **`DeleteMarked`:**
  1. Se activa si `MarkedCount > 0` y el runner está libre.
  2. Pide `confirm(Drivers.ConfirmDelete + lista de nombres)`. **Si `confirm` es null o responde no, no hace nada.**
  3. Ejecuta `cleaner.Remove` en el runner. Le pasa el nombre del grupo como `className` y un `progress` que pone `ProgressText = Drivers.Progress` con el paso y el total. Lo hace a través del `Dispatcher` de la app cuando lo hay; en los tests, directamente.
  4. Pone `Summary`: borrados, no borrados con su motivo (`Drivers.Result.*`) y `Drivers.NoRestorePoint` si no se creó el punto.
  5. Recarga la lista y las copias.
- **`Restore`:** restaura en el runner. `Summary` dice si salió bien o mal.
- **`DeleteBackup`:** pide `confirm(Drivers.ConfirmDeleteBackup)` (si es null, no hace nada), borra la copia y recarga las copias.

Textos (ES / EN):

| Clave | ES | EN |
|---|---|---|
| `Nav.Drivers` | Drivers | Drivers |
| `Drivers.Title` | Drivers | Drivers |
| `Drivers.Intro` | Todos los drivers de este PC, con sus ventajas y desventajas. Solo se pueden borrar drivers que no usa ningún dispositivo; antes se guarda una copia. | Every driver on this PC, with its pros and cons. Only drivers no device uses can be removed, and a backup is saved first. |
| `Drivers.Search` | Buscar… | Search… |
| `Drivers.OnlyOld` | Solo viejos y sin uso | Only old and unused |
| `Drivers.Refresh` | Actualizar | Refresh |
| `Drivers.DeleteMarked` | Borrar marcados ({0}) | Remove selected ({0}) |
| `Drivers.ConfirmDelete` | Se van a borrar estos drivers. Antes se guarda una copia de cada uno y se crea un punto de restauración. | These drivers will be removed. A backup of each one is saved first and a restore point is created. |
| `Drivers.Status.InUse` | En uso | In use |
| `Drivers.Status.Windows` | De Windows | Windows driver |
| `Drivers.Status.OldVersion` | Versión vieja | Old version |
| `Drivers.Status.Unused` | Sin uso | Unused |
| `Drivers.UnusedWarning` | Puede ser de un dispositivo que conectas a veces. | It may belong to a device you plug in only sometimes. |
| `Drivers.CannotTellUse` | Windows no indica si este tipo de driver está en uso, así que no se puede borrar. | Windows doesn't show whether this kind of driver is in use, so it can't be removed. |
| `Drivers.UnknownVersion` | desconocida | unknown |
| `Drivers.GeneralNotes` | Notas generales del tipo | General notes for this type |
| `Drivers.OtherGroup` | Otros | Other |
| `Drivers.Gaming` | Gaming | Gaming |
| `Drivers.Laptop` | Portátil | Laptop |
| `Drivers.OldPc` | PC viejo | Old PC |
| `Drivers.Pros` | Ventajas | Pros |
| `Drivers.Cons` | Desventajas | Cons |
| `Drivers.Backups` | Copias | Backups |
| `Drivers.BackupsNote` | Las copias ocupan espacio: borrar un driver viejo no libera espacio hasta que borras su copia. | Backups take up space: removing an old driver frees no space until you delete its backup. |
| `Drivers.Restore` | Restaurar | Restore |
| `Drivers.DeleteBackup` | Borrar copia | Delete backup |
| `Drivers.ConfirmDeleteBackup` | La copia se borrará para siempre y ese driver ya no se podrá restaurar. | The backup will be deleted for good and that driver can no longer be restored. |
| `Drivers.Result.Removed` | Borrados: {0} | Removed: {0} |
| `Drivers.Result.NoSpace` | No hay espacio para la copia | Not enough space for the backup |
| `Drivers.Result.ExportFailed` | No se pudo guardar la copia; no se borró | The backup failed, so it wasn't removed |
| `Drivers.Result.DeleteFailed` | Windows no lo borró (puede estar en uso) | Windows didn't remove it (it may be in use) |
| `Drivers.Result.Invalid` | No se puede borrar | Can't be removed |
| `Drivers.Progress` | Borrando {0} de {1}… | Removing {0} of {1}… |
| `Drivers.NoRestorePoint` | No se pudo crear el punto de restauración. | The restore point couldn't be created. |
| `Drivers.RestoreOk` | Driver restaurado. | Driver restored. |
| `Drivers.RestoreFailed` | No se pudo restaurar el driver. | The driver couldn't be restored. |

- [ ] **Step 1: Write the failing tests** (runner síncrono `new OperationRunner(a => { a(); return Task.CompletedTask; })`, `FakeRegistry` con un dispositivo en uso y dos paquetes `amdfendr.inf`, `FakeCommandRunner`, carpeta temporal)

```csharp
[Fact] public void Loads_rows_grouped_by_type_with_notes() { /* GroupName = name.es de la nota de clase; GamingPros del vendor-class */ }
[Fact] public void Only_old_and_unused_filter() { }
[Fact] public void Search_filters_by_name_or_provider() { }
[Fact] public void Unknown_vendor_shows_general_notes_label() { }
[Fact] public void Delete_marked_asks_and_does_nothing_on_no() { /* confirm => false → ninguna llamada a pnputil */ }
[Fact] public void Delete_marked_with_null_confirm_does_nothing() { }
[Fact] public void Delete_marked_runs_cleaner_and_reloads() { /* confirm => true → export + delete; Summary contiene "Borrados: 1"; Backups.Count 1 */ }
[Fact] public void Delete_backup_asks_first() { }
[Fact] public void Language_change_refreshes_texts_without_rereading() { }
// MainViewModelTests
[Fact] public void Navigate_drivers_builds_drivers_page() { }
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~DriversViewModelTests|FullyQualifiedName~MainViewModelTests"`
Expected: FAIL.

- [ ] **Step 3: Implement the context wiring, the three view models, `Page.Drivers` and the strings**

- [ ] **Step 4: Run the full suite**

Run: `dotnet test`
Expected: PASS, todos.

- [ ] **Step 5: Commit**

```bash
git add src tests
git commit -m "feat(app): drivers page view model"
```

### Task 7: Vista, menú y documentación

**Files:**
- Create: `src/OpTicX.App/Views/DriversView.xaml`, `src/OpTicX.App/Views/DriversView.xaml.cs`
- Modify: `src/OpTicX.App/MainWindow.xaml` (DataTemplate + botón de menú entre Energía y Ratón), `docs/app-smoke-test.md` (sección 15), `README.md`, `README.en.md`, `docs/specs/2026-11-23-opticxoptimizer-design.md` (§5.6: una viñeta "Drivers" que apunta al spec de drivers)

**Interfaces:**
- Consumes: `DriversViewModel`, `DriverRowViewModel` y `DriverBackupRowViewModel` (Task 6).

Contenido:
- **Vista** como en el esbozo de spec §5.6, con los estilos de `PowerView.xaml`:
  - arriba, `Drivers.Intro`;
  - una barra con buscar, "Solo viejos y sin uso" y Actualizar;
  - la lista agrupada (cabecera con nombre y número);
  - cada fila con casilla (visible solo si `CanMark`), nombre, fabricante, versión, fecha y estado;
  - al pulsar la fila, se despliegan el resumen y las tres columnas con ventajas y desventajas, `NotesLevelText` y `WarningText`;
  - abajo, `ProgressText`, `Summary`, la sección Copias con `Drivers.BackupsNote` y el botón **Borrar marcados (N)**.
  - Mientras `IsLoading` es true, la lista muestra un indicador de carga.
- **Accesibilidad:** cada botón y casilla lleva `AutomationProperties.Name`, igual que el resto de vistas.
- **`docs/app-smoke-test.md` §15 "Drivers":**
  - que la pantalla carga y cuánto tarda en el Athlon;
  - que una versión vieja aparece marcable;
  - borrar una y comprobar que la copia aparece en Copias;
  - restaurarla;
  - borrar la copia;
  - los cuatro puntos de spec §6.
- **README ES/EN:** una línea en la lista de pantallas de la app.

- [ ] **Step 1: Create the view and the menu entry**

- [ ] **Step 2: Build and run the full suite**

Run: `dotnet build OpTicX.sln` → 0 advertencias. Run: `dotnet test` → PASS.

- [ ] **Step 3: Write the docs**

- [ ] **Step 4: Commit**

```bash
git add src docs README.md README.en.md
git commit -m "feat(app): drivers page view, menu entry and docs"
```
