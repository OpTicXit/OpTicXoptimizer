using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;

namespace OpTicX.Build
{
    // docs/FUNCIONES.md: the parts that come from the catalog (counts, profiles, every option) are written again; the rest of the text is kept. ES only.
    public static class FunctionsDoc
    {
        static readonly (string Id, string Name)[] Categories =
        {
            ("gaming", "Gaming"), ("power", "Energía"), ("input", "Entrada"), ("network", "Red"), ("dns", "DNS"), ("system", "Sistema"),
            ("services", "Servicios"), ("privacy", "Privacidad"), ("apps", "Aplicaciones"), ("security", "Seguridad"),
        };
        static readonly string[] Profiles = { "seguro", "competitivo", "extremo", "torneo", "hardcore" };
        static string Title(string p) => char.ToUpperInvariant(p[0]) + p.Substring(1);

        public static string Update(string doc, Catalog catalog, string version, DateTime today)
        {
            var crlf = doc.Contains("\r\n");
            doc = doc.Replace("\r\n", "\n");
            var all = catalog.Tweaks;
            // Windows' names of the power settings: the document already has them, the catalog only has the codes.
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(doc, "\\| ([^|`]+?) `([0-9a-f]{8}-[0-9a-f-]{27})`")) names[m.Groups[2].Value] = m.Groups[1].Value;
            int infos = all.Count(t => t.Type == "info"), inProfile = all.Count(InProfile), pending = all.Count(t => t.Evidence?.Status == "pending");
            doc = Line(doc, "- **Estado:**", "- **Estado:** código del " + today.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) + " (v" + version + ").");
            doc = Row(doc, "Opciones del catálogo", all.Count + ": " + (all.Count - infos) + " con interruptor y " + infos + " solo informativas");
            doc = Row(doc, "Cambios concretos que escriben", all.Sum(t => t.Changes?.Count ?? 0).ToString());
            doc = Row(doc, "Riesgo", all.Count(t => t.Risk == "low") + " bajo, " + all.Count(t => t.Risk == "medium") + " medio, " + all.Count(t => t.Risk == "high") + " alto");
            doc = Row(doc, "Opciones en algún perfil", inProfile + "; las otras " + (all.Count - inProfile) + " solo se activan a mano");
            doc = Row(doc, "Opciones con su efecto ya medido", (all.Count - pending) + " de " + all.Count);
            doc = Line(doc, "> **El dato más importante", "> **El dato más importante para decidir qué añadir:** " + pending + " de las " + all.Count
                + " opciones tienen la evidencia en «pendiente». Sabemos qué cambia cada una, pero no hay ninguna medida propia de cuánto mejora.");

            var before = 0;
            foreach (var p in Profiles)
            {
                var members = all.Where(t => t.Profiles?.Contains(p) == true).ToList();
                doc = Cells(doc, Title(p), members.Count.ToString(), (members.Count - before).ToString());
                before = members.Count;
                var isNew = members.Where(t => First(t) == p);
                doc = Line(doc, "**" + Title(p) + " añade:**", "**" + Title(p) + " añade:** " + Names(isNew) + ".");
            }
            doc = Line(doc, "**En ningún perfil:**", "**En ningún perfil:** " + Names(all.Where(t => !InProfile(t))) + ".");
            foreach (var kind in Kinds) doc = Count(doc, kind.Key, all.SelectMany(t => t.Changes ?? new List<ChangeSpec>()).Count(kind.Value));

            var start = doc.IndexOf("\n### Gaming (", StringComparison.Ordinal);
            var end = doc.IndexOf("\n## 5. ", StringComparison.Ordinal);
            if (start < 0 || end < start) throw new InvalidOperationException("FUNCIONES.md: no se encuentra el apartado 4");
            doc = doc.Substring(0, start) + "\n" + Options(all, names) + doc.Substring(end + 1);
            return crlf ? doc.Replace("\n", "\r\n") : doc;
        }

        static bool InProfile(TweakDefinition t) => t.Profiles != null && t.Profiles.Count > 0;
        static string First(TweakDefinition t) => Profiles.FirstOrDefault(p => t.Profiles?.Contains(p) == true);

        static IEnumerable<TweakDefinition> Sorted(IEnumerable<TweakDefinition> list) =>
            list.OrderBy(t => { var i = Array.FindIndex(Categories, c => c.Id == t.Category); return i < 0 ? 99 : i; }).ThenBy(t => t.Id, StringComparer.Ordinal);

        static string Names(IEnumerable<TweakDefinition> list) => string.Join(", ", Sorted(list).Select(t => t.Name.Es + (t.OptIn ? " (desmarcada por defecto)" : "")));

        // A line that must be there: a heading somebody renamed is an error, not a table left behind.
        static string Swap(string doc, string pattern, string with)
        {
            var r = new Regex(pattern, RegexOptions.Multiline | RegexOptions.CultureInvariant);
            if (!r.IsMatch(doc)) throw new InvalidOperationException("FUNCIONES.md: falta «" + pattern + "»");
            return r.Replace(doc, m => with, 1);
        }
        static string Line(string doc, string start, string with) => Swap(doc, "^" + Regex.Escape(start) + ".*$", with);
        static string Row(string doc, string name, string value) => Swap(doc, "^\\| " + Regex.Escape(name) + " \\|.*$", "| " + name + " | " + value + " |");
        static string Cells(string doc, string name, string one, string two) => Swap(doc, "(?<=^\\| " + Regex.Escape(name) + " \\| )\\d+ \\| \\d+(?= \\|)", one + " | " + two);
        static string Count(string doc, string kind, int n) => Swap(doc, "(?<=^\\| " + Regex.Escape(kind) + " \\| .* \\| )\\d+(?= \\|$)", n.ToString());

        // How the «Tipos de cambio» table names each one.
        static readonly Dictionary<string, Func<ChangeSpec, bool>> Kinds = new Dictionary<string, Func<ChangeSpec, bool>>
        {
            ["Registro"] = c => c.Registry != null, ["Servicio"] = c => c.Service != null, ["App de Windows"] = c => c.Appx != null, ["Valor de dispositivo"] = c => c.Device != null,
            ["Tarea programada"] = c => c.Task != null, ["Ajuste de energía"] = c => c.PowerSetting != null, ["Driver de NVIDIA"] = c => c.NvidiaSetting != null,
            ["Exclusión de Defender"] = c => c.DefenderExclusion != null, ["TCP de Windows"] = c => c.TcpGlobal != null, ["Arranque"] = c => c.Bcd != null, ["DNS"] = c => c.Dns != null,
            ["Adaptador de red"] = c => c.TcpipInterface != null, ["Característica opcional"] = c => c.OptionalFeature != null, ["Función de Windows"] = c => c.Feature != null, ["Plan de energía"] = c => c.PowerScheme != null,
            ["Dispositivo"] = c => c.PnpDevice != null, ["Discord"] = c => c.DiscordAcceleration != null, ["Programa de inicio"] = c => c.StartupItem != null,
            ["Visibilidad de energía"] = c => c.PowerAttributes != null, ["Memoria de Windows"] = c => c.Mmagent != null, ["Almacenamiento reservado"] = c => c.ReservedStorage != null,
        };

        static string Options(IReadOnlyList<TweakDefinition> all, Dictionary<string, string> names)
        {
            var sb = new StringBuilder();
            foreach (var c in Categories)
            {
                var list = Sorted(all.Where(t => t.Category == c.Id)).ToList();
                sb.Append("### " + c.Name + " (" + list.Count + ")\n\n");
                foreach (var t in list)
                {
                    sb.Append("#### " + t.Name.Es + "\n\n*`" + t.Id + "` · " + string.Join(" · ", Tags(t, all)) + "*\n\n");
                    sb.Append("- **Qué hace:** " + Text(t.Does) + "\n");
                    if (t.Benefit != null) sb.Append("- **Qué ganas:** " + Text(t.Benefit) + "\n");
                    if (t.Tradeoff != null) sb.Append("- **Qué pierdes:** " + Text(t.Tradeoff) + "\n");
                    if (t.Sources?.Count > 0) sb.Append("- **Fuente:** " + string.Join(", ", t.Sources.Select(s => "<" + s + ">")) + "\n");
                    sb.Append("\n");
                    if (!(t.Changes?.Count > 0)) continue;
                    sb.Append("| Tipo | Qué modifica | OpTicX pone | De fábrica |\n|---|---|---|---|\n");
                    foreach (var x in t.Changes) sb.Append("| " + string.Join(" | ", Change(x, names).Select(s => s.Replace("|", "\\|"))) + " |\n");
                    sb.Append("\n");
                }
            }
            return sb.ToString();
        }

        static string Text(LocalizedText t) => Regex.Replace(t.Es, "\\s*\\n\\s*", " ").Trim();

        static IEnumerable<string> Tags(TweakDefinition t, IReadOnlyList<TweakDefinition> all)
        {
            yield return "riesgo " + (t.Risk == "low" ? "bajo" : t.Risk == "medium" ? "medio" : "alto");
            var p = First(t);
            yield return p == null ? "solo a mano" : "perfil " + Title(p) + (p == "hardcore" ? "" : " y superiores");
            if (t.Type == "info") yield return "solo informa, no cambia nada";
            if (t.Experimental) yield return "**experimental**";
            if (t.OptIn) yield return "desmarcada por defecto";
            var group = t.Exclusive == null ? new List<string>() : all.Where(o => o.Id != t.Id && o.Exclusive == t.Exclusive).Select(o => "`" + o.Id + "`").OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (group.Count > 0) yield return "deshace antes las otras de su grupo: " + string.Join(", ", group);
            if (t.Heat) yield return "da más calor";
            var min = t.Windows?.Min ?? 0;
            if (min >= 26100) yield return "Windows 11 24H2 o posterior"; else if (min >= 22621) yield return "Windows 11 22H2 o posterior"; else if (min >= 22000) yield return "Windows 11";
            foreach (var c in t.Conditions ?? new List<string>())
                switch (c)
                {
                    case "amd": yield return "solo AMD"; break;
                    case "nvidia": yield return "solo NVIDIA"; break;
                    case "cpu-intel": yield return "solo procesadores Intel"; break;
                    case "cpu-amd": yield return "solo procesadores AMD"; break;
                    case "intel": yield return "solo Intel"; break;
                    case "desktop-only": yield return "solo sobremesa"; break;
                    case "laptop-warn": yield return "avisa en portátiles"; break;
                    case "no-hdd-system": yield return "no se ofrece si Windows está en un HDD"; break;
                    case "no-printer": yield return "no se ofrece con impresora instalada"; break;
                    case "no-work": yield return "no se ofrece en un PC del trabajo o de estudios"; break;
                    case "ram-min-16": yield return "16 GB de RAM o más"; break;
                    case "tamper-off": yield return "necesita apagar a mano la Protección contra alteraciones"; break;
                    case "undo-only": yield return "**retirada: solo se puede deshacer**"; break;
                    default: yield return "`" + c + "`"; break;
                }
        }

        const string Skipped = " (opcional: se salta si no existe)";
        static string Value(string v) => v == null || v == "<absent>" ? "no existe" : v == "other-core" ? "el primer núcleo rápido que no es el 0" : v == "" ? "vacío" : v;
        static string OnOff(string v, string on, string off) => v == "enabled" || v == "on" || v == "present" ? on : off;
        static string Plan(string v) => v == "opticx" ? "OpTicXit Power plan" : v == "ultimate" ? "copia de Máximo rendimiento" : v == "balanced" ? "Equilibrado" : v == "high-performance" ? "Alto rendimiento" : v == "power-saver" ? "Economizador" : v;

        // Type, what it changes, what OpTicX writes, what Windows brings.
        static string[] Change(ChangeSpec c, Dictionary<string, string> names)
        {
            if (c.Registry is RegistrySpec r) return new[] { "Registro", "`" + r.Path + "\\" + r.Name + "`" + (r.Part == null ? "" : ", solo su parte `" + r.Part + "`") + " (" + r.Kind + ")", Value(r.Applied), Value(r.Default) };
            if (c.Service is ServiceSpec s) return new[] { "Servicio", "`" + s.Name + "`" + (s.TrustedInstaller ? " (con TrustedInstaller)" : ""), s.Applied, s.Default };
            if (c.Task is TaskSpec k) return new[] { "Tarea programada", "`" + k.Path + "`" + (k.Optional ? Skipped : ""), k.Applied, k.Default };
            if (c.Bcd is BcdSpec b) return new[] { "Arranque (BCD)", "`" + b.Element + "`", Value(b.Applied), Value(b.Default) };
            if (c.PowerScheme is PowerSchemeSpec ps) return new[] { "Plan de energía", "plan activo", Plan(ps.Applied), Plan(ps.Default) };
            if (c.PowerSetting is PowerSettingSpec w)
            {
                var name = names.TryGetValue(w.Setting, out var n) && n != w.Setting ? n + " " : "";
                return new[] { "Ajuste de energía", name + "`" + w.Setting + "`, " + (w.Mode == "dc" ? "con batería" : "enchufado") + (w.Optional ? Skipped : ""), w.Applied, w.Default };
            }
            if (c.Device is DeviceSpec d)
                return new[] { "Dispositivo", "`" + (string.IsNullOrEmpty(d.Subkey) ? "" : d.Subkey + "\\") + d.Name + "` (" + d.Kind + ") en la clave del " + (d.Target == "driver" ? "driver" : "dispositivo") + "; "
                    + d.Enumerator + " " + (d.Services?.Count > 0 ? string.Join(", ", d.Services) : d.ClassGuid) + (d.OnlyIfPresent ? Skipped : ""), Value(d.Applied), Value(d.Default) };
            if (c.PowerAttributes != null) return new[] { "Visibilidad de energía", "todos los ajustes de energía ocultos", "visibles", "como estaban" };
            if (c.Appx is AppxSpec a) return new[] { "App de Windows", "`" + a.Package + "`", a.Applied == "absent" ? "desinstalada para tu usuario" : "instalada", a.Default == "absent" ? "sin instalar" : "instalada" };
            if (c.DefenderExclusion is DefenderExclusionSpec e) return new[] { "Exclusión de Defender", "`" + e.Path + "`", OnOff(e.Applied, "excluida", "sin excluir"), OnOff(e.Default, "excluida", "sin excluir") };
            if (c.ReservedStorage is ReservedStorageSpec rs) return new[] { "Almacenamiento reservado", "DISM", OnOff(rs.Applied, "activado", "desactivado"), OnOff(rs.Default, "activado", "desactivado") };
            if (c.OptionalFeature is OptionalFeatureSpec f) return new[] { "Característica opcional", "`" + f.Name + "` (DISM, sin /Remove)", OnOff(f.Applied, "activada", "desactivada"), OnOff(f.Default, "activada", "desactivada") };
            if (c.Feature is FeatureSpec fe) return new[] { "Función de Windows", "`" + fe.Id + "`", "activada", "lo que decida Microsoft" };
            if (c.StartupItem is StartupItemSpec si) return new[] { "Programa de inicio", "`" + si.Name + "` (marca del Administrador de tareas)", OnOff(si.Applied, "arranca con Windows", "no arranca con Windows"), OnOff(si.Default, "arranca con Windows", "no arranca con Windows") };
            if (c.PnpDevice is PnpDeviceSpec pd) return new[] { "Dispositivo", string.Join(", ", pd.HardwareIds.Select(h => "`" + h + "`")), "desactivado", "activado" };
            if (c.TcpipInterface is TcpipInterfaceSpec ti) return new[] { "Adaptador de red", "`" + ti.Name + "` (" + ti.Kind + ") en cada adaptador", Value(ti.Applied), Value(ti.Default) };
            if (c.TcpGlobal is TcpGlobalSpec tg) return new[] { "TCP de Windows", "`" + tg.Name + "`", tg.Applied, tg.Default };
            if (c.Mmagent is MmagentSpec m) return new[] { "Memoria de Windows", "`" + m.Name + "`", m.Applied, m.Default };
            if (c.NvidiaSetting is NvidiaSettingSpec nv) return new[] { "Driver de NVIDIA", "`" + nv.Name + "` (perfil global)", nv.Applied, "lo que tenías" };
            if (c.DiscordAcceleration != null) return new[] { "Discord", "`settings.json`, `enableHardwareAcceleration`", "apagada", "encendida" };
            if (c.Dns is DnsSpec dn) return new[] { "DNS", "IPv4 de los adaptadores conectados", string.Join(", ", dn.Servers), "lo que tenías" };
            throw new InvalidOperationException("tipo de cambio sin descripción en FunctionsDoc");
        }
    }
}
