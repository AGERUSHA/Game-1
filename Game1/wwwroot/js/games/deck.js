/* ==========================================================================
   EDU AI — "Deck of knowledge" (prototype). Views/Games/Deck.cshtml, css/deck.css.
   A roguelite card game: cards are SQL clauses, a hand you play is a query. A query that is valid SQL
   gets a combo multiplier; nonsense scores ×1; UPDATE / DELETE without WHERE is a disaster.
   8 floors, bosses on 3 / 6 / 8 with a rule, a modifier shop between floors, a quiz trap before each boss
   (real questions of the SQL course). Animations: Web Animations API + a canvas particle layer.
   ========================================================================== */
(function () {
  "use strict";
  const root = document.getElementById("deckGame");
  if (!root) return;
  const T = window.DECK_T || {};
  const $ = s => root.querySelector(s);
  const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
  const wait = ms => new Promise(r => setTimeout(r, reduce ? Math.min(ms, 60) : ms));
  const rnd = n => Math.floor(Math.random() * n);
  const shuffle = a => { a = a.slice(); for (let i = a.length - 1; i > 0; i--) { const j = rnd(i + 1); [a[i], a[j]] = [a[j], a[i]]; } return a; };
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const fill = (s, o) => String(s).replace(/\{(\w+)\}/g, (_, k) => o[k] ?? "");
  let questions = [];
  try { questions = JSON.parse(root.dataset.questions || "[]") || []; } catch { questions = []; }

  // ------------------------------------------------------------------ content

  /** kind = colour family; rank = position in a SELECT statement. */
  const CARDS = {
    "SELECT": { k: "select", chips: 10, rank: 0 }, "DISTINCT": { k: "func", chips: 15, rank: 1 }, "COUNT(*)": { k: "func", chips: 15, rank: 2 },
    "FROM": { k: "from", chips: 10, rank: 3 }, "JOIN": { k: "join", chips: 20, rank: 4 }, "ON": { k: "join", chips: 10, rank: 4 },
    "WHERE": { k: "filter", chips: 15, rank: 6 }, "GROUP BY": { k: "group", chips: 20, rank: 7 }, "HAVING": { k: "filter", chips: 25, rank: 8 },
    "ORDER BY": { k: "order", chips: 15, rank: 9 }, "LIMIT": { k: "order", chips: 10, rank: 10 },
    "INSERT": { k: "write", chips: 10, rank: 20 }, "INTO": { k: "write", chips: 5, rank: 21 }, "VALUES": { k: "write", chips: 10, rank: 22 },
    "UPDATE": { k: "write", chips: 15, rank: 23 }, "SET": { k: "write", chips: 10, rank: 24 }, "DELETE": { k: "write", chips: 20, rank: 25 },
  };
  const START_DECK = ["SELECT", "SELECT", "SELECT", "FROM", "FROM", "FROM", "WHERE", "WHERE", "WHERE", "JOIN", "JOIN", "ON", "ON",
    "GROUP BY", "GROUP BY", "HAVING", "ORDER BY", "ORDER BY", "LIMIT", "COUNT(*)", "DISTINCT",
    "INSERT", "INTO", "VALUES", "UPDATE", "SET", "DELETE"];
  const SHOP_CARDS = ["WHERE", "JOIN", "ON", "GROUP BY", "HAVING", "ORDER BY", "LIMIT", "COUNT(*)", "DISTINCT", "FROM", "SELECT", "SET", "VALUES"];

  const MODS = {
    index: { icon: "zap", price: 5 }, cache: { icon: "database", price: 5 }, norm: { icon: "git-merge", price: 6 }, tx: { icon: "rotate-ccw", price: 6 },
    optim: { icon: "gauge", price: 5 }, aggr: { icon: "sigma", price: 6 }, backup: { icon: "life-buoy", price: 4 }, coffee: { icon: "coffee", price: 3 },
    intern: { icon: "graduation-cap", price: 7 }, proc: { icon: "cpu", price: 6 }, long: { icon: "ruler", price: 5 },
  };
  const MAX_MODS = 5, HAND = 8, MAX_PICK = 6, FLOORS = 8;
  const TARGETS = [100, 180, 300, 480, 720, 1050, 1500, 2200];
  const BOSSES = { 3: "noWhere", 6: "hands", 8: "grow" };
  const BUG_COLORS = ["#22c55e", "#06b6d4", "#a855f7", "#f97316", "#eab308", "#ef4444", "#14b8a6", "#e11d48"];

  // ------------------------------------------------------------------ evaluating a query

  /** Returns { key, mult, err?, disaster? } for the cards in the order they were picked. */
  function evaluate(seq) {
    if (seq.length === 1) return { key: "single", mult: 1 };
    const has = n => seq.includes(n);
    const first = seq[0];
    const count = n => seq.filter(x => x === n).length;
    const bad = (err, o) => ({ key: "invalid", mult: 1, err: fill(T["e_" + err] || err, o || {}) });

    if (first === "SELECT") {
      const allowed = ["SELECT", "DISTINCT", "COUNT(*)", "FROM", "JOIN", "ON", "WHERE", "GROUP BY", "HAVING", "ORDER BY", "LIMIT"];
      if (seq.some(x => !allowed.includes(x))) return bad("mix");
      for (const n of allowed) if (!["JOIN", "ON"].includes(n) && count(n) > 1) return bad("dup");
      let last = -1, prev = "";
      for (let i = 0; i < seq.length; i++) {
        const c = seq[i], r = CARDS[c].rank;
        if (r < last) return bad("order", { a: c, b: prev });
        if (c === "ON" && seq[i - 1] !== "JOIN") return bad("on");
        if (c === "JOIN" && seq[i + 1] !== "ON") return bad("on");
        last = r; prev = c;
      }
      if (!has("FROM")) return bad("from");
      if (has("HAVING") && !has("GROUP BY")) return bad("having");
      let mult = 2, key = "select";
      if (has("WHERE")) { mult += 1; key = "filter"; }
      if (has("ORDER BY") || has("LIMIT")) { mult += (has("ORDER BY") ? 1 : 0) + (has("LIMIT") ? 1 : 0); if (key === "select" || key === "filter") key = "report"; }
      if (has("JOIN")) { mult += 2 * count("JOIN"); key = "join"; }
      if (has("GROUP BY")) { mult += 2; key = "group"; }
      if (has("HAVING")) { mult += 2; key = "having"; }
      if (has("DISTINCT")) mult += 1;
      if (has("COUNT(*)")) mult += has("GROUP BY") ? 2 : 1;
      return { key, mult };
    }
    if (first === "INSERT") {
      if (seq.join(" ") === "INSERT INTO VALUES") return { key: "insert", mult: 3 };
      return seq.every(x => ["INSERT", "INTO", "VALUES"].includes(x)) ? bad("order", { a: "VALUES", b: "INTO" }) : bad("mix");
    }
    if (first === "UPDATE") {
      if (seq.some(x => !["UPDATE", "SET", "WHERE"].includes(x)) || count("SET") > 1 || count("WHERE") > 1) return bad("mix");
      if (seq[1] !== "SET") return bad("order", { a: seq[1], b: "SET" });
      return has("WHERE") ? { key: "update", mult: 4 } : { key: "updateAll", mult: 0, disaster: "update" };
    }
    if (first === "DELETE") {
      if (seq.some(x => !["DELETE", "FROM", "WHERE"].includes(x)) || count("FROM") > 1 || count("WHERE") > 1) return bad("mix");
      if (seq[1] !== "FROM") return bad("from");
      return has("WHERE") ? { key: "delete", mult: 4 } : { key: "deleteAll", mult: 0, disaster: "delete" };
    }
    return bad("start");
  }

  // ------------------------------------------------------------------ state

  let S;
  function newRun() {
    S = {
      floor: 1, deck: START_DECK.slice(), mods: [], coins: 4, learned: new Set(), bestQuery: { dmg: 0, text: "" },
      draw: [], hand: [], picked: [], hp: 0, max: 0, hands: 4, discards: 3, played: 0, ruleOff: false, busy: false,
    };
  }
  const has = m => S.mods.includes(m);
  const boss = () => BOSSES[S.floor];
  const ruleOn = r => boss() === r && !S.ruleOff;

  function startFloor() {
    S.max = TARGETS[S.floor - 1]; S.hp = S.max;
    S.hands = (ruleOn("hands") ? 3 : 4) + (has("tx") ? 1 : 0);
    S.discards = 3 + (has("coffee") ? 2 : 0);
    S.played = 0;
    S.draw = shuffle(S.deck);
    S.hand = []; S.picked = [];
    drawUp();
    renderAll(true);
    say(boss() ? "k_boss" : "k_hi");
  }
  function drawUp() {
    const fresh = [];
    while (S.hand.length < HAND && S.draw.length) { const c = { id: Math.random().toString(36).slice(2), name: S.draw.pop() }; S.hand.push(c); fresh.push(c.id); }
    return fresh;
  }

  // ------------------------------------------------------------------ rendering

  function cardEl(name, extra = "") {
    const d = CARDS[name];
    return `<span class="cd-word">${esc(name)}</span><span class="cd-chips">+${d.chips}</span><span class="cd-kind"></span>${extra}`;
  }

  function renderTop() {
    $("#dkFloor").textContent = `${S.floor}/${FLOORS}`;
    $("#dkHands").textContent = S.hands;
    $("#dkDiscards").textContent = S.discards;
    $("#dkCoins").textContent = S.coins;
    $("#dkPileN").textContent = S.draw.length;
  }

  function bugSvg(color, isBoss) {
    const legs = [0, 1, 2].map(i => `<path class="bug-leg" d="M${40 - i * 2} ${66 + i * 12} q-22 ${4 + i * 4} -28 ${18 + i * 4}" />
      <path class="bug-leg" d="M${160 + i * 2} ${66 + i * 12} q22 ${4 + i * 4} 28 ${18 + i * 4}" />`).join("");
    return `<svg viewBox="0 0 200 200" aria-hidden="true"><g class="bug-body">
      <g stroke="${color}" stroke-width="7" stroke-linecap="round" fill="none">${legs}
        <path d="M78 46 q-14 -26 -30 -30" /><path d="M122 46 q14 -26 30 -30" /></g>
      <circle cx="47" cy="15" r="7" fill="${color}" /><circle cx="153" cy="15" r="7" fill="${color}" />
      <ellipse cx="100" cy="118" rx="${isBoss ? 70 : 60}" ry="${isBoss ? 70 : 62}" fill="${color}" />
      <ellipse cx="100" cy="118" rx="${isBoss ? 70 : 60}" ry="${isBoss ? 70 : 62}" fill="url(#shine)" />
      <path d="M100 58 V178" stroke="rgba(0,0,0,.25)" stroke-width="4" />
      <circle cx="100" cy="62" r="34" fill="${color}" stroke="rgba(0,0,0,.2)" stroke-width="3" />
      <circle cx="86" cy="58" r="11" fill="#fff" /><circle cx="114" cy="58" r="11" fill="#fff" />
      <circle cx="88" cy="60" r="5.5" fill="#111" class="bug-eye" /><circle cx="116" cy="60" r="5.5" fill="#111" class="bug-eye" />
      <path d="M84 ${isBoss ? 82 : 80} q16 ${isBoss ? -8 : 8} 32 0" stroke="#111" stroke-width="3.5" fill="none" stroke-linecap="round" />
      ${isBoss ? `<path d="M70 34 l10 -26 l20 18 l20 -18 l10 26 z" fill="#fbbf24" stroke="#b45309" stroke-width="3" stroke-linejoin="round" />` : ""}
      <text x="100" y="132" text-anchor="middle" font-family="monospace" font-weight="900" font-size="20" fill="rgba(0,0,0,.35)">${isBoss ? "0xDEAD" : "ERR"}</text>
      <defs><radialGradient id="shine" cx=".35" cy=".3" r=".7"><stop offset="0" stop-color="#fff" stop-opacity=".45" /><stop offset=".5" stop-color="#fff" stop-opacity="0" /></radialGradient></defs>
    </g></svg>`;
  }

  function renderEnemy(enter) {
    const isBoss = !!boss();
    $("#dkEnemyName").textContent = (T.bugs || [])[S.floor - 1] || "Bug";
    const tag = $("#dkBossTag"); tag.hidden = !isBoss; tag.textContent = T.boss;
    const bug = $("#dkBug");
    bug.innerHTML = bugSvg(BUG_COLORS[S.floor - 1], isBoss);
    bug.style.transform = isBoss ? "scale(1.12)" : "";
    const rule = $("#dkRule");
    rule.hidden = !isBoss;
    if (isBoss) { rule.textContent = `${T.rule}: ${T["b_" + boss()]}${S.ruleOff ? " — " + T.off : ""}`; rule.classList.toggle("is-off", S.ruleOff); }
    renderHp(true);
    if (enter && !reduce) bug.animate([{ transform: "translateY(-60px) scale(.4)", opacity: 0 }, { transform: isBoss ? "scale(1.12)" : "none", opacity: 1 }], { duration: 650, easing: "cubic-bezier(.2,1.4,.4,1)" });
  }
  function renderHp(instant) {
    const pct = Math.max(0, S.hp) / S.max * 100;
    const bar = $("#dkHpBar"), lag = $("#dkHpLag");
    if (instant) { lag.style.transition = "none"; lag.style.width = pct + "%"; void lag.offsetWidth; lag.style.transition = ""; }
    bar.style.width = pct + "%";
    lag.style.width = pct + "%";
    $("#dkHpText").textContent = `${Math.max(0, Math.ceil(S.hp))} / ${S.max}`;
  }

  function renderMods() {
    const box = $("#dkMods");
    box.innerHTML = S.mods.length === 0 ? `<div class="empty">${esc(T.noMods)}</div>`
      : S.mods.map(m => `<div class="dk-mod" data-mod="${m}" data-desc="${esc(T["m_" + m][1])}"><i data-lucide="${MODS[m].icon}" class="icon"></i>${esc(T["m_" + m][0])}</div>`).join("");
    icons();
  }

  function renderHand(freshIds = []) {
    const hand = $("#dkHand");
    const n = S.hand.length;
    hand.innerHTML = S.hand.map((c, i) => {
      const order = S.picked.indexOf(c.id);
      return `<button type="button" class="dk-card k-${CARDS[c.name].k} ${order >= 0 ? "is-picked" : ""}" data-id="${c.id}" style="--rot:${((i - (n - 1) / 2) * 3).toFixed(1)}deg" aria-pressed="${order >= 0}">
        ${cardEl(c.name, order >= 0 ? `<span class="cd-order">${order + 1}</span>` : "")}</button>`;
    }).join("");
    if (freshIds.length && !reduce) {
      const pile = $("#dkPile").getBoundingClientRect();
      freshIds.forEach((id, k) => {
        const el = hand.querySelector(`[data-id="${id}"]`); if (!el) return;
        const r = el.getBoundingClientRect();
        el.animate([
          { transform: `translate(${pile.left - r.left}px, ${pile.top - r.top}px) rotate(-30deg) scale(.55)`, opacity: 0 },
          { opacity: 1, offset: .3 },
          { transform: getComputedStyle(el).transform === "none" ? "none" : getComputedStyle(el).transform },
        ], { duration: 420, delay: k * 70, easing: "cubic-bezier(.2,.8,.2,1)", fill: "backwards" });
      });
    }
    updateButtons();
  }

  function updateButtons() {
    $("#dkPlay").disabled = S.busy || S.picked.length === 0;
    $("#dkDiscard").disabled = S.busy || S.picked.length === 0 || S.discards === 0;
    $("#dkSort").disabled = S.busy;
    const seq = pickedNames();
    if (!S.busy) {
      // live preview of what the query would be
      if (seq.length) {
        const ev = evaluate(seq);
        $("#dkQuery").innerHTML = seq.map(n => `<span class="q-word" style="--c:var(--k-${CARDS[n].k})">${esc(n)}</span>`).join("");
        const combo = $("#dkCombo");
        combo.textContent = T["c_" + ev.key] || ev.key;
        combo.className = "dk-combo " + (ev.key === "invalid" || ev.disaster ? "is-bad" : ev.key === "single" ? "" : "is-good");
        $("#dkChips").textContent = chipsOf(seq).total;
        $("#dkMult").textContent = ev.mult;
        $("#dkTip").textContent = ev.err || "";
      } else clearBoard();
    }
  }
  function clearBoard() {
    $("#dkQuery").innerHTML = ""; $("#dkCombo").textContent = ""; $("#dkCombo").className = "dk-combo";
    $("#dkChips").textContent = "0"; $("#dkMult").textContent = "0"; $("#dkTip").textContent = "";
  }

  function renderAll(enter) { renderTop(); renderEnemy(enter); renderMods(); renderHand(enter ? S.hand.map(c => c.id) : []); clearBoard(); }

  const pickedNames = () => S.picked.map(id => S.hand.find(c => c.id === id)?.name).filter(Boolean);
  function chipsOf(seq) {
    const per = seq.map(n => (n === "WHERE" && ruleOn("noWhere")) ? 0 : CARDS[n].chips);
    return { per, total: per.reduce((a, b) => a + b, 0) };
  }

  // ------------------------------------------------------------------ kitten, icons, fx

  let sayTimer;
  function say(key, text) {
    const b = $("#dkSay"); if (!b) return;
    b.textContent = text || T[key] || "";
    b.classList.add("is-on");
    clearTimeout(sayTimer); sayTimer = setTimeout(() => b.classList.remove("is-on"), 2600);
    const cat = $("#dkKitten svg");
    if (cat && !reduce) cat.animate([{ transform: "none" }, { transform: "translateY(-10px) rotate(-4deg)" }, { transform: "none" }], { duration: 420 });
  }
  const icons = () => { if (window.lucide) window.lucide.createIcons(); };
  const pop = (el, scale = 1.25) => { if (!reduce && el) el.animate([{ transform: "scale(1)" }, { transform: `scale(${scale})` }, { transform: "scale(1)" }], { duration: 260, easing: "cubic-bezier(.2,1.6,.4,1)" }); };
  function shake() { if (reduce) return; root.classList.remove("is-shake"); void root.offsetWidth; root.classList.add("is-shake"); }

  async function countTo(el, from, to, ms) {
    if (reduce || from === to) { el.textContent = to; return; }
    const t0 = performance.now();
    await new Promise(res => {
      const step = t => { const k = Math.min(1, (t - t0) / ms); el.textContent = Math.round(from + (to - from) * (1 - Math.pow(1 - k, 3))); k < 1 ? requestAnimationFrame(step) : res(); };
      requestAnimationFrame(step);
    });
  }
  function floatText(text, x, y, color = "#fff", size = 22) {
    if (reduce) return;
    const d = document.createElement("div");
    d.className = "dk-dmg"; d.textContent = text; d.style.fontSize = size + "px"; d.style.color = color;
    d.style.left = x + "px"; d.style.top = y + "px"; root.appendChild(d);
    d.animate([{ transform: "translate(-50%, 0) scale(.6)", opacity: 0 }, { transform: "translate(-50%, -30px) scale(1.1)", opacity: 1, offset: .25 }, { transform: "translate(-50%, -70px) scale(1)", opacity: 0 }], { duration: 900, easing: "ease-out" }).onfinish = () => d.remove();
  }

  // canvas particles
  const fx = $("#dkFx"), ctx = fx.getContext("2d");
  let parts = [], running = false;
  function resize() { fx.width = innerWidth * devicePixelRatio; fx.height = innerHeight * devicePixelRatio; ctx.setTransform(devicePixelRatio, 0, 0, devicePixelRatio, 0, 0); }
  addEventListener("resize", resize); resize();
  function burst(x, y, colors, n = 40, speed = 7, gravity = .25) {
    if (reduce) return;
    for (let i = 0; i < n; i++) {
      const a = Math.random() * Math.PI * 2, v = speed * (.3 + Math.random());
      parts.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v - speed * .4, g: gravity, life: 1, size: 3 + Math.random() * 5, c: colors[rnd(colors.length)], sq: Math.random() < .5 });
    }
    if (!running) { running = true; requestAnimationFrame(tick); }
  }
  function tick() {
    ctx.clearRect(0, 0, fx.width, fx.height);
    parts = parts.filter(p => p.life > 0);
    for (const p of parts) {
      p.vy += p.g; p.x += p.vx; p.y += p.vy; p.vx *= .985; p.life -= .016;
      ctx.globalAlpha = Math.max(0, p.life); ctx.fillStyle = p.c;
      if (p.sq) ctx.fillRect(p.x, p.y, p.size, p.size); else { ctx.beginPath(); ctx.arc(p.x, p.y, p.size / 2, 0, 7); ctx.fill(); }
    }
    ctx.globalAlpha = 1;
    if (parts.length) requestAnimationFrame(tick); else running = false;
  }
  const center = el => { const r = el.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 }; };

  // ------------------------------------------------------------------ playing a hand

  async function play() {
    if (S.busy || !S.picked.length) return;
    S.busy = true; updateButtons();
    const ids = S.picked.slice();
    const seq = pickedNames();
    const ev = evaluate(seq);
    const { per } = chipsOf(seq);
    const hand = $("#dkHand");

    // cards leave the hand
    const leaving = ids.map(id => hand.querySelector(`[data-id="${id}"]`)).filter(Boolean);
    await Promise.all(leaving.map((el, i) => reduce ? null : el.animate([{ transform: getComputedStyle(el).transform, opacity: 1 }, { transform: "translateY(-160px) scale(.7)", opacity: 0 }], { duration: 300, delay: i * 50, easing: "ease-in", fill: "forwards" }).finished));

    // the query is typed word by word, each word adds its chips
    const q = $("#dkQuery"), chipsEl = $("#dkChips"), multEl = $("#dkMult"), combo = $("#dkCombo"), tip = $("#dkTip");
    q.innerHTML = ""; combo.textContent = ""; combo.className = "dk-combo"; tip.textContent = "";
    chipsEl.textContent = "0"; multEl.textContent = "0";
    let chips = 0;
    for (let i = 0; i < seq.length; i++) {
      const w = document.createElement("span");
      w.className = "q-word"; w.style.setProperty("--c", `var(--k-${CARDS[seq[i]].k})`); w.textContent = seq[i];
      q.appendChild(w);
      if (!reduce) w.animate([{ transform: "translateY(18px) scale(.6)", opacity: 0 }, { transform: "none", opacity: 1 }], { duration: 220, easing: "cubic-bezier(.2,1.5,.4,1)" });
      chips += per[i];
      chipsEl.textContent = chips; pop(chipsEl, 1.15);
      const c = center(w); floatText(per[i] ? "+" + per[i] : "0", c.x, c.y - 24, per[i] ? "#93c5fd" : "#fca5a5", 18);
      await wait(170);
    }

    // combo
    combo.textContent = T["c_" + ev.key] || ev.key;
    combo.className = "dk-combo " + (ev.key === "invalid" || ev.disaster ? "is-bad" : ev.key === "single" ? "" : "is-good");
    pop(combo, 1.3);
    let mult = ev.mult;
    await countTo(multEl, 0, mult, 300);
    if (!["single", "invalid"].includes(ev.key) && !S.learned.has(ev.key)) {
      S.learned.add(ev.key);
      if (!ev.disaster) { const c = center(combo); floatText(T.newCombo, c.x, c.y - 30, "#fde68a", 20); burst(c.x, c.y, ["#fde68a", "#f472b6", "#a78bfa"], 30, 5); }
    }
    tip.textContent = ev.err || T["t_" + ev.key] || "";

    // disasters: UPDATE / DELETE without WHERE
    if (ev.disaster) {
      if (has("backup")) {
        S.mods.splice(S.mods.indexOf("backup"), 1); renderMods();
        say("k_saved"); mult = 1; multEl.textContent = 1;
      } else {
        shake(); say("k_disaster");
        const c = center(q); burst(c.x, c.y, ["#ef4444", "#f97316", "#111"], 60, 9);
        await wait(1100);
        // UPDATE without WHERE costs this hand; DELETE without WHERE also the next one
        return endHand(ids, ev.disaster === "delete" ? 2 : 1);
      }
    } else if (ev.key === "invalid") { say("k_err"); }

    // modifiers fire one by one
    const fire = async (m, fn) => {
      if (!has(m)) return;
      const before = { chips, mult };
      fn();
      if (before.chips === chips && before.mult === mult) return;
      const el = $(`#dkMods [data-mod="${m}"]`); if (el) { el.classList.remove("is-pulse"); void el.offsetWidth; el.classList.add("is-pulse"); }
      if (chips !== before.chips) { await countTo(chipsEl, before.chips, chips, 220); pop(chipsEl); }
      if (mult !== before.mult) { await countTo(multEl, before.mult, Math.round(mult * 10) / 10, 220); pop(multEl); }
      await wait(120);
    };
    await fire("cache", () => { chips += 12 * seq.length; });
    await fire("index", () => { if (seq.includes("WHERE")) mult += 4; });
    await fire("optim", () => { mult += (seq.includes("ORDER BY") ? 2 : 0) + (seq.includes("LIMIT") ? 2 : 0); });
    await fire("long", () => { if (seq.length === 6) mult += 5; });
    await fire("intern", () => { mult += S.floor - 1; });
    await fire("norm", () => { if (seq.includes("JOIN")) mult *= 2; });
    await fire("aggr", () => { if (seq.includes("GROUP BY")) mult *= 1.5; });
    await fire("proc", () => { if (S.played === 0) mult *= 2; });

    // smash: chips × mult → damage flies to the bug
    let dmg = Math.round(chips * mult);
    if (!reduce) {
      const a = chipsEl.animate([{ transform: "none" }, { transform: "translateX(40px) scale(1.15)" }, { transform: "none" }], { duration: 300, easing: "ease-in" });
      multEl.animate([{ transform: "none" }, { transform: "translateX(-40px) scale(1.15)" }, { transform: "none" }], { duration: 300, easing: "ease-in" });
      await a.finished;
    }
    const sc = center($(".dk-score"));
    burst(sc.x, sc.y, ["#60a5fa", "#f87171", "#fde68a", "#fff"], Math.min(120, 20 + dmg / 15), 6 + Math.min(8, dmg / 300));
    if (dmg >= S.max * .5 && dmg > 60) { shake(); say("k_big"); }
    const bug = $("#dkBug"), bc = center(bug);
    if (!reduce) {
      const d = document.createElement("div");
      d.className = "dk-dmg"; d.textContent = dmg; root.appendChild(d);
      d.style.left = sc.x + "px"; d.style.top = sc.y + "px";
      await d.animate([
        { transform: "translate(-50%, -50%) scale(.5)", opacity: 0 },
        { transform: "translate(-50%, -50%) scale(1.5)", opacity: 1, offset: .3 },
        { transform: `translate(calc(-50% + ${bc.x - sc.x}px), calc(-50% + ${bc.y - sc.y}px)) scale(.9)`, opacity: 1 },
      ], { duration: 650, easing: "cubic-bezier(.5,0,.75,0)" }).finished;
      d.remove();
    }
    if (dmg > S.bestQuery.dmg) S.bestQuery = { dmg, text: seq.join(" ") };
    await hit(dmg);
    return endHand(ids, 1);
  }

  async function hit(dmg) {
    const bug = $("#dkBug"), bc = center(bug);
    S.hp -= dmg;
    bug.classList.add("is-hit");
    if (!reduce) bug.animate([{ transform: bug.style.transform || "none" }, { transform: "translateX(14px) rotate(6deg)" }, { transform: "translateX(-10px) rotate(-4deg)" }, { transform: bug.style.transform || "none" }], { duration: 320 });
    burst(bc.x, bc.y, [BUG_COLORS[S.floor - 1], "#fff", "#fde68a"], 26, 6);
    renderHp(false);
    await wait(180); bug.classList.remove("is-hit");
    await wait(250);
  }

  /** cost = hands this play used up (1, or 2 for DELETE without WHERE). */
  async function endHand(ids, cost) {
    S.played++;
    S.hand = S.hand.filter(c => !ids.includes(c.id));
    S.picked = [];
    S.hands = Math.max(0, S.hands - cost);

    if (S.hp <= 0) return floorCleared();
    if (ruleOn("grow")) { const add = Math.round(S.max * .08); S.max += add; S.hp += add; renderHp(false); }
    if (S.hands <= 0) { await wait(400); return gameOver(false); }
    const fresh = drawUp();
    S.busy = false;
    renderTop(); clearBoard(); renderHand(fresh);
  }

  async function discard() {
    if (S.busy || !S.picked.length || S.discards <= 0) return;
    S.busy = true; updateButtons();
    const hand = $("#dkHand");
    await Promise.all(S.picked.map((id, i) => {
      const el = hand.querySelector(`[data-id="${id}"]`);
      return el && !reduce ? el.animate([{ transform: getComputedStyle(el).transform, opacity: 1 }, { transform: "translateY(120px) rotate(25deg)", opacity: 0 }], { duration: 260, delay: i * 40, fill: "forwards" }).finished : null;
    }));
    S.hand = S.hand.filter(c => !S.picked.includes(c.id));
    S.picked = [];
    S.discards--;
    const fresh = drawUp();
    S.busy = false;
    renderTop(); renderHand(fresh);
  }

  // ------------------------------------------------------------------ between floors

  async function floorCleared() {
    const bug = $("#dkBug"), bc = center(bug);
    burst(bc.x, bc.y, [BUG_COLORS[S.floor - 1], "#fff", "#fde68a", "#f472b6"], 140, 11, .3);
    if (!reduce) await bug.animate([{ transform: bug.style.transform || "none", opacity: 1, filter: "none" }, { transform: "scale(1.3) rotate(8deg)", opacity: 0, filter: "blur(6px) brightness(3)" }], { duration: 500, fill: "forwards" }).finished;
    say("k_win");
    if (S.floor === FLOORS) { await wait(500); return gameOver(true); }
    const base = boss() ? 5 : 3, left = S.hands, interest = Math.min(3, Math.floor(S.coins / 5));
    S.coins += base + left + interest;
    await wait(500);
    S.busy = false;
    shop({ base, left, interest });
  }

  function overlay(html) {
    const o = $("#dkOverlay"), p = $("#dkPanel");
    p.innerHTML = html; o.hidden = false; icons();
    if (!reduce) p.animate([{ transform: "translateY(24px) scale(.96)", opacity: 0 }, { transform: "none", opacity: 1 }], { duration: 320, easing: "cubic-bezier(.2,1.2,.4,1)" });
    p.querySelector("button")?.focus();
  }
  const closeOverlay = () => { $("#dkOverlay").hidden = true; };

  let offers = [];
  function rollOffers() {
    const free = Object.keys(MODS).filter(m => !S.mods.includes(m));
    offers = [
      ...shuffle(free).slice(0, 3).map(m => ({ type: "mod", id: m, price: MODS[m].price })),
      ...shuffle(SHOP_CARDS).slice(0, 2).map(c => ({ type: "card", id: c, price: 3 })),
    ];
  }
  function shop(reward) {
    rollOffers();
    renderShop(reward);
  }
  function renderShop(reward, removing) {
    const offerHtml = offers.map((o, i) => {
      const sold = o.sold;
      const body = o.type === "mod"
        ? `<div class="dk-mod"><i data-lucide="${MODS[o.id].icon}" class="icon"></i>${esc(T["m_" + o.id][0])}</div><small>${esc(T["m_" + o.id][1])}</small>`
        : `<span class="dk-card k-${CARDS[o.id].k}">${cardEl(o.id)}</span><small>${esc(T.addCard)}</small>`;
      const can = !sold && S.coins >= o.price && !(o.type === "mod" && S.mods.length >= MAX_MODS);
      return `<div class="dk-offer ${sold ? "is-sold" : ""}">${body}<button class="btn btn-primary btn-sm" type="button" data-buy="${i}" ${can ? "" : "disabled"}>${sold ? esc(T.sold) : `${esc(T.buy)} · <span class="price">${o.price}</span>`}</button>
        ${o.type === "mod" && !sold && S.mods.length >= MAX_MODS ? `<small>${esc(T.full)}</small>` : ""}</div>`;
    }).join("");
    const deckHtml = removing ? `<p>${esc(T.removePick)}</p><div class="dk-deck-list">${S.deck.map((c, i) => `<button type="button" class="dk-card k-${CARDS[c].k}" data-remove="${i}">${cardEl(c)}</button>`).join("")}</div>` : "";
    overlay(`
      <h2>${esc(T.cleared)}</h2>
      ${reward ? `<div class="dk-reward"><div><span>${esc(T.reward)}</span><b>+${reward.base}</b></div><div><span>${esc(T.leftHands)}</span><b>+${reward.left}</b></div><div><span>${esc(T.interest)}</span><b>+${reward.interest}</b></div></div>` : ""}
      <h2 style="font-size:22px;margin-top:14px">${esc(T.shop)} · <span style="color:var(--gold)">${S.coins} 🪙</span></h2>
      <p>${esc(T.shopSub)}</p>
      <div class="dk-shop">${offerHtml}</div>
      ${deckHtml}
      <div class="btn-row">
        <button class="btn btn-outline" type="button" data-reroll ${S.coins >= 2 ? "" : "disabled"}>${esc(T.reroll)} · 2</button>
        <button class="btn btn-outline" type="button" data-removeopen ${S.coins >= 3 && S.deck.length > 12 && !removing ? "" : "disabled"}>${esc(T.removeCard)} · 3</button>
        <button class="btn btn-primary btn-lg" type="button" data-next>${esc(T.next)} →</button>
      </div>`);
    $("#dkPanel").onclick = e => {
      const b = e.target.closest("button"); if (!b || b.disabled) return;
      if (b.dataset.buy !== undefined) {
        const o = offers[+b.dataset.buy];
        S.coins -= o.price; o.sold = true;
        if (o.type === "mod") S.mods.push(o.id); else S.deck.push(o.id);
        renderMods(); renderTop();
        const c = center(b); burst(c.x, c.y, ["#fde68a", "#fbbf24", "#fff"], 24, 5);
        renderShop(null, removing);
      } else if (b.dataset.reroll !== undefined) { S.coins -= 2; rollOffers(); renderShop(null, removing); }
      else if (b.dataset.removeopen !== undefined) renderShop(null, true);
      else if (b.dataset.remove !== undefined) { S.deck.splice(+b.dataset.remove, 1); S.coins -= 3; renderShop(null, false); }
      else if (b.dataset.next !== undefined) nextFloor();
    };
  }

  function nextFloor() {
    S.floor++;
    S.ruleOff = false;
    closeOverlay();
    if (boss() && questions.length) return trap();
    startFloor();
  }

  function trap() {
    const q = questions.splice(rnd(questions.length), 1)[0];
    overlay(`<div class="dk-big">🪤</div><h2>${esc(T.trap)}</h2><p>${esc(T.trapSub)}</p>
      <p style="color:#fecaca">${esc(T.rule)}: ${esc(T["b_" + boss()])}</p>
      <div class="dk-q">${esc(q.q)}</div>
      <div class="dk-answers">${q.o.map((o, i) => `<button type="button" data-ans="${i}">${esc(o)}</button>`).join("")}</div>
      <div id="dkTrapRes"></div>`);
    $("#dkPanel").onclick = e => {
      const b = e.target.closest("[data-ans]"); if (!b) return;
      const ok = +b.dataset.ans === q.a;
      $("#dkPanel").querySelectorAll("[data-ans]").forEach(x => { x.disabled = true; if (+x.dataset.ans === q.a) x.classList.add("is-right"); });
      if (!ok) b.classList.add("is-wrong");
      S.ruleOff = ok;
      const c = center(b);
      if (ok) burst(c.x, c.y, ["#22c55e", "#86efac", "#fff"], 50, 7); else shake();
      $("#dkTrapRes").innerHTML = `<p style="margin-top:14px;color:${ok ? "#86efac" : "#fca5a5"}"><b>${esc(ok ? T.trapOk : T.trapBad)}</b></p>
        ${q.e ? `<p>${esc(q.e)}</p>` : ""}<div class="btn-row"><button class="btn btn-primary btn-lg" type="button" data-go>${esc(T.fight)} ⚔</button></div>`;
      $("#dkPanel").onclick = ev => { if (ev.target.closest("[data-go]")) { closeOverlay(); startFloor(); } };
    };
  }

  // ------------------------------------------------------------------ start / end

  function bestRecord() { try { return JSON.parse(localStorage.getItem("edu_deck_best") || "null"); } catch { return null; } }
  function saveBest(floors, dmg) {
    const b = bestRecord() || { floors: 0, dmg: 0 };
    localStorage.setItem("edu_deck_best", JSON.stringify({ floors: Math.max(b.floors, floors), dmg: Math.max(b.dmg, dmg) }));
  }

  function intro() {
    const b = bestRecord();
    overlay(`<div class="dk-big">🃏</div><h2>${esc(T.title)}</h2><p>${esc(T.intro)}</p>
      <ul>${(T.rules || []).map(r => `<li>${esc(r)}</li>`).join("")}</ul>
      ${b ? `<p>${esc(T.best)}: ${esc(T.floors)} <b>${b.floors}</b> · ${esc(T.bestQuery)} <b>${b.dmg}</b></p>` : ""}
      <div class="btn-row"><button class="btn btn-primary btn-lg" type="button" data-start>${esc(T.start)}</button></div>`);
    $("#dkPanel").onclick = e => { if (e.target.closest("[data-start]")) { closeOverlay(); newRun(); startFloor(); } };
  }

  function gameOver(won) {
    S.busy = true;
    const floors = won ? FLOORS : S.floor - 1;
    saveBest(floors, S.bestQuery.dmg);
    if (won) { const c = { x: innerWidth / 2, y: innerHeight / 3 }; burst(c.x, c.y, ["#fde68a", "#f472b6", "#a78bfa", "#60a5fa", "#22c55e"], 200, 14, .2); }
    overlay(`<div class="dk-big">${won ? "🏆" : "🐞"}</div><h2>${esc(won ? T.win : T.lose)}</h2>
      <div class="dk-reward">
        <div><span>${esc(T.floors)}</span><b>${floors} / ${FLOORS}</b></div>
        <div><span>${esc(T.bestQuery)}</span><b>${S.bestQuery.dmg}</b></div>
        <div><span>${esc(T.learned)}</span><b>${S.learned.size}</b></div>
      </div>
      ${S.bestQuery.text ? `<p style="font-family:var(--font-mono)">${esc(S.bestQuery.text)}</p>` : ""}
      <div class="btn-row"><a class="btn btn-outline" href="/Games">${esc(T.toZone)}</a><button class="btn btn-primary btn-lg" type="button" data-again>${esc(T.again)}</button></div>`);
    $("#dkPanel").onclick = e => { if (e.target.closest("[data-again]")) { closeOverlay(); newRun(); startFloor(); } };
  }

  // ------------------------------------------------------------------ input

  $("#dkHand").addEventListener("click", e => {
    const b = e.target.closest(".dk-card"); if (!b || S.busy) return;
    const id = b.dataset.id, i = S.picked.indexOf(id);
    if (i >= 0) S.picked.splice(i, 1);
    else if (S.picked.length < MAX_PICK) S.picked.push(id);
    else { pop(b, 1.05); return; }
    renderHand();
  });
  $("#dkPlay").addEventListener("click", () => { if (!S.picked.length) return say(null, T.needCards); play(); });
  $("#dkDiscard").addEventListener("click", () => { if (S.discards <= 0) return say(null, T.noDiscards); discard(); });
  $("#dkSort").addEventListener("click", () => { S.hand.sort((a, b) => CARDS[a.name].rank - CARDS[b.name].rank); renderHand(); });
  document.addEventListener("keydown", e => {
    if (!$("#dkOverlay").hidden || S.busy) return;
    if (e.key === "Enter") { e.preventDefault(); $("#dkPlay").click(); }
    if (/^[1-8]$/.test(e.key)) { const c = S.hand[+e.key - 1]; if (c) $(`#dkHand [data-id="${c.id}"]`)?.click(); }
  });

  root.querySelectorAll("[data-t]").forEach(el => { el.textContent = T[el.dataset.t] || el.textContent; });
  newRun();
  renderTop();
  intro();
})();
