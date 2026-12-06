/* Unscramble — ⭐ read the definition, put the mixed-up letters of the term in order.
   The play mode sets the word length (easy ≤ 6 letters, normal ≤ 8, hard any). */
(function () {
  "use strict";
  const G = window.EduGames, T = window.SG_T, TERMS = window.EduTerms, $ = (s) => document.querySelector(s);
  const ROUND = 8, LIVES = 3, SECONDS = 180;

  let words = [], w = null, i = 0, tiles = [], slots = [], correct = 0, lives = LIVES, score = 0, combo = 0, steps = [], review = [], over = true, busy = false, shownAt = 0, clock = null, hinted = 0;

  function build() {
    const max = { easy: 6, normal: 8, hard: 99 }[G.level()] || 8;
    const pool = TERMS.of(G.option("topic"));
    let fit = pool.filter(x => x.w.length >= 3 && x.w.length <= max);
    if (fit.length < ROUND) fit = TERMS.of("all").filter(x => x.w.length >= 3 && x.w.length <= max);
    return G.sample(fit, Math.min(ROUND, fit.length));
  }

  /** Letters in a new order that is never the word itself. */
  function mix(word) {
    let s = word;
    for (let n = 0; n < 10 && s === word; n++) s = G.shuffle([...word]).join("");
    return [...s];
  }

  function start() {
    words = build(); i = 0; correct = 0; lives = LIVES; score = 0; combo = 0; steps = []; review = []; over = false; busy = false;
    G.hud.score(0); G.hud.lives(lives, LIVES); G.hud.progress(0, words.length); G.hud.combo(0);
    G.hints.setup({ max: 3, perStep: 2, provider: hint });
    clock?.stop(); clock = G.timer(SECONDS, (l, t) => G.hud.timer(l, t), () => finish(T.overTime)).start();
    show();
  }

  function show() {
    w = words[i]; shownAt = Date.now(); hinted = 0;
    G.hints.step();
    $("[data-sg-explain]").hidden = true;
    $("[data-scr-topic]").textContent = G.tr(TERMS.TOPICS[w.topic]);
    $("[data-scr-def]").textContent = G.tr(w.d);
    tiles = mix(w.w).map((ch, n) => ({ ch, n, used: false }));
    slots = Array(w.w.length).fill(null);   // slot → tile index
    render();
  }

  function render() {
    $("[data-scr-slots]").innerHTML = slots.map((t, k) =>
      `<button class="scr-slot ${t != null ? "full" : ""} ${t != null && tiles[t].locked ? "locked" : ""}" type="button" data-slot="${k}" ${t == null ? "disabled" : ""}>${t != null ? G.esc(tiles[t].ch) : ""}</button>`).join("");
    $("[data-scr-tiles]").innerHTML = tiles.map((t, k) =>
      `<button class="scr-tile" type="button" data-tile="${k}" ${t.used ? "disabled" : ""} style="--d:${k * 40}ms">${G.esc(t.ch)}</button>`).join("");
  }

  function place(k) {
    if (over || busy) return;
    const t = tiles[k]; if (!t || t.used) return;
    const free = slots.indexOf(null); if (free < 0) return;
    slots[free] = k; t.used = true; G.sfx.click();
    render();
    if (!slots.includes(null)) check();
  }
  function unplace(s) {
    if (over || busy) return;
    const k = slots[s]; if (k == null || tiles[k].locked) return;
    tiles[k].used = false; slots[s] = null; render();
  }
  function clear() { slots.forEach((k, s) => { if (k != null && !tiles[k].locked) unplace(s); }); }

  /** Hint 1: the first letter; hint 2+: the next letter put in its place (and locked). Counts against the score. */
  function hint(level) {
    if (!w) return null;
    if (level === 1 && slots[0] == null) return T.nudgeFirst.replace("{c}", w.w[0]);
    clear();
    const s = slots.findIndex((k, n) => k == null || tiles[k].ch !== w.w[n]);
    if (s < 0) return null;
    if (slots[s] != null) { tiles[slots[s]].used = false; slots[s] = null; }
    const k = tiles.findIndex(t => !t.used && t.ch === w.w[s]);
    if (k < 0) return null;
    slots[s] = k; tiles[k].used = true; tiles[k].locked = true; hinted++;
    render();
    if (!slots.includes(null)) setTimeout(check, 300);
    return T.nudgeLetter;
  }

  function check() {
    busy = true;
    const built = slots.map(k => tiles[k].ch).join("");
    const ok = built === w.w;
    const row = $("[data-scr-slots]");
    row.classList.add(ok ? "ok" : "no");
    steps.push({ q: T.unscrambleQ.replace("{d}", G.tr(w.d)), answer: built, right: w.w, ok, explain: "", ms: Date.now() - shownAt });
    if (ok) {
      correct++; combo++;
      const pts = Math.max(5, w.w.length * 5 * Math.min(combo, 3) - hinted * 10);
      score += pts; G.hud.score(score); G.hud.combo(combo); G.floatText(row, "+" + pts);
      combo >= 3 ? G.sfx.combo() : G.sfx.ok(); G.owl.good(combo >= 3 ? undefined : false);
    } else {
      combo = 0; lives--; G.hud.combo(0); G.hud.lives(lives, LIVES); G.sfx.bad(); G.shake(row); G.owl.bad(false);
      const ex = $("[data-sg-explain]");
      ex.hidden = false; ex.textContent = T.wordWas.replace("{w}", w.w); ex.classList.remove("in"); void ex.offsetWidth; ex.classList.add("in");
      if (review.length < 6) review.push(`${G.esc(G.tr(w.d))} → <b>${G.esc(w.w)}</b>`);
    }
    i++; G.hud.progress(i, words.length);
    setTimeout(() => {
      row.classList.remove("ok", "no"); busy = false;
      if (lives <= 0) return finish(T.overLives);
      if (i >= words.length) return finish();
      show();
    }, ok ? 800 : 1900);
  }

  function finish(reason) {
    if (over) return; over = true; clock?.stop(); G.hints.off();
    const total = words.length, answered = steps.length, out = lives <= 0, used = G.hints.used;
    const win = !out && answered >= total && correct >= Math.ceil(total * .6);
    const stars = !win ? 0 : correct === total && !used ? 3 : correct >= total - 1 ? 2 : 1;
    G.finish("scramble", {
      win, over: !win && (out || reason === T.overTime), score, stars,
      base: answered ? Math.round(80 * correct / answered) : 0,
      perfect: correct === total && !used,
      title: out ? T.overLives : reason || T.done, text: `${correct} / ${total}`,
      stats: [{ label: T.words, value: `${correct}/${total}` }, { label: T.score, value: score }, ...(used ? [{ label: T.hints, value: used }] : [])],
      review, steps,
    });
  }

  document.addEventListener("click", e => {
    const t = e.target.closest("[data-tile]"); if (t && !t.disabled) return place(+t.dataset.tile);
    const s = e.target.closest("[data-slot]"); if (s) return unplace(+s.dataset.slot);
    if (e.target.closest("[data-scr-clear]")) clear();
  });
  document.addEventListener("keydown", e => {
    if ($("[data-game-stage]").hidden || over || busy || e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.key === "Backspace") {
      e.preventDefault();
      for (let s = slots.length - 1; s >= 0; s--) if (slots[s] != null && !tiles[slots[s]].locked) { unplace(s); break; }
      return;
    }
    if (/^[a-z]$/i.test(e.key)) {
      const k = tiles.findIndex(t => !t.used && t.ch === e.key.toUpperCase());
      if (k >= 0) place(k);
    }
  });
  G.intro(start);
})();
