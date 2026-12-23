// The page's own icons in 3D (Three.js), with smooth turns and hover (GSAP). Decoration: without this file or without WebGL the flat icons stay.
// Each icon is built from its <symbol> in index.html, so there is one drawing for both. One renderer draws them all and copies each
// picture to its own canvas; an icon that isn't moving costs nothing.
import { WebGLRenderer, Scene, PerspectiveCamera, PMREMGenerator, MeshStandardMaterial, MeshBasicMaterial, Mesh, PlaneGeometry, BoxGeometry, SphereGeometry, TubeGeometry, LineCurve3, CatmullRomCurve3, OctahedronGeometry, ExtrudeGeometry, Shape, Vector2, Vector3, Group, DirectionalLight, NeutralToneMapping, DoubleSide, BackSide } from "three";
import { SVGLoader } from "three/examples/jsm/loaders/SVGLoader.js";
import { mergeGeometries } from "three/examples/jsm/utils/BufferGeometryUtils.js";
import gsap from "gsap";

const calm = matchMedia("(prefers-reduced-motion: reduce)"), weak = (navigator.deviceMemory || 8) <= 4 || (navigator.hardwareConcurrency || 8) <= 4;
const SHARP = Math.min(devicePixelRatio || 1, weak ? 1 : 1.5), REST = -.5, root = document.documentElement;
let gl = null; try { gl = new WebGLRenderer({ antialias: true, alpha: true, powerPreference: "low-power", failIfMajorPerformanceCaveat: true }); } catch { }
if (gl) begin();

function begin() {
  gl.setPixelRatio(1); gl.toneMapping = NeutralToneMapping; gl.setClearColor(0, 0); gl.setScissorTest(true);
  // A dark studio with the lights of the page: white above, violet on one side, cyan on the other.
  const studio = new Scene(), lamp = (color, power, w, h, x, y, z) => { const m = new Mesh(new PlaneGeometry(w, h), new MeshBasicMaterial({ color, side: DoubleSide })); m.material.color.multiplyScalar(power); m.position.set(x, y, z); m.lookAt(0, 0, 0); studio.add(m); };
  studio.add(new Mesh(new BoxGeometry(20, 20, 20), new MeshBasicMaterial({ color: "#1B1730", side: BackSide }))); lamp("#fff", 7, 5, 6, -5, 5, 5); lamp("#fff", 3, 8, 3, 2, 8, 1); lamp("#8B5CF6", 6, 3, 9, 8, 0, 0); lamp("#22D3EE", 6, 2, 9, -8, -1, -3); lamp("#fff", 1.2, 7, 5, 3, 0, 8);
  const pm = new PMREMGenerator(gl), env = pm.fromScene(studio, .035).texture; pm.dispose();

  // --- From drawing to solid. 24 px grid, centred, y upwards.
  const R = .8, forms = {};
  const rod = run => new TubeGeometry(run.length === 2 ? new LineCurve3(...run) : new CatmullRomCurve3(run), run.length === 2 ? 1 : run.length * 2, R, 14);
  const ball = p => new SphereGeometry(R, 14, 10).translate(p.x, p.y, p.z);
  const slab = (pts, depth, bevel) => new ExtrudeGeometry(new Shape(pts.map(p => new Vector2(p.x, p.y))), { depth, bevelEnabled: !!bevel, bevelSize: bevel, bevelThickness: bevel, bevelOffset: -bevel, bevelSegments: 2 }).translate(0, 0, -depth / 2);
  function form(name) {
    if (forms[name]) return forms[name];
    if (name === "mark") return forms.mark = { gems: [["#08C9F5", 0, 5.7], ["#168BFF", 5.7, 0], ["#7655F7", 0, -5.7], ["#1F5FE0", -5.7, 0]].map(([color, x, y]) => [color, new OctahedronGeometry(5.1).scale(1, 1, .75).translate(x, y, 0)]) };
    const wire = [], glass = [], solid = [], { paths } = new SVGLoader().parse(`<svg xmlns="http://www.w3.org/2000/svg">${document.getElementById("i-" + name).innerHTML}</svg>`);
    for (const path of paths) for (const sub of path.subPaths) {
      let pts = sub.getPoints(10).map(p => new Vector3(p.x - 12, 12 - p.y, 0)); pts = pts.filter((p, i) => !i || p.distanceTo(pts[i - 1]) > .02);
      if (path.userData.node.getAttribute("fill") === "currentColor") { solid.push(slab(pts.reverse(), 2.2, .35)); continue; }
      if (pts.length === 1) { wire.push(ball(pts[0]).scale(1.25, 1.25, 1.25)); continue; }
      const closed = pts[0].distanceTo(pts.at(-1)) < .15 || sub.autoClose; if (closed && pts[0].distanceTo(pts.at(-1)) > .05) pts.push(pts[0].clone());
      const way = i => pts[i + 1].clone().sub(pts[i]).normalize();
      let run = []; // a smooth tube from corner to corner, and a ball at each corner
      pts.forEach((p, i) => { run.push(p); if (i === 0 || i === pts.length - 1 || way(i - 1).dot(way(i)) < .9) { wire.push(ball(p)); if (run.length > 1) wire.push(rod(run)); run = [p]; } });
      const area = Math.abs(pts.reduce((s, p, i) => { const q = pts[(i + 1) % pts.length]; return s + p.x * q.y - q.x * p.y; }, 0) / 2); if (closed && area > 20) glass.push(slab(pts, 1, 0));
    }
    const join = l => l.length ? mergeGeometries(l.map(g => { const n = g.index ? g.toNonIndexed() : g; n.deleteAttribute("uv"); return n; })) : null;
    return forms[name] = { wire: join(wire), glass: join(glass), solid: join(solid) };
  }
  const paints = {}, paint = (color, clear) => paints[color + clear] ??= new MeshStandardMaterial({ color, roughness: clear ? .08 : .2, metalness: clear ? 0 : .35, emissive: color, emissiveIntensity: clear ? .08 : .2, flatShading: clear === "gem", ...(clear === true && { transparent: true, opacity: .2, depthWrite: false, side: DoubleSide }) });
  function solidOf(name, color) {
    const f = form(name), g = new Group(), add = (geo, m) => geo && g.add(new Mesh(geo, m));
    if (f.gems) f.gems.forEach(([c, geo]) => add(geo, paint(c, "gem"))); else { add(f.glass, paint(color, true)); add(f.wire, paint(color, false)); add(f.solid, paint(color, false)); } return g;
  }

  // --- One view per icon
  let views = []; const queue = [], met = new Set();
  const step = (v, target, o) => gsap.to(target, { overwrite: "auto", ...o, onUpdate: () => v.dirty = true });
  function show(v) {
    v.spin = new Group(); v.tilt = new Group(); v.spin.add(solidOf(v.name, getComputedStyle(v.icon).color)); v.tilt.add(v.spin); v.scene.add(v.tilt); v.spin.rotation.y = REST; v.tilt.rotation.x = .12; v.ready = v.dirty = true; v.host.classList.add("ready");
    if (!calm.matches && !met.has(v.name)) { v.spin.rotation.y = REST - 3.2; v.spin.scale.setScalar(.7); const delay = v.nth % 5 * .07; step(v, v.spin.rotation, { y: REST, duration: 1.4, delay, ease: "power3.out" }); step(v, v.spin.scale, { x: 1, y: 1, z: 1, duration: .9, delay, ease: "power3.out" }); }
    met.add(v.name);
  }
  const eye = new IntersectionObserver(es => es.forEach(e => { const v = e.target.view; v.on = e.isIntersecting; if (v.on) { v.dirty = true; if (!v.ready && !queue.includes(v)) queue.push(v); } }), { rootMargin: "160px 0px" });
  const ruler = new ResizeObserver(es => {
    for (const e of es) { const v = e.target.view, w = Math.round(e.contentRect.width * SHARP), h = Math.round(e.contentRect.height * SHARP); if (!w || !h || (v.w === w && v.h === h)) continue; v.w = v.canvas.width = w; v.h = v.canvas.height = h; v.cam.aspect = w / h; v.cam.position.z = 27 / Math.min(1, w / h) / .4663 + 4; v.cam.updateProjectionMatrix(); v.dirty = true; }
    const W = Math.max(1, ...views.map(v => v.w)), H = Math.max(1, ...views.map(v => v.h)), d = gl.domElement; if (W > d.width || H > d.height) { gl.setSize(Math.max(W, d.width), Math.max(H, d.height), false); views.forEach(v => v.dirty = true); }
  });
  function find() { // the profile cards are written again when the language changes
    const old = new Map(views.map(v => [v.canvas, v])); let nth = 0;
    views = [...document.querySelectorAll("canvas[data-icon]")].map(canvas => {
      if (old.has(canvas)) { const v = old.get(canvas); old.delete(canvas); nth++; return v; }
      const host = canvas.parentElement, card = canvas.closest("li, .way, button, .finale"), v = { canvas, host, icon: host.querySelector("svg"), name: canvas.dataset.icon, nth: nth++, w: 0, h: 0, on: false, dirty: true, ctx: canvas.getContext("2d"), scene: new Scene(), cam: new PerspectiveCamera(26.3, 1, 1, 400) };
      v.scene.environment = env; const key = new DirectionalLight("#fff", 1.6); key.position.set(-3, 5, 6); v.scene.add(key); canvas.view = v; eye.observe(canvas); ruler.observe(canvas);
      // Over the card: one turn, and then the icon looks towards the pointer.
      const mouse = f => e => { if (e.pointerType === "mouse" && v.ready && !calm.matches) f(e); }, whole = () => { v.turns = (v.turns || 0) + 1; step(v, v.spin.rotation, { y: REST + v.turns * Math.PI * 2, duration: 1.2, ease: "power3.out" }); };
      card.addEventListener("pointerenter", mouse(() => { whole(); step(v, v.spin.scale, { x: 1.1, y: 1.1, z: 1.1, duration: .5, ease: "power3.out" }); }));
      card.addEventListener("pointermove", mouse(e => { const b = card.getBoundingClientRect(); step(v, v.tilt.rotation, { y: ((e.clientX - b.left) / b.width - .5) * .9, x: .12 + ((e.clientY - b.top) / b.height - .5) * .5, duration: .6, ease: "power2.out" }); }));
      card.addEventListener("pointerleave", mouse(() => { step(v, v.tilt.rotation, { x: .12, y: 0, duration: .8, ease: "power3.out" }); step(v, v.spin.scale, { x: 1, y: 1, z: 1, duration: .5, ease: "power3.out" }); }));
      card.addEventListener("click", () => { if (v.ready && !calm.matches && !matchMedia("(hover: hover)").matches) whole(); });
      return v;
    });
    old.forEach(v => { eye.unobserve(v.canvas); ruler.unobserve(v.canvas); v.on = false; if (v.ready) gsap.killTweensOf([v.spin.rotation, v.spin.scale, v.tilt.rotation]); });
  }
  find(); addEventListener("opticx-lang", find);
  gsap.ticker.add(() => {
    if (document.hidden) return;
    if (queue.length) { const v = queue.shift(); if (v.canvas.isConnected) show(v); } // one new icon per frame: scrolling never waits
    for (const v of views) { if (!v.on || !v.dirty || !v.ready || !v.w) continue; v.dirty = false;
      gl.setViewport(0, 0, v.w, v.h); gl.setScissor(0, 0, v.w, v.h); gl.render(v.scene, v.cam); v.ctx.clearRect(0, 0, v.w, v.h); v.ctx.drawImage(gl.domElement, 0, gl.domElement.height - v.h, v.w, v.h, 0, 0, v.w, v.h); }
  });
  root.classList.add("solid");
  gl.domElement.addEventListener("webglcontextlost", e => { e.preventDefault(); root.classList.remove("solid"); });
  gl.domElement.addEventListener("webglcontextrestored", () => { root.classList.add("solid"); views.forEach(v => v.dirty = true); });
}
