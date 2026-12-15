/* ==========================================================================
   EDU AI — shared 3D layer for the game zone (Three.js r170, local copy in /lib/three)
   - stage(container): renderer, camera rig with pointer parallax, lights,
     a background of floating code glyphs and star dust, auto-resize, pause when hidden
   - tween(obj, to, opts): promise-based animation driven by the stage loop
   - burst(pos): 3D confetti; shake(obj): quick wobble
   - textTexture(text, opts): canvas texture for letters / glyphs
   Exposed as window.Edu3D; fires "edu3d-ready" on window when loaded.
   ========================================================================== */
import * as THREE from "/lib/three/three.module.min.js";

const reduceMotion = matchMedia("(prefers-reduced-motion: reduce)");

function supported() {
  try {
    const c = document.createElement("canvas");
    return !!(c.getContext("webgl2") || c.getContext("webgl"));
  } catch { return false; }
}

/* ---------- Easing ---------- */
const ease = {
  linear: t => t,
  outCubic: t => 1 - Math.pow(1 - t, 3),
  inOutCubic: t => t < .5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2,
  outBack: t => { const c1 = 1.70158, c3 = c1 + 1; return 1 + c3 * Math.pow(t - 1, 3) + c1 * Math.pow(t - 1, 2); },
  outElastic: t => t === 0 || t === 1 ? t : Math.pow(2, -10 * t) * Math.sin((t * 10 - .75) * (2 * Math.PI / 3)) + 1,
  /** 0 → 1 → 0, for jumps and lifts */
  arc: t => Math.sin(t * Math.PI),
};

/* ---------- Canvas textures ---------- */
function roundRect(g, x, y, w, h, r) {
  g.beginPath(); g.moveTo(x + r, y); g.arcTo(x + w, y, x + w, y + h, r); g.arcTo(x + w, y + h, x, y + h, r);
  g.arcTo(x, y + h, x, y, r); g.arcTo(x, y, x + w, y, r); g.closePath();
}

const MONO = "ui-monospace, 'JetBrains Mono', 'Cascadia Code', Consolas, monospace";

/** Centered text on a transparent (or rounded, filled) square canvas. */
function textTexture(text, { size = 256, fg = "#fff", weight = 800, scale = .62, bg = null, radius = 44, glow = null, alpha = 1 } = {}) {
  const c = document.createElement("canvas"); c.width = c.height = size;
  const g = c.getContext("2d");
  if (bg) { roundRect(g, 4, 4, size - 8, size - 8, radius); g.fillStyle = bg; g.fill(); }
  if (text) {
    g.globalAlpha = alpha;
    g.font = `${weight} ${Math.round(size * scale)}px ${MONO}`;
    g.textAlign = "center"; g.textBaseline = "middle";
    if (glow) { g.shadowColor = glow; g.shadowBlur = size * .12; }
    g.fillStyle = fg;
    g.fillText(text, size / 2, size / 2 + size * .045);
  }
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4;
  return t;
}

/** Rounded box for tiles / cards, centered on the origin. */
function roundedBox(w, h, d, r = .16, bevel = .05) {
  const s = new THREE.Shape(), x = -w / 2 + bevel, y = -h / 2 + bevel, W = w - bevel * 2, H = h - bevel * 2, R = Math.min(r, W / 2, H / 2);
  s.moveTo(x + R, y); s.lineTo(x + W - R, y); s.quadraticCurveTo(x + W, y, x + W, y + R); s.lineTo(x + W, y + H - R);
  s.quadraticCurveTo(x + W, y + H, x + W - R, y + H); s.lineTo(x + R, y + H); s.quadraticCurveTo(x, y + H, x, y + H - R);
  s.lineTo(x, y + R); s.quadraticCurveTo(x, y, x + R, y);
  const geo = new THREE.ExtrudeGeometry(s, { depth: Math.max(.001, d - bevel * 2), bevelEnabled: true, bevelThickness: bevel, bevelSize: bevel, bevelSegments: 3, curveSegments: 8 });
  geo.center();
  return geo;
}

/* ---------- Stage ---------- */
function stage(container, opts = {}) {
  const {
    fov = 38,
    glyphs = ["{", "}", "<", "/>", ";", "=", "()", "[]", "#", "$", "=>", "&&", "if", "fn", "01", "SQL"],
    colors = ["#A78BFA", "#F472B6", "#22D3EE", "#FBBF24", "#C4B5FD"],
    glyphCount = 42, dust = 320, parallax = .55,
  } = opts;
  const calm = reduceMotion.matches;

  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, powerPreference: "high-performance" });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.05;
  renderer.domElement.className = "edu3d-canvas";
  container.appendChild(renderer.domElement);

  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(fov, 1, .1, 120);
  const rig = new THREE.Group(); rig.add(camera); scene.add(rig);
  camera.position.set(0, 0, 10);

  scene.add(new THREE.HemisphereLight(0xffffff, 0x3b1d7a, 1.15));
  const key = new THREE.DirectionalLight(0xffffff, 2.1); key.position.set(3, 6, 9); scene.add(key);
  const rimA = new THREE.PointLight(0xEC4899, 40, 40, 1.6); rimA.position.set(-7, 4, 5); scene.add(rimA);
  const rimB = new THREE.PointLight(0x22D3EE, 34, 40, 1.6); rimB.position.set(7, -4, 5); scene.add(rimB);

  // Background: floating code glyphs drifting upwards + star dust
  const bg = new THREE.Group(); scene.add(bg);
  const glyphMats = glyphs.map((g, i) => new THREE.SpriteMaterial({
    map: textTexture(g, { fg: colors[i % colors.length], glow: colors[i % colors.length], weight: 700, scale: g.length > 2 ? .34 : .5 }),
    transparent: true, opacity: .42, depthWrite: false,
  }));
  const sprites = [];
  const placeGlyph = (s, anywhere) => {
    s.position.set((Math.random() - .5) * 22, anywhere ? (Math.random() - .5) * 14 : -8 - Math.random() * 3, -2.5 - Math.random() * 7);
    const k = 1 + Math.random() * 1.3; s.scale.set(k, k, 1);
    s.userData.v = .25 + Math.random() * .55; s.userData.w = Math.random() * Math.PI * 2;
  };
  for (let i = 0; i < glyphCount; i++) { const s = new THREE.Sprite(glyphMats[i % glyphMats.length]); placeGlyph(s, true); bg.add(s); sprites.push(s); }

  const dustGeo = new THREE.BufferGeometry(), pos = new Float32Array(dust * 3);
  for (let i = 0; i < dust; i++) { pos[i * 3] = (Math.random() - .5) * 40; pos[i * 3 + 1] = (Math.random() - .5) * 24; pos[i * 3 + 2] = -6 - Math.random() * 18; }
  dustGeo.setAttribute("position", new THREE.BufferAttribute(pos, 3));
  const dustPts = new THREE.Points(dustGeo, new THREE.PointsMaterial({ color: 0xC4B5FD, size: .06, transparent: true, opacity: .7, depthWrite: false }));
  bg.add(dustPts);

  // Pointer parallax
  const pointer = { x: 0, y: 0 };
  const onMove = e => {
    const r = container.getBoundingClientRect();
    pointer.x = ((e.clientX - r.left) / r.width - .5) * 2;
    pointer.y = ((e.clientY - r.top) / r.height - .5) * 2;
  };
  window.addEventListener("pointermove", onMove, { passive: true });

  // Fit: keep a world-size box fully visible whatever the container's aspect
  let fitBox = { w: 8, h: 8, margin: 1.12 };
  function fit(w = fitBox.w, h = fitBox.h, margin = fitBox.margin) {
    fitBox = { w, h, margin };
    const t = Math.tan(THREE.MathUtils.degToRad(camera.fov / 2));
    camera.position.z = Math.max(h / 2 / t, w / 2 / (t * camera.aspect)) * margin;
  }
  function resize() {
    const w = container.clientWidth, h = container.clientHeight;
    if (!w || !h) return;
    renderer.setSize(w, h, false);
    camera.aspect = w / h; camera.updateProjectionMatrix(); fit();
  }
  const ro = new ResizeObserver(resize); ro.observe(container); resize();

  // Loop: tweens, per-frame callbacks, background; pauses when off-screen or the tab is hidden
  const frames = new Set(), tweens = new Set();
  let visible = true, raf = 0, last = performance.now(), alive = true;
  const io = new IntersectionObserver(([e]) => { visible = e.isIntersecting; if (visible) loop(); });
  io.observe(container);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) loop(); });

  function loop() {
    if (raf || !alive) return;
    raf = requestAnimationFrame(tick);
  }
  function tick(now) {
    raf = 0;
    if (!alive || !visible || document.hidden) { last = now; return; }
    const dt = Math.min(.05, (now - last) / 1000); last = now;
    const time = now / 1000;
    for (const s of sprites) {
      s.position.y += s.userData.v * dt * (calm ? .3 : 1);
      s.position.x += Math.sin(time * .6 + s.userData.w) * dt * .15;
      if (s.position.y > 8) placeGlyph(s, false);
    }
    dustPts.rotation.z += dt * .01;
    if (!calm) {
      camera.position.x += (pointer.x * parallax - camera.position.x) * .05;
      camera.position.y += (-pointer.y * parallax * .6 - camera.position.y) * .05;
    }
    camera.lookAt(rig.position.x * .2, rig.position.y * .4, 0);
    for (const t of [...tweens]) t.step(now);
    for (const f of frames) f(dt, time);
    renderer.render(scene, camera);
    watchFps(now);
    loop();
  }
  loop();

  /* Adaptive quality: no switch for the user — if the device can't hold 40 fps, the stage gets lighter
     (pixel ratio, background glyphs and dust), step by step. */
  let fpsFrames = 0, fpsStart = 0, quality = 2;
  const qualityListeners = new Set();
  function watchFps(now) {
    if (!fpsStart) { fpsStart = now; return; }
    fpsFrames++;
    if (now - fpsStart < 2500) return;
    const fps = fpsFrames * 1000 / (now - fpsStart);
    fpsFrames = 0; fpsStart = now;
    if (fps >= 40 || quality === 0) return;
    quality--;
    renderer.setPixelRatio(quality === 1 ? 1 : .75);
    resize();
    sprites.forEach((s, i) => { s.visible = quality === 1 ? i % 2 === 0 : i % 4 === 0; });
    dustPts.visible = quality > 0;
    qualityListeners.forEach(f => f(quality));
  }

  // Leaving the page frees the GPU memory
  window.addEventListener("pagehide", () => dispose(), { once: true });

  /** Animates numeric props of obj; returns a promise. opts: dur (s), delay (s), ease, onUpdate(p). */
  function tween(obj, to, { dur = .4, delay = 0, ease: e = ease.outCubic, onUpdate } = {}) {
    if (calm) dur = Math.min(dur, .18);
    return new Promise(resolve => {
      const start = performance.now() + delay * 1000;
      let from = null;
      const t = {
        step(now) {
          if (now < start) return;
          from ??= Object.fromEntries(Object.keys(to).map(k => [k, obj[k]]));
          const p = Math.min(1, (now - start) / (dur * 1000)), k = e(p);
          for (const key in to) obj[key] = from[key] + (to[key] - from[key]) * k;
          onUpdate?.(p);
          if (p >= 1) { tweens.delete(t); resolve(); }
        },
      };
      tweens.add(t); loop();
    });
  }
  /** Promise that resolves after s seconds of stage time. */
  const wait = s => new Promise(r => setTimeout(r, s * 1000));

  /** Quick horizontal wobble (wrong answer). */
  function shake(obj, amp = .18, dur = .45) {
    const x0 = obj.position.x;
    return tween({ p: 0 }, { p: 1 }, { dur, ease: ease.linear, onUpdate: p => { obj.position.x = x0 + Math.sin(p * Math.PI * 8) * amp * (1 - p); } })
      .then(() => { obj.position.x = x0; });
  }

  /** 3D confetti from a point (world coordinates). */
  const confettiGeo = new THREE.PlaneGeometry(.12, .2);
  function burst(origin = new THREE.Vector3(), { count = 140, colors: cs = ["#8B5CF6", "#EC4899", "#22C55E", "#FBBF24", "#22D3EE", "#ffffff"], power = 7 } = {}) {
    if (calm) count = Math.round(count / 3);
    const mat = new THREE.MeshBasicMaterial({ side: THREE.DoubleSide, transparent: true });
    const mesh = new THREE.InstancedMesh(confettiGeo, mat, count);
    const parts = [], m = new THREE.Matrix4(), q = new THREE.Quaternion(), e = new THREE.Euler(), sc = new THREE.Vector3(1, 1, 1), col = new THREE.Color();
    for (let i = 0; i < count; i++) {
      const a = Math.random() * Math.PI * 2, up = .6 + Math.random() * .9;
      parts.push({
        p: origin.clone(), v: new THREE.Vector3(Math.cos(a) * power * (.3 + Math.random() * .7), up * power, (Math.random() - .2) * power * .6),
        r: new THREE.Vector3(Math.random() * 6, Math.random() * 6, Math.random() * 6), s: new THREE.Vector3((Math.random() - .5) * 12, (Math.random() - .5) * 12, (Math.random() - .5) * 12),
      });
      mesh.setColorAt(i, col.set(cs[i % cs.length]));
    }
    scene.add(mesh);
    let life = 0;
    const f = dt => {
      life += dt;
      parts.forEach((p, i) => {
        p.v.y -= 9.8 * dt * .9; p.v.multiplyScalar(.985);
        p.p.addScaledVector(p.v, dt); p.r.addScaledVector(p.s, dt);
        m.compose(p.p, q.setFromEuler(e.set(p.r.x, p.r.y, p.r.z)), sc); mesh.setMatrixAt(i, m);
      });
      mesh.instanceMatrix.needsUpdate = true;
      mat.opacity = Math.max(0, 1 - Math.max(0, life - 1.6) / .8);
      if (life > 2.4) { frames.delete(f); scene.remove(mesh); mesh.dispose(); mat.dispose(); }
    };
    frames.add(f); loop();
  }

  /** Flash the rim lights in a color (success / error feedback). */
  function flash(color = 0x22C55E, ms = 600) {
    const a = rimA.color.getHex(), b = rimB.color.getHex();
    rimA.color.set(color); rimB.color.set(color);
    tween(rimA, { intensity: 90 }, { dur: .15 }).then(() => tween(rimA, { intensity: 40 }, { dur: ms / 1000 }))
      .then(() => { rimA.color.setHex(a); rimB.color.setHex(b); });
  }

  /** Stops the loop and frees every geometry, material and texture of the scene. */
  function dispose() {
    if (!alive) return;
    alive = false; cancelAnimationFrame(raf); ro.disconnect(); io.disconnect();
    window.removeEventListener("pointermove", onMove);
    scene.traverse(o => {
      o.geometry?.dispose?.();
      [].concat(o.material || []).forEach(m => { for (const k in m) if (m[k]?.isTexture) m[k].dispose(); m.dispose?.(); });
    });
    renderer.dispose(); renderer.domElement.remove();
  }

  return {
    THREE, scene, camera, rig, renderer, bg, onFrame: f => (frames.add(f), loop(), () => frames.delete(f)),
    tween, wait, shake, burst, flash, fit, resize, dispose, calm,
    /** 2 = full, 1 = lighter, 0 = lightest; games may drop their own extras when it falls. */
    get quality() { return quality; }, onQuality: f => qualityListeners.add(f),
  };
}

window.Edu3D = { THREE, supported, stage, ease, textTexture, roundedBox };
window.dispatchEvent(new Event("edu3d-ready"));
