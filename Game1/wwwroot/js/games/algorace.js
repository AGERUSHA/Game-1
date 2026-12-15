/* Algorithm Race — a race to 8 right answers against a rival ghost. Questions are generated every round: loop counts,
   nested loops, sums, halving, binary search, Big-O, stack and queue, recursion. A right answer moves the cat one step;
   a mistake freezes it for 3 s. The rival runs at the pace of the best fair win of the last 30 days (window.AR_RIVAL_MS,
   from the server's records). The server checks the reported base against the steps and the time. */
(function () {
  "use strict";
  const G = window.EduGames, T = window.AR_T, $ = (s) => document.querySelector(s);
  const GOAL = 8, MAX_Q = 16, FREEZE = 3000;
  const R = (a, b) => a + G.rnd(b - a + 1);
  const fill = (s, o) => Object.entries(o).reduce((t, [k, v]) => t.split(`{${k}}`).join(v), s);

  /* ---------- question generators: { q, code, a, wrong[], ex } ---------- */
  const GEN = [
    () => { const a = R(0, 3), s = G.pick([1, 2, 3]), b = a + s * R(3, 9) + G.pick([0, 1]); const r = Math.ceil((b - a) / s);
      return { q: T.loop, code: `for (let i = ${a}; i < ${b}; i += ${s}) {\n  doWork();\n}`, a: r, wrong: [r + 1, r - 1, b - a], ex: fill(T.exLoop, { a, b, s, r }) }; },
    () => { const n = R(2, 6), m = R(2, 7), r = n * m;
      return { q: T.nested, code: `for (let i = 0; i < ${n}; i++)\n  for (let j = 0; j < ${m}; j++)\n    count++;`, a: r, wrong: [n + m, r + n, r - m], ex: fill(T.exNested, { n, m, r }) }; },
    () => { const n = R(4, 12), r = n * (n + 1) / 2;
      return { q: T.sum, code: `let s = 0;\nfor (let i = 1; i <= ${n}; i++) s += i;`, a: r, wrong: [r - n, n * n, r + n + 1], ex: fill(T.exSum, { n, r }) }; },
    () => { const n = R(10, 300), r = Math.floor(Math.log2(n));
      return { q: T.halving, code: `let n = ${n}, c = 0;\nwhile (n > 1) {\n  n = Math.floor(n / 2);\n  c++;\n}`, a: r, wrong: [r + 1, r - 1, Math.round(n / 2)], ex: fill(T.exHalving, { n, r }) }; },
    () => { const n = G.pick([7, 15, 31, 63, 100, 127, 255, 500, 1000, 1023, 4095]), r = Math.ceil(Math.log2(n + 1));
      return { q: fill(T.binary, { n }), code: "", a: r, wrong: [r + 2, Math.round(n / 2), r - 1], ex: fill(T.exBinary, { n, r }) }; },
    () => { const k = G.rnd(4);
      const code = [
        "function f(arr) {\n  return arr[0] + arr[arr.length - 1];\n}",
        "function f(arr) {\n  let s = 0;\n  for (const x of arr) s += x;\n  return s;\n}",
        "function f(arr) {\n  for (let i = 0; i < arr.length; i++)\n    for (let j = 0; j < arr.length; j++)\n      if (arr[i] === arr[j] && i !== j) return true;\n  return false;\n}",
        "function f(n) {\n  let c = 0;\n  for (let i = 1; i < n; i *= 2) c++;\n  return c;\n}",
      ][k];
      const all = ["O(1)", "O(n)", "O(n²)", "O(log n)"];
      return { q: T.bigO, code, a: all[k], wrong: all.filter((_, x) => x !== k), ex: [T.exO1, T.exOn, T.exOn2, T.exOlog][k] }; },
    () => { const vals = G.sample([3, 5, 7, 8, 11, 13, 21, 42], 4); const ops = [], st = [];
      vals.forEach((v, x) => { ops.push(`push(${v})`); st.push(v); if (x === 1 || (x === 3 && Math.random() < .5)) { ops.push("pop()"); st.pop(); } });
      const r = st[st.length - 1];
      return { q: T.stack, code: ops.join("\n"), a: r, wrong: vals.filter(v => v !== r).slice(0, 3), ex: fill(T.exStack, { r }) }; },
    () => { const names = G.sample(["Aru", "Dana", "Erlan", "Timur", "Aigerim", "Nurlan"], 4); const ops = [], q = [];
      names.forEach((v, x) => { ops.push(`enqueue("${v}")`); q.push(v); if (x === 2) { ops.push("dequeue()"); q.shift(); } });
      const r = q[0];
      return { q: T.queue, code: ops.join("\n"), a: r, wrong: names.filter(v => v !== r).slice(0, 3), ex: fill(T.exQueue, { r }) }; },
    () => { const n = R(3, 6), r = [1, 1, 2, 6, 24, 120, 720][n];
      return { q: fill(T.fact, { n }), code: "function f(n) {\n  if (n <= 1) return 1;\n  return n * f(n - 1);\n}", a: r, wrong: [r / n, r * (n + 1), n * n], ex: fill(T.exFact, { n, r }) }; },
  ];

  function question() {
    const g = G.pick(GEN)();
    const opts = [String(g.a)];
    for (const w of g.wrong) { const s = String(w); if (!opts.includes(s) && s !== "NaN" && opts.length < 4) opts.push(s); }
    for (let k = 2; opts.length < 4; k++) { const s = String(typeof g.a === "number" ? g.a + k : g.a + k); if (!opts.includes(s)) opts.push(s); }
    return { ...g, a: String(g.a), opts: G.shuffle(opts) };
  }

  /* ---------- race ---------- */
  let q = null, pos = 0, asked = 0, mistakes = 0, score = 0, steps = [], review = [], over = true, frozen = false, shownAt = 0, startedAt = 0, rivalMs = 9000, raf = 0;

  function start() {
    const scale = { easy: 1.3, normal: 1, hard: .75 }[G.level()] ?? 1;
    rivalMs = Math.round((window.AR_RIVAL_MS || 9000) * scale);
    pos = 0; asked = 0; mistakes = 0; score = 0; steps = []; review = []; over = false; frozen = false;
    G.hud.score(0); G.hud.progress(0, GOAL); G.hud.combo(0);
    G.hints.setup({ max: 2, provider: () => T.nudge });
    move($("[data-ar-me]"), 0); move($("[data-ar-rival]"), 0);
    startedAt = Date.now();
    cancelAnimationFrame(raf); raf = requestAnimationFrame(tick);
    next();
  }

  const move = (el, share) => el && el.style.setProperty("--p", Math.min(1, share));
  function tick() {
    if (over) return;
    const share = (Date.now() - startedAt) / (rivalMs * GOAL);
    move($("[data-ar-rival]"), share);
    if (share >= 1) return finish(false);
    raf = requestAnimationFrame(tick);
  }

  function next() {
    if (over) return;
    if (asked >= MAX_Q) return finish(false);
    q = question(); asked++; shownAt = Date.now(); frozen = false;
    G.hints.step();
    $("[data-ar-q]").textContent = q.q;
    const code = $("[data-ar-code]"); code.hidden = !q.code; code.textContent = q.code;
    $("[data-ar-explain]").hidden = true;
    $("[data-ar-opts]").innerHTML = q.opts.map((o, k) => `<button type="button" class="ar-opt" data-ar-opt="${k}"><span class="key">${k + 1}</span>${G.esc(o)}</button>`).join("");
  }

  function answer(k) {
    if (over || frozen || !q) return;
    frozen = true;
    const pick = q.opts[k], ok = pick === q.a;
    const btns = Array.from(document.querySelectorAll("[data-ar-opt]"));
    btns.forEach((b, n) => { b.disabled = true; if (q.opts[n] === q.a) b.classList.add("ok"); });
    steps.push({ q: q.q + (q.code ? "\n" + q.code : ""), answer: pick, right: q.a, ok, explain: q.ex, ms: Date.now() - shownAt });
    const ex = $("[data-ar-explain]");
    if (ok) {
      pos++; const pts = 100 + Math.max(0, 50 - Math.floor((Date.now() - shownAt) / 200));
      score += pts; G.hud.score(score); G.hud.progress(pos, GOAL); G.floatText(btns[k], "+" + pts); G.sfx.ok(); G.owl.good(false);
      move($("[data-ar-me]"), pos / GOAL);
      if (pos >= GOAL) return setTimeout(() => finish(true), 500);
      setTimeout(next, 700);
    } else {
      mistakes++; btns[k].classList.add("no"); G.shake(btns[k]); G.sfx.bad(); G.owl.bad(T.frozen);
      $("[data-ar-me]").classList.add("frozen");
      ex.hidden = false; ex.textContent = q.ex;
      if (review.length < 6) review.push(G.esc(`${q.q} → ${q.a}. ${q.ex}`));
      setTimeout(() => { $("[data-ar-me]").classList.remove("frozen"); if (!over) next(); }, FREEZE);
    }
  }

  function finish(first) {
    if (over) return; over = true; cancelAnimationFrame(raf);
    const sec = Math.round((Date.now() - startedAt) / 1000), answered = steps.length, correct = steps.filter(s => s.ok).length;
    const win = first && pos >= GOAL;
    const stars = !win ? 0 : mistakes === 0 ? 3 : mistakes <= 2 ? 2 : 1;
    G.finish("algorace", {
      win, over: !win, score, stars,
      base: answered ? Math.round(110 * correct / answered * (win ? 1 : .6)) : 0,
      perfect: win && mistakes === 0,
      title: win ? T.won : T.lost, text: `${pos} / ${GOAL}`,
      stats: [{ label: T.correct, value: `${correct}/${answered}` }, { label: T.mistakes, value: mistakes }, { label: T.time, value: sec + " s" }, { label: T.score, value: score }],
      review, steps,
    });
  }

  document.addEventListener("click", e => { const b = e.target.closest("[data-ar-opt]"); if (b && !b.disabled) answer(+b.dataset.arOpt); });
  document.addEventListener("keydown", e => {
    if ($("[data-game-stage]").hidden || over || e.ctrlKey || e.altKey || e.metaKey) return;
    const k = "1234".indexOf(e.key); if (k >= 0) answer(k);
  });
  G.intro(start);
})();
