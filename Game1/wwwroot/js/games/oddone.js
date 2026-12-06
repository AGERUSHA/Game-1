/* Odd one out — 🌱 four cards, three from one topic and one from another; tap the odd one.
   After every answer each card shows its topic, so even a wrong tap teaches what belongs where. */
(function () {
  "use strict";
  const G = window.EduGames, T = window.SG_T, TERMS = window.EduTerms, $ = (s) => document.querySelector(s);
  const ROUND = 10, LIVES = 3, SECONDS = 120;

  let rounds = [], r = null, i = 0, correct = 0, lives = LIVES, combo = 0, score = 0, steps = [], review = [], over = true, busy = false, shownAt = 0, clock = null;
  const topicName = (k) => G.tr(TERMS.TOPICS[k]);

  /** The chosen topic (if any) is the "main" one of every round; otherwise each round picks its own. */
  function build() {
    const chosen = G.option("topic");
    const topics = Object.keys(TERMS.TOPICS);
    return Array.from({ length: ROUND }, () => {
      const main = chosen && chosen !== "all" ? chosen : G.pick(topics);
      const odd = G.pick(topics.filter(x => x !== main));
      const cards = G.shuffle([...G.sample(TERMS.of(main), 3), G.pick(TERMS.of(odd))]);
      return { main, odd, cards };
    });
  }

  function start() {
    rounds = build(); i = 0; correct = 0; lives = LIVES; combo = 0; score = 0; steps = []; review = []; over = false; busy = false;
    G.hud.score(0); G.hud.lives(lives, LIVES); G.hud.progress(0, ROUND); G.hud.combo(0);
    $("[data-sg-explain]").hidden = true;
    clock?.stop(); clock = G.timer(SECONDS, (l, t) => G.hud.timer(l, t), () => finish(T.overTime)).start();
    show();
  }

  function show() {
    r = rounds[i]; shownAt = Date.now();
    const withDefs = G.level() === "easy";
    const grid = $("[data-odd-grid]");
    grid.innerHTML = r.cards.map((c, k) => `
      <button class="odd-card" type="button" data-odd="${k}" style="--d:${k * 60}ms">
        <span class="key">${k + 1}</span>
        <b>${G.esc(c.w)}</b>
        ${withDefs ? `<small>${G.esc(G.tr(c.d))}</small>` : ""}
        <span class="odd-topic" hidden></span>
      </button>`).join("");
  }

  function answer(k) {
    if (over || busy || !r) return;
    busy = true;
    const pick = r.cards[k], oddTerm = r.cards.find(c => c.topic === r.odd);
    const ok = pick === oddTerm;
    const btns = Array.from(document.querySelectorAll("[data-odd]"));
    btns.forEach((b, n) => {
      b.disabled = true;
      const c = r.cards[n], tag = b.querySelector(".odd-topic");
      tag.hidden = false; tag.textContent = topicName(c.topic);
      if (c === oddTerm) b.classList.add("is-odd");
    });
    btns[k].classList.add(ok ? "ok" : "no");
    const explain = T.oddIs.replace("{w}", oddTerm.w).replace("{t}", topicName(r.odd)).replace("{o}", topicName(r.main));
    steps.push({ q: T.oddQ.replace("{list}", r.cards.map(c => c.w).join(", ")), answer: pick.w, right: oddTerm.w, ok, explain, ms: Date.now() - shownAt });
    const ex = $("[data-sg-explain]");
    if (ok) {
      correct++; combo++;
      const pts = 10 * Math.min(combo, 4) + (Date.now() - shownAt < 4000 ? 5 : 0);
      score += pts; G.hud.score(score); G.hud.combo(combo); G.floatText(btns[k], "+" + pts);
      combo >= 3 && combo % 3 === 0 ? G.sfx.combo() : G.sfx.ok();
      G.owl.good(combo % 3 === 0 ? undefined : false);
      ex.hidden = true;
    } else {
      combo = 0; lives--; G.hud.combo(0); G.hud.lives(lives, LIVES); G.sfx.bad(); G.shake(btns[k]);
      G.owl.bad(false);
      ex.hidden = false; ex.textContent = explain; ex.classList.remove("in"); void ex.offsetWidth; ex.classList.add("in");
      if (review.length < 6) review.push(G.esc(explain));
    }
    i++; G.hud.progress(i, ROUND);
    setTimeout(() => {
      busy = false;
      if (lives <= 0) return finish(T.overLives);
      if (i >= ROUND) return finish();
      ex.hidden = true; show();
    }, ok ? 900 : 2000);
  }

  function finish(reason) {
    if (over) return; over = true; clock?.stop();
    const answered = steps.length, out = lives <= 0;
    const win = !out && answered >= ROUND && correct >= 7;
    const stars = !win ? 0 : correct === ROUND ? 3 : correct >= 8 ? 2 : 1;
    G.finish("oddone", {
      win, over: !win && (out || reason === T.overTime), score, stars,
      base: answered ? Math.round(40 * correct / answered) : 0,
      perfect: correct === ROUND,
      title: out ? T.overLives : reason || T.done, text: `${correct} / ${ROUND}`,
      stats: [{ label: T.correct, value: `${correct}/${ROUND}` }, { label: T.score, value: score }],
      review, steps,
    });
  }

  document.addEventListener("click", e => { const b = e.target.closest("[data-odd]"); if (b && !b.disabled) answer(+b.dataset.odd); });
  document.addEventListener("keydown", e => {
    if ($("[data-game-stage]").hidden || over) return;
    const k = "1234".indexOf(e.key); if (k >= 0) answer(k);
  });
  G.intro(start);
})();
