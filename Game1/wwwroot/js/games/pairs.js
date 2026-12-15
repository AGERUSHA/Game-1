/* Find the pair — 🌱 memory game: every term has a twin card with its definition. Turn two cards; a term and its
   definition stay open. The play mode sets the number of pairs (easy 5, normal 6, hard 8). */
(function () {
  "use strict";
  const G = window.EduGames, T = window.SG_T, TERMS = window.EduTerms, $ = (s) => document.querySelector(s);
  const SECONDS = 150;

  let cards = [], open = [], matched = 0, pairs = 0, moves = 0, mistakes = 0, score = 0, combo = 0, steps = [], review = [], over = true, lock = false, clock = null, started = 0;

  function start() {
    pairs = { easy: 5, normal: 6, hard: 8 }[G.level()] || 6;
    const pool = TERMS.of(G.option("topic"));
    const chosen = G.sample(pool.length >= pairs ? pool : TERMS.of("all"), pairs);
    cards = G.shuffle(chosen.flatMap((t, k) => [{ k, kind: "term", t }, { k, kind: "def", t }]));
    open = []; matched = 0; moves = 0; mistakes = 0; score = 0; combo = 0; steps = []; review = []; over = false; lock = false; started = Date.now();
    G.hud.score(0); G.hud.progress(0, pairs); G.hud.combo(0);
    $("[data-sg-explain]").hidden = true;
    const grid = $("[data-pairs-grid]");
    grid.style.setProperty("--cols", pairs > 6 ? 4 : pairs > 5 ? 4 : 5);
    grid.innerHTML = cards.map((c, n) => `
      <button class="pair-card" type="button" data-pair="${n}" aria-label="${n + 1}">
        <span class="pair-back" aria-hidden="true">?</span>
        <span class="pair-face ${c.kind}">${c.kind === "term" ? `<b>${G.esc(c.t.w)}</b>` : `<small>${G.esc(G.tr(c.t.d))}</small>`}</span>
      </button>`).join("");
    grid.querySelectorAll(".pair-card").forEach((b, n) => b.style.setProperty("--d", n * 30 + "ms"));
    clock?.stop(); clock = G.timer(SECONDS, (l, t) => G.hud.timer(l, t), () => finish(T.overTime)).start();
  }

  function flip(n) {
    if (over || lock) return;
    const el = document.querySelector(`[data-pair="${n}"]`);
    if (!el || el.classList.contains("up") || el.classList.contains("done")) return;
    el.classList.add("up"); el.setAttribute("aria-label", cards[n].kind === "term" ? cards[n].t.w : G.tr(cards[n].t.d));
    G.sfx.click();
    open.push(n);
    if (open.length < 2) return;

    moves++;
    const [a, b] = open.map(x => cards[x]);
    const els = open.map(x => document.querySelector(`[data-pair="${x}"]`));
    open = [];
    if (a.k === b.k) {
      matched++; combo++;
      const pts = 20 * Math.min(combo, 4);
      score += pts; G.hud.score(score); G.hud.combo(combo); G.hud.progress(matched, pairs);
      els.forEach(e => { e.classList.add("done"); e.disabled = true; });
      G.floatText(els[1], "+" + pts);
      combo >= 3 ? G.sfx.combo() : G.sfx.ok();
      G.owl.good(combo >= 3 ? undefined : false);
      steps.push({ q: G.tr(a.t.d), answer: a.t.w, right: a.t.w, ok: true, ms: 0 });
      if (matched === pairs) setTimeout(() => finish(), 500);
      return;
    }
    combo = 0; G.hud.combo(0);
    lock = true;
    els.forEach(e => e.classList.add("miss"));
    // Only "a term + the wrong definition" is a knowledge mistake; two terms or two definitions is just a look around
    if (a.kind !== b.kind) {
      mistakes++;
      const term = a.kind === "term" ? a.t : b.t, def = a.kind === "def" ? a.t : b.t;
      steps.push({ q: G.tr(def.d), answer: term.w, right: def.w, ok: false, explain: `${term.w} ${T.isDef} ${G.tr(term.d)}`, ms: 0 });
      if (review.length < 6) review.push(`${G.esc(G.tr(def.d))} → <b>${G.esc(def.w)}</b>`);
      G.sfx.bad(); G.owl.bad(false);
    }
    setTimeout(() => { els.forEach(e => { e.classList.remove("up", "miss"); e.setAttribute("aria-label", ""); }); lock = false; }, 900);
  }

  function finish(reason) {
    if (over) return; over = true; clock?.stop();
    const win = matched === pairs;
    const stars = !win ? 0 : mistakes === 0 ? 3 : mistakes <= 2 ? 2 : 1;
    const secs = Math.round((Date.now() - started) / 1000);
    G.finish("pairs", {
      win, over: !win, score: score + (win ? Math.max(0, SECONDS - secs) : 0), stars,
      base: steps.length ? Math.round(40 * matched / steps.length) : 0,
      perfect: win && mistakes === 0,
      title: win ? T.allPairs : reason || T.overTime, text: `${matched} / ${pairs}`,
      stats: [{ label: T.pairs, value: `${matched}/${pairs}` }, { label: T.moves, value: moves }, { label: T.mistakes, value: mistakes }, { label: T.time, value: secs + "s" }],
      review, steps,
    });
  }

  document.addEventListener("click", e => { const b = e.target.closest("[data-pair]"); if (b) flip(+b.dataset.pair); });
  G.intro(start);
})();
