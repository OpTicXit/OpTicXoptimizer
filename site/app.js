// Texts that only exist in scripts: [English, Spanish].
const UI = {
  apply: ["Apply the setting", "Aplicar el ajuste"], undo: ["Undo it", "Deshacerlo"], again: ["Start over", "Empezar de nuevo"],
  now: ["your value", "tu valor"], saved: ["now applied, yours is saved", "ya aplicado, el tuyo está guardado"], lost: ["now applied, yours is gone", "ya aplicado, el tuyo se perdió"],
  back: ["your value is back", "ha vuelto tu valor"], factory: ["the factory value, not yours", "el valor de fábrica, no el tuyo"], lucky: ["the factory value, the same as yours", "el valor de fábrica, igual que el tuyo"],
  free: ["Every profile is free. No payments, no account.", "Todos los perfiles son gratis. Sin pagos y sin cuenta."],
  who: ["Made for", "Para quién"], adds: ["What it adds", "Qué añade"], lose: ["What you give up", "A qué renuncias"], daily: ["Everyday use", "Uso diario"],
  newOne: ["See the setting it adds", "Ver el ajuste que añade"], newIn: ["See the {0} settings it adds", "Ver los {0} ajustes que añade"], total: ["{0} settings", "{0} ajustes"],
  all: ["All", "Todas"], anyRisk: ["Any", "Cualquiera"], count: ["{0} of {1} settings", "{0} de {1} ajustes"], more: ["Show all {0}", "Mostrar los {0}"],
  none: ["No setting matches. Try another word or choose All.", "Ningún ajuste coincide. Prueba otra palabra o elige Todas."],
  gain: ["You gain", "Ganas"], cost: ["You lose", "Pierdes"], inProf: ["Profiles", "Perfiles"], onlyYou: ["None. You turn it on yourself.", "Ninguno. Lo activas tú."], source: ["Source", "Fuente"],
  heroCount: ["{0} settings, 5 profiles", "{0} ajustes, 5 perfiles"], low: ["Low risk", "Riesgo bajo"], medium: ["Medium risk", "Riesgo medio"], high: ["High risk", "Riesgo alto"]
};
const KINDS = { gaming: ["Gaming", "Gaming"], power: ["Power", "Energía"], input: ["Mouse, keyboard and USB", "Ratón, teclado y USB"], network: ["Network", "Red"], dns: ["DNS", "DNS"], privacy: ["Privacy", "Privacidad"],
  apps: ["Apps", "Aplicaciones"], services: ["Services", "Servicios"], system: ["System", "Sistema"], security: ["Security", "Seguridad"] };
const KIND_ICON = { "": "grid", gaming: "pad", power: "bolt", input: "mouse", network: "net", dns: "server", privacy: "eye", apps: "layers", services: "gear", system: "chip", security: "shield" };
const icon = n => `<svg class="i" aria-hidden="true"><use href="#i-${n}"/></svg>`;
const PROFILES = [
  { id: "seguro", icon: "shield", color: "--p-safe", risk: "low", name: ["Safe", "Seguro"], who: ["Anyone, laptops and work PCs included.", "Cualquiera, también portátiles y PCs de trabajo."],
    adds: ["Gaming, network and power settings that take nothing away from you.", "Ajustes de juego, red y energía que no te quitan nada."],
    lose: ["Almost nothing: recording clips with the Game Bar, and Windows suggestions.", "Casi nada: grabar clips con la Barra de juegos y las sugerencias de Windows."], daily: ["Yes", "Sí"] },
  { id: "competitivo", icon: "pad", color: "--p-comp", risk: "low", name: ["Competitive", "Competitivo"], who: ["A gaming PC you also use for everything else.", "Un PC de juego que también usas para todo lo demás."],
    adds: ["Removes services, apps and power saving that do nothing for games.", "Quita servicios, apps y ahorros de energía que no sirven para jugar."],
    lose: ["Printing, fax, offline maps, some preinstalled apps, hibernation and Copilot.", "Imprimir, fax, mapas sin conexión, algunas apps de serie, hibernación y Copilot."], daily: ["Yes", "Sí"] },
  { id: "extremo", icon: "rocket", color: "--p-extreme", risk: "medium", name: ["Extreme", "Extremo"], who: ["Competitive players who accept some risk.", "Jugadores competitivos que aceptan algo de riesgo."],
    adds: ["Turns off processor and kernel protections that can slow the PC down.", "Apaga protecciones del procesador y del núcleo que pueden costar rendimiento."],
    lose: ["Protection from advanced attacks (Spectre, Meltdown, malicious drivers) and fast search.", "Protección frente a ataques avanzados (Spectre, Meltdown, drivers maliciosos) y la búsqueda rápida."], daily: ["Yes, with care", "Sí, con cuidado"] },
  { id: "torneo", icon: "cup", color: "--p-cup", risk: "high", name: ["Tournament", "Torneo"], who: ["A PC used mostly to play, by someone who runs nothing suspicious.", "Un PC casi solo para jugar, de alguien que no ejecuta nada dudoso."],
    adds: ["Turns off SmartScreen, admin prompts and automatic updates. Readies the PC for 8000 Hz mice.", "Apaga SmartScreen, los avisos de administrador y las actualizaciones automáticas. Prepara el PC para ratones a 8000 Hz."],
    lose: ["Security warnings. Defender, the Store and Game Pass keep working.", "Los avisos de seguridad. Defender, la Tienda y Game Pass siguen funcionando."], daily: ["Only if you know what you are doing", "Solo si sabes lo que haces"] },
  { id: "hardcore", icon: "skull", color: "--p-hard", risk: "high", name: ["Hardcore", "Hardcore"], who: ["Benchmarks, LAN or offline PCs.", "PCs para benchmarks, LAN o sin conexión."],
    adds: ["Tournament plus settings that add no speed, such as hiding Windows Security.", "Torneo más ajustes que no dan velocidad, como ocultar Seguridad de Windows."],
    lose: ["Nothing beyond Tournament. Defender, the Store and Game Pass keep working.", "Nada más que Torneo. Defender, la Tienda y Game Pass siguen funcionando."], daily: ["No", "No"] }
];
const SHOTS = [
  ["graphics", ["Graphics", "Gráfica"], ["Detects your cards, integrated or dedicated, and shows only the settings for that brand.", "Detecta tus gráficas, integradas o dedicadas, y enseña solo los ajustes de esa marca."]],
  ["power", ["Power", "Energía"], ["Each power setting says whether it is right for speed, and one button puts the best value.", "Cada ajuste de energía te dice si está bien para ir rápido, y un botón pone el mejor valor."]],
  ["fps", ["FPS meter", "Medidor de FPS"], ["Three runs before and three after. Then it says if the change helped.", "Tres medidas antes y tres después. Luego te dice si el cambio ha servido."]],
  ["latency", ["Driver latency", "Latencia de drivers"], ["The slowest drivers, by name, and what to do with the worst one.", "Los drivers más lentos, con su nombre, y qué hacer con el peor."]],
  ["stream", ["Record and stream", "Grabar y emitir"], ["Where OBS lost frames, and a Live mode that cleans up after itself.", "Dónde perdió fotogramas OBS, y un Modo Directo que recoge al terminar."]],
  ["usbrate", ["USB Hz", "Hz USB"], ["Reads your controller, mouse or keyboard up to 8000 times a second, if it can keep up. The driver comes from its author's page; the top modes are high risk, and it says so.", "Lee tu mando, ratón o teclado hasta 8000 veces por segundo, si los aguanta. El driver viene de la página de su autor; los modos altos son de riesgo alto, y te lo dice."]],
  ["catalog", ["Catalog", "Catálogo"], ["Every setting with its risk and state. One switch turns it on, the same switch undoes it.", "Cada ajuste con su riesgo y su estado. Un interruptor lo activa y el mismo lo deshace."]],
  ["services", ["Services", "Servicios"], ["Two presets turn off what you don't use. They detect laptops, printers and Bluetooth, and the vital services are locked.", "Dos ajustes rápidos apagan lo que no usas. Detectan portátiles, impresoras y Bluetooth, y los servicios vitales están bloqueados."]],
  ["monitor", ["Live monitor", "Monitor en vivo"], ["Processor, graphics, memory and disks, with the last five minutes of each.", "Procesador, gráfica, memoria y discos, con los últimos cinco minutos de cada uno."]],
  ["network", ["Network", "Red"], ["Your connection, a ping test and DNS you can switch in one click.", "Tu conexión, una prueba de ping y DNS que cambias con un clic."]],
  ["privacy", ["Privacy", "Privacidad"], ["Limit what Windows sends, searches and shows you.", "Limita lo que Windows envía, busca y te muestra."]],
  ["mouse", ["Mouse check", "Chequeo del ratón"], ["Test every button and find ghost double clicks. Another tab measures the real Hz.", "Prueba cada botón y encuentra dobles clics fantasma. Otra pestaña mide los Hz reales."]],
  ["bios", ["BIOS guide", "Guía de BIOS"], ["Your board, the settings that matter and how to go back. You make the change.", "Tu placa, los ajustes que importan y cómo volver atrás. El cambio lo haces tú."]],
  ["cleanup", ["Cleanup", "Limpieza"], ["Measures first, deletes only what you tick. Downloads and documents are never touched.", "Primero mide y solo borra lo que marques. Nunca toca descargas ni documentos."]],
  ["repairs", ["Repairs", "Arreglos"], ["Put Wi-Fi, the Store, Windows Update and more back to normal.", "Devuelve a la normalidad el Wi-Fi, la Tienda, Windows Update y más."]],
  ["programs", ["Programs", "Programas"], ["Install well-known programs with winget, Microsoft's own installer.", "Instala programas conocidos con winget, el instalador de Microsoft."]]
];

const $ = id => document.getElementById(id);
const EN = { "page.title": document.title };
document.querySelectorAll("[data-i18n]").forEach(e => EN[e.dataset.i18n] = e.innerHTML);
document.querySelectorAll("[data-i18n-label]").forEach(e => EN[e.dataset.i18nLabel] = EN[e.dataset.i18nLabel] || e.getAttribute("aria-label"));
document.querySelectorAll("[data-i18n-ph]").forEach(e => EN[e.dataset.i18nPh] = EN[e.dataset.i18nPh] || e.placeholder);
// Plays an entry animation again on something that has just changed.
const replay = (e, name) => { e.classList.remove(name); void e.offsetWidth; e.classList.add(name); };
let L = 0; // 0 English, 1 Spanish: index into every [en, es] pair
const t = (k, ...a) => a.reduce((s, v, i) => s.replace("{" + i + "}", v), UI[k][L]);
const esc = s => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/"/g, "&quot;");

// --- Prism: one real setting split into what it gives, what it costs and the way back
const PRISM = ["Higher priority for games (MMCSS)", "Turn off background recording (Game DVR)", "Turn off mouse acceleration", "Turn off MPO (multiplane overlays)", "Keep every processor core awake", "More CPU for the active program"].map(n => CATALOG.find(c => c.n[0] === n)).filter(Boolean);
let ray = 1;
function prism() {
  const c = PRISM[ray];
  $("prismName").textContent = c.n[L]; $("prismGain").textContent = c.b[L]; $("prismCost").textContent = c.t[L];
}
$("prismNext").addEventListener("click", () => {
  ray = (ray + 1) % PRISM.length; prism(); replay($("prism"), "lit");
});

// --- Undo demo
let step = 0;
function demo() {
  const mine = +$("mine").value, pct = v => v + " %";
  $("mineOut").textContent = pct(mine);
  $("mine").disabled = step > 0; $("mine").style.setProperty("--v", mine + "%");
  $("ours").textContent = pct(step === 1 ? 10 : mine);
  $("pack").textContent = pct([mine, 10, 20][step]);
  $("oursNote").textContent = t(["now", "saved", "back"][step]);
  $("packNote").textContent = t(step === 2 ? (mine === 20 ? "lucky" : "factory") : ["now", "lost"][step]);
  $("demoBtn").textContent = t(["apply", "undo", "again"][step]);
  $("demo").dataset.step = step;
  [...$("flow").children].forEach((li, i) => li.classList.toggle("on", [i === 0, i > 0 && i < 3, i === 3][step])); // the drawing beside it follows the demo
}
$("mine").addEventListener("input", demo);
$("demo").addEventListener("submit", e => {
  e.preventDefault(); step = (step + 1) % 3; demo();
  $("demoStatus").textContent = "OpTicX: " + $("ours").textContent + ", " + $("oursNote").textContent + ". " + document.querySelector("[data-i18n='demo.pack']").textContent + ": " + $("pack").textContent + ", " + $("packNote").textContent;
});

// --- App tour
let shot = 0;
function tour() {
  $("tabs").innerHTML = SHOTS.map((s, i) => `<button type="button" role="tab" id="tab${i}" aria-controls="panel" aria-selected="${i === shot}" tabindex="${i === shot ? 0 : -1}">${s[1][L]}</button>`).join("");
  showShot();
}
function showShot() {
  const s = SHOTS[shot];
  [...$("tabs").children].forEach((b, i) => { b.setAttribute("aria-selected", i === shot); b.tabIndex = i === shot ? 0 : -1; });
  $("panel").setAttribute("aria-labelledby", "tab" + shot);
  $("shotText").textContent = s[2][L];
  replay($("shotImg"), "swap");
  $("shotImg").src = `img/${s[0]}-${L ? "es" : "en"}.webp`;
  $("shotImg").alt = s[1][L] + ". " + s[2][L];
}
// Arrow keys move inside a tab list or radio group, as screen-reader users expect.
function arrows(box, get, set) {
  box.addEventListener("keydown", e => {
    const d = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 }[e.key];
    if (!d) return;
    e.preventDefault(); const n = box.children.length; set((get() + d + n) % n); box.children[get()].focus();
  });
  box.addEventListener("click", e => { const i = [...box.children].indexOf(e.target.closest("button")); if (i >= 0) set(i); });
}
arrows($("tabs"), () => shot, i => { shot = i; showShot(); });

// --- Profiles
let prof = 0;
const inProfile = id => CATALOG.filter(c => c.p.includes(id));
const added = i => i ? inProfile(PROFILES[i].id).filter(c => !c.p.includes(PROFILES[i - 1].id)) : inProfile(PROFILES[0].id);
function ladder() {
  $("ladder").innerHTML = PROFILES.map((p, i) => `<button type="button" role="radio" style="--c:var(${p.color})"><span class="plate" aria-hidden="true">${icon(p.icon)}<canvas data-icon="${p.icon}"></canvas></span><b>${p.name[L]}</b><span class="total">${t("total", inProfile(p.id).length)}</span><span class="risk ${p.risk}">${t(p.risk)}</span><span class="meter" aria-hidden="true">${PROFILES.map((_, n) => `<i${n <= i ? ' class="on"' : ""}></i>`).join("")}</span></button>`).join("");
  showProfile();
}
function showProfile() {
  const p = PROFILES[prof], list = added(prof);
  [...$("ladder").children].forEach((b, i) => { b.setAttribute("aria-checked", i === prof); b.tabIndex = i === prof ? 0 : -1; });
  $("profile").style.setProperty("--c", `var(${p.color})`);
  $("profile").innerHTML = `<p class="price"><b>${L ? "Gratis" : "Free"}</b> ${t("free")}</p><dl>${["who", "adds", "lose", "daily"].map(k => `<div><dt>${t(k)}</dt><dd>${p[k][L]}</dd></div>`).join("")}</dl>
    <details><summary>${list.length === 1 ? t("newOne") : t("newIn", list.length)}</summary><ul>${list.map(c => `<li>${esc(c.n[L])}</li>`).join("")}</ul></details>`;
}
arrows($("ladder"), () => prof, i => { if (i === prof) return; prof = i; showProfile(); replay($("profile"), "swap"); });

// --- Catalog
const FIRST = 12; let full = false;
const plain = s => s.toLowerCase().normalize("NFD").replace(/[̀-ͯ]/g, "");
const RISKS = ["", "low", "medium", "high"], KIND_IDS = ["", ...Object.keys(KINDS)];
let kind = "", risk = "";
function filters() {
  $("kind").innerHTML = KIND_IDS.map(x => `<button type="button" role="radio">${icon(KIND_ICON[x])}<span>${x ? KINDS[x][L] : t("all")}</span><small>${CATALOG.filter(c => !x || c.c === x).length}</small></button>`).join("");
  $("risk").innerHTML = RISKS.map(x => `<button type="button" role="radio">${x ? `<span class="risk ${x}">${t(x)}</span>` : t("anyRisk")}</button>`).join("");
}
const pick = (box, on) => [...box.children].forEach((b, i) => { b.setAttribute("aria-checked", i === on); b.tabIndex = i === on ? 0 : -1; });
function catalog() {
  pick($("kind"), KIND_IDS.indexOf(kind)); pick($("risk"), RISKS.indexOf(risk));
  const words = plain($("q").value).split(/\s+/).filter(Boolean);
  const hits = CATALOG.filter(c => (!kind || c.c === kind) && (!risk || c.r === risk) && words.every(w => plain([c.n, c.d, c.b, c.t].map(x => x[L]).join(" ")).includes(w)));
  const shown = full ? hits : hits.slice(0, FIRST);
  $("count").textContent = t("count", hits.length, CATALOG.length);
  $("list").innerHTML = shown.map((c, i) => `<details style="--i:${Math.min(i, 12)}"><summary>${icon(KIND_ICON[c.c])}<span class="name">${esc(c.n[L])}</span><span class="risk ${c.r}">${t(c.r)}</span></summary>
    <div class="body"><p>${esc(c.d[L])}</p><dl><div><dt>${t("gain")}</dt><dd>${esc(c.b[L])}</dd></div><div><dt>${t("cost")}</dt><dd>${esc(c.t[L])}</dd></div>
    <div><dt>${t("inProf")}</dt><dd>${PROFILES.filter(p => c.p.includes(p.id)).map(p => p.name[L]).join(", ") || t("onlyYou")}</dd></div>${c.s ? `<div><dt>${t("source")}</dt><dd><a href="${esc(c.s)}" rel="noopener">${new URL(c.s).hostname}</a></dd></div>` : ""}</dl></div></details>`).join("") || `<p class="empty">${t("none")}</p>`;
  $("moreBtn").hidden = shown.length === hits.length;
  $("moreBtn").textContent = t("more", hits.length);
}
const narrow = () => { full = false; catalog(); replay($("list"), "fresh"); };
$("q").addEventListener("input", () => { full = false; catalog(); });
arrows($("kind"), () => KIND_IDS.indexOf(kind), i => { kind = KIND_IDS[i]; narrow(); });
arrows($("risk"), () => RISKS.indexOf(risk), i => { risk = RISKS[i]; narrow(); });
$("moreBtn").addEventListener("click", () => { full = true; catalog(); const next = $("list").children[FIRST]; if (next) next.firstElementChild.focus(); });

// --- Latest release: the page carries the last known data, and GitHub corrects it when the downloads come near
const REL = { v: "0.9.17", app: 21321410, book: { EN: 20344647, ES: 20344647 } };
function release() {
  const mb = n => (n / 1e6).toLocaleString(L ? "es" : "en", { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + " MB";
  const show = { v: REL.v, app: mb(REL.app), book: mb(REL.book[L ? "ES" : "EN"]) };
  document.querySelectorAll("[data-rel]").forEach(e => e.textContent = show[e.dataset.rel]);
}
async function askRelease() {
  try {
    const r = await fetch("https://api.github.com/repos/OpTicXit/OpTicXoptimizer/releases/latest"); if (!r.ok) return;
    const { tag_name, assets } = await r.json(), size = re => (assets.find(a => re.test(a.name)) || {}).size;
    const app = size(/^OpTicX-.*\.zip$/), en = size(/-EN\.apbx$/), es = size(/-ES\.apbx$/);
    if (/^v[\d.]+$/.test(tag_name) && app && en && es) { REL.v = tag_name.slice(1); REL.app = app; REL.book = { EN: en, ES: es }; release(); }
  } catch { } // offline or over GitHub's hourly limit: the data above stays
}
new IntersectionObserver((e, o) => { if (e[0].isIntersecting) { o.disconnect(); askRelease(); } }, { rootMargin: "600px" }).observe($("install"));

// --- A link to one question opens it
const openAt = () => { const d = location.hash && document.getElementById(location.hash.slice(1)); if (d && d.tagName === "DETAILS") d.open = true; };
addEventListener("hashchange", openAt); openAt();
document.addEventListener("click", e => { if (e.target.closest && e.target.closest("a[href='#q-undo']")) $("q-undo").open = true; });

// --- Menu on small screens
const menu = open => { $("menu").setAttribute("aria-expanded", open); $("nav").classList.toggle("open", open); };
$("menu").addEventListener("click", () => menu($("menu").getAttribute("aria-expanded") !== "true"));
$("nav").addEventListener("click", () => menu(false));
document.addEventListener("click", e => { if (!e.target.closest("#nav, #menu")) menu(false); });
addEventListener("keydown", e => { if (e.key === "Escape" && $("nav").classList.contains("open")) { menu(false); $("menu").focus(); } });

// --- Language: English unless the visitor chose Spanish before or the link says ?lang=es
function setLang(code) {
  L = code === "es" ? 1 : 0;
  const dict = L ? ES : EN;
  document.documentElement.lang = L ? "es" : "en";
  document.title = dict["page.title"];
  document.querySelectorAll("[data-i18n]").forEach(e => e.innerHTML = dict[e.dataset.i18n]);
  document.querySelectorAll(".versus td:nth-child(2)").forEach(e => e.dataset.who = e.closest("table").querySelector("thead th").textContent);
  document.querySelectorAll("[data-i18n-label]").forEach(e => e.setAttribute("aria-label", dict[e.dataset.i18nLabel]));
  document.querySelectorAll("[data-i18n-ph]").forEach(e => e.placeholder = dict[e.dataset.i18nPh]);
  document.querySelectorAll("[data-lang]").forEach(b => b.setAttribute("aria-pressed", (b.dataset.lang === "es") === !!L));
  $("playbook").href = `https://github.com/OpTicXit/OpTicXoptimizer/releases/latest/download/OpTicXoptimizer-${L ? "ES" : "EN"}.apbx`;
  $("heroImg").src = `img/monitor-${L ? "es" : "en"}.webp`; $("heroImg").alt = SHOTS.find(s => s[0] === "monitor")[2][L];
  $("heroCount").textContent = t("heroCount", CATALOG.length);
  prism(); demo(); tour(); ladder(); filters(); catalog(); release();
  dispatchEvent(new Event("opticx-lang")); // the pill of the menu has to be measured again
}
document.querySelectorAll("[data-lang]").forEach(b => b.addEventListener("click", () => {
  setLang(b.dataset.lang);
  try { localStorage.setItem("opticx-lang", b.dataset.lang); } catch { } // private windows may refuse storage
  const u = new URL(location); u.searchParams.delete("lang"); if (L) u.searchParams.set("lang", "es"); history.replaceState(null, "", u);
}));
let saved = null; try { saved = localStorage.getItem("opticx-lang"); } catch { }
setLang(new URLSearchParams(location.search).get("lang") || saved || "en");


// --- The icons in 3D wait until the page is on screen
const solid = () => (window.requestIdleCallback || setTimeout)(() => document.head.append(Object.assign(document.createElement("script"), { src: "icons3d.js" })));
document.readyState === "complete" ? solid() : addEventListener("load", solid);
