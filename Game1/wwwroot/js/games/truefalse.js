/* True or false — 🌱 a statement "TERM — definition"; swipe right if it's right, left if not.
   Half the statements are true; a false one pairs the term with the definition of another term of the same topic. */
(function () {
  "use strict";
  const G = window.EduGames, T = window.SG_T, TERMS = window.EduTerms, $ = (s) => document.querySelector(s);
  const ROUND = 12, LIVES = 3, SECONDS = 120;

  let queue = [], q = null, i = 0, correct = 0, lives = LIVES, combo = 0, score = 0, steps = [], review = [], over = true, busy = false, shownAt = 0, clock = null;

  /** "Структура, которая…" → "структура, которая…" after "— это"; acronyms like "SQL-команда" or "HTTP" stay as they are. */
  const lc = (x) => x && x[0] !== x[0].toLowerCase() && (x.length < 2 || x[1] === x[1].toLowerCase()) ? x[0].toLowerCase() + x.slice(1) : x;

  function build() {
    const pool = TERMS.of(G.option("topic"));
    const all = pool.length >= 4 ? pool : TERMS.of("all");
    return G.sample(all, Math.min(ROUND, all.length)).map(term => {
      const truth = Math.random() < .5;
      if (truth) return { term, def: term.d, truth };
      const same = all.filter(x => x !== term && x.topic === term.topic);
      const other = G.pick(same.length ? same : all.filter(x => x !== term));
      return { term, def: other.d, truth };
    });
  }

  function start() {
    queue = build(); i = 0; correct = 0; lives = LIVES; combo = 0; score = 0; steps = []; review = []; over = false; busy = false;
    G.hud.score(0); G.hud.lives(lives, LIVES); G.hud.progress(0, queue.length); G.hud.combo(0);
    $("[data-sg-explain]").hidden = true;
    clock?.stop(); clock = G.timer(SECONDS, (l, t) => G.hud.timer(l, t), () => finish(T.overTime)).start();
    show();
  }

  function show() {
    q = queue[i]; shownAt = Date.now();
    const card = $("[data-tf-card]");
    card.className = "tf-card"; card.style.transform = "";
    $("[data-tf-topic]").textContent = G.tr(TERMS.TOPICS[q.term.topic]);
    $("[data-tf-term]").textContent = q.term.w;
    $("[data-tf-def]").textContent = `${T.isDef} ${lc(G.tr(q.def))}`;
    void card.offsetWidth; card.classList.add("in");
    document.querySelectorAll("[data-tf]").forEach(b => { b.disabled = false; b.classList.remove("ok", "no"); });
  }

  function answer(says) {
    if (over || busy || !q) return;
    busy = true;
    const ok = says === q.truth;
    const card = $("[data-tf-card]");
    card.classList.add(says ? "go-right" : "go-left", ok ? "is-ok" : "is-no");
    const btn = document.querySelector(`[data-tf="${says ? 1 : 0}"]`);
    btn?.classList.add(ok ? "ok" : "no");
    document.querySelectorAll("[data-tf]").forEach(b => b.disabled = true);
    const real = T.rightDef.replace("{w}", q.term.w).replace("{d}", lc(G.tr(q.term.d)));
    steps.push({ q: `${q.term.w} ${T.isDef} ${lc(G.tr(q.def))}`, answer: says ? T.truth : T.lie, right: q.truth ? T.truth : T.lie, ok, explain: q.truth ? "" : real, ms: Date.now() - shownAt });
    const ex = $("[data-sg-explain]");
    if (ok) {
      correct++; combo++;
      const pts = 10 * Math.min(combo, 4);
      score += pts; G.hud.score(score); G.hud.combo(combo); G.floatText(btn, "+" + pts);
      combo >= 3 && combo % 3 === 0 ? G.sfx.combo() : G.sfx.ok();
      G.owl.good(combo % 3 === 0 ? undefined : false);
      ex.hidden = true;
    } else {
      combo = 0; lives--; G.hud.combo(0); G.hud.lives(lives, LIVES); G.sfx.bad();
      G.owl.bad(false);
      // Mistakes are never silent: the right definition stays on screen for a moment
      ex.hidden = false; ex.textContent = real; ex.classList.remove("in"); void ex.offsetWidth; ex.classList.add("in");
      if (!q.truth) review.push(`${G.esc(q.term.w)} → ${G.esc(G.tr(q.term.d))}`);
      else review.push(`${G.esc(q.term.w)} ${G.esc(T.isDef)} <b>${G.esc(G.tr(q.term.d))}</b>`);
    }
    i++; G.hud.progress(i, queue.length);
    setTimeout(() => {
      busy = false;
      if (lives <= 0) return finish(T.overLives);
      if (i >= queue.length) return finish();
      show();
    }, ok ? 420 : 1600);
  }

  function finish(reason) {
    if (over) return; over = true; clock?.stop();
    const total = queue.length, answered = steps.length;
    const out = lives <= 0;
    const win = !out && answered >= total && correct >= Math.ceil(total * .7);
    const stars = out ? 0 : correct === total ? 3 : correct >= total - 2 ? 2 : win ? 1 : 0;
    G.finish("truefalse", {
      win, over: out || (reason === T.overTime && !win), score, stars,
      base: answered ? Math.round(40 * correct / answered) : 0,
      perfect: correct === total,
      title: out ? T.overLives : reason || T.done, text: `${correct} / ${total}`,
      stats: [{ label: T.correct, value: `${correct}/${total}` }, { label: T.score, value: score }],
      review: review.slice(0, 6), steps,
    });
  }

  document.addEventListener("click", e => { const b = e.target.closest("[data-tf]"); if (b && !b.disabled) answer(b.dataset.tf === "1"); });
  document.addEventListener("keydown", e => {
    if ($("[data-game-stage]").hidden || over) return;
    if (e.key === "ArrowLeft") answer(false);
    if (e.key === "ArrowRight") answer(true);
  });

  // Swipe: drag the card; past a third of its width it counts as an answer
  (function swipe() {
    const card = $("[data-tf-card]"); if (!card) return;
    let x0 = null, dx = 0;
    card.addEventListener("pointerdown", e => { if (over || busy) return; x0 = e.clientX; dx = 0; card.setPointerCapture(e.pointerId); card.classList.add("dragging"); });
    card.addEventListener("pointermove", e => {
      if (x0 == null) return;
      dx = e.clientX - x0;
      card.style.transform = `translateX(${dx}px) rotate(${dx / 18}deg)`;
      card.classList.toggle("lean-right", dx > 30); card.classList.toggle("lean-left", dx < -30);
    });
    const end = () => {
      if (x0 == null) return;
      x0 = null; card.classList.remove("dragging", "lean-right", "lean-left");
      if (Math.abs(dx) > card.offsetWidth / 3) answer(dx > 0);
      else card.style.transform = "";
    };
    card.addEventListener("pointerup", end); card.addEventListener("pointercancel", end);
  })();

  G.intro(start);
})();
