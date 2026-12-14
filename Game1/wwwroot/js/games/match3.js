/* Code gems — match-3 with 40 levels in 5 chapters (the level table comes from the server: window.M3_LEVELS). The server deals the seed of the board; the browser plays and sends back only the
   moves, the server replays them (Services/Match3.cs) and sets the score and the stars itself.
   The engine below MUST stay rule-for-rule identical to Match3.cs: same RNG, same generation, same match order,
   same gravity and refill. Cell ids exist only for the animation. */
(function () {
  "use strict";
  const G = window.EduGames, T = window.M3_T, $ = (s) => document.querySelector(s);
  const W = 8, H = 8;
  /** /Games/Play/match3?cup=1 — a Daily Cup round (WorldService), always in normal mode. */
  const CUP = new URLSearchParams(location.search).get("cup") === "1";

  /* ---------- levels: Match3.ClientLevels(), so both engines read the same table ---------- */
  const LEVELS = window.M3_LEVELS;
  const CH = 8;   // levels per chapter (Match3.ChapterSize)
  const movesFor = (l, mode) => l.moves + (mode === "easy" ? 3 : mode === "hard" ? -3 : 0);
  const GLYPH = ["{ }", "</>", ";", "#", "$", "( )"];

  /* ---------- engine ---------- */
  let uid = 0;
  const cell = (c, s = 0) => ({ c, s, id: ++uid });

  function Engine(L, seed, mode) {
    let s = (seed >>> 0) || 1;
    const next = () => { s = (Math.imul(s, 1664525) + 1013904223) >>> 0; return s >>> 8; };
    const rnd = (n) => next() % n;
    const g = Array.from({ length: H }, () => Array(W).fill(null));
    const ice = Array.from({ length: H }, () => Array(W).fill(0));   // ice layers left
    const e = { L, g, ice, score: 0, movesLeft: movesFor(L, mode), specials: 0, iceLeft: L.ice.reduce((a, x) => a + x[2], 0), cascades: 0, collected: [0, 0, 0, 0, 0, 0], won: false, over: false };
    const K = L.k, iceTotal = L.ice.reduce((a, x) => a + x[2], 0);
    const col = (r, c) => g[r][c] ? g[r][c].c : -2;
    function safeColor(r, c) {
      let x;
      do x = rnd(K);
      while ((c >= 2 && col(r, c - 1) === x && col(r, c - 2) === x) || (r >= 2 && col(r - 1, c) === x && col(r - 2, c) === x));
      return x;
    }
    function matchAt(r, c) {
      const x = col(r, c); if (x < 0) return false;
      let h = 1, v = 1;
      for (let k = c - 1; k >= 0 && col(r, k) === x; k--) h++;
      for (let k = c + 1; k < W && col(r, k) === x; k++) h++;
      for (let k = r - 1; k >= 0 && col(k, c) === x; k--) v++;
      for (let k = r + 1; k < H && col(k, c) === x; k++) v++;
      return h >= 3 || v >= 3;
    }
    const swap = (r1, c1, r2, c2) => { const t = g[r1][c1]; g[r1][c1] = g[r2][c2]; g[r2][c2] = t; };
    function hasMove() {
      for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) {
        if (g[r][c].s === 3) return true;
        for (const [dr, dc] of [[0, 1], [1, 0]]) {
          const r2 = r + dr, c2 = c + dc; if (r2 >= H || c2 >= W) continue;
          swap(r, c, r2, c2); const ok = matchAt(r, c) || matchAt(r2, c2); swap(r, c, r2, c2);
          if (ok) return true;
        }
      }
      return false;
    }
    function reshuffle() {
      for (let t = 0; t < 50; t++) {
        for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) if (g[r][c].s === 0) { g[r][c].c = -2; g[r][c].c = safeColor(r, c); }
        if (hasMove()) return true;
      }
      return true;
    }
    function findMatches(sw) {
      const mask = Array.from({ length: H }, () => Array(W).fill(false)), creates = []; let any = false;
      for (const hz of [true, false]) {
        const N = hz ? W : H;
        for (let i = 0; i < (hz ? H : W); i++) {
          let j = 0;
          const R = k => hz ? i : k, C = k => hz ? k : i;
          while (j < N) {
            const x = col(R(j), C(j)); let len = 1;
            while (j + len < N && x >= 0 && col(R(j + len), C(j + len)) === x) len++;
            if (x >= 0 && len >= 3) {
              any = true;
              for (let k = j; k < j + len; k++) mask[R(k)][C(k)] = true;
              if (len >= 4) {
                let pos = j;
                if (sw) for (const [pr, pc] of sw) if (hz ? pr === i && pc >= j && pc < j + len : pc === i && pr >= j && pr < j + len) { pos = hz ? pc : pr; break; }
                const st = len >= 5 ? 3 : hz ? 1 : 2;
                if (!creates.some(q => q.r === R(pos) && q.c === C(pos))) creates.push({ r: R(pos), c: C(pos), s: st, color: st === 3 ? -1 : x });
              }
            }
            j += len;
          }
        }
      }
      return { mask, creates, any };
    }
    /** Clears, cascades and refills; returns animation frames [{ cleared: [{id,r,c}], fired: [...], board }]. */
    function resolve(first, sw) {
      const frames = []; let cascade = 0;
      while (true) {
        cascade++;
        let mask, creates;
        if (cascade === 1 && first) { mask = first; creates = []; }
        else { const f = findMatches(cascade === 1 ? sw : null); if (!f.any) break; mask = f.mask; creates = f.creates; }
        const queue = [], fired = [];
        for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) if (mask[r][c] && (g[r][c].s === 1 || g[r][c].s === 2)) queue.push([r, c]);
        for (let q = 0; q < queue.length; q++) {
          const [qr, qc] = queue[q], row = g[qr][qc].s === 1;
          fired.push({ r: qr, c: qc, row });
          for (let k = 0; k < (row ? W : H); k++) {
            const r = row ? qr : k, c = row ? k : qc;
            if (mask[r][c]) continue;
            mask[r][c] = true;
            if (g[r][c].s === 1 || g[r][c].s === 2) queue.push([r, c]);
          }
        }
        for (const x of creates) mask[x.r][x.c] = false;
        const cleared = [];
        for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) {
          if (!mask[r][c]) continue;
          const cl = g[r][c];
          if (cl.c >= 0) e.collected[cl.c]++;
          e.score += 10 * cascade;
          if (ice[r][c] > 0) { ice[r][c]--; e.iceLeft--; }
          cleared.push({ id: cl.id, r, c, color: cl.c });
          g[r][c] = null;
        }
        const made = [];
        for (const x of creates) { const nc = cell(x.color, x.s); g[x.r][x.c] = nc; e.specials++; made.push(nc.id); }
        const fallFrom = {};   // new gems start above the board, as many rows up as the hole is deep
        for (let c = 0; c < W; c++) {
          let write = H - 1;
          for (let r = H - 1; r >= 0; r--) if (g[r][c]) { const gm = g[r][c]; g[r][c] = null; g[write][c] = gm; write--; }
          for (let r = write; r >= 0; r--) { const nc = cell(rnd(K)); g[r][c] = nc; fallFrom[nc.id] = r - write - 1; }
        }
        frames.push({ cleared, fired, made, fallFrom, cascade, board: snapshot() });
      }
      e.cascades = Math.max(e.cascades, cascade - 1);
      let shuffled = false;
      if (!hasMove()) { reshuffle(); shuffled = true; }
      checkEnd();
      if (shuffled) frames.push({ cleared: [], fired: [], made: [], fallFrom: {}, cascade: 0, shuffled: true, board: snapshot() });
      return frames;
    }
    const snapshot = () => g.map(row => row.map(x => x && { id: x.id, c: x.c, s: x.s }));
    e.progress = () => L.goal === "collect" ? Math.min(L.target, e.collected[L.color]) : L.goal === "score" ? Math.min(L.target, e.score) : L.goal === "ice" ? iceTotal - e.iceLeft : Math.min(L.target, e.specials);
    e.target = () => L.goal === "ice" ? iceTotal : L.target;
    function checkEnd() {
      if (e.progress() >= e.target()) { e.won = true; e.over = true; e.bonus = e.movesLeft * 50; e.score += e.bonus; }
      else if (e.movesLeft <= 0) e.over = true;
    }
    e.stars = () => !e.won ? 0 : e.score >= L.s3 ? 3 : e.score >= L.s2 ? 2 : 1;
    /** One move: null when illegal (nothing changes), else the animation frames. */
    e.move = (r1, c1, r2, c2) => {
      if (e.over || Math.abs(r1 - r2) + Math.abs(c1 - c2) !== 1) return null;
      if ([r1, r2].some(r => r < 0 || r >= H) || [c1, c2].some(c => c < 0 || c >= W)) return null;
      const a = g[r1][c1], b = g[r2][c2];
      if (a.s === 3 || b.s === 3) {
        const mask = Array.from({ length: H }, () => Array(W).fill(false));
        if (a.s === 3 && b.s === 3) mask.forEach(row => row.fill(true));
        else {
          const color = a.s === 3 ? b.c : a.c;
          for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) if (g[r][c].c === color) mask[r][c] = true;
          mask[r1][c1] = mask[r2][c2] = true;
        }
        e.movesLeft--;
        return resolve(mask, null);
      }
      swap(r1, c1, r2, c2);
      if (!matchAt(r1, c1) && !matchAt(r2, c2)) { swap(r1, c1, r2, c2); return null; }
      e.movesLeft--;
      return resolve(null, [[r1, c1], [r2, c2]]);
    };
    /** A legal move for the hint (or null). */
    e.hint = () => {
      for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) for (const [dr, dc] of [[0, 1], [1, 0]]) {
        const r2 = r + dr, c2 = c + dc; if (r2 >= H || c2 >= W) continue;
        if (g[r][c].s === 3 || g[r2][c2].s === 3) return [r, c, r2, c2];
        swap(r, c, r2, c2); const ok = matchAt(r, c) || matchAt(r2, c2); swap(r, c, r2, c2);
        if (ok) return [r, c, r2, c2];
      }
      return null;
    };
    for (const [r, c, n] of L.ice) ice[r][c] = n;
    for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) g[r][c] = cell(safeColor(r, c));
    if (!hasMove()) reshuffle();
    e.snapshot = snapshot;
    return e;
  }

  /* ---------- screen ---------- */
  let eng = null, level = null, moves = [], busy = false, sel = null, info = null, best = {}, unlocked = 1, idle = null;
  const board = () => $("[data-m3-board]");
  const sleep = (ms) => new Promise(r => setTimeout(r, ms));
  const goalText = (l) => l.goal === "collect" ? T.gCollect.replace("{n}", l.target)
    : l.goal === "score" ? T.gScore.replace("{n}", l.target) : l.goal === "ice" ? T.gIce : T.gSpecials.replace("{n}", l.target);

  function gemHtml(x, r, c) {
    const cls = x.s === 3 ? "rainbow" : `c${x.c}` + (x.s === 1 ? " st-row" : x.s === 2 ? " st-col" : "");
    return `<div class="m3-gem ${cls}" data-id="${x.id}" style="--r:${r};--c:${c}"><span>${x.s === 3 ? "★" : G.esc(GLYPH[x.c])}</span></div>`;
  }
  function draw(snap, fallFrom = {}) {
    const b = board(), seen = new Set();
    for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) {
      const x = snap[r][c]; if (!x) continue;
      seen.add(String(x.id));
      let el = b.querySelector(`[data-id="${x.id}"]`);
      if (!el) {
        b.insertAdjacentHTML("beforeend", gemHtml(x, r, c));
        el = b.querySelector(`[data-id="${x.id}"]`);
        if (fallFrom[x.id] != null) { el.style.setProperty("--r", fallFrom[x.id]); el.classList.add("drop"); void el.offsetWidth; el.style.setProperty("--r", r); }
      } else {
        el.style.setProperty("--r", r); el.style.setProperty("--c", c);
        el.className = "m3-gem " + (x.s === 3 ? "rainbow" : `c${x.c}` + (x.s === 1 ? " st-row" : x.s === 2 ? " st-col" : ""));
        el.firstElementChild.textContent = x.s === 3 ? "★" : GLYPH[x.c];
      }
    }
    b.querySelectorAll(".m3-gem").forEach(el => { if (!seen.has(el.dataset.id) && !el.classList.contains("pop")) el.remove(); });
    b.querySelectorAll(".m3-ice").forEach(el => { const n = eng.ice[+el.dataset.r][+el.dataset.c]; el.classList.toggle("gone", !n); el.classList.toggle("l2", n > 1); });
  }

  function updateHud() {
    G.hud.score(eng.score);
    G.hud.progress(eng.progress(), eng.target());
    const m = $("[data-m3-moves]"); m.textContent = eng.movesLeft; m.parentElement.classList.toggle("low", eng.movesLeft <= 5);
    $("[data-m3-goalbar]").style.width = (eng.progress() / eng.target() * 100) + "%";
    $("[data-m3-goalnum]").textContent = `${eng.progress()} / ${eng.target()}`;
    const st = eng.score >= level.s3 ? 3 : eng.score >= level.s2 ? 2 : 1;
    $("[data-m3-stars]").innerHTML = [1, 2, 3].map(i => `<span class="${i <= st ? "on" : ""}">★</span>`).join("");
  }

  /* level map: 5 chapters, a winding path of nodes, "you are here", a level card before playing */
  const STEP = 92;   // px between two nodes on the path
  const xAt = (i) => 50 + 30 * Math.sin(i * 0.95);   // % across the path
  const goalIcon = (l) => l.goal === "collect" ? `<span class="m3-mini c${l.color}">${G.esc(GLYPH[l.color])}</span>`
    : l.goal === "score" ? "🎯" : l.goal === "ice" ? "🧊" : "✨";

  function showMap() {
    clearTimeout(idle);
    closeCard();
    $("[data-m3-play]").hidden = true;
    delete $(".m3-stage").dataset.ch;
    const map = $("[data-m3-map]"); map.hidden = false;
    const total = LEVELS.reduce((a, l) => a + (best[l.id] || 0), 0);
    $("[data-m3-total]").textContent = `${total} / ${LEVELS.length * 3}`;
    const chapters = [];
    for (let ch = 0; ch * CH < LEVELS.length; ch++) {
      const lv = LEVELS.slice(ch * CH, ch * CH + CH), meta = T.chapters[ch] || { name: "", emoji: "⭐" };
      const got = lv.reduce((a, l) => a + (best[l.id] || 0), 0), locked = lv[0].id > unlocked;
      const pts = lv.map((_, i) => [xAt(ch * CH + i), i * STEP + 72]);
      const d = pts.map((p, i) => i === 0 ? `M${p[0]} ${p[1]}` : `C${pts[i - 1][0]} ${pts[i - 1][1] + STEP / 2} ${p[0]} ${p[1] - STEP / 2} ${p[0]} ${p[1]}`).join(" ");
      const doneTo = lv.filter(l => l.id < unlocked).length;
      chapters.push(`<section class="m3-ch ch${ch + 1} ${locked ? "locked" : ""}">
        <header class="m3-ch-head"><span class="m3-ch-em">${meta.emoji}</span>
          <div><small>${G.esc(T.chapter.replace("{n}", ch + 1))}</small><b>${G.esc(meta.name)}</b></div>
          <span class="m3-ch-stars">★ ${got}/${lv.length * 3}</span></header>
        <div class="m3-path" style="height:${lv.length * STEP + 30}px">
          <svg viewBox="0 0 100 ${lv.length * STEP + 30}" preserveAspectRatio="none" aria-hidden="true">
            <path d="${d}" class="m3-road"/><path d="${d}" class="m3-road-done" style="--len:${doneTo / lv.length}" pathLength="1"/></svg>
          ${lv.map((l, i) => {
            const open = l.id <= unlocked, st = best[l.id] || 0, cur = l.id === unlocked;
            return `<button type="button" class="m3-node ${open ? "" : "locked"} ${cur ? "next" : ""} ${st ? "done" : ""} g-${l.goal}" data-m3-pick="${l.id}" ${open ? "" : "disabled"}
                style="left:${pts[i][0]}%;top:${pts[i][1]}px" aria-label="${G.esc(T.level.replace("{n}", l.id))}">
              <span class="m3-node-n">${open ? l.id : "🔒"}</span>
              <span class="m3-node-stars">${[1, 2, 3].map(k => `<i class="${k <= st ? "on" : ""}">★</i>`).join("")}</span>
              ${cur ? `<span class="m3-here">🐱<em>${G.esc(T.here)}</em></span>` : ""}</button>`;
          }).join("")}
        </div>
        ${locked ? `<div class="m3-ch-lock">🔒 ${G.esc(T.chLocked.replace("{n}", lv[0].id - 1))}</div>` : ""}
      </section>`);
    }
    map.querySelector("[data-m3-levels]").innerHTML = chapters.join("");
    requestAnimationFrame(() => map.querySelector(".m3-node.next")?.scrollIntoView({ block: "center", behavior: "smooth" }));
  }

  function openCard(n) {
    const l = LEVELS[n - 1], st = best[l.id] || 0, card = $("[data-m3-card]");
    const thick = l.ice.some(x => x[2] > 1);
    card.querySelector("[data-m3-card-body]").innerHTML = `
      <div class="m3-card-ch">${(T.chapters[Math.floor((n - 1) / CH)] || {}).emoji || ""} ${G.esc(T.level.replace("{n}", n))}</div>
      <div class="m3-card-stars">${[1, 2, 3].map(k => `<i class="${k <= st ? "on" : ""}">★</i>`).join("")}</div>
      <div class="m3-card-goal">${goalIcon(l)} <b>${G.esc(goalText(l))}</b></div>
      <div class="m3-card-facts">
        <span>👣 ${G.esc(T.movesN.replace("{n}", movesFor(l, G.level())))}</span>
        <span>🎨 ${G.esc(T.colorsN.replace("{n}", l.k))}</span>
        <span>⭐⭐ ${l.s2} · ⭐⭐⭐ ${l.s3}</span>
        ${thick ? `<span class="warn">🧊🧊 ${G.esc(T.thick)}</span>` : ""}
      </div>`;
    card.querySelector("[data-m3-go]").dataset.m3Level = n;
    card.hidden = false;
  }
  function closeCard() { const c = $("[data-m3-card]"); if (c) c.hidden = true; }

  async function start() {
    // practice (tutorial) rounds have no server round: a local seed, nothing is sent
    info = G.practice ? null : await (G.round() || G.beginRound());
    // the round after a finish may be opened before the server stored the win: keep what this page already knows
    if (info) {
      for (const [k, v] of Object.entries(info.best || {})) best[k] = Math.max(best[k] || 0, v);
      unlocked = Math.max(unlocked, info.unlocked || 1);
    }
    else if (!G.practice) { best = {}; unlocked = 1; }
    if (G.practice) { play(1, null); return; }
    if (CUP) {   // Daily Cup / Puzzle Masters: the server deals today's level and seed, the same for everybody
      const cup = await G.beginRound("cup");
      if (cup) { play(cup.level, cup); return; }
    }
    showMap();
  }

  async function play(n, data) {
    level = LEVELS[n - 1];
    if (!G.practice) {
      if (!data || data.level !== n) data = await G.beginRound("m3L" + n);
      if (!data) { G.finish("match3", { win: false, over: true, title: T.offline, stats: [] }); return; }
      if (data.level !== n) level = LEVELS[data.level - 1];
    }
    info = data;
    $("[data-m3-map]").hidden = true; $("[data-m3-play]").hidden = false;
    $(".m3-stage").dataset.ch = Math.floor((level.id - 1) / CH) + 1;   // the board takes its chapter's colors
    eng = Engine(level, data ? data.seed : (Math.random() * 4e9) >>> 0, data && data.cup ? "normal" : G.level());
    moves = []; busy = false; sel = null;
    $("[data-m3-title]").textContent = (data && data.cup ? "🏆 Daily Cup · " : "") + T.level.replace("{n}", level.id);
    $("[data-m3-goal]").innerHTML = (level.goal === "collect" ? `<span class="m3-mini c${level.color}">${G.esc(GLYPH[level.color])}</span>` : "") + G.esc(goalText(level));
    const b = board(); b.innerHTML = "";
    for (const [r, c, n] of level.ice) b.insertAdjacentHTML("beforeend", `<div class="m3-ice ${n > 1 ? "l2" : ""}" data-r="${r}" data-c="${c}" style="--r:${r};--c:${c}"></div>`);
    draw(eng.snapshot());
    b.querySelectorAll(".m3-gem").forEach((el, i) => el.style.setProperty("--d", (i % 8) * 25 + Math.floor(i / 8) * 35 + "ms"));
    b.classList.remove("intro"); void b.offsetWidth; b.classList.add("intro");
    updateHud(); G.hud.combo(0);
    armIdle();
  }

  function armIdle() {
    clearTimeout(idle);
    board().querySelectorAll(".hint").forEach(x => x.classList.remove("hint"));
    idle = setTimeout(() => {
      const h = eng && !eng.over && eng.hint(); if (!h) return;
      const s = eng.snapshot();
      [s[h[0]][h[1]], s[h[2]][h[3]]].forEach(x => board().querySelector(`[data-id="${x.id}"]`)?.classList.add("hint"));
    }, 7000);
  }

  async function tryMove(r1, c1, r2, c2) {
    if (busy || !eng || eng.over) return;
    if (r2 < 0 || r2 >= H || c2 < 0 || c2 >= W) return;
    busy = true; select(null); armIdle();
    const before = eng.snapshot();
    const frames = eng.move(r1, c1, r2, c2);
    const elA = board().querySelector(`[data-id="${before[r1][c1].id}"]`), elB = board().querySelector(`[data-id="${before[r2][c2].id}"]`);
    if (!frames) {   // illegal: swap there and back
      elA.style.setProperty("--r", r2); elA.style.setProperty("--c", c2); elB.style.setProperty("--r", r1); elB.style.setProperty("--c", c1);
      G.sfx.bad?.();
      await sleep(180);
      elA.style.setProperty("--r", r1); elA.style.setProperty("--c", c1); elB.style.setProperty("--r", r2); elB.style.setProperty("--c", c2);
      await sleep(180); busy = false; return;
    }
    moves.push([r1, c1, r2, c2]);
    if (before[r1][c1].s !== 3 && before[r2][c2].s !== 3) {
      elA.style.setProperty("--r", r2); elA.style.setProperty("--c", c2); elB.style.setProperty("--r", r1); elB.style.setProperty("--c", c1);
      await sleep(170);
    }
    for (const f of frames) {
      if (f.shuffled) { board().classList.add("shuffle"); G.floatText(board(), T.shuffle); await sleep(300); draw(f.board); await sleep(350); board().classList.remove("shuffle"); continue; }
      for (const fr of f.fired) {
        board().insertAdjacentHTML("beforeend", `<div class="m3-beam ${fr.row ? "row" : "col"}" style="--r:${fr.r};--c:${fr.c}"></div>`);
      }
      for (const x of f.cleared) board().querySelector(`[data-id="${x.id}"]`)?.classList.add("pop");
      if (f.cleared.length) {
        const any = board().querySelector(`[data-id="${f.cleared[Math.floor(f.cleared.length / 2)].id}"]`);
        if (any) G.floatText(any, "+" + f.cleared.length * 10 * f.cascade);
      }
      f.cascade >= 2 ? G.sfx.combo() : G.sfx.ok();
      G.hud.combo(f.cascade);
      if (f.fired.length || f.cleared.length >= 8) G.shake?.(board());
      await sleep(230);
      board().querySelectorAll(".m3-gem.pop, .m3-beam").forEach(el => el.remove());
      draw(f.board, f.fallFrom);
      for (const id of f.made) board().querySelector(`[data-id="${id}"]`)?.classList.add("born");
      await sleep(260);
    }
    G.hud.combo(0);
    updateHud();
    busy = false;
    if (eng.over) setTimeout(end, 450);
  }

  function select(p) {
    board().querySelectorAll(".sel").forEach(x => x.classList.remove("sel"));
    sel = p;
    if (p) board().querySelector(`[data-id="${eng.snapshot()[p[0]][p[1]].id}"]`)?.classList.add("sel");
  }

  function end() {
    clearTimeout(idle);
    const won = eng.won, stars = eng.stars();
    if (won) { best[level.id] = Math.max(best[level.id] || 0, stars); if (level.id === unlocked && unlocked < LEVELS.length) unlocked++; }
    G.finish("match3", {
      win: won, over: !won, score: eng.score, stars, perfect: stars === 3, moves: G.practice ? null : moves,
      title: won ? T.levelDone.replace("{n}", level.id) : T.noMoves,
      text: won ? (eng.bonus ? T.bonus.replace("{n}", eng.bonus) : "") : `${goalText(level)}: ${eng.progress()} / ${eng.target()}`,
      stats: [{ label: T.score, value: eng.score }, { label: T.goal, value: `${eng.progress()}/${eng.target()}` }, { label: T.movesUsed, value: moves.length }, { label: T.combo, value: "×" + (eng.cascades + 1) }],
    });
  }

  /* input: tap–tap or swipe */
  let down = null;
  function cellAt(ev) {
    const b = board().getBoundingClientRect();
    const c = Math.floor((ev.clientX - b.left) / (b.width / W)), r = Math.floor((ev.clientY - b.top) / (b.height / H));
    return r >= 0 && r < H && c >= 0 && c < W ? [r, c] : null;
  }
  document.addEventListener("pointerdown", e => {
    if (!e.target.closest("[data-m3-board]") || busy || !eng || eng.over) return;
    const p = cellAt(e); if (!p) return;
    e.preventDefault();
    down = { p, x: e.clientX, y: e.clientY, moved: false };
  });
  document.addEventListener("pointermove", e => {
    if (!down || down.moved) return;
    const dx = e.clientX - down.x, dy = e.clientY - down.y, cellPx = board().getBoundingClientRect().width / W;
    if (Math.max(Math.abs(dx), Math.abs(dy)) < cellPx * .35) return;
    down.moved = true;
    const [r, c] = down.p;
    Math.abs(dx) > Math.abs(dy) ? tryMove(r, c, r, c + Math.sign(dx)) : tryMove(r, c, r + Math.sign(dy), c);
  });
  document.addEventListener("pointerup", e => {
    if (!down) return;
    const d = down; down = null;
    if (d.moved) return;
    const p = d.p;
    if (sel && Math.abs(sel[0] - p[0]) + Math.abs(sel[1] - p[1]) === 1) tryMove(sel[0], sel[1], p[0], p[1]);
    else if (sel && sel[0] === p[0] && sel[1] === p[1]) select(null);
    else { select(p); G.sfx.click(); }
    void e;
  });
  document.addEventListener("click", e => {
    const pick = e.target.closest("[data-m3-pick]"); if (pick && !pick.disabled) { G.sfx.click(); openCard(+pick.dataset.m3Pick); }
    if (e.target.closest("[data-m3-close]") || e.target.matches("[data-m3-card]")) closeCard();
    const b = e.target.closest("[data-m3-level]"); if (b && !b.disabled) { G.sfx.click(); closeCard(); play(+b.dataset.m3Level, info); }
    if (e.target.closest("[data-m3-tomap]")) { if (!busy) { clearTimeout(idle); showMap(); } }
    if (e.target.closest("[data-m3-hint]") && eng && !busy) { clearTimeout(idle); const h = eng.hint(); if (h) { const s = eng.snapshot(); [s[h[0]][h[1]], s[h[2]][h[3]]].forEach(x => board().querySelector(`[data-id="${x.id}"]`)?.classList.add("hint")); } }
  });

  // Tests can check the JS engine against the server's: window.M3Engine(level, seed, mode) → engine
  window.M3Engine = (n, seed, mode) => Engine(LEVELS[n - 1], seed, mode);
  G.intro(start);
})();
