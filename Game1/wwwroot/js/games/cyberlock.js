/* Cyber Lock — boolean logic. Every lock shows a condition built from switches A…E with && || ! ^; the player turns
   switches on so the condition is true and presses "Open". Fewer switches on than needed is impossible, exactly the
   minimum earns a bonus. A wrong "Open" costs a life, shows the evaluation and a right answer, and moves on.
   Like every solo game, the server checks the reported base against the steps and the time (GameService.CheckBase). */
(function () {
  "use strict";
  const G = window.EduGames, T = window.CL_T, $ = (s) => document.querySelector(s);
  const LOCKS = 8, LIVES = 3, SECONDS = 150, NAMES = "ABCDE";
  const SETUP = {
    easy: { n: 3, ops: ["and", "or"], depth: 2 },
    normal: { n: 4, ops: ["and", "or", "xor"], depth: 2 },
    hard: { n: 5, ops: ["and", "or", "xor"], depth: 3 },
  };
  const SYM = { and: "&&", or: "||", xor: "^" };

  let locks = [], lock = null, bits = [], i = 0, solved = 0, lean = 0, lives = LIVES, score = 0, steps = [], review = [], over = true, busy = false, shownAt = 0, clock = null;

  /* ---------- expressions ---------- */
  function leaf(n) { const v = { t: "v", i: G.rnd(n) }; return Math.random() < .35 ? { t: "not", a: v } : v; }
  function tree(cfg, d) {
    if (d === 0 || (d < cfg.depth && Math.random() < .25)) return leaf(cfg.n);
    const node = { t: G.pick(cfg.ops), a: tree(cfg, d - 1), b: tree(cfg, d - 1) };
    return d < cfg.depth && Math.random() < .15 ? { t: "not", a: node } : node;
  }
  function ev(x, b) {
    switch (x.t) {
      case "v": return !!b[x.i];
      case "not": return !ev(x.a, b);
      case "and": return ev(x.a, b) && ev(x.b, b);
      case "or": return ev(x.a, b) || ev(x.b, b);
      default: return ev(x.a, b) !== ev(x.b, b);
    }
  }
  /** Text of the condition; with values = the same text with 0/1 in place of the letters. */
  function str(x, top, b) {
    if (x.t === "v") return b ? (b[x.i] ? "1" : "0") : NAMES[x.i];
    if (x.t === "not") return "!" + (x.a.t === "v" ? str(x.a, false, b) : "(" + str(x.a, true, b) + ")");
    const s = `${str(x.a, false, b)} ${SYM[x.t]} ${str(x.b, false, b)}`;
    return top ? s : "(" + s + ")";
  }
  function vars(x, set = new Set()) { if (x.t === "v") set.add(x.i); else { vars(x.a, set); if (x.b) vars(x.b, set); } return set; }
  /** "B || B", "A && !A": an operator whose two sides use the same switch only — silly, so such locks are thrown away. */
  function twin(x) {
    if (x.t === "v") return false;
    if (x.t === "not") return twin(x.a);
    const a = vars(x.a), b = vars(x.b);
    return (a.size === 1 && b.size === 1 && [...a][0] === [...b][0]) || twin(x.a) || twin(x.b);
  }
  const ones = (b) => b.reduce((s, v) => s + (v ? 1 : 0), 0);

  /** A lock worth solving: uses most switches, is false with everything off, and is true for at most half of the combinations. */
  function makeLock(cfg) {
    for (let tries = 0; tries < 400; tries++) {
      const e = tree(cfg, cfg.depth);
      if (vars(e).size < Math.min(cfg.n, 3) || twin(e)) continue;
      const all = 1 << cfg.n, good = [];
      for (let m = 0; m < all; m++) {
        const b = Array.from({ length: cfg.n }, (_, k) => (m >> k) & 1);
        if (ev(e, b)) good.push(b);
      }
      if (!good.length || good.length > all / 2 || ev(e, Array(cfg.n).fill(0))) continue;
      const min = Math.min(...good.map(ones));
      return { e, n: cfg.n, min, best: good.filter(b => ones(b) === min)[0] };
    }
    return { e: { t: "v", i: 0 }, n: cfg.n, min: 1, best: [1, ...Array(cfg.n - 1).fill(0)] };
  }

  /* ---------- round ---------- */
  function start() {
    const cfg = SETUP[G.level()] || SETUP.easy;
    locks = Array.from({ length: LOCKS }, () => makeLock(cfg));
    i = 0; solved = 0; lean = 0; lives = LIVES; score = 0; steps = []; review = []; over = false; busy = false;
    G.hud.score(0); G.hud.lives(lives, LIVES); G.hud.progress(0, LOCKS); G.hud.combo(0);
    G.hints.setup({ max: 3, provider: () => T.nudge });
    clock?.stop(); clock = G.timer(SECONDS, (l, t) => G.hud.timer(l, t), () => finish(T.overTime)).start();
    show();
  }

  function show() {
    lock = locks[i]; bits = Array(lock.n).fill(0); shownAt = Date.now();
    G.hints.step();
    $("[data-cl-lock]").classList.remove("open", "fail");
    $("[data-cl-explain]").hidden = true;
    $("[data-cl-expr]").textContent = `if (${str(lock.e, true)}) open();`;
    renderSwitches();
  }

  function renderSwitches() {
    $("[data-cl-switches]").innerHTML = bits.map((v, k) => `
      <button type="button" class="cl-sw ${v ? "on" : ""}" data-cl-sw="${k}" aria-pressed="${v ? "true" : "false"}">
        <span class="cl-sw-name">${NAMES[k]}</span><span class="cl-sw-knob" aria-hidden="true"></span><b>${v ? 1 : 0}</b><kbd>${k + 1}</kbd>
      </button>`).join("");
  }

  function toggle(k) {
    if (over || busy || !lock || k >= lock.n) return;
    bits[k] = bits[k] ? 0 : 1; G.sfx.click(); renderSwitches();
  }

  function open() {
    if (over || busy || !lock) return;
    busy = true;
    const ok = ev(lock.e, bits), n = ones(bits), isLean = ok && n === lock.min;
    const shape = str(lock.e, true), calc = `${str(lock.e, true, bits)} = ${ok}`;
    const solution = lock.best.map((v, k) => `${NAMES[k]}=${v}`).join(", ");
    const ex = $("[data-cl-explain]"), box = $("[data-cl-lock]");
    steps.push({ q: T.q.replace("{e}", shape), answer: bits.map((v, k) => `${NAMES[k]}=${v}`).join(", "), right: solution, ok, explain: ok ? calc : T.wrong.replace("{calc}", calc).replace("{sol}", solution), ms: Date.now() - shownAt });
    if (ok) {
      solved++; if (isLean) lean++;
      const pts = 10 + (isLean ? 10 : 0) + (Date.now() - shownAt < 12000 ? 5 : 0);
      score += pts; G.hud.score(score); G.hud.combo(isLean ? lean : 0);
      box.classList.add("open"); G.floatText(box, "+" + pts); G.sfx.ok(); G.owl.good(isLean ? T.optimal : false);
      ex.hidden = false; ex.textContent = isLean ? `${T.opened} ${calc}` : T.canLess.replace("{n}", lock.min);
    } else {
      lives--; G.hud.lives(lives, LIVES); G.hud.combo(0);
      box.classList.add("fail"); G.shake(box); G.sfx.bad(); G.owl.bad(false);
      ex.hidden = false; ex.textContent = T.wrong.replace("{calc}", calc).replace("{sol}", solution);
      if (review.length < 6) review.push(G.esc(`${shape} → ${solution}`));
    }
    i++; G.hud.progress(i, LOCKS);
    setTimeout(() => {
      busy = false;
      if (lives <= 0) return finish(T.overLives);
      if (i >= LOCKS) return finish();
      show();
    }, ok ? 1100 : 2600);
  }

  function finish(reason) {
    if (over) return; over = true; clock?.stop();
    const tried = steps.length, out = lives <= 0;
    const win = !out && tried >= LOCKS && solved >= 6;
    const stars = !win ? 0 : solved === LOCKS && lean >= 6 ? 3 : solved >= 7 ? 2 : 1;
    G.finish("cyberlock", {
      win, over: !win && (out || reason === T.overTime), score, stars,
      base: tried ? Math.round(90 * (solved + lean) / (2 * tried)) : 0,
      perfect: solved === LOCKS && lean === LOCKS,
      title: out ? T.overLives : reason || T.done, text: `${solved} / ${LOCKS}`,
      stats: [{ label: T.locks, value: `${solved}/${LOCKS}` }, { label: T.optimalN, value: lean }, { label: T.score, value: score }],
      review, steps,
    });
  }

  document.addEventListener("click", e => {
    const sw = e.target.closest("[data-cl-sw]"); if (sw) return toggle(+sw.dataset.clSw);
    if (e.target.closest("[data-cl-open]")) return open();
    if (e.target.closest("[data-cl-reset]") && lock && !busy) { bits = Array(lock.n).fill(0); renderSwitches(); }
  });
  document.addEventListener("keydown", e => {
    if ($("[data-game-stage]").hidden || over || e.ctrlKey || e.altKey || e.metaKey) return;
    const k = "12345".indexOf(e.key);
    if (k >= 0) { e.preventDefault(); toggle(k); }
    else if (e.key === "Enter") { e.preventDefault(); open(); }
  });
  G.intro(start);
})();
