// The opening scene: white light enters the mark, splits in three, and the camera goes through it into the app.
// No libraries. It draws only while something moves (scroll, pointer, the first second) and nothing when still.
const relight = (() => {
  const root = document.documentElement, scene = document.getElementById("scene"), stage = scene.querySelector(".stage"), canvas = document.getElementById("light");
  const none = () => { root.classList.remove("live", "open"); return () => { }; };
  const fits = matchMedia("(min-height: 35rem) and (prefers-reduced-motion: no-preference)");
  const gl = fits.matches && root.classList.contains("live") && canvas.getContext("webgl2", { alpha: false, antialias: true, powerPreference: "low-power", failIfMajorPerformanceCaveat: true });
  if (!gl) return none();

  const program = (vs, fs) => {
    const p = gl.createProgram();
    [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]].forEach(([type, src]) => { const s = gl.createShader(type); gl.shaderSource(s, "#version 300 es\nprecision highp float;\n" + src); gl.compileShader(s); gl.attachShader(p, s); });
    gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) return null;
    const u = {}; for (let i = gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i--;) { const n = gl.getActiveUniform(p, i).name; u[n] = gl.getUniformLocation(p, n); }
    return { p, u };
  };
  const rays = program(`void main(){ gl_Position = vec4(gl_VertexID == 1 ? 3. : -1., gl_VertexID == 2 ? 3. : -1., 0., 1.); }`, `
    uniform vec2 o; uniform float open, fan, beam, inFront, outFront, k, H, R; out vec4 c;
    void main(){
      vec2 q = vec2(gl_FragCoord.x, H - gl_FragCoord.y) * k - o;
      float r = length(q), u = atan(q.y, q.x) / open, a = abs(u);
      vec3 col = mix(mix(vec3(.03,.79,.96), vec3(1.,.42,.54), smoothstep(-.4,-.27,u)), vec3(.47,.34,1.), smoothstep(.27,.4,u));
      float streak = .9 + .1 * sin(u * 37.) * sin(u * 61. + 1.7);
      float body = smoothstep(1.04, .96, a) * streak + .16 * exp(-max(a - 1., 0.) * 3.) * smoothstep(.96, 1.04, a);
      vec3 light = col * body * (exp(-r / R * 1.5) * .85 + .08) * fan * smoothstep(outFront, outFront - 160., r);
      light += vec3(1.) * exp(-r / 60.) * .7 * fan;
      float d = abs(q.y);
      light += vec3(.92,.95,1.) * (exp(-d * d / 14.) + .3 * exp(-d / 12.) + .1 * exp(-d / 80.)) * smoothstep(90., -90., q.x) * smoothstep(inFront, inFront + 90., -q.x) * beam;
      light += (fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453) - .5) / 190.; // breaks the banding of dark gradients
      c = vec4(vec3(.031,.051,.106) + light, 1.);
    }`);
  const gems = program(`
    layout(location=0) in vec3 pos; layout(location=1) in vec3 nor; layout(location=2) in vec3 bar;
    uniform vec2 o, res, at; uniform float S, spread, yaw, pitch, spin; out vec3 b; flat out vec3 n;
    mat3 ry(float a){ float s = sin(a), c = cos(a); return mat3(c,0.,-s, 0.,1.,0., s,0.,c); }
    mat3 rx(float a){ float s = sin(a), c = cos(a); return mat3(1.,0.,0., 0.,c,s, 0.,-s,c); }
    void main(){
      mat3 g = rx(pitch) * ry(yaw), m = g * ry(spin);
      vec3 q = m * pos + g * vec3(at * .54 * spread, 0.);
      n = m * nor; b = bar;
      vec2 px = o + q.xy * S * 3.6 / (3.6 - q.z);
      gl_Position = vec4((px / res * 2. - 1.) * vec2(1., -1.), 0., 1.);
    }`, `
    in vec3 b; flat in vec3 n; uniform vec3 base; uniform float side, fade; out vec4 c;
    void main(){
      if (n.z * side < 0.) discard;
      vec3 L = vec3(-.62, -.5, .6); float dif = max(dot(n * side, L), 0.), e = min(b.x, min(b.y, b.z));
      vec3 col = base * (side > 0. ? .4 + .75 * dif : .75 + .7 * dif) + pow(max(reflect(-L, n * side).z, 0.), 14.) * .55;
      col += (1. - smoothstep(0., fwidth(e) * 1.8, e)) * (side > 0. ? .38 : .15);
      float a = (side > 0. ? .72 : .85) * fade; c = vec4(col * a, a);
    }`);
  if (!rays || !gems) return none();

  // One gem: eight flat faces, each vertex with its position, face normal and corner.
  const data = [], W = .455, Z = .34;
  for (const x of [1, -1]) for (const y of [1, -1]) for (const z of [1, -1]) {
    const n = [x / W, y / W, z / Z], len = Math.hypot(...n);
    [[x * W, 0, 0], [0, y * W, 0], [0, 0, z * Z]].forEach((v, i) => data.push(...v, ...n.map(a => a / len), +(i === 0), +(i === 1), +(i === 2)));
  }
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(data), gl.STATIC_DRAW);
  [0, 1, 2].forEach(i => { gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, 3, gl.FLOAT, false, 36, i * 12); });
  gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
  const GEMS = [[0, -1, .03, .79, .96], [1, 0, .09, .55, 1], [0, 1, .46, .33, .97], [-1, 0, .12, .37, .88]];

  const mix = (a, b, x) => a + (b - a) * x, clamp = x => Math.min(1, Math.max(0, x));
  const at = (p, a, b) => { const x = clamp((p - a) / (b - a)); return x * x * (3 - 2 * x); };
  const hero = stage.querySelector(".hero"), prism = stage.querySelector(".prism"), parts = [...prism.querySelectorAll(".white, .colors > div")], win = stage.querySelector(".window");
  let w = 0, h = 0, below = 0, wide = true, len = 1, p = 0, goal = 0, mx = 0, my = 0, gx = 0, gy = 0, born = 0, lit = 0, frame = 0, shown = true, sharp = 1, before = 0, slow = 0;

  function size() {
    const k = Math.min(devicePixelRatio || 1, 1.5, 1800 / w) * sharp; // enough for clean edges, without paying for a 4K screen
    canvas.width = Math.round(w * k); canvas.height = Math.round(h * k);
  }
  function measure() {
    w = stage.clientWidth; h = stage.clientHeight; wide = w >= 992; len = scene.offsetHeight - h;
    const last = hero.lastElementChild; below = last.offsetTop + last.offsetHeight; // on phones the crystal sits under the text
    size(); scroll(); p = goal; wake();
  }
  const top = () => scene.getBoundingClientRect().top + scrollY;
  function scroll() { goal = clamp((scrollY - top()) / len); root.classList.toggle("open", goal < 1); if (shown) wake(); }
  const wake = () => { if (!frame && root.classList.contains("live")) frame = requestAnimationFrame(draw); };

  function draw(now) {
    frame = 0; born = born || now; lit = lit || now;
    // A graphics card that can't keep up gets fewer pixels, not fewer frames.
    const took = now - before; before = now;
    if (took < 250) { slow = took > 24 ? slow + 1 : Math.max(0, slow - 1); if (slow > 14 && sharp > .4) { sharp *= .7; slow = 0; size(); } }
    const ease = 1 - .84 ** Math.min(6, took / 16.7); // same speed at 60 and at 240 Hz
    p += (goal - p) * ease; gx += (mx - gx) * ease * .45; gy += (my - gy) * ease * .45;
    const still = Math.abs(goal - p) < .0004 && Math.abs(mx - gx) + Math.abs(my - gy) < .002;
    if (still) p = goal;
    const age = clamp((now - born) / 1700), split = clamp((now - lit) / 1500), enter = 1 - (1 - age) ** 3;
    const A = at(p, .02, .3), B = at(p, .56, .88), R = Math.max(w, h);

    const from = wide ? { x: .66 * w, y: .7 * h, s: Math.min(.25 * h, .17 * w) } : { x: .56 * w, y: Math.max(.78 * h, below + .13 * h), s: Math.min(.12 * h, .3 * w) };
    const mid = wide ? { x: .38 * w, y: .53 * h, s: Math.min(.2 * h, .12 * w) } : { x: .1 * w, y: .63 * h, s: Math.min(.1 * h, .2 * w) };
    const x = mix(mix(from.x, mid.x, A), .5 * w, B), y = mix(mix(from.y, mid.y, A), .53 * h, B);
    const s1 = mix(from.s, mid.s, A), S = s1 * (3 * R / s1) ** B;
    const open = mix(mix(.24, wide ? .95 : 1.12, A), Math.PI, B);

    gl.viewport(0, 0, canvas.width, canvas.height);
    const r = rays.u; gl.useProgram(rays.p);
    gl.uniform2f(r.o, x, y); gl.uniform1f(r.k, w / canvas.width); gl.uniform1f(r.H, canvas.height); gl.uniform1f(r.R, R); gl.uniform1f(r.open, open);
    gl.uniform1f(r.fan, mix(mix(1, .62, A), .5, B)); gl.uniform1f(r.beam, 1 - B);
    gl.uniform1f(r.inFront, x * (1 - clamp(age * 2.4)) - 90); gl.uniform1f(r.outFront, at(split, .3, 1) * R * 1.9);
    gl.drawArrays(gl.TRIANGLES, 0, 3);

    const g = gems.u, fade = (1 - at(p, .74, .86)) * clamp(age * 4);
    if (fade > 0) {
      const yaw = mix(2.6, .42, enter) + gx * .5 - A * .84, pitch = -.16 + gy * .35;
      gl.useProgram(gems.p); gl.uniform2f(g.o, x, y); gl.uniform2f(g.res, w, h); gl.uniform1f(g.S, S); gl.uniform1f(g.fade, fade);
      gl.uniform1f(g.spread, 1 + .22 * A + .5 * B); gl.uniform1f(g.yaw, yaw); gl.uniform1f(g.pitch, pitch); gl.uniform1f(g.spin, A * Math.PI + B * 1.2);
      // Farthest gem first: they are see-through.
      [...GEMS].sort((a, b) => b[0] * Math.sin(yaw) - a[0] * Math.sin(yaw)).forEach(m => {
        gl.uniform2f(g.at, m[0], m[1]); gl.uniform3f(g.base, m[2], m[3], m[4]);
        for (const side of [-1, 1]) { gl.uniform1f(g.side, side); gl.drawArrays(gl.TRIANGLES, 0, 24); }
      });
    }

    const gone = at(p, .03, .17), leave = at(p, .54, .63);
    hero.style.opacity = 1 - gone; hero.style.transform = `translateY(${-gone * 9}vh)`;
    parts.forEach((e, i) => { const v = at(p, .16 + i * .035, .28 + i * .035); e.style.opacity = v * (1 - leave); e.style.setProperty("--in", (1 - v) * -3 + "rem"); });
    const open2 = at(p, .62, .9); win.style.opacity = at(p, .62, .76); win.style.transform = `scale(${mix(.22, 1, open2)})`;
    stage.dataset.at = p < .14 ? 0 : p < .6 ? 1 : 2;
    if (!still || age < 1 || split < 1) wake();
  }

  new IntersectionObserver(e => { shown = e[0].isIntersecting; if (shown) wake(); }).observe(scene);
  addEventListener("scroll", scroll, { passive: true });
  const sizes = new ResizeObserver(measure); [stage, ...hero.children].forEach(e => sizes.observe(e)); // the text changes length with the language
  if (matchMedia("(pointer: fine)").matches) stage.addEventListener("pointermove", e => { mx = e.clientX / innerWidth * 2 - 1; my = e.clientY / innerHeight * 2 - 1; wake(); }, { passive: true });
  // Keyboard: focusing something in a layer that is not on screen yet takes the scene to it.
  stage.addEventListener("focusin", e => { const to = hero.contains(e.target) ? 0 : prism.contains(e.target) ? .42 : 1; if (+stage.dataset.at !== (to === 0 ? 0 : to === 1 ? 2 : 1)) scrollTo({ top: top() + to * len, behavior: "instant" }); });
  fits.addEventListener("change", () => { root.classList.toggle("live", fits.matches); [hero, win, ...parts].forEach(e => e.removeAttribute("style")); if (fits.matches) measure(); });
  canvas.addEventListener("webglcontextlost", () => { none(); [hero, win, ...parts].forEach(e => e.removeAttribute("style")); });
  return () => { lit = performance.now(); wake(); };
})();
