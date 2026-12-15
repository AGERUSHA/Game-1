/* CSS greenhouse — place Mysykai's pots with real flexbox and grid; the target is measured from the solution, so it always matches the board. */
(function () {
  "use strict";
  const G = window.EduGames, T = window.GRD_T, $ = (s) => document.querySelector(s);
  const TOL = 6;   // px a pot may miss its footprint by

  const LEVELS = [
    { t: { ru: "К свету", kk: "Жарыққа", en: "Into the light" },
      d: { ru: "Окно справа — отправьте горшок к правому краю оранжереи.", kk: "Терезе оң жақта — құмыраны жылыжайдың оң шетіне жіберіңіз.", en: "The window is on the right — send the pot to the right edge." },
      kind: "flex", base: "display:flex", sol: "justify-content:flex-end", par: 1, pots: 1 },

    { t: { ru: "Ровно посередине", kk: "Дәл ортасында", en: "Dead centre" },
      d: { ru: "Мысықай любит симметрию: поставьте горшок по центру по горизонтали.", kk: "Мысықай симметрияны ұнатады: құмыраны көлденеңінен ортаға қойыңыз.", en: "Mysykai likes symmetry: centre the pot horizontally." },
      kind: "flex", base: "display:flex", sol: "justify-content:center", par: 1, pots: 1 },

    { t: { ru: "Три на полке", kk: "Сөреде үшеу", en: "Three on the shelf" },
      d: { ru: "Расставьте три горшка так, чтобы промежутки между ними были равными, а крайние прижались к краям.", kk: "Үш құмыраны аралары бірдей болып, шеткілері шетке тиетіндей орналастырыңыз.", en: "Spread three pots so the gaps between them are equal and the outer ones touch the edges." },
      kind: "flex", base: "display:flex", sol: "justify-content:space-between", par: 1, pots: 3 },

    { t: { ru: "На землю", kk: "Жерге", en: "Down to the soil" },
      d: { ru: "Горшки должны стоять на полу оранжереи, а не висеть сверху.", kk: "Құмыралар жоғарыда ілініп тұрмай, жылыжайдың еденінде тұруы керек.", en: "The pots belong on the greenhouse floor, not hanging at the top." },
      kind: "flex", base: "display:flex", sol: "align-items:flex-end", par: 1, pots: 3 },

    { t: { ru: "Витрина", kk: "Витрина", en: "The display" },
      d: { ru: "Один горшок — в самом центре оранжереи, по обеим осям.", kk: "Бір құмыра — екі осьпен де жылыжайдың дәл ортасында.", en: "One pot, in the very middle of the greenhouse, on both axes." },
      kind: "flex", base: "display:flex", sol: "justify-content:center;align-items:center", par: 2, pots: 1 },

    { t: { ru: "Задом наперёд", kk: "Кері қарай", en: "Back to front" },
      d: { ru: "Мысықай пересадила растения в обратном порядке — разверните ряд, не трогая разметку.", kk: "Мысықай өсімдіктерді кері ретпен отырғызды — қатарды аударыңыз.", en: "Mysykai replanted them in reverse — flip the row around." },
      kind: "flex", base: "display:flex;justify-content:space-between", sol: "flex-direction:row-reverse", par: 1, pots: 3 },

    { t: { ru: "Башня у стены", kk: "Қабырғадағы мұнара", en: "Tower by the wall" },
      d: { ru: "Поставьте горшки в столбик и прижмите столбик к правой стене.", kk: "Құмыраларды бағанға тұрғызып, бағанды оң қабырғаға тақаңыз.", en: "Stack the pots in a column and push the column to the right wall." },
      kind: "flex", base: "display:flex", sol: "flex-direction:column;align-items:flex-end", par: 2, pots: 3 },

    { t: { ru: "Грядки поровну", kk: "Бірдей алаңқайлар", en: "Equal beds" },
      d: { ru: "Это уже grid. Разбейте оранжерею на три одинаковые колонки — по горшку в каждой.", kk: "Бұл енді grid. Жылыжайды үш бірдей бағанға бөліңіз — әрқайсысында бір құмыра.", en: "This is grid now. Split the greenhouse into three equal columns — one pot each." },
      kind: "grid", base: "display:grid", sol: "grid-template-columns:repeat(3,1fr)", par: 1, pots: 3 },

    { t: { ru: "Каждый в своей клетке", kk: "Әрқайсысы өз торында", en: "Each in its cell" },
      d: { ru: "Колонки уже есть. Поставьте каждое растение по центру своей клетки — по обеим осям.", kk: "Бағандар бар. Әр өсімдікті өз торының ортасына қойыңыз — екі ось бойынша.", en: "The columns are there. Centre each plant inside its own cell, on both axes." },
      kind: "grid", base: "display:grid;grid-template-columns:repeat(3,1fr)", sol: "justify-items:center;align-items:center", par: 2, pots: 3 },

    { t: { ru: "Сердце оранжереи", kk: "Жылыжайдың жүрегі", en: "Heart of the greenhouse" },
      d: { ru: "Сетка 3×3 уже размечена. Теперь вы пишете CSS для самого горшка: поставьте его во вторую колонку и второй ряд.", kk: "3×3 тор дайын. Енді құмыраның өзіне CSS жазасыз: оны екінші бағанға және екінші қатарға қойыңыз.", en: "The 3×3 grid is set. Now you write CSS for the pot itself: put it in the second column and the second row." },
      kind: "grid", scope: "item", base: "display:grid;grid-template-columns:repeat(3,1fr);grid-template-rows:repeat(3,1fr)",
      sol: "grid-column:2;grid-row:2", par: 2, pots: 1 },
  ];

  const PLANTS = [
    { emo: "🌵", name: { ru: "кактус", kk: "кактус", en: "cactus" } },
    { emo: "🌻", name: { ru: "подсолнух", kk: "күнбағыс", en: "sunflower" } },
    { emo: "🌷", name: { ru: "тюльпан", kk: "қызғалдақ", en: "tulip" } },
  ];

  let lvl, solvedNow, givenUp, hinted;
  const stars = () => G.getStars("garden");
  const seen = () => G.state().grdSeen || {};
  const unlocked = (i) => i === 0 || !!stars()[i - 1] || !!seen()[i - 1] || !!stars()[i];

  /* Only declarations reach the element: braces and angle brackets can never escape the inline style. */
  const clean = (css) => String(css || "").replace(/[{}<>]/g, "");
  const declCount = (css) => clean(css).split(";").filter(d => d.includes(":") && d.trim()).length;

  function start() {
    const mode = G.option("start") || "auto";
    if (mode === "flex") lvl = 0;
    else if (mode === "grid") lvl = LEVELS.findIndex(L => L.kind === "grid");
    else { const st = stars(); lvl = LEVELS.findIndex((_, i) => !st[i]); if (lvl < 0) lvl = 0; }
    load();
  }

  function renderLevels() {
    const st = stars();
    $("[data-grd-levels]").innerHTML = LEVELS.map((L, i) => `<button type="button" class="rx-lvl ${i === lvl ? "active" : ""} ${st[i] ? "solved" : ""}" data-lvl="${i}" ${unlocked(i) ? "" : "disabled"} title="${G.esc(G.tr(L.t))}">
        <b>${i + 1}</b><small>${st[i] ? "★".repeat(st[i]) : unlocked(i) ? (L.kind === "grid" ? "#" : "·") : "🔒"}</small></button>`).join("");
  }

  const potHtml = (L) => Array.from({ length: L.pots }, (_, i) => {
    const p = PLANTS[i % PLANTS.length];
    return `<div class="pot"><span class="plant">${p.emo}</span><b>.${G.tr(p.name)}</b></div>`;
  }).join("");

  function load() {
    if (lvl == null || !LEVELS[lvl]) lvl = 0;   // e.g. "again" after the tutorial, before a level was picked
    const L = LEVELS[lvl];
    solvedNow = false; givenUp = false; hinted = false;
    G.hints.setup({ max: 2, perStep: 0, provider: hint });
    renderLevels();
    G.hud.progress(lvl + 1, LEVELS.length);
    $("[data-grd-kind]").textContent = L.kind === "grid" ? T.grid : T.flex;
    $("[data-grd-title]").textContent = `${T.level} ${lvl + 1}. ${G.tr(L.t)}`;
    $("[data-grd-desc]").textContent = G.tr(L.d);
    $("[data-grd-par]").textContent = T.par.replace("{n}", L.par);
    $("[data-grd-sel]").textContent = (L.scope === "item" ? ".pot" : ".garden") + " {";
    $("[data-grd-file]").textContent = L.scope === "item" ? "pot.css" : "garden.css";
    $("[data-grd-done]").hidden = true;
    $("[data-grd-next]").hidden = true;
    $("[data-grd-hint]").hidden = true;
    $("[data-grd-give]").disabled = false;
    $("[data-grd-hint-btn]").disabled = false;

    $("[data-grd-garden]").innerHTML = potHtml(L);
    $("[data-grd-ghost]").innerHTML = potHtml(L);
    const inp = $("[data-grd-input]");
    inp.value = ""; inp.disabled = false;
    inp.placeholder = L.scope === "item" ? "grid-column: ..." : L.kind === "grid" ? "grid-template-columns: ..." : "justify-content: ...";
    apply();
    inp.focus();
  }

  /** Lays out the ghost with the solution and draws a footprint under every pot it produces. */
  function drawSlots() {
    const L = LEVELS[lvl], board = $("[data-grd-board]"), ghost = $("[data-grd-ghost]");
    ghost.style.cssText = L.base + (L.scope === "item" ? "" : ";" + L.sol);
    const gpots = Array.from(ghost.children);
    if (L.scope === "item") gpots.forEach(p => p.style.cssText = L.sol);
    const br = board.getBoundingClientRect();
    $("[data-grd-slots]").innerHTML = gpots.map(p => {
      const r = p.getBoundingClientRect();
      return `<i style="left:${r.left - br.left}px;top:${r.top - br.top}px;width:${r.width}px;height:${r.height}px"></i>`;
    }).join("");
  }

  /** Applies what the player typed, then compares every pot with its footprint. */
  function apply() {
    if (lvl == null || !LEVELS[lvl]) return;
    const L = LEVELS[lvl], css = clean($("[data-grd-input]").value);
    const garden = $("[data-grd-garden]"), pots = Array.from(garden.children);
    garden.style.cssText = L.base + (L.scope === "item" ? "" : ";" + css);
    if (L.scope === "item") pots.forEach(p => p.style.cssText = css);
    drawSlots();

    $("[data-grd-count]").textContent = T.used.replace("{n}", declCount(css));
    const ghosts = Array.from($("[data-grd-ghost]").children);
    let ok = pots.length > 0;
    pots.forEach((p, i) => {
      const a = p.getBoundingClientRect(), b = ghosts[i].getBoundingClientRect();
      const hit = Math.abs(a.left - b.left) <= TOL && Math.abs(a.top - b.top) <= TOL;
      p.classList.toggle("placed", hit);
      if (!hit) ok = false;
    });
    if (ok && !solvedNow && !givenUp) win(css);
  }

  function win(css) {
    solvedNow = true;
    const used = declCount(css);
    const s = hinted ? Math.min(2, used <= LEVELS[lvl].par ? 2 : 1) : used <= LEVELS[lvl].par ? 3 : used <= LEVELS[lvl].par + 1 ? 2 : 1;
    G.setStars("garden", lvl, s);
    renderLevels();
    $("[data-grd-input]").disabled = true;
    $("[data-grd-give]").disabled = true;
    const done = $("[data-grd-done]");
    done.hidden = false;
    done.innerHTML = `<b>${T.solved.replace("{s}", "★".repeat(s))}</b>`;
    G.sfx.win(); G.owl.good(T.cheer);
    if (lvl < LEVELS.length - 1) $("[data-grd-next]").hidden = false;
    const st = stars(), total = Object.values(st).reduce((x, y) => x + y, 0), solved = Object.keys(st).length;
    G.finish("garden", {
      steps: [{ q: G.plain(G.tr(LEVELS[lvl].d)), answer: css, right: LEVELS[lvl].sol, ok: true, explain: "" }],
      win: true, score: total * 10, base: 10 + s * 5, perfect: s === 3 && !G.hints.used, stars: s,
      title: lvl === LEVELS.length - 1 ? T.allDone : `${T.level} ${lvl + 1} ✓`,
      text: css.trim(),
      stats: [{ label: T.solvedCount, value: `${solved}/${LEVELS.length}` }, { label: T.stars, value: `★ ${total}` },
              ...(G.hints.used ? [{ label: T.hints, value: G.hints.used }] : [])],
    });
  }

  /**
   * Level 1 — how many declarations the par solution needs and along which axis the pots have to move;
   * level 2 — the group of properties to look in (alignment, order, grid tracks…), still not the property
   * and never its value. Typing the rule stays the player's job; "Сдаться" is what shows the answer.
   */
  function hint(level) {
    const L = LEVELS[lvl]; if (!L) return null;
    if (solvedNow || givenUp) return null;
    hinted = true;
    if (level === 1) {
      const pots = Array.from($("[data-grd-garden]").children), ghosts = Array.from($("[data-grd-ghost]").children);
      const off = pots.reduce((acc, p, i) => {
        const a = p.getBoundingClientRect(), b = ghosts[i]?.getBoundingClientRect(); if (!b) return acc;
        if (Math.abs(a.left - b.left) > TOL) acc.x = true;
        if (Math.abs(a.top - b.top) > TOL) acc.y = true;
        return acc;
      }, { x: false, y: false });
      const axis = off.x && off.y ? T.axisBoth : off.x ? T.axisX : off.y ? T.axisY : T.axisNone;
      return T.nudgePar.replace("{n}", L.par).replace("{a}", axis);
    }
    const props = L.sol.split(";").map(d => d.split(":")[0].trim()).filter(Boolean);
    const group = props.some(p => /template|areas|auto-/.test(p)) ? "tracks"
      : props.some(p => /^(grid-column|grid-row|order|align-self|justify-self)/.test(p)) ? "item"
      : props.some(p => /gap/.test(p)) ? "gap"
      : props.some(p => /align/.test(p)) ? "cross" : "main";
    const el = $("[data-grd-hint]");
    if (el) { el.hidden = false; el.textContent = T.groups[group]; }
    return T.nudgeGroup.replace("{g}", T.groups[group]).replace("{n}", props.length);
  }

  function giveUp() {
    if (!LEVELS[lvl]) return;
    givenUp = true;
    const L = LEVELS[lvl];
    $("[data-grd-input]").value = L.sol.split(";").join(";\n");
    apply();
    $("[data-grd-input]").disabled = true;
    $("[data-grd-give]").disabled = true;
    const done = $("[data-grd-done]");
    done.hidden = false;
    done.innerHTML = T.given.replace("{r}", `<code>${G.esc(L.sol)}</code>`);
    G.patch(s => { s.grdSeen ??= {}; s.grdSeen[lvl] = 1; });
    renderLevels();
    if (lvl < LEVELS.length - 1) $("[data-grd-next]").hidden = false;
    G.owl.think();
    const total = Object.values(stars()).reduce((x, y) => x + y, 0);
    G.gameOver("garden", {
      steps: [{ q: G.plain(G.tr(L.d)), answer: "", right: L.sol, ok: false, explain: G.plain(G.tr(L.d)) }],
      score: total * 10, base: 0, stars: 0,
      title: T.gaveUp, text: T.gaveUpText,
      stats: [{ label: T.stars, value: `★ ${total}` }, ...(G.hints.used ? [{ label: T.hints, value: G.hints.used }] : [])],
    });
  }

  document.addEventListener("input", e => { if (e.target.matches("[data-grd-input]")) apply(); });
  document.addEventListener("click", e => {
    const b = e.target.closest("[data-lvl]"); if (b && !b.disabled) { lvl = +b.dataset.lvl; load(); return; }
    if (e.target.closest("[data-grd-next]")) { lvl = Math.min(LEVELS.length - 1, lvl + 1); load(); }
    if (e.target.closest("[data-grd-hint-btn]")) G.hints.use();
    if (e.target.closest("[data-grd-give]")) giveUp();
  });
  window.addEventListener("resize", () => { if (!$("[data-game-stage]").hidden) apply(); });

  G.intro(start);
  // "Play again" from the result dialog continues to the next level
  G.onAgain(() => {
    $("[data-game-intro]").hidden = true; $("[data-game-stage]").hidden = false;
    if (solvedNow && lvl < LEVELS.length - 1) lvl++;
    load();
  });
})();
