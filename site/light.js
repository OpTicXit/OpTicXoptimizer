// Light and movement: the digital horizon behind the opening, what appears on scroll, the menu pill and the light under the pointer.
// No libraries. Everything here is decoration: without this file, or without WebGL, the page is complete and readable.
(() => {
  const calm = matchMedia("(prefers-reduced-motion: reduce)"), fine = matchMedia("(hover: hover) and (pointer: fine)").matches;
  const weak = (navigator.deviceMemory || 8) <= 4 || (navigator.hardwareConcurrency || 8) <= 4;

  // --- Things appear once, the first time they come into view; neighbours follow one another
  const seen = new IntersectionObserver(list => {
    let d = 0;
    list.filter(e => e.isIntersecting).forEach(e => {
      const t = e.target; seen.unobserve(t); t.style.setProperty("--d", Math.min(d++, 6)); t.classList.add("in", "enter");
      setTimeout(() => t.classList.remove("enter"), 1300); // afterwards hovering must answer without that delay
    });
  }, { rootMargin: "0px 0px -8% 0px", threshold: .05 });
  document.querySelectorAll("[data-reveal]").forEach(e => seen.observe(e));

  // --- Menu: which section is on screen
  const nav = document.getElementById("nav"), links = [...nav.querySelectorAll("a")], pill = document.createElement("span");
  pill.className = "pill"; pill.setAttribute("aria-hidden", "true"); nav.prepend(pill);
  const place = () => { const a = nav.querySelector("[aria-current]"); if (a) { nav.style.setProperty("--x", a.offsetLeft + "px"); nav.style.setProperty("--w", a.offsetWidth + "px"); } };
  const marks = links.map(a => [document.querySelector(a.getAttribute("href")), a]);
  let current = null, ticking = false;
  function where() {
    ticking = false;
    const line = innerHeight * .4; let on = marks[0][1];
    marks.forEach(([s, a]) => { if (s.getBoundingClientRect().top <= line) on = a; });
    if (scrollY + innerHeight >= document.documentElement.scrollHeight - 4) on = marks[marks.length - 1][1];
    if (on !== current) { current && current.removeAttribute("aria-current"); on.setAttribute("aria-current", "true"); current = on; place(); }
  }
  addEventListener("scroll", () => { if (!ticking) { ticking = true; requestAnimationFrame(where); } }, { passive: true });
  addEventListener("resize", () => { where(); place(); }); addEventListener("opticx-lang", place); where();
  if (document.fonts) document.fonts.ready.then(place);

  // --- Light under the pointer, only on the card it is over
  const mouse = { x: 0, y: 0 }, device = document.getElementById("device"), hero = document.getElementById("home");
  if (fine && !calm.matches) {
    let last = null, queued = false;
    const paint = () => {
      queued = false; const p = last.target.closest && last.target.closest(".panel");
      if (p) { const b = p.getBoundingClientRect(); p.style.setProperty("--mx", last.clientX - b.left + "px"); p.style.setProperty("--my", last.clientY - b.top + "px"); }
      if (hero.contains(last.target)) { mouse.x = last.clientX / innerWidth * 2 - 1; mouse.y = last.clientY / innerHeight * 2 - 1; device.style.setProperty("--tx", mouse.x.toFixed(3)); device.style.setProperty("--ty", mouse.y.toFixed(3)); }
    };
    addEventListener("pointermove", e => { last = e; if (!queued) { queued = true; requestAnimationFrame(paint); } }, { passive: true });
  }

  // --- The horizon: sky, ridges, a grid floor and dust, drawn by one shader; and the OpTicX mark, cut in crystal
  const canvas = document.getElementById("light");
  const gl = canvas.getContext("webgl2", { alpha: false, antialias: false, powerPreference: "low-power", failIfMajorPerformanceCaveat: true });
  if (!gl) return;
  const program = (vs, fs) => {
    const p = gl.createProgram();
    [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]].forEach(([type, src]) => { const s = gl.createShader(type); gl.shaderSource(s, "#version 300 es\nprecision highp float;\n" + src); gl.compileShader(s); gl.attachShader(p, s); });
    gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) return null;
    const u = {}; for (let i = gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i--;) { const n = gl.getActiveUniform(p, i).name; u[n] = gl.getUniformLocation(p, n); }
    return { p, u };
  };
  const world = program(`void main(){ gl_Position = vec4(gl_VertexID == 1 ? 3. : -1., gl_VertexID == 2 ? 3. : -1., 0., 1.); }`, `
    uniform vec2 res, m; uniform float t, H, cx; out vec4 c;
    const vec3 V = vec3(.545,.361,.965), C = vec3(.133,.827,.933);
    float h1(float n){ return fract(sin(n * 127.1) * 43758.5453); }
    float h2(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
    float n1(float x){ float i = floor(x), f = fract(x); return mix(h1(i), h1(i + 1.), f); }
    float n2(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f); return mix(mix(h2(i), h2(i + vec2(1,0)), f.x), mix(h2(i + vec2(0,1)), h2(i + vec2(1,1)), f.x), f.y); }
    float ridge(float x, float s){ return n1(x * 3. + s) * .5 + n1(x * 7. + s) * .28 + n1(x * 17. + s) * .13 + n1(x * 41. + s) * .06; }
    float dust(vec2 p, float k, float s){ p.y -= t * .006 * s; p.x += sin(t * .05 + s) * .02; vec2 g = p * k, i = floor(g), f = fract(g) - .5; float r = h2(i + s); vec2 o = vec2(h2(i + 3.1 + s), h2(i + 7.7 + s)) * .7 - .35;
      return step(.8, r) * smoothstep(.055, 0., length(f - o)) * max(0., .5 + .5 * sin(t * (.3 + r) + r * 40.)); }
    void main(){
      vec2 uv = gl_FragCoord.xy / res; float asp = res.x / res.y; vec2 p = vec2(uv.x * asp, uv.y); float x0 = asp * cx;
      vec3 col = mix(vec3(.035,.031,.071), vec3(.055,.04,.12), smoothstep(1., H, uv.y));
      float d = length((p - vec2(x0 + m.x * .02, H + .24)) * vec2(.72, 1.));
      vec3 glow = V * .62 * exp(-d * 3.1) + C * .24 * exp(-length((p - vec2(x0 + .62, H + .1)) * vec2(1., 1.5)) * 3.4);
      if (uv.y > H) {
        float f = n2(p * 2.1 + vec2(t * .018, -t * .008)) * .6 + n2(p * 5.3 - vec2(t * .022, 0.)) * .3;
        col += glow * (.65 + .75 * f) + V * .14 * smoothstep(.45, .85, f) * exp(-d * 1.2);
        col += (dust(p, 9., 1.) * V * 1.5 + dust(p + .37, 15., 2.) * C * 1.1) * mix(.35, .8, step(1., asp));
        for (int i = 0; i < 2; i++) { float s = float(i), px = p.x + m.x * (.008 + s * .012);
          float far = smoothstep(.15, .95, abs(p.x - x0 + .1) / .9);
          float top = H + ridge(px * (1.1 + s * .5), 11. + s * 23.) * (.34 - s * .13) * (.18 + far) , y = uv.y - top;
          if (y < 0.) { float lit = n2(vec2(px * 26., uv.y * 34.) + s * 9.); col = mix(vec3(.05,.036,.105), vec3(.028,.024,.058), s) + glow * (.13 + .2 * lit) * (1. - s * .45) * smoothstep(-.3, 0., y); }
          col += mix(V, C, smoothstep(x0 - .1, x0 + .7, p.x)) * exp(-abs(y) * 260.) * .42 * exp(-d * 1.3) * (1. - s * .3); }
      } else {
        float y = H - uv.y, z = .1 / (y + .006); vec2 g = vec2((p.x - x0) * z * 5., z * 2.2 + t * .1), w = fwidth(g);
        vec2 q = abs(fract(g - .5) - .5) / max(w, 1e-4); float line = (1. - min(min(q.x, q.y), 1.)) * smoothstep(1.1, .1, max(w.x, w.y));
        col += glow * (.28 + .3 * n2(vec2(p.x * 3., y * 46.))) * exp(-y * 4.);
        col += mix(V, C, smoothstep(x0 - .2, x0 + .8, p.x)) * line * .34 * exp(-abs(p.x - x0) * 1.1) * smoothstep(0., .05, y);
      }
      float beam = exp(-abs(p.x - x0) * 1.7); col += (mix(V, vec3(1.), .35) * exp(-abs(uv.y - H) * 420.) + V * .4 * exp(-abs(uv.y - H) * 46.)) * beam * .85;
      col *= mix(1., mix(.42, 1., smoothstep(.0, .52, uv.x)), step(1., asp)); // the text side stays dark
      col += (h2(gl_FragCoord.xy + fract(t)) - .5) / 170.; // breaks the banding of dark gradients
      c = vec4(col, 1.);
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
    in vec3 b; flat in vec3 n; uniform vec3 base; uniform float side; out vec4 c;
    void main(){
      if (n.z * side < 0.) discard;
      vec3 L = vec3(-.62, -.5, .6); float dif = max(dot(n * side, L), 0.), e = min(b.x, min(b.y, b.z));
      vec3 col = base * (side > 0. ? .4 + .75 * dif : .75 + .7 * dif) + pow(max(reflect(-L, n * side).z, 0.), 14.) * .55;
      col += (1. - smoothstep(0., fwidth(e) * 1.8, e)) * (side > 0. ? .38 : .15);
      float a = side > 0. ? .72 : .85; c = vec4(col * a, a);
    }`);
  if (!world || !gems) return;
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

  let w = 0, h = 0, sharp = weak ? .6 : 1, frame = 0, shown = true, before = 0, time = 0, slow = 0, gx = 0, gy = 0;
  const gap = 1000 / (weak ? 24 : 30) - 3; // slow scenery: half the frames look the same and cost half
  function size() {
    w = hero.clientWidth; h = hero.clientHeight;
    const k = Math.min(devicePixelRatio || 1, 1.25, 1500 / w) * sharp; canvas.width = Math.round(w * k); canvas.height = Math.round(h * k); draw();
  }
  function draw() {
    const wide = w > 1056, H = wide ? .2 : .16, u = world.u, g = gems.u;
    gx += (mouse.x - gx) * .08; gy += (mouse.y - gy) * .08;
    gl.viewport(0, 0, canvas.width, canvas.height);
    gl.useProgram(world.p); gl.uniform2f(u.res, canvas.width, canvas.height); gl.uniform2f(u.m, gx, gy); gl.uniform1f(u.t, time); gl.uniform1f(u.H, H); gl.uniform1f(u.cx, wide ? .73 : .55); gl.drawArrays(gl.TRIANGLES, 0, 3);
    if (!wide) return; // on a phone the crystal would only crowd the app
    const yaw = .5 + Math.sin(time * .22) * .45 + gx * .35;
    gl.useProgram(gems.p); gl.uniform2f(g.o, w - Math.max(70, (w - 1248) / 2 * .72), h * .17); gl.uniform2f(g.res, w, h); gl.uniform1f(g.S, Math.min(120, w * .075)); gl.uniform1f(g.spread, 1.04); gl.uniform1f(g.yaw, yaw); gl.uniform1f(g.pitch, -.16 + gy * .2); gl.uniform1f(g.spin, time * .16);
    // Farthest gem first: they are see-through.
    [...GEMS].sort((a, b) => b[0] * Math.sin(yaw) - a[0] * Math.sin(yaw)).forEach(m => {
      gl.uniform2f(g.at, m[0], m[1]); gl.uniform3f(g.base, m[2], m[3], m[4]);
      for (const side of [-1, 1]) { gl.uniform1f(g.side, side); gl.drawArrays(gl.TRIANGLES, 0, 24); }
    });
  }
  function loop(now) {
    frame = 0; const took = now - before;
    if (took >= gap) {
      before = now;
      if (took < 250) {
        time += took / 1000;
        // A graphics card that can't keep up gets fewer pixels; if that is not enough, a still picture.
        slow = took > 70 ? slow + 1 : Math.max(0, slow - .5);
        if (slow > 12) { slow = 0; sharp *= .7; if (sharp < .3) { shown = false; look.disconnect(); return; } size(); }
      }
      draw();
    }
    wake();
  }
  const wake = () => { if (!frame && shown && !calm.matches) frame = requestAnimationFrame(loop); };
  const look = new IntersectionObserver(e => { shown = e[0].isIntersecting; wake(); }); look.observe(hero);
  new ResizeObserver(size).observe(hero); calm.addEventListener("change", wake);
  canvas.addEventListener("webglcontextlost", () => { shown = false; canvas.classList.remove("on"); });
  size(); canvas.classList.add("on"); wake();
})();
