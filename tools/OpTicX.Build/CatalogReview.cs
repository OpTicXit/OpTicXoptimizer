using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Install;
using OpTicX.Engine.Drivers;
using OpTicX.Engine.Overclock;

namespace OpTicX.Build
{
    // docs/catalogo-revision.md: the list the author approves before publishing (spec 5.8). ES only.
    public static class CatalogReview
    {
        static string Cell(string s) =>
            string.IsNullOrWhiteSpace(s) ? "—" : s.Replace("|", @"\|").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');

        static string Options(TweakDefinition t)
        {
            var o = (t.OptIn ? new[] { "opt-in" } : new string[0]).Concat(t.Conditions ?? new List<string>()).ToList();
            return o.Count == 0 ? "—" : string.Join(", ", o.Select(x => "`" + x + "`"));
        }

        // Writes one table and returns its rows in table order (for the sources list).
        static List<TweakDefinition> Table(StringBuilder sb, IEnumerable<TweakDefinition> tweaks)
        {
            var list = tweaks.OrderBy(t => t.Group, StringComparer.Ordinal).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
            if (list.Count == 0) { sb.Append("Sin funciones nuevas.\n"); return list; }
            sb.Append("| Grupo | Función | Riesgo | Opciones | Nombre | Qué hace | Qué pierdes |\n|---|---|---|---|---|---|---|\n");
            foreach (var t in list)
                sb.Append("| `").Append(Cell(t.Group)).Append("` | `").Append(Cell(t.Id)).Append("` | ").Append(Cell(t.Risk)).Append(" | ").Append(Options(t))
                  .Append(" | ").Append(Cell(t.Name?.Es)).Append(" | ").Append(Cell(t.Does?.Es)).Append(" | ").Append(Cell(t.Tradeoff?.Es)).Append(" |\n");
            return list;
        }

        public static string Render(Catalog catalog, PlaybookText text)
        {
            var ladder = CatalogValidator.KnownProfiles;
            // Lowest profile of each tweak; -1 = app only.
            int First(TweakDefinition t) => Array.FindIndex(ladder, p => t.Profiles?.Contains(p) == true);

            var sb = new StringBuilder("# Revisión del catálogo\n\n");
            sb.Append("Generado con `dotnet run --project tools/OpTicX.Build -c Release -- --review`. No lo edites a mano: cambia el catálogo y vuelve a generarlo.\n\n");
            sb.Append("Cada perfil incluye todo lo del anterior, así que cada función aparece solo en el primer perfil que la trae. ");
            sb.Append("Opciones: `opt-in` = desmarcada por defecto; `desktop-only` = no disponible en portátiles; `laptop-warn` = aviso en portátiles; `tamper-off` = necesita la Protección contra alteraciones apagada; `no-printer`, `no-bluetooth`, `no-work`, `no-remote` = no se ofrece si el PC usa impresora, Bluetooth, cuenta de trabajo o Escritorio remoto.\n; `undo-only` = retirada: OpTicX ya no la aplica, solo se puede deshacer");
            var ordered = new List<TweakDefinition>();
            for (var i = 0; i < ladder.Length; i++)
            {
                ProfileText pt = null;
                text.Profiles?.TryGetValue(ladder[i], out pt);
                sb.Append("\n## ").Append(pt?.Name?.Es ?? ladder[i]).Append("\n\n");
                ordered.AddRange(Table(sb, catalog.Tweaks.Where(t => First(t) == i)));
            }
            sb.Append("\n## Solo en la app\n\nInterruptores de la app: ningún perfil los aplica y no aparecen en el playbook.\n\n");
            ordered.AddRange(Table(sb, catalog.Tweaks.Where(t => First(t) < 0)));

            sb.Append("\n## Fuentes\n\n");
            foreach (var t in ordered)
                sb.Append("- `").Append(t.Id).Append("`: ").Append(string.Join(", ", t.Sources ?? new List<string>())).Append('\n');
            return sb.ToString();
        }

        static string Line(LocalizedText t) =>
            string.IsNullOrWhiteSpace(t?.Es) ? "—" : t.Es.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');

        static void Note(StringBuilder sb, string key, DriverNote n, string extra = null)
        {
            sb.Append("\n#### ").Append(Line(n.Name)).Append(" (`").Append(key).Append("`)\n\n");
            if (extra != null) sb.Append(extra).Append("\n\n");
            sb.Append(Line(n.Summary)).Append("\n\n");
            foreach (var (label, s) in new[] { ("Juegos", n.Gaming), ("Portátil", n.Laptop), ("PC viejo", n.OldPc) })
                sb.Append("- **").Append(label).Append("** — Ventaja: ").Append(Line(s?.Pros)).Append(" Desventaja: ").Append(Line(s?.Cons)).Append('\n');
        }

        // Section appended to docs/catalogo-revision.md so the author approves the driver notes too (spec 5.5). ES only.
        public static string RenderDriverNotes(DriverNotesData data)
        {
            var sb = new StringBuilder("\n## Notas de drivers\n\n");
            sb.Append("De `catalog-notes/driver-notes.yml`. La pantalla de drivers busca la nota de marca + tipo, luego la del tipo, luego la de marca y, si no hay ninguna, la genérica. Si la marca tiene nota y no es la elegida, la fila añade una línea con el resumen de la marca (p. ej. «Sobre AMD: …»).\n");
            sb.Append("\n### Tipos\n");
            foreach (var kv in data.Classes ?? new Dictionary<string, DriverNote>()) Note(sb, kv.Key, kv.Value);
            sb.Append("\n### Marcas\n");
            foreach (var kv in data.Vendors ?? new Dictionary<string, DriverVendor>())
                Note(sb, kv.Key, kv.Value.Note ?? new DriverNote(), "Alias: " + string.Join(", ", kv.Value.Aliases ?? new List<string>()));
            sb.Append("\n### Marca + tipo\n");
            foreach (var kv in data.VendorClasses ?? new Dictionary<string, DriverNote>()) Note(sb, kv.Key, kv.Value);
            sb.Append("\n### Genérica\n");
            Note(sb, "generic", data.Generic ?? DriverNotes.BuiltInGeneric);
            return sb.ToString();
        }

        // Section appended to docs/catalogo-revision.md so the author approves the install notes copy (plan 8). ES only.
        public static string RenderInstallNotes(InstallNotesText t)
        {
            var sb = new StringBuilder("\n## Notas de la instalación\n\n");
            sb.Append("De `catalog-notes/install-notes.yml`. El archivo se deja en el escritorio al terminar la instalación y se abre una vez tras el reinicio. El contenido sale del estado real del PC, no del perfil teórico.\n");
            void Item(string label, LocalizedText x) => sb.Append("- **").Append(label).Append("**: ").Append(Line(x)).Append('\n');
            sb.Append("\n### Cabecera\n\n");
            Item("Nombre del archivo", t.FileName); Item("Título", t.Title); Item("Perfil", t.ProfileLabel); Item("Fecha", t.DateLabel);
            Item("Windows", t.WindowsLabel); Item("Perfil desconocido", t.UnknownProfile);
            sb.Append("\n### Secciones\n\n");
            Item("Aplicados", t.Applied); Item("Aplicaciones quitadas", t.AppsRemoved); Item("Otros ajustes activos", t.OtherActive);
            Item("No aplicado", t.Skipped); Item("Arranque y recuperación", t.Boot); Item("Cómo deshacer", t.Undo); Item("Reinicio", t.Reboot);
            sb.Append("\n### Motivos de omisión\n\n");
            Item("No compatible", t.NotCompatible); Item("Protección contra alteraciones", t.Tamper); Item("No quedó aplicado", t.NotApplied);
            Item("Parcial", t.Partial); Item("Error", t.Error);
            sb.Append("\n### Arranque y recuperación\n\n");
            Item("Menú ya estándar", t.MenuOk); Item("Menú corregido", t.MenuFixed); Item("Menú no revisado", t.MenuFailed);
            Item("Recuperación activa", t.RecoveryOk); Item("Recuperación no activada", t.RecoveryFailed);
            sb.Append("\n### Textos fijos\n\n");
            Item("Deshacer", t.UndoText); Item("Antes de OpTicX", t.BeforeOpticxText); Item("Reinicio", t.RebootText);
            sb.Append("\n### Perfiles\n\n");
            foreach (var kv in t.Profiles) Item(kv.Key, kv.Value);
            sb.Append("\n### Categorías\n\n");
            foreach (var kv in t.Categories) Item(kv.Key, kv.Value);
            return sb.ToString();
        }

        // Section appended to docs/catalogo-revision.md so the author approves the overclock patterns and BIOS guides (spec 5.3, 5.4). ES only.
        public static string RenderOverclock(OverclockContent c)
        {
            var sb = new StringBuilder("\n## Overclock: patrones y guías\n\n");
            sb.Append("De `catalog-notes/overclock.yml`. Un procesador de sobremesa está desbloqueado si su nombre encaja con algún patrón; en portátil siempre se trata como bloqueado. ");
            sb.Append("Para la RAM gana el primer patrón que encaja con el número de pieza, y los MT/s son el grupo `mts` por el multiplicador.\n");
            sb.Append("\n### Procesadores desbloqueados\n\n");
            foreach (var p in c.UnlockedCpuPatterns) sb.Append("- `").Append(p).Append("`\n");
            sb.Append("\n### Números de pieza de RAM\n\n");
            foreach (var p in c.RamPartPatterns)
                sb.Append("- **").Append(string.IsNullOrWhiteSpace(p.Brand) ? "—" : p.Brand).Append("**: `").Append(p.Regex).Append("` (MT/s = `mts` × ").Append(p.Multiplier > 0 ? p.Multiplier : 1).Append(")\n");
            sb.Append("\n### Guías de BIOS\n");
            foreach (var kv in c.Guides)
                sb.Append("\n#### `").Append(kv.Key).Append("`\n\n").Append(string.IsNullOrWhiteSpace(kv.Value?.Es) ? "—" : kv.Value.Es.Trim().Replace("\r\n", "\n")).Append('\n');
            return sb.ToString();
        }
    }
}
