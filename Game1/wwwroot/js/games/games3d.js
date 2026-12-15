/* ==========================================================================
   EDU AI — 3D scenes of the game zone (all games except Codle, which draws its own board).
   Every scene is built on the shared stage of edu3d.js and reacts to the events games.js
   announces ("edu:game": good, bad, progress, score, combo, lives, timer, start, finish, and
   game-specific ones such as robot:move or sort:state). Questions, code and answers stay in
   the HTML layer: the 3D scene is the picture, not the content.
     bughunt  floating code panels; a found bug bursts and the fixed panel assembles
     output   a 3D monitor; variables become boxes that light up after the answer
     puzzle   a tower of blocks; a wrong build drops a block
     sqldet   EDU-City: tables are buildings, JOIN builds bridges, the solved case lights the city
     sort     crystal columns that really swap (click a crystal in selection sort)
     robot    an isometric grid where the robot kitten walks the program
     regex    word targets: the ones the pattern matches are cut in two
     blitz    a spinning question card inside a timer ring
     garden   a garden bed that grows a new plant for every solved level
   ========================================================================== */
const E = window.Edu3D;
const G = window.EduGames;
const game = document.querySelector("[data-game]")?.dataset.game;

if (E && G && game && game !== "kodl") {
  G.ready3D().then(ok => { if (ok) init(); });
}

function init() {
  const { THREE } = E;
  const SCENES = { bughunt, output, puzzle, sqldet, sort, robot, regex, blitz, garden };
  const build = SCENES[game]; if (!build) return;

  // Where the scene goes: robot and sort replace their 2D board, the rest get a 3D banner on top of the stage
  const stageEl = document.querySelector("[data-game-stage]");
  const replace = { robot: "[data-rb-board]", sort: "[data-srt-stage]" }[game];
  const host = document.createElement("div");
  host.className = "g3d " + (replace ? "g3d-board" : "g3d-banner") + " g3d-" + game;
  host.setAttribute("aria-hidden", "true");
  if (replace) {
    const board = document.querySelector(replace);
    board.parentNode.insertBefore(host, board);
    board.classList.add("g3d-hidden");   // stays in the DOM for keyboard / screen readers
  } else stageEl.insertBefore(host, stageEl.firstChild);
  document.documentElement.classList.add("has-g3d");

  let scene = null;
  const ensure = () => { if (!scene && host.clientWidth) scene = build(E.stage(host, {}), THREE); return scene; };
  const handlers = [];
  const on = (type, fn) => handlers.push([type, fn]);
  document.addEventListener("edu:game", e => {
    if (!ensure()) return;
    for (const [type, fn] of handlers) if (type === e.detail.type) fn(e.detail);
  });
  // The stage becomes visible on "start"; build then (the container has no size while hidden)
  new ResizeObserver(() => ensure()).observe(host);

  // Each builder registers its handlers through `on` and returns an object (truthy)
  function bughunt(st) {
    st.fit(9, 4.4, 1.05);
    const panels = [];
    const codeTex = (ok) => {
      const c = document.createElement("canvas"); c.width = 512; c.height = 340;
      const g = c.getContext("2d");
      g.fillStyle = ok ? "#052e1a" : "#140f2e"; g.fillRect(0, 0, 512, 340);
      g.fillStyle = "rgba(255,255,255,.08)"; g.fillRect(0, 0, 512, 36);
      ["#F87171", "#FBBF24", "#34D399"].forEach((col, i) => { g.fillStyle = col; g.beginPath(); g.arc(22 + i * 22, 18, 7, 0, 7); g.fill(); });
      const pal = ok ? ["#86EFAC", "#4ADE80", "#BBF7D0"] : ["#C4B5FD", "#F472B6", "#22D3EE", "#FBBF24", "#A78BFA"];
      for (let y = 58; y < 330; y += 26) {
        let x = 20 + (Math.random() < .4 ? 30 : 0) + (Math.random() < .2 ? 30 : 0);
        while (x < 470 && Math.random() < .85) { const w = 30 + Math.random() * 90; g.fillStyle = pal[(Math.random() * pal.length) | 0]; g.globalAlpha = .9; g.fillRect(x, y, w, 12); x += w + 12; }
      }
      g.globalAlpha = 1;
      if (ok) { g.fillStyle = "#22C55E"; g.font = "800 120px sans-serif"; g.textAlign = "center"; g.fillText("✓", 420, 300); }
      const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
    };
    const frameGeo = E.roundedBox(2.5, 1.68, .1, .12, .03), faceGeo = new THREE.PlaneGeometry(2.4, 1.58);
    const make = (x, y, z, ry, s) => {
      const g = new THREE.Group();
      g.add(new THREE.Mesh(frameGeo, new THREE.MeshPhysicalMaterial({ color: 0x2A1B5E, roughness: .3, clearcoat: 1, emissive: 0x4C1D95, emissiveIntensity: .25 })));
      const face = new THREE.Mesh(faceGeo, new THREE.MeshBasicMaterial({ map: codeTex(false) })); face.position.z = .06; g.add(face);
      g.position.set(x, y, z); g.rotation.y = ry; g.scale.setScalar(s); g.userData = { face, home: g.position.clone(), phase: Math.random() * 6 };
      st.scene.add(g); return g;
    };
    [[-3.3, .6, -1.2, .45, .75], [3.3, .6, -1.2, -.45, .75], [-3.6, -1, -2, .5, .6], [3.6, -1, -2, -.5, .6]].forEach(p => panels.push(make(...p)));
    let main = make(0, 0, .4, 0, 1.05);
    st.onFrame((dt, t) => [main, ...panels].forEach(p => { p.position.y = p.userData.home.y + Math.sin(t * 1.2 + p.userData.phase) * .08; }));
    const swapCode = () => { main.userData.face.material.map.dispose(); main.userData.face.material.map = codeTex(false); main.userData.face.material.needsUpdate = true;
      main.scale.setScalar(.01); st.tween(main.scale, { x: 1.05, y: 1.05, z: 1.05 }, { dur: .5, ease: E.ease.outBack }); };
    on("start", swapCode); on("progress", swapCode);
    on("good", () => {
      const pos = main.position.clone();
      st.burst(pos, { count: 120, colors: ["#C4B5FD", "#F472B6", "#22D3EE", "#FBBF24"], power: 5 });
      st.tween(main.scale, { x: .01, y: .01, z: .01 }, { dur: .2 }).then(() => {
        main.userData.face.material.map.dispose(); main.userData.face.material.map = codeTex(true); main.userData.face.material.needsUpdate = true;
        return st.tween(main.scale, { x: 1.05, y: 1.05, z: 1.05 }, { dur: .55, ease: E.ease.outBack });
      });
      st.flash(0x22C55E, 700);
    });
    on("bad", () => { st.shake(main, .25); st.flash(0xEF4444, 600); panels.forEach(p => st.shake(p, .1)); });
    return {};
  }

  function output(st) {
    st.fit(8, 4.4, 1.05);
    const mon = new THREE.Group(); st.scene.add(mon);
    mon.add(new THREE.Mesh(E.roundedBox(4.4, 2.7, .3, .2, .06), new THREE.MeshPhysicalMaterial({ color: 0x1E1B4B, roughness: .35, clearcoat: 1 })));
    const stand = new THREE.Mesh(new THREE.CylinderGeometry(.12, .16, .9, 16), new THREE.MeshStandardMaterial({ color: 0x4C1D95, metalness: .4, roughness: .4 }));
    stand.position.set(0, -1.75, -.1); mon.add(stand);
    const base = new THREE.Mesh(new THREE.CylinderGeometry(.9, 1, .12, 32), new THREE.MeshStandardMaterial({ color: 0x4C1D95, metalness: .4, roughness: .4 }));
    base.position.set(0, -2.2, -.1); mon.add(base);
    const c = document.createElement("canvas"); c.width = 640; c.height = 384;
    const tex = new THREE.CanvasTexture(c); tex.colorSpace = THREE.SRGBColorSpace;
    const screen = new THREE.Mesh(new THREE.PlaneGeometry(4.1, 2.42), new THREE.MeshBasicMaterial({ map: tex })); screen.position.z = .16; mon.add(screen);
    let lines = ["$ run main", "▌"], mode = "idle";
    const draw = () => {
      const g = c.getContext("2d");
      const bg = { idle: "#0B0820", ok: "#04210F", bad: "#2A0710" }[mode];
      g.fillStyle = bg; g.fillRect(0, 0, 640, 384);
      g.fillStyle = "rgba(255,255,255,.04)"; for (let y = 0; y < 384; y += 4) g.fillRect(0, y, 640, 1);   // scan lines
      g.font = "700 40px ui-monospace, Consolas, monospace";
      g.fillStyle = { idle: "#C4B5FD", ok: "#4ADE80", bad: "#F87171" }[mode];
      lines.forEach((l, i) => g.fillText(l, 36, 80 + i * 56));
      tex.needsUpdate = true;
    };
    // Variables as boxes above the monitor
    const boxes = ["a", "b", "x"].map((n, i) => {
      const g = new THREE.Group();
      const m = new THREE.Mesh(E.roundedBox(.8, .8, .8, .14, .05), new THREE.MeshPhysicalMaterial({ color: 0x8B5CF6, roughness: .3, clearcoat: 1, emissive: 0x7C3AED, emissiveIntensity: .15 }));
      const label = new THREE.Mesh(new THREE.PlaneGeometry(.7, .7), new THREE.MeshBasicMaterial({ map: E.textTexture(n, { fg: "#fff" }), transparent: true })); label.position.z = .41;
      g.add(m, label); g.position.set((i - 1) * 1.2 + 3.6, .9 - i * .9, .3); g.userData = { m, y: g.position.y };
      st.scene.add(g); return g;
    });
    st.onFrame((dt, t) => { boxes.forEach((b, i) => { b.rotation.y = Math.sin(t + i) * .3; b.position.y = b.userData.y + Math.sin(t * 1.4 + i) * .06; }); mon.rotation.y = Math.sin(t * .4) * .06; });
    const set = (m, l) => { mode = m; lines = l; draw(); };
    const color = (hex) => boxes.forEach((b, i) => { b.userData.m.material.color.setHex(hex); st.tween(b.position, { z: 1 }, { dur: .2, delay: i * .08 }).then(() => st.tween(b.position, { z: .3 }, { dur: .4, ease: E.ease.outBack })); });
    on("progress", d => { set("idle", [`$ run main  #${d.value}/${d.max}`, "> tracing…", "▌"]); color(0x8B5CF6); });
    on("good", () => { set("ok", ["$ run main", "> output matches ✓", "  exit 0"]); color(0x22C55E); st.burst(new THREE.Vector3(0, 1.4, .5), { count: 80, power: 4 }); });
    on("bad", () => {
      set("bad", ["$ run main", "> output differs ✗", "  exit 1"]); color(0xEF4444); st.flash(0xEF4444, 500);
      st.tween({ p: 0 }, { p: 1 }, { dur: .4, onUpdate: p => { screen.position.x = Math.sin(p * 40) * .04 * (1 - p); } });
    });
    draw();
    return {};
  }

  function puzzle(st) {
    st.fit(7, 5.2, 1.05);
    const base = new THREE.Mesh(new THREE.CylinderGeometry(1.8, 2, .3, 6), new THREE.MeshPhysicalMaterial({ color: 0x4C1D95, roughness: .4, clearcoat: .6 }));
    base.position.y = -2.2; st.scene.add(base);
    const blockGeo = E.roundedBox(2, .5, 1.1, .12, .04);
    const colors = [0x8B5CF6, 0xEC4899, 0x22D3EE, 0xF59E0B, 0x22C55E, 0xA78BFA];
    const tower = [];
    const topY = () => -2.05 + .25 + tower.length * .55;
    const add = () => {
      const m = new THREE.Mesh(blockGeo, new THREE.MeshPhysicalMaterial({ color: colors[tower.length % colors.length], roughness: .3, clearcoat: 1 }));
      const y = topY(); m.position.set((Math.random() - .5) * .2, 5, 0); m.rotation.y = (Math.random() - .5) * .3;
      st.scene.add(m); tower.push(m);
      st.tween(m.position, { y }, { dur: .55, ease: E.ease.outBack });
      st.tween(st.rig.position, { y: Math.max(0, y - 1) * .5 }, { dur: .8 });
    };
    const drop = () => {
      const m = new THREE.Mesh(blockGeo, new THREE.MeshPhysicalMaterial({ color: 0xEF4444, roughness: .4 }));
      m.position.set(0, 4.5, 0); st.scene.add(m);
      st.tween(m.position, { y: topY() + .3 }, { dur: .4, ease: E.ease.outCubic })
        .then(() => st.tween({ p: 0 }, { p: 1 }, { dur: .9, ease: E.ease.linear, onUpdate: p => { m.position.x = p * 4; m.position.y = topY() + .3 - p * p * 7; m.rotation.z = -p * 3; } }))
        .then(() => { st.scene.remove(m); m.material.dispose(); });
    };
    on("start", () => { tower.splice(0).forEach(m => { st.scene.remove(m); m.material.dispose(); }); st.rig.position.y = 0; add(); });
    on("good", () => { add(); st.burst(new THREE.Vector3(0, topY(), .8), { count: 70, power: 4 }); });
    on("bad", () => { drop(); st.flash(0xEF4444, 400); });
    st.onFrame((dt, t) => { base.rotation.y += dt * .2; });
    return {};
  }

  function sqldet(st) {
    st.fit(12, 6, 1.0);
    const city = new THREE.Group(); city.rotation.x = .55; city.position.y = -.6; st.scene.add(city);
    const ground = new THREE.Mesh(new THREE.PlaneGeometry(16, 10), new THREE.MeshStandardMaterial({ color: 0x1E1B4B, roughness: .9 }));
    ground.rotation.x = -Math.PI / 2; city.add(ground);
    const grid = new THREE.GridHelper(16, 16, 0x7C3AED, 0x3B2A7A); grid.position.y = .01; city.add(grid);
    const winTex = (() => {
      const c = document.createElement("canvas"); c.width = 64; c.height = 128; const g = c.getContext("2d");
      g.fillStyle = "#2A1B5E"; g.fillRect(0, 0, 64, 128);
      for (let y = 6; y < 124; y += 14) for (let x = 6; x < 60; x += 14) { g.fillStyle = Math.random() < .55 ? "#FDE68A" : "#3B2A7A"; g.fillRect(x, y, 8, 8); }
      const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
    })();
    const TABLES = ["people", "cars", "crime_reports", "interviews", "museum_visits"];
    const spots = [[-4.5, -1.5], [-1.5, 1.8], [1.5, -1.8], [4.5, 1.2], [0, 0]];
    const buildings = {};
    TABLES.forEach((name, i) => {
      const h = 1.6 + i * .35;
      const mat = new THREE.MeshStandardMaterial({ color: 0xffffff, map: winTex, emissive: 0x7C3AED, emissiveIntensity: .15, roughness: .6 });
      const b = new THREE.Mesh(new THREE.BoxGeometry(1.3, h, 1.3), mat);
      b.position.set(spots[i][0], h / 2, spots[i][1]); city.add(b);
      const label = new THREE.Sprite(new THREE.SpriteMaterial({ map: E.textTexture(name, { fg: "#E9D5FF", scale: .13, weight: 700, size: 512 }), transparent: true, depthTest: false }));
      label.scale.set(3.2, 3.2, 1); label.position.set(spots[i][0], h + .55, spots[i][1]); city.add(label);
      buildings[name] = { b, mat, h };
    });
    // Filler blocks
    for (let k = 0; k < 26; k++) {
      const x = (Math.random() - .5) * 15, z = (Math.random() - .5) * 9;
      if (spots.some(([sx, sz]) => Math.hypot(sx - x, sz - z) < 1.6)) continue;
      const h = .3 + Math.random() * 1.2;
      const m = new THREE.Mesh(new THREE.BoxGeometry(.7, h, .7), new THREE.MeshStandardMaterial({ color: 0x3B2A7A, map: winTex, emissive: 0x2A1B5E, emissiveIntensity: .2 }));
      m.position.set(x, h / 2, z); city.add(m);
    }
    const bridges = new THREE.Group(); city.add(bridges);
    st.onFrame((dt, t) => { city.rotation.y = Math.sin(t * .15) * .25; });
    on("sql:query", ({ sql }) => {
      const q = (sql || "").toLowerCase();
      const used = TABLES.filter(n => new RegExp(`\\b${n}\\b`).test(q));
      TABLES.forEach(n => { const B = buildings[n], on_ = used.includes(n);
        B.mat.emissive.setHex(on_ ? 0xEC4899 : 0x7C3AED); st.tween(B.mat, { emissiveIntensity: on_ ? .7 : .15 }, { dur: .3 });
        st.tween(B.b.scale, { y: on_ ? 1.15 : 1 }, { dur: .4, ease: E.ease.outBack }); B.b.position.y = B.h * B.b.scale.y / 2; });
      bridges.children.splice(0).forEach(o => { o.geometry.dispose(); o.material.dispose(); });
      if (/\bjoin\b/.test(q) && used.length > 1)
        for (let i = 1; i < used.length; i++) {
          const a = buildings[used[i - 1]].b.position, b = buildings[used[i]].b.position;
          const curve = new THREE.QuadraticBezierCurve3(new THREE.Vector3(a.x, 1.4, a.z), new THREE.Vector3((a.x + b.x) / 2, 3.2, (a.z + b.z) / 2), new THREE.Vector3(b.x, 1.4, b.z));
          const tube = new THREE.Mesh(new THREE.TubeGeometry(curve, 32, .07, 8), new THREE.MeshBasicMaterial({ color: 0x22D3EE }));
          tube.scale.setScalar(.01); bridges.add(tube); st.tween(tube.scale, { x: 1, y: 1, z: 1 }, { dur: .5, ease: E.ease.outBack });
        }
    });
    on("good", () => {
      TABLES.forEach(n => { buildings[n].mat.emissive.setHex(0xFBBF24); st.tween(buildings[n].mat, { emissiveIntensity: .9 }, { dur: .5 }); });
      [0, 300, 650, 1000].forEach((d, i) => setTimeout(() => st.burst(new THREE.Vector3((i - 1.5) * 2.5, 2.5, 0), { count: 90, power: 5 }), d));
      st.flash(0xFBBF24, 1200);
    });
    on("bad", () => { let k = 0; const id = setInterval(() => { st.flash(k++ % 2 ? 0x3B82F6 : 0xEF4444, 200); if (k > 5) clearInterval(id); }, 220); });
    return {};
  }

  function sort(st) {
    st.fit(8, 4.6, 1.05);
    const shelf = new THREE.Mesh(E.roundedBox(9, .25, 1.6, .1, .04), new THREE.MeshPhysicalMaterial({ color: 0x2A1B5E, roughness: .5, clearcoat: .5 }));
    shelf.position.y = -1.9; st.scene.add(shelf);
    const crystals = new Map();   // value → { g, mat, label }
    let state = null;
    const ray = new THREE.Raycaster(), ptr = new THREE.Vector2();
    const crystal = (v, max) => {
      const g = new THREE.Group();
      const h = .6 + v / max * 3;
      const mat = new THREE.MeshPhysicalMaterial({ color: new THREE.Color().setHSL(.72 - v / max * .25, .75, .6), roughness: .12, metalness: .1, clearcoat: 1, emissive: 0x7C3AED, emissiveIntensity: .12, transparent: true, opacity: .95 });
      const body = new THREE.Mesh(new THREE.CylinderGeometry(.34, .34, h, 6), mat); body.position.y = h / 2;
      const tip = new THREE.Mesh(new THREE.ConeGeometry(.34, .4, 6), mat); tip.position.y = h + .2;
      const label = new THREE.Sprite(new THREE.SpriteMaterial({ map: E.textTexture(String(v), { fg: "#fff", scale: .5 }), transparent: true, depthTest: false }));
      label.scale.set(.7, .7, 1); label.position.y = -.4;
      g.add(body, tip, label); g.position.y = -1.78; g.userData = { v, body };
      st.scene.add(g); return { g, mat };
    };
    on("sort:state", s => {
      const max = Math.max(...s.values), n = s.values.length;
      if (!state || state.values.length !== n || s.values.some(v => !crystals.has(v))) {
        crystals.forEach(c => { st.scene.remove(c.g); c.mat.dispose(); }); crystals.clear();
        s.values.forEach(v => crystals.set(v, crystal(v, max)));
        st.fit(Math.max(6, n * 1.05 + 1), 4.6, 1.05);
      }
      s.values.forEach((v, i) => {
        const c = crystals.get(v), x = (i - (n - 1) / 2) * 1.0;
        c.g.userData.index = i;
        if (Math.abs(c.g.position.x - x) > .01) st.tween({ p: 0 }, { p: 1 }, { dur: .45, ease: E.ease.inOutCubic, onUpdate: (p, x0 = c.g.userData.x0 ??= c.g.position.x) => { c.g.position.x = x0 + (x - x0) * p; c.g.position.z = Math.sin(p * Math.PI) * (x > x0 ? .8 : -.8); if (p >= 1) c.g.userData.x0 = undefined; } });
        const done = s.done[i], focus = s.focus[i];
        c.mat.emissive.setHex(done ? 0x22C55E : focus ? 0xEC4899 : 0x7C3AED);
        c.mat.emissiveIntensity = done ? .45 : focus ? .55 : .12;
        if (s.flash[i] === "swapped") st.tween(c.g.position, { y: -1.2 }, { dur: .15 }).then(() => st.tween(c.g.position, { y: -1.78 }, { dur: .4, ease: E.ease.outBack }));
        if (s.flash[i] === "hint") st.shake(c.g, .12);
      });
      if (s.done.every(Boolean)) st.burst(new THREE.Vector3(0, 1, .5), { count: 140 });
      state = s;
    });
    st.onFrame((dt, t) => crystals.forEach(c => { if (c.mat.emissive.getHex() === 0xEC4899) c.g.rotation.y += dt * 2; else c.g.rotation.y += (0 - c.g.rotation.y) * .1; }));
    // Selection sort: click a crystal = click its 2D gem
    st.renderer.domElement.addEventListener("pointerdown", e => {
      const r = st.renderer.domElement.getBoundingClientRect();
      ptr.set(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1);
      ray.setFromCamera(ptr, st.camera);
      const hit = ray.intersectObjects([...crystals.values()].map(c => c.g), true)[0];
      let o = hit?.object; while (o && o.userData.index === undefined) o = o.parent;
      if (o) document.querySelector(`[data-gem="${o.userData.index}"]`)?.click();
    });
    host.style.cursor = "pointer";
    on("bad", () => st.flash(0xEF4444, 400));
    return {};
  }

  function robot(st) {
    const world = new THREE.Group(); st.scene.add(world);
    world.rotation.set(.85, -.55, 0, "XYZ");
    let tiles = new THREE.Group(), stars = {}, bot = null, cols = 1, rows = 1;
    world.add(tiles);
    const tileGeo = E.roundedBox(.94, .3, .94, .1, .03);
    const tileMat = [new THREE.MeshPhysicalMaterial({ color: 0x8B5CF6, roughness: .35, clearcoat: 1 }), new THREE.MeshPhysicalMaterial({ color: 0xA78BFA, roughness: .35, clearcoat: 1 })];
    const starShape = (() => { const s = new THREE.Shape(); for (let i = 0; i < 10; i++) { const r = i % 2 ? .13 : .3, a = i / 10 * Math.PI * 2 + Math.PI / 2; i ? s.lineTo(Math.cos(a) * r, Math.sin(a) * r) : s.moveTo(Math.cos(a) * r, Math.sin(a) * r); } return s; })();
    const starGeo = new THREE.ExtrudeGeometry(starShape, { depth: .08, bevelEnabled: true, bevelSize: .02, bevelThickness: .02, bevelSegments: 2 }); starGeo.center();
    const starMat = new THREE.MeshStandardMaterial({ color: 0xFBBF24, emissive: 0xF59E0B, emissiveIntensity: .6, metalness: .5, roughness: .25 });
    const cat = () => {
      const g = new THREE.Group();
      const purple = new THREE.MeshPhysicalMaterial({ color: 0x7C3AED, roughness: .3, clearcoat: 1 });
      const body = new THREE.Mesh(E.roundedBox(.62, .5, .62, .16, .05), purple); body.position.y = .3; g.add(body);
      [-.17, .17].forEach(z => { const ear = new THREE.Mesh(new THREE.ConeGeometry(.1, .22, 4), purple); ear.position.set(-.05, .64, z); g.add(ear); });
      [-.12, .12].forEach(z => {
        const eye = new THREE.Mesh(new THREE.SphereGeometry(.085, 16, 12), new THREE.MeshBasicMaterial({ color: 0xffffff })); eye.position.set(.31, .36, z); g.add(eye);
        const pupil = new THREE.Mesh(new THREE.SphereGeometry(.045, 12, 10), new THREE.MeshBasicMaterial({ color: 0x1B1530 })); pupil.position.set(.38, .36, z); g.add(pupil);
      });
      const nose = new THREE.Mesh(new THREE.SphereGeometry(.04, 10, 8), new THREE.MeshBasicMaterial({ color: 0xF472B6 })); nose.position.set(.32, .24, 0); g.add(nose);
      const ant = new THREE.Mesh(new THREE.SphereGeometry(.06, 12, 10), new THREE.MeshStandardMaterial({ color: 0xF59E0B, emissive: 0xF59E0B, emissiveIntensity: .7 })); ant.position.set(0, .74, 0); g.add(ant);
      return g;
    };
    const at = (x, y) => new THREE.Vector3(x - (cols - 1) / 2, 0, y - (rows - 1) / 2);
    on("robot:level", ({ map, robot: r }) => {
      world.remove(tiles); tiles.traverse(o => o.geometry && o !== tiles && o.geometry !== tileGeo && o.geometry !== starGeo && o.geometry.dispose());
      tiles = new THREE.Group(); world.add(tiles); stars = {};
      rows = map.length; cols = Math.max(...map.map(r => r.length));
      map.forEach((row, y) => [...row].forEach((ch, x) => {
        if (ch === "#") return;
        const t = new THREE.Mesh(tileGeo, tileMat[(x + y) % 2]); t.position.copy(at(x, y)); t.position.y = -.15; tiles.add(t);
        if (ch === "*") { const s = new THREE.Mesh(starGeo, starMat); s.position.copy(at(x, y)); s.position.y = .55; tiles.add(s); stars[`${x},${y}`] = s; }
        // tiles rise in one after another
        t.position.y = -3; st.tween(t.position, { y: -.15 }, { dur: .5, delay: (x + y) * .04, ease: E.ease.outBack });
      }));
      if (!bot) { bot = cat(); world.add(bot); }
      bot.position.copy(at(r.x, r.y)); bot.rotation.set(0, -r.d * Math.PI / 2, 0); bot.userData.d = r.d;
      st.fit(Math.max(4, cols * 1.25 + 1), Math.max(3.4, rows * 1.05 + 1.6), 1.0);
    });
    on("robot:move", ({ x, y, d, animate }) => {
      if (!bot) return;
      const to = at(x, y);
      if (!animate) { bot.position.copy(to); bot.rotation.set(0, -d * Math.PI / 2, 0); bot.userData.d = d; return; }
      let dr = d - (bot.userData.d ?? 0); if (dr > 2) dr -= 4; if (dr < -2) dr += 4;
      bot.userData.d = d;
      st.tween(bot.rotation, { y: bot.rotation.y - dr * Math.PI / 2 }, { dur: .22 });
      const from = bot.position.clone();
      if (from.distanceTo(to) > .01) st.tween({ p: 0 }, { p: 1 }, { dur: .3, ease: E.ease.inOutCubic, onUpdate: p => { bot.position.lerpVectors(from, to, p); bot.position.y = E.ease.arc(p) * .25; } });
    });
    on("robot:star", ({ x, y }) => {
      const s = stars[`${x},${y}`]; if (!s) return;
      st.burst(s.getWorldPosition(new THREE.Vector3()), { count: 50, colors: ["#FBBF24", "#FDE68A", "#ffffff"], power: 3 });
      st.tween(s.scale, { x: 1.8, y: 1.8, z: 1.8 }, { dur: .2 }).then(() => st.tween(s.scale, { x: .01, y: .01, z: .01 }, { dur: .25 }));
    });
    on("robot:fall", () => { if (!bot) return; st.tween(bot.position, { y: -6 }, { dur: .8, ease: t => t * t }); st.tween(bot.rotation, { x: 2.5 }, { dur: .8 }); st.flash(0xEF4444, 500); });
    on("finish", ({ win }) => { if (win && bot) { st.burst(bot.getWorldPosition(new THREE.Vector3()).add(new THREE.Vector3(0, .6, 0)), { count: 140 }); st.tween({ p: 0 }, { p: 1 }, { dur: .8, onUpdate: p => { bot.rotation.y += .25; } }); } });
    on("start", () => { if (bot) bot.rotation.x = 0; });
    st.onFrame((dt, t) => { Object.values(stars).forEach(s => { s.rotation.y += dt * 2; s.position.y = .55 + Math.sin(t * 2 + s.position.x) * .08; }); });
    return {};
  }

  function regex(st) {
    st.fit(10, 4.4, 1.05);
    const cards = new THREE.Group(); st.scene.add(cards);
    let key = "";
    const halfTex = (w, side, border) => {
      const c = document.createElement("canvas"); c.width = 256; c.height = 128; const g = c.getContext("2d");
      g.fillStyle = "#1E1240"; g.strokeStyle = border; g.lineWidth = 10;
      g.beginPath(); g.roundRect(5, 5, 502 - (side ? 251 : 0), 118, 22); g.fill(); g.stroke();
      // draw the whole word centered on a 512-wide card, keep only this half
      const full = document.createElement("canvas"); full.width = 512; full.height = 128; const f = full.getContext("2d");
      f.fillStyle = "#1E1240"; f.beginPath(); f.roundRect(5, 5, 502, 118, 22); f.fill(); f.strokeStyle = border; f.lineWidth = 10; f.stroke();
      f.fillStyle = "#F5F3FF"; f.font = `700 ${w.length > 10 ? 34 : 46}px ui-monospace, Consolas, monospace`; f.textAlign = "center"; f.textBaseline = "middle"; f.fillText(w, 256, 66);
      g.clearRect(0, 0, 256, 128); g.drawImage(full, side ? 256 : 0, 0, 256, 128, 0, 0, 256, 128);
      const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
    };
    const geo = new THREE.PlaneGeometry(1, 1);
    const make = (w, x, y, should) => {
      const g = new THREE.Group();
      const halves = [0, 1].map(side => {
        const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ map: halfTex(w, side, should ? "#22C55E" : "#EF4444"), transparent: true, side: THREE.DoubleSide }));
        m.scale.set(1.1, .55, 1); m.position.x = side ? .55 : -.55; g.add(m); return m;
      });
      g.position.set(x, y, 0); g.userData = { w, halves, should, cut: false, y, phase: Math.random() * 6 };
      cards.add(g); return g;
    };
    const cutTo = (g, cut) => {
      if (g.userData.cut === cut) return; g.userData.cut = cut;
      const [a, b] = g.userData.halves;
      st.tween(a.position, { x: cut ? -.72 : -.55, y: cut ? .12 : 0 }, { dur: .3, ease: E.ease.outBack });
      st.tween(b.position, { x: cut ? .72 : .55, y: cut ? -.12 : 0 }, { dur: .3, ease: E.ease.outBack });
      st.tween(a.rotation, { z: cut ? .18 : 0 }, { dur: .3 }); st.tween(b.rotation, { z: cut ? -.18 : 0 }, { dur: .3 });
      if (cut) st.burst(g.position.clone().add(new THREE.Vector3(0, 0, .3)), { count: 24, power: 2.4, colors: ["#ffffff", "#C4B5FD", "#22D3EE"] });
    };
    on("regex:test", ({ left, right }) => {
      const k = left.map(x => x.w).join("|") + "#" + right.map(x => x.w).join("|");
      if (k !== key) {
        key = k;
        cards.children.splice(0).forEach(g => g.children.forEach(m => m.material.map.dispose()));
        left.forEach((x, i) => make(x.w, -2.6 + (i % 2) * .4, 1.3 - i * .95, true));
        right.forEach((x, i) => make(x.w, 2.6 - (i % 2) * .4, 1.3 - i * .95, false));
        st.fit(10, Math.max(4.4, Math.max(left.length, right.length) * .95 + 1.4), 1.05);
      }
      // matched by the pattern = cut: wanted on the left, a mistake on the right
      cards.children.forEach(g => {
        const item = (g.userData.should ? left : right).find(x => x.w === g.userData.w);
        const matched = item?.ok == null ? false : g.userData.should ? item.ok : !item.ok;
        cutTo(g, matched);
      });
    });
    on("finish", ({ win }) => { if (win) st.burst(new THREE.Vector3(-2.6, 0, .5), { count: 120 }); });
    st.onFrame((dt, t) => cards.children.forEach(g => { g.position.y = g.userData.y + Math.sin(t * 1.3 + g.userData.phase) * .06; g.rotation.y = Math.sin(t * .8 + g.userData.phase) * .15; }));
    return {};
  }

  function blitz(st) {
    st.fit(6, 4.2, 1.05);
    const card = new THREE.Group(); st.scene.add(card);
    const faceMat = new THREE.MeshBasicMaterial({ map: E.textTexture("?", { fg: "#fff", bg: "#7C3AED", radius: 40, scale: .5 }) });
    card.add(new THREE.Mesh(E.roundedBox(2.6, 2.6, .16, .3, .05), new THREE.MeshPhysicalMaterial({ color: 0x7C3AED, roughness: .25, clearcoat: 1, emissive: 0x5B21B6, emissiveIntensity: .3 })));
    const face = new THREE.Mesh(new THREE.PlaneGeometry(2.4, 2.4), faceMat); face.position.z = .09; card.add(face);
    const back = face.clone(); back.rotation.y = Math.PI; back.position.z = -.09; card.add(back);
    const ringBg = new THREE.Mesh(new THREE.TorusGeometry(2, .07, 8, 96), new THREE.MeshBasicMaterial({ color: 0x3B2A7A })); st.scene.add(ringBg);
    let ring = null, combo = 0;
    const setRing = (f) => {
      if (ring) { st.scene.remove(ring); ring.geometry.dispose(); }
      ring = new THREE.Mesh(new THREE.TorusGeometry(2, .11, 8, 96, Math.max(.001, f) * Math.PI * 2),
        new THREE.MeshBasicMaterial({ color: f < .25 ? 0xEF4444 : combo >= 4 ? 0xFBBF24 : 0x22D3EE }));
      ring.rotation.z = Math.PI / 2; ring.scale.x = -1; st.scene.add(ring);
    };
    setRing(1);
    let n = 0;
    on("blitz:question", d => {
      n = d.n; faceMat.map.dispose(); faceMat.map = E.textTexture(String(n), { fg: "#fff", bg: "#7C3AED", radius: 40, scale: .5 }); faceMat.needsUpdate = true;
      st.tween(card.rotation, { y: card.rotation.y + Math.PI * 2 }, { dur: .5, ease: E.ease.outCubic });
    });
    on("timer", d => setRing(d.value / d.max));
    on("combo", d => { combo = d.value; });
    on("good", () => { st.tween(card.scale, { x: 1.12, y: 1.12, z: 1.12 }, { dur: .1 }).then(() => st.tween(card.scale, { x: 1, y: 1, z: 1 }, { dur: .3, ease: E.ease.outBack })); st.burst(new THREE.Vector3(0, 0, .6), { count: 30, power: 3 }); });
    on("bad", () => { st.shake(card, .3); st.flash(0xEF4444, 300); });
    st.onFrame((dt, t) => { card.rotation.x = Math.sin(t * .9) * .12; });
    return {};
  }

  function garden(st) {
    st.fit(10, 4.2, 1.05);
    const bed = new THREE.Mesh(E.roundedBox(10, .7, 2.4, .25, .06), new THREE.MeshStandardMaterial({ color: 0x5B3A29, roughness: .9 }));
    bed.position.y = -1.7; st.scene.add(bed);
    const soil = new THREE.Mesh(new THREE.BoxGeometry(9.4, .1, 1.9), new THREE.MeshStandardMaterial({ color: 0x3B2416, roughness: 1 }));
    soil.position.y = -1.32; st.scene.add(soil);
    const plants = [];
    const flowerColors = [0xEC4899, 0xA78BFA, 0xFBBF24, 0x22D3EE, 0xF472B6];
    const plant = (i, stars, animate) => {
      const g = new THREE.Group();
      const h = .9 + stars * .35;
      const stem = new THREE.Mesh(new THREE.CylinderGeometry(.05, .07, h, 8), new THREE.MeshStandardMaterial({ color: 0x16A34A })); stem.position.y = h / 2; g.add(stem);
      [-1, 1].forEach(s => { const leaf = new THREE.Mesh(new THREE.SphereGeometry(.2, 12, 8), new THREE.MeshStandardMaterial({ color: 0x22C55E })); leaf.scale.set(1.4, .45, .7); leaf.position.set(s * .2, h * .45, 0); leaf.rotation.z = s * .5; g.add(leaf); });
      const flower = new THREE.Group(); flower.position.y = h;
      for (let k = 0; k < 6; k++) { const p = new THREE.Mesh(new THREE.SphereGeometry(.14, 12, 8), new THREE.MeshStandardMaterial({ color: flowerColors[i % flowerColors.length], emissive: flowerColors[i % flowerColors.length], emissiveIntensity: .2 })); const a = k / 6 * Math.PI * 2; p.position.set(Math.cos(a) * .17, Math.sin(a) * .17, 0); p.scale.set(1, .7, .4); flower.add(p); }
      const core = new THREE.Mesh(new THREE.SphereGeometry(.1, 12, 8), new THREE.MeshStandardMaterial({ color: 0xFDE68A, emissive: 0xF59E0B, emissiveIntensity: .4 })); flower.add(core);
      g.add(flower);
      g.position.set(-4.2 + (i % 10) * .93, -1.3, (i % 2 ? .35 : -.35));
      g.userData = { phase: Math.random() * 6 };
      st.scene.add(g); plants.push(g);
      if (animate) { g.scale.setScalar(.01); st.tween(g.scale, { x: 1, y: 1, z: 1 }, { dur: 1, ease: E.ease.outElastic }); st.burst(g.position.clone().add(new THREE.Vector3(0, h, .3)), { count: 50, power: 3, colors: ["#F472B6", "#FDE68A", "#86EFAC"] }); }
    };
    const solved = () => Object.entries(G.getStars("garden") || {});
    const sync = (animateLast) => {
      const s = solved();
      while (plants.length < s.length) plant(plants.length, s[plants.length][1], animateLast && plants.length === s.length - 1);
    };
    sync(false);
    on("finish", ({ win }) => { if (win) sync(true); });
    st.onFrame((dt, t) => plants.forEach(p => { p.rotation.z = Math.sin(t * 1.2 + p.userData.phase) * .05; }));
    return {};
  }
}
