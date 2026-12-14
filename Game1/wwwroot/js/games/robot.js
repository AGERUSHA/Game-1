/* Robo-Mysykai — Lightbot-style programming: moves, turns and a function that may call itself (a loop). */
(function () {
  "use strict";
  const G = window.EduGames, T = window.RB_T, $ = (s) => document.querySelector(s);

  // '.' floor, '*' star, 'S' start (facing east), '#' void
  const LEVELS = [
    { map: ["S.*"], main: 5, f1: 0, best: 2 },
    { map: ["S.#", "#.#", "#.*"], main: 8, f1: 0, best: 6 },
    { map: ["S*.*.*"], main: 6, f1: 0, best: 5 },
    { map: ["S.......*"], main: 3, f1: 4, best: 6 },
    { map: ["S*####", "#.*###", "##.*##", "###.*#", "####.*"], main: 3, f1: 5, best: 7 },
    { map: ["S..*", ".##.", ".##.", "*..*"], main: 3, f1: 4, best: 7 },
    { map: ["S.#*", "#.#.", "#..."], main: 8, f1: 3, best: 9 },
  ];
  const DX = [1, 0, -1, 0], DY = [0, 1, 0, -1];   // E, S, W, N
  const ICON = { F: "↑", L: "↺", R: "↻", P: "ƒ1" };
  const MAX_STEPS = 150;

  const TRIES = 4;
  let lvl, L, prog, active, running, robot, starsLeft, tries;

  function start() {
    const st = G.getStars("robot");
    lvl = LEVELS.findIndex((_, i) => !st[i]); if (lvl < 0) lvl = 0;
    load();
  }
  const unlocked = (i) => { const st = G.getStars("robot"); return i === 0 || !!st[i - 1] || !!st[i]; };

  function load() {
    if (lvl == null || !LEVELS[lvl]) lvl = 0;   // e.g. "again" after the tutorial, before a level was picked
    L = LEVELS[lvl]; prog = { main: [], f1: [] }; active = "main"; running = false; tries = TRIES;
    G.hud.lives(tries, TRIES);
    G.hints.setup({ max: 2, perStep: 0, provider: hint });
    renderLevels();
    $("[data-rb-title]").textContent = `${T.level} ${lvl + 1}. ${T.names[lvl]}`;
    $("[data-rb-best]").textContent = T.best.replace("{n}", L.best);
    document.querySelector('[data-prog="f1"]').hidden = L.f1 === 0;
    document.querySelector('[data-cmd="P"]').hidden = L.f1 === 0;
    G.hud.progress(lvl + 1, LEVELS.length);
    reset(); renderCode();
  }

  function renderLevels() {
    const st = G.getStars("robot");
    $("[data-rb-levels]").innerHTML = LEVELS.map((_, i) => `<button type="button" class="rx-lvl ${i === lvl ? "active" : ""} ${st[i] ? "solved" : ""}" data-rlvl="${i}" ${unlocked(i) ? "" : "disabled"}><b>${i + 1}</b><small>${st[i] ? "★".repeat(st[i]) : unlocked(i) ? "·" : "🔒"}</small></button>`).join("");
  }

  function reset() {
    robot = null; starsLeft = 0;
    const rows = L.map.length, cols = Math.max(...L.map.map(r => r.length));
    const board = $("[data-rb-board]");
    board.style.setProperty("--cols", cols); board.style.setProperty("--rows", rows);
    let html = "";
    L.map.forEach((row, y) => [...row.padEnd(cols, "#")].forEach((c, x) => {
      if (c === "S") robot = { x, y, d: 0 };
      if (c === "*") starsLeft++;
      html += `<div class="rb-tile ${c === "#" ? "void" : ""}" data-xy="${x},${y}">${c === "*" ? '<span class="rb-star">⭐</span>' : ""}</div>`;
    }));
    html += `<div class="rb-bot" data-bot><svg viewBox="0 0 40 40" aria-hidden="true"><path d="M9 13 L10 3 L17 9 Z M31 13 L30 3 L23 9 Z" fill="#7C3AED"/><path d="M11 10 L11.5 6 L14.5 8.5 Z M29 10 L28.5 6 L25.5 8.5 Z" fill="#F9A8D4"/><rect x="7" y="9" width="26" height="22" rx="8" fill="#7C3AED"/><circle cx="15" cy="19" r="5" fill="#fff"/><circle cx="25" cy="19" r="5" fill="#fff"/><circle cx="16.5" cy="19" r="2.2" fill="#1B1530"/><circle cx="26.5" cy="19" r="2.2" fill="#1B1530"/><path d="M18.5 25 h3 l-1.5 1.8z" fill="#F472B6"/><path d="M17.5 27.5 q1.25 1.5 2.5 0 q1.25 1.5 2.5 0" fill="none" stroke="#fff" stroke-width="1" stroke-linecap="round"/><path d="M33 20 l5 0" stroke="#F59E0B" stroke-width="3" stroke-linecap="round"/></svg></div>`;
    board.innerHTML = html;
    G.emit("robot:level", { map: L.map, robot: { ...robot } });
    place(false);
    status("");
  }

  function place(animate = true) {
    const b = $("[data-bot]"); if (!b) return;
    G.emit("robot:move", { ...robot, animate });
    b.style.transition = animate ? "" : "none";
    b.style.setProperty("--x", robot.x); b.style.setProperty("--y", robot.y); b.style.setProperty("--r", robot.d * 90 + "deg");
  }
  const status = (t, cls = "") => { const s = $("[data-rb-status]"); s.textContent = t; s.className = "rb-status " + cls; };

  function renderCode(hl) {
    ["main", "f1"].forEach(p => {
      const max = p === "main" ? L.main : L.f1;
      $(`[data-slots="${p}"]`).innerHTML = Array.from({ length: max }, (_, i) => {
        const c = prog[p][i];
        return `<button type="button" class="rb-slot ${c ? "filled" : ""} ${c === "P" ? "fn" : ""} ${hl && hl.p === p && hl.i === i ? "running" : ""}" data-slot="${p}:${i}" ${c ? "" : "tabindex='-1'"}>${c ? ICON[c] : ""}</button>`;
      }).join("");
      document.querySelector(`[data-prog="${p}"]`).classList.toggle("active", active === p);
    });
  }

  /**
   * Level 1 — the budget of the level (how many slots, how many stars, whether ƒ1 has to be used);
   * level 2 — where the nearest star lies from the robot's start. The program itself is never written
   * out: the player still has to turn, step and decide when to call ƒ1.
   */
  function hint(level) {
    if (running || !L) return null;
    const stars = L.map.join("").split("*").length - 1;
    if (level === 1) {
      const slots = L.main + L.f1;
      return L.f1 > 0
        ? T.nudgeFn.replace("{m}", L.main).replace("{f}", L.f1).replace("{s}", stars)
        : T.nudgeBudget.replace("{n}", slots).replace("{s}", stars).replace("{b}", L.best);
    }
    const cells = [];
    L.map.forEach((row, y) => [...row].forEach((c, x) => { if (c === "*") cells.push({ x, y }); }));
    if (!cells.length || !robot) return T.nudgeBudget.replace("{n}", L.main + L.f1).replace("{s}", stars).replace("{b}", L.best);
    const near = cells.reduce((a, b) => (Math.abs(b.x - robot.x) + Math.abs(b.y - robot.y) < Math.abs(a.x - robot.x) + Math.abs(a.y - robot.y) ? b : a));
    const dx = near.x - robot.x, dy = near.y - robot.y;
    const where = [dy > 0 ? T.down : dy < 0 ? T.up : "", dx > 0 ? T.right : dx < 0 ? T.left : ""].filter(Boolean).join(" " + T.and + " ");
    return T.nudgeStar.replace("{w}", where || T.here).replace("{n}", Math.abs(dx) + Math.abs(dy));
  }

  const wait = (ms) => new Promise(r => setTimeout(r, ms));
  async function run() {
    if (running) return;
    reset(); running = true; $("[data-rb-run]").disabled = true;
    const stack = [{ p: "main", i: 0 }];
    let steps = 0, result = "end";
    while (stack.length) {
      const fr = stack[stack.length - 1];
      if (fr.i >= prog[fr.p].length) { stack.pop(); continue; }
      const c = prog[fr.p][fr.i]; renderCode({ p: fr.p, i: fr.i }); fr.i++;
      if (++steps > MAX_STEPS) { result = "loop"; break; }
      if (c === "P") { if (stack.length > 60) { result = "loop"; break; } stack.push({ p: "f1", i: 0 }); await wait(120); continue; }
      if (c === "L") robot.d = (robot.d + 3) % 4;
      if (c === "R") robot.d = (robot.d + 1) % 4;
      if (c === "F") {
        const nx = robot.x + DX[robot.d], ny = robot.y + DY[robot.d];
        const ch = (L.map[ny] || "")[nx];
        robot.x = nx; robot.y = ny;
        if (!ch || ch === "#") { place(); $("[data-bot]").classList.add("fall"); G.emit("robot:fall"); result = "fell"; break; }
        const tile = document.querySelector(`[data-xy="${nx},${ny}"] .rb-star`);
        if (tile && !tile.classList.contains("got")) { tile.classList.add("got"); starsLeft--; G.sfx.ok(); G.emit("robot:star", { x: nx, y: ny }); }
      }
      place(); await wait(330);
      if (starsLeft === 0) { result = "win"; break; }
    }
    renderCode(); running = false; $("[data-rb-run]").disabled = false;
    if (result === "win") return win();
    // A failed run costs one of the level's attempts; with none left the level can't be finished
    tries--; G.hud.lives(Math.max(0, tries), TRIES);
    G.sfx.bad(); G.owl.bad(false);
    const why = result === "fell" ? T.fell : result === "loop" ? T.loop : T.missing.replace("{n}", starsLeft);
    status(tries > 0 ? `${why} ${T.triesLeft.replace("{n}", tries)}` : why, "bad");
    if (tries <= 0) {
      $("[data-rb-run]").disabled = true;
      const total = Object.values(G.getStars("robot")).reduce((a, b) => a + b, 0);
      G.gameOver("robot", {
        score: total * 10, base: 5 + lvl, stars: 0,
        title: T.overTries, text: T.overTriesText.replace("{n}", lvl + 1),
        stats: [{ label: T.commands, value: `${prog.main.length + prog.f1.length} / ${L.best}` }, { label: T.stars, value: "★ " + total },
                ...(G.hints.used ? [{ label: T.hints, value: G.hints.used }] : [])],
      });
    }
  }

  function win() {
    const used = prog.main.length + prog.f1.length, hinted = G.hints.used;
    const s = used <= L.best && !hinted ? 3 : used <= L.best + 2 ? 2 : 1;
    G.setStars("robot", lvl, s);
    renderLevels();   // the next level unlocks right away
    status(T.win.replace("{n}", used), "ok");
    const total = Object.values(G.getStars("robot")).reduce((a, b) => a + b, 0);
    G.finish("robot", {
      win: true, score: total * 10, base: 10 + s * 5 + lvl * 2, perfect: s === 3 && !hinted, stars: s,
      title: `${T.level} ${lvl + 1} ✓`, text: T.win.replace("{n}", used),
      stats: [{ label: T.commands, value: `${used} / ${L.best}` }, { label: T.stars, value: "★ " + total },
              ...(hinted ? [{ label: T.hints, value: hinted }] : [])],
    });
  }

  document.addEventListener("click", e => {
    if (running || !L) return;
    const c = e.target.closest("[data-cmd]");
    if (c) { const max = active === "main" ? L.main : L.f1; if (prog[active].length < max) { prog[active].push(c.dataset.cmd); G.sfx.click(); renderCode(); } else G.shake(document.querySelector(`[data-prog="${active}"]`)); return; }
    const s = e.target.closest("[data-slot]");
    if (s) { const [p, i] = s.dataset.slot.split(":"); active = p; if (prog[p][+i]) prog[p].splice(+i, 1); renderCode(); return; }
    const row = e.target.closest("[data-prog]"); if (row) { active = row.dataset.prog; renderCode(); }
    if (e.target.closest("[data-rb-run]")) run();
    if (e.target.closest("[data-rb-reset]")) reset();
    if (e.target.closest("[data-rb-clear]")) { prog = { main: [], f1: [] }; reset(); renderCode(); }
    const lv = e.target.closest("[data-rlvl]"); if (lv && !lv.disabled) { lvl = +lv.dataset.rlvl; load(); }
  });
  G.intro(start);
  G.onAgain(() => { $("[data-game-intro]").hidden = true; $("[data-game-stage]").hidden = false; const st = G.getStars("robot"); if (st[lvl] && lvl < LEVELS.length - 1) lvl++; load(); });
})();
