/* ==========================================================================
   EDU AI — game engine shared by every game in /Games
   - rounds on the server: /Games/Start opens a round, /Games/Finish stores it and returns the XP
     the server computed (Services/GameService.cs); the browser keeps only a cache of records / stars
   - HUD (score, combo, lives, timer, progress), countdown timer
   - sound effects (Web Audio, off by default), owl reactions, floating points
   - tiny syntax highlighter for code snippets
   - shared result dialog (#gameResult)
   Public API: window.EduGames
   ========================================================================== */
(function () {
  "use strict";
  const LANG = document.documentElement.lang || "ru";
  const T = window.GAME_T || {};
  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => Array.from(r.querySelectorAll(s));

  /** Picks the current language from { ru, kk, en } (falls back to ru). */
  const tr = (o) => o == null ? "" : typeof o === "string" ? o : (o[LANG] ?? o.ru ?? o.en ?? "");
  /** Text of an html snippet (explanations stored in the round history are plain text). */
  const plain = (h) => { const d = document.createElement("div"); d.innerHTML = String(h ?? ""); return d.textContent.trim(); };
  const esc = (s) => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

  /* ---------- Randomness ---------- */
  const rnd = (n) => Math.floor(Math.random() * n);
  const shuffle = (a) => { a = a.slice(); for (let i = a.length - 1; i > 0; i--) { const j = rnd(i + 1); [a[i], a[j]] = [a[j], a[i]]; } return a; };
  const sample = (a, n) => shuffle(a).slice(0, n);
  /** Deterministic generator — the same "daily" content for everyone. */
  function seeded(seed) { let s = (seed >>> 0) || 1; return () => { s = (Math.imul(s, 1664525) + 1013904223) >>> 0; return s / 4294967296; }; }
  const todayKey = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`; };
  const dayNumber = () => Math.floor((Date.parse(todayKey()) - Date.parse("2026-01-01")) / 86400000);

  /* ---------- Progress & XP economy (per browser until the backend stores it) ---------- */
  const KEY = "edu_games_v1", CAP = 300;
  function load() {
    let s; try { s = JSON.parse(localStorage.getItem(KEY)) || {}; } catch { s = {}; }
    s.best ??= {}; s.stars ??= {}; s.totals ??= {}; s.kodl ??= {}; s.games ??= 0;
    if (s.day !== todayKey()) { s.day = todayKey(); s.xpToday = 0; s.plays = {}; s.wins = {}; }
    return s;
  }
  const save = (s) => { try { localStorage.setItem(KEY, JSON.stringify(s)); } catch { } };

  /* ---------- Rounds on the server ---------- */
  const gameId = () => document.querySelector("[data-game]")?.dataset.game;
  const token = () => document.querySelector("input[name=__RequestVerificationToken]")?.value || "";
  const VERSION = "3d-1";
  let round = null;   // Promise<{ sessionId, … } | null> of the open round (match-3 also gets its level and seed)

  async function post(url, body, json = false) {
    const r = await fetch(url, {
      method: "POST", credentials: "same-origin",
      headers: json ? { "Content-Type": "application/json", RequestVerificationToken: token() } : { RequestVerificationToken: token() },
      body: json ? JSON.stringify(body) : body,
    });
    return { ok: r.ok, status: r.status, data: await r.json().catch(() => null) };
  }
  /** Opens a round on the server (the server's clock times it). Called on Start, "Play again" and after every finish. */
  function beginRound(extra) {
    const id = gameId(); if (!id) return;
    const mode = [...$$("[data-opt-group] [data-opt].active").map(b => b.dataset.opt), ...(extra ? [extra] : [])].join(",");
    const f = new FormData(); f.set("mode", mode);
    round = post(`/Games/Start/${encodeURIComponent(id)}`, f).then(r => r.data?.ok ? r.data : null).catch(() => null);
    return round;
  }
  /** Old browser records → server, once (records and stars only, never XP). */
  function importOnce() {
    try {
      if (localStorage.getItem("edu_games_imported") === "1") return;
      const s = load();
      const stars = Object.fromEntries(Object.entries(s.stars || {}).map(([k, v]) => [k, Math.max(0, ...Object.values(v || {}))]));
      if (!Object.keys(s.best || {}).length && !Object.keys(stars).length) { localStorage.setItem("edu_games_imported", "1"); return; }
      post("/Games/Import", { best: s.best || {}, stars }, true).then(r => { if (r.ok) localStorage.setItem("edu_games_imported", "1"); });
    } catch { }
  }

  function setBest(id, score) { const s = load(); if (score > (s.best[id] || 0)) { s.best[id] = score; save(s); return true; } return false; }
  function setStars(id, level, stars) { const s = load(); s.stars[id] ??= {}; if ((s.stars[id][level] || 0) < stars) { s.stars[id][level] = stars; save(s); } }
  function getStars(id) { return load().stars[id] || {}; }
  function patch(fn) { const s = load(); fn(s); save(s); return s; }

  /* ---------- Sound (Web Audio, off by default) ---------- */
  const SOUND_KEY = "edu_games_sound";
  // effects go through EduAudio (js/audio.js): one mixer with its own volume; the old key still works without it
  let soundOn = window.EduAudio ? EduAudio.settings.sfx : (() => { try { return localStorage.getItem(SOUND_KEY) === "1"; } catch { return false; } })();
  let actx;
  window.EduAudio?.onChange(c => { soundOn = c.sfx; renderSound(); });
  function tone(freqs, dur = .12, type = "sine", vol = .07) {
    if (!soundOn) return;
    try {
      const out = window.EduAudio ? EduAudio.sfxOut() : null;
      actx = out ? out.context : (actx ?? new (window.AudioContext || window.webkitAudioContext)());
      let t = actx.currentTime;
      freqs.forEach(f => {
        const o = actx.createOscillator(), g = actx.createGain();
        o.type = type; o.frequency.value = f;
        g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.0001, t + dur);
        o.connect(g).connect(out || actx.destination); o.start(t); o.stop(t + dur); t += dur * .75;
      });
    } catch { }
  }
  const sfx = {
    ok: () => tone([660, 880]), bad: () => tone([220, 150], .16, "triangle"), combo: () => tone([660, 880, 1175], .08),
    win: () => tone([523, 659, 784, 1047], .15), lose: () => tone([392, 330, 262], .18, "triangle"), click: () => tone([900], .03, "square", .02),
    coin: () => tone([1319, 1760], .05, "sine", .04),
  };
  function renderSound() {
    $$("[data-game-sound]").forEach(b => {
      b.innerHTML = `<i data-lucide="${soundOn ? "volume-2" : "volume-x"}" class="icon"></i>`;
      b.setAttribute("aria-pressed", soundOn);
    });
    const music = window.EduAudio?.settings, game = document.querySelector("[data-game]")?.dataset.game;
    $$("[data-game-music]").forEach(b => {
      const on = !!music && music.music && !(game && music.off[game]);
      b.innerHTML = `<i data-lucide="${on ? "music" : "music-2"}" class="icon"></i>`;
      b.classList.toggle("is-off", !on);
      b.setAttribute("aria-pressed", on);
    });
    window.eduIcons?.();
  }
  document.addEventListener("click", e => {
    if (e.target.closest("[data-game-music]") && window.EduAudio) {
      const game = document.querySelector("[data-game]")?.dataset.game, s = EduAudio.settings;
      if (!s.music) { EduAudio.set({ music: true }); if (game && s.off[game]) EduAudio.toggleGame(game); }
      else if (game) EduAudio.toggleGame(game);   // music stays on elsewhere, off for this game
      else EduAudio.toggleMusic();
      renderSound(); return;
    }
    if (!e.target.closest("[data-game-sound]")) return;
    if (window.EduAudio) { EduAudio.toggleSfx(); soundOn = EduAudio.settings.sfx; }
    else { soundOn = !soundOn; try { localStorage.setItem(SOUND_KEY, soundOn ? "1" : "0"); } catch { } }
    renderSound(); sfx.ok();
  });

  /* ---------- Event bus: every game event is also announced for the 3D scene (js/games/games3d.js) ---------- */
  /** emit("good" | "bad" | "progress" | "score" | "combo" | "lives" | "start" | "finish" | any game-specific type, data) */
  const emit = (type, data = {}) => document.dispatchEvent(new CustomEvent("edu:game", { detail: { type, game: document.querySelector("[data-game]")?.dataset.game, ...data } }));

  /* ---------- HUD ---------- */
  const hudEl = (k) => $(`[data-hud="${k}"]`);
  const hud = {
    score(v) { emit("score", { value: v }); const el = hudEl("score"); if (!el) return; el.hidden = false; const b = el.querySelector("b"); b.textContent = v; b.classList.remove("pop"); void b.offsetWidth; b.classList.add("pop"); },
    combo(v) { emit("combo", { value: v }); const el = hudEl("combo"); if (!el) return; el.hidden = v < 2; el.querySelector("b").textContent = "×" + v; el.classList.toggle("hot", v >= 4); },
    lives(n, max) { emit("lives", { value: n, max }); const el = hudEl("lives"); if (!el) return; el.hidden = false; el.innerHTML = Array.from({ length: max }, (_, i) => `<span class="heart ${i < n ? "" : "lost"}">♥</span>`).join(""); },
    timer(left, total) {
      emit("timer", { value: left, max: total });
      const el = hudEl("timer"); if (!el) return; el.hidden = false;
      el.querySelector("b").textContent = left >= 60 ? `${Math.floor(left / 60)}:${String(left % 60).padStart(2, "0")}` : left;
      el.classList.toggle("urgent", left <= Math.min(10, Math.ceil(total * .25)));
      el.style.setProperty("--t", Math.max(0, left / total * 100) + "%");
    },
    progress(i, n) { emit("progress", { value: i, max: n }); const el = hudEl("progress"); if (!el) return; el.hidden = false; el.querySelector("b").textContent = `${Math.min(i, n)}/${n}`; },
    hideAll() { $$("[data-hud]").forEach(e => e.hidden = true); },
  };

  /* ---------- Play mode: Easy / Normal / Hard (chips "lvl-*" on every intro screen) ----------
     The server multiplies XP by ×1 / ×1.5 / ×2 (Services/GameXp.cs); here the mode changes the game itself:
     more time and an extra hint when easy, less time and half the hints when hard. Remembered per browser. */
  const LVL_KEY = "edu_games_lvl";
  const level = () => (option("lvl") || "lvl-easy").slice(4);
  const timeScale = () => ({ easy: 1.25, normal: 1, hard: .75 })[level()] ?? 1;
  const scaleTime = (s) => Math.max(5, Math.round(s * timeScale()));
  function restoreLevel() {
    let saved = null; try { saved = localStorage.getItem(LVL_KEY); } catch { }
    const b = saved && $(`[data-opt-group="lvl"] [data-opt="lvl-${saved}"]`);
    if (b) $$("[data-opt]", b.parentElement).forEach(x => { x.classList.toggle("active", x === b); x.setAttribute("aria-checked", x === b); });
  }
  document.addEventListener("click", e => {
    const b = e.target.closest('[data-opt-group="lvl"] [data-opt]');
    if (b) try { localStorage.setItem(LVL_KEY, b.dataset.opt.slice(4)); } catch { }
  });

  /** Countdown that survives pauses: timer(seconds, onTick(left), onEnd()). The play mode stretches or shortens it. */
  function timer(seconds, onTick, onEnd) {
    seconds = scaleTime(seconds);
    let left = seconds, id = null, paused = false;
    const t = {
      start() { t.stop(); onTick?.(left, seconds); id = setInterval(() => { if (paused) return; left--; onTick?.(left, seconds); if (left <= 0) { t.stop(); onEnd?.(); } }, 1000); return t; },
      stop() { clearInterval(id); id = null; },
      reset(s) { left = seconds = s == null ? seconds : scaleTime(s); },
      add(s) { left = Math.max(0, left + s); onTick?.(left, seconds); if (left <= 0 && id) { t.stop(); onEnd?.(); } },
      pause(p) { paused = p; },
      get left() { return left; },
    };
    return t;
  }

  /* ---------- Owl & feedback ---------- */
  const owlEl = () => $("[data-game-owl]");
  const pick = (a) => a?.length ? a[rnd(a.length)] : "";
  const owl = {
    say(text, ms = 2600) { window.eduOwl?.say(owlEl(), text, ms); },
    good(text) { emit("good"); const o = owlEl(); if (!o) return; o.classList.remove("is-sad"); window.eduOwl?.mood(o, "is-cheer", 1100); if (text !== false) owl.say(text || pick(T.cheers)); },
    bad(text) { emit("bad"); const o = owlEl(); if (!o) return; o.classList.remove("is-cheer"); window.eduOwl?.mood(o, "is-sad", 1600); if (text !== false) owl.say(text || pick(T.oops)); },
    think() { emit("think"); const o = owlEl(); if (o) window.eduOwl?.mood(o, "is-thinking", 1500); },
  };

  /* ---------- Hints: a nudge, never the answer, and only a few of them ---------- */
  /*
     One shared button in the game bar for every game. A game registers what to say with
     hints.setup({ max, perStep, provider }); the provider gets the hint level (1, 2, 3…) and returns
     a nudge — the rule to recall, the half of the board to look at, how many pieces already sit right —
     and NEVER the answer itself. The engine keeps the count: `max` per round, `perStep` per question,
     and the game lowers its own score by hints.used.
  */
  let hintCfg = null, hintUsed = 0, hintStep = 0, hintLevel = 0;
  const hintBtn = () => $("[data-game-hint]");

  function renderHints() {
    const b = hintBtn(); if (!b) return;
    b.hidden = !hintCfg;
    if (!hintCfg) return;
    const left = hintCfg.max - hintUsed;
    b.querySelector("b").textContent = left;
    b.disabled = left <= 0;
    b.classList.toggle("spent", left <= 0);
    b.title = left > 0 ? (T.hintLeft || "").replace("{n}", left) : (T.hintNone || "");
  }
  /** Shows the nudge next to the board and lets the cat read it out. */
  function showHint(text) {
    const box = $("[data-game-hintbox]");
    if (box) {
      box.hidden = false;
      box.innerHTML = `<i data-lucide="lightbulb" class="icon icon-sm"></i> <span>${esc(text)}</span>`;
      box.classList.remove("in"); void box.offsetWidth; box.classList.add("in");
      window.eduIcons?.();
    }
    owl.think(); owl.say(text, 4200); sfx.click();
  }
  function clearHint() { const box = $("[data-game-hintbox]"); if (box) { box.hidden = true; box.innerHTML = ""; } }

  const hints = {
    /** Called by a game on start: max per round, perStep per question (0 = no per-question limit). */
    setup(o) {
      const base = Math.max(0, o.max ?? 3), lv = level();
      hintCfg = { max: lv === "easy" ? base + 1 : lv === "hard" ? Math.floor(base / 2) : base, perStep: o.perStep ?? 1, provider: o.provider }; hintUsed = 0; hintStep = 0; hintLevel = 0; clearHint(); renderHints(); },
    /** A new question / level: the per-question budget and the hint level start over. */
    step() { hintStep = 0; hintLevel = 0; clearHint(); renderHints(); },
    off() { hintCfg = null; clearHint(); renderHints(); },
    get used() { return hintUsed; },
    get left() { return hintCfg ? hintCfg.max - hintUsed : 0; },
    get any() { return hintUsed > 0; },
    /** The button, and games that keep their own hint control. */
    use() {
      if (!hintCfg) return false;
      if (hintCfg.max - hintUsed <= 0) { window.eduToast?.(T.hintNone || "", "lightbulb-off"); return false; }
      if (hintCfg.perStep && hintStep >= hintCfg.perStep) { window.eduToast?.(T.hintStepUsed || "", "lightbulb-off"); return false; }
      const text = hintCfg.provider?.(hintLevel + 1);
      if (!text) { window.eduToast?.(T.hintNone || "", "lightbulb-off"); return false; }
      hintUsed++; hintStep++; hintLevel++;
      renderHints(); showHint(text);
      emit("hint", { used: hintUsed, level: hintLevel });
      return true;
    },
  };
  document.addEventListener("click", e => { if (e.target.closest("[data-game-hint]")) hints.use(); });
  document.addEventListener("keydown", e => {
    if (e.key !== "h" && e.key !== "H") return;
    if (e.ctrlKey || e.altKey || e.metaKey || /^(INPUT|TEXTAREA)$/.test(e.target.tagName) || e.target.isContentEditable) return;
    if (hintCfg && !$("#gameResult")?.classList.contains("open")) { e.preventDefault(); hints.use(); }
  });

  /** "+10" flying up from an element. */
  function floatText(el, text, cls = "") {
    if (!el) return;
    const r = el.getBoundingClientRect(), f = document.createElement("span");
    f.className = "game-float " + cls; f.textContent = text;
    f.style.left = (r.left + r.width / 2) + "px"; f.style.top = (r.top + 4) + "px";
    document.body.appendChild(f); setTimeout(() => f.remove(), 900);
  }
  /** Shake an element (wrong answer). */
  function shake(el) { if (!el) return; el.classList.remove("shake"); void el.offsetWidth; el.classList.add("shake"); }

  /* ---------- Code highlighter (php, js, python, sql) ---------- */
  const KW = {
    php: "function|return|if|else|elseif|foreach|for|while|as|echo|new|class|public|private|protected|static|use|namespace|null|true|false|array|fn|match|throw|try|catch|isset|count|strlen",
    js: "function|return|if|else|for|while|of|in|const|let|var|new|class|this|null|undefined|true|false|await|async|typeof|console|=>",
    python: "def|return|if|elif|else|for|while|in|not|and|or|import|from|as|class|None|True|False|print|len|range|lambda|with|yield",
    sql: "SELECT|FROM|WHERE|JOIN|LEFT|RIGHT|INNER|ON|GROUP|BY|ORDER|HAVING|LIMIT|INSERT|INTO|VALUES|UPDATE|SET|DELETE|AND|OR|NOT|NULL|IS|AS|COUNT|SUM|AVG|MAX|MIN|DISTINCT|LIKE|IN|DESC|ASC",
  };
  function highlight(code, lang = "js") {
    const kw = KW[lang] || KW.js;
    const comment = { sql: String.raw`--[^\n]*`, python: String.raw`#[^\n]*`, php: String.raw`\/\/[^\n]*|#[^\n]*` }[lang] || String.raw`\/\/[^\n]*`;
    const re = new RegExp(String.raw`(${comment})|("(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*'|\x60(?:\\.|[^\x60\\])*\x60)|(\$[A-Za-z_]\w*)|\b(\d+(?:\.\d+)?)\b|(?:^|(?<=[^\w$]))(${kw})(?![\w$])`, lang === "sql" ? "gi" : "g");
    let out = "", last = 0, m;
    while ((m = re.exec(code))) {
      if (!m[0]) { re.lastIndex++; continue; }
      out += esc(code.slice(last, m.index));
      const [tok, com, str, vr, num, k] = m;
      if (com) out += `<span class="tk-com">${esc(tok)}</span>`;
      else if (str) out += `<span class="tk-str">${esc(tok)}</span>`;
      else if (vr) out += `<span class="tk-var">${esc(tok)}</span>`;
      else if (num) out += `<span class="tk-num">${esc(tok)}</span>`;
      else if (k) out += `<span class="tk-kw">${esc(tok)}</span>`;
      else out += esc(tok);
      last = m.index + tok.length;
    }
    return out + esc(code.slice(last));
  }

  /* ---------- Result dialog ---------- */
  let againFn = null, lastSteps = [];
  /**
   * Ends a round. o: { win, base, perfect, score, stars, title, text, stats[], review[] (html), steps[] }.
   * steps: [{ q, answer, right, ok, explain, ms }] — stored on the server and shown as the review with
   * "Ask AI" and "To flashcards" on every missed one. XP comes back from the server.
   */
  function finish(id, o) {
    const m = $("#gameResult");
    if (m?.classList.contains("open")) return Promise.resolve(null);   // a double "Next" must not end the round twice
    emit("finish", { win: o.win !== false, stars: o.stars ?? 0, over: !!o.over });
    hints.off();
    const stars = Math.max(0, Math.min(3, o.stars ?? 0));
    const steps = (o.steps || []).map(x => ({
      q: String(x.q ?? ""), answer: x.answer == null ? "" : String(x.answer), right: x.right == null ? "" : String(x.right),
      ok: !!x.ok, explain: x.explain == null ? "" : String(x.explain), ms: Math.round(x.ms || 0),
    }));
    lastSteps = steps;
    if (o.score != null) setBest(id, o.score);
    if (m) {
      m.classList.toggle("is-over", !!o.over);
      m.querySelector("[data-r-over]").hidden = !o.over;
      m.querySelector("[data-r-stars]").innerHTML = [0, 1, 2].map(i => `<span class="r-star ${i < stars ? "on" : ""}" style="--d:${i * 160}ms">★</span>`).join("");
      m.querySelector("[data-r-title]").textContent = o.title || (o.over ? T.over : o.win === false ? T.lose : T.win);
      m.querySelector("[data-r-text]").textContent = o.text || (o.over ? T.overText : "");
      m.querySelector("[data-r-record]").hidden = true;
      m.querySelector("[data-r-stats]").innerHTML = (o.stats || []).map(s => `<div><small>${esc(s.label)}</small><b>${esc(s.value)}</b></div>`).join("");
      m.querySelector("[data-r-lines]").innerHTML = `<li class="r-saving"><span>${esc(T.saving || "…")}</span><b>…</b></li>`;
      m.querySelector("[data-r-xp]").textContent = "…";
      const chest = m.querySelector("[data-r-chest]"); if (chest) chest.className = "r-chest " + (o.win === false || o.over ? "is-lost" : "is-waiting");
      m.querySelector("[data-r-cap]").hidden = true;
      const hist = m.querySelector("[data-r-round]"); if (hist) hist.hidden = true;
      renderReview(m, o, steps);
      m.classList.add("open");
      window.eduIcons?.();
    }
    if (o.win !== false) { sfx.win(); owl.good(false); } else { sfx.lose(); owl.bad(false); }

    if (practice) {   // tutorial practice round: shown, never scored
      practice = false;
      if (m) {
        m.querySelector("[data-r-lines]").innerHTML = `<li><span>${esc(T.practiceDone || "")}</span><b>0</b></li>`;
        m.querySelector("[data-r-xp]").textContent = "+0";
      }
      return Promise.resolve(null);
    }
    const pending = round; round = null;
    const send = async () => {
      const sessionId = (await pending)?.sessionId;
      if (!sessionId) throw new Error("no round");
      const r = await post("/Games/Finish", {
        sessionId, score: Math.max(0, Math.round(o.score ?? 0)), stars, win: o.win !== false, perfect: !!o.perfect,
        base: Math.max(0, Math.round(o.base || 0)), steps, clientVersion: VERSION, moves: o.moves || null,
      }, true);
      if (!r.ok || !r.data?.ok) throw new Error(r.data?.error || "failed");
      return r.data;
    };
    const done = send().then(res => {
      if (!m) return res;
      m.querySelector("[data-r-record]").hidden = !res.record;
      m.querySelector("[data-r-lines]").innerHTML = res.lines.filter((l, i) => l.value !== 0 || i === 0)
        .map(l => `<li><span>${esc(l.label)}</span><b class="${l.value < 0 ? "neg" : ""}">${l.value > 0 ? "+" : ""}${l.value}</b></li>`).join("")
        + (res.flag ? `<li class="r-flag"><span>${esc(T.flagged || "")}</span><b>0</b></li>` : "");
      m.querySelector("[data-r-xp]").textContent = "+" + res.total;
      m.querySelector("[data-r-cap]").hidden = !res.capped;
      m.querySelector("[data-r-today]").textContent = `${res.xpToday} / ${res.cap}`;
      m.querySelector("[data-r-todaybar]").style.width = Math.min(100, res.xpToday / res.cap * 100) + "%";
      const hist = m.querySelector("[data-r-round]"); if (hist) { hist.href = `/Games/Round/${res.sessionId}`; hist.hidden = !steps.length; }
      if (res.cards > 0) {   // missed questions were added to "My cards" by the server
        m.querySelectorAll("[data-rv-card]").forEach(b => { b.disabled = true; b.innerHTML = `<i data-lucide="check" class="icon icon-sm"></i> ${esc(T.cardAdded || "")}`; });
        m.querySelector("[data-r-lines]").insertAdjacentHTML("beforeend", `<li><span>🃏 ${esc((T.cardsAuto || "").replace("{n}", res.cards))}</span><b></b></li>`);
        window.eduIcons?.();
      }
      if (res.coins > 0) {   // Coins of the digital world (WalletService), granted by the server for a fair win
        m.querySelector("[data-r-lines]").insertAdjacentHTML("beforeend", `<li class="r-coins"><span>🪙 Coins</span><b>+${Number(res.coins) | 0}</b></li>`);
      }
      if (o.win !== false && res.total > 0) { openChest(m, res.total, Number(res.coins) | 0); setTimeout(() => window.eduCelebrate?.({ xp: res.total }), 250); }
      else { const c = m.querySelector("[data-r-chest]"); if (c) c.className = "r-chest is-lost"; }
      return res;
    }).catch(() => {
      if (m) {
        m.querySelector("[data-r-lines]").innerHTML = `<li class="r-flag"><span>${esc(T.offline || "")}</span><b>0</b></li>`;
        m.querySelector("[data-r-xp]").textContent = "+0";
      }
      return null;
    });
    beginRound();   // the next level / round is timed from now
    return done;
  }

  /**
   * Reward chest (prompt §5.4.7): it opens, coins fly from it into the XP total and the number counts up.
   * Only decoration — the numbers already came from the server. Skipped with "reduce motion".
   */
  function openChest(m, xp, coins) {
    const chest = m.querySelector("[data-r-chest]"), total = m.querySelector("[data-r-xp]");
    if (!chest || !total) return;
    chest.className = "r-chest is-open";
    if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const from = chest.getBoundingClientRect(), to = total.getBoundingClientRect();
    const n = Math.min(12, 3 + Math.ceil((xp + coins) / 25));
    for (let i = 0; i < n; i++) {
      const c = document.createElement("span");
      c.className = "r-fly"; c.textContent = "🪙";
      c.style.left = from.left + from.width / 2 - 11 + "px"; c.style.top = from.top + from.height / 3 + "px";
      document.body.appendChild(c);
      const dx = to.left + to.width / 2 - (from.left + from.width / 2), dy = to.top - from.top - from.height / 3;
      const spread = (Math.random() - .5) * 140;
      c.animate([
        { transform: "translate(0,0) scale(.4)", opacity: 0 },
        { transform: `translate(${spread}px,-70px) scale(1.1)`, opacity: 1, offset: .35 },
        { transform: `translate(${dx}px,${dy}px) scale(.6)`, opacity: .9 },
      ], { duration: 900, delay: 250 + i * 70, easing: "cubic-bezier(.3,.7,.4,1)", fill: "both" })
        .finished.then(() => { c.remove(); total.classList.remove("bump"); void total.offsetWidth; total.classList.add("bump"); sfx.coin(); });
    }
    const t0 = performance.now() + 250, dur = 250 + n * 70 + 700;
    (function count(now) {
      const k = Math.max(0, Math.min(1, (now - t0) / dur));
      total.textContent = "+" + Math.round(xp * (1 - Math.pow(1 - k, 3)));
      if (k < 1) requestAnimationFrame(count);
    })(performance.now());
  }

  /** Review: per-step cards (right answer, the student's answer, why) or the game's own html lines. */
  function renderReview(m, o, steps) {
    const review = m.querySelector("[data-r-review]");
    const items = steps.length
      ? steps.map((x, i) => x.q ? `<li class="rv ${x.ok ? "ok" : "bad"}">
          <div class="rv-q"><span class="rv-mark">${x.ok ? "✓" : "✗"}</span><span>${esc(x.q)}</span></div>
          ${x.ok ? "" : `<div class="rv-a"><small>${esc(T.yourAnswer || "")}</small> <s>${esc(x.answer || "—")}</s> · <small>${esc(T.rightAnswer || "")}</small> <b>${esc(x.right)}</b></div>`}
          ${x.explain ? `<div class="rv-why">${esc(x.explain)}</div>` : ""}
          ${x.ok ? "" : `<div class="rv-actions"><button type="button" class="btn btn-ghost btn-sm" data-rv-ai="${i}"><i data-lucide="sparkles" class="icon icon-sm"></i> ${esc(T.askAi || "AI")}</button>${String(x.q || "").trim() && String(x.right || "").trim() ? `<button type="button" class="btn btn-ghost btn-sm" data-rv-card="${i}"><i data-lucide="layers" class="icon icon-sm"></i> ${esc(T.toCards || "")}</button>` : ""}</div><div class="rv-ai" hidden></div>`}
        </li>` : "").filter(Boolean)
      : (o.review || []).map(r => `<li>${r}</li>`);
    review.hidden = !items.length;
    review.querySelector("ul").innerHTML = items.join("");
    const head = review.querySelector("[data-r-review-score]");
    const shown = steps.filter(x => x.q);
    if (head) head.textContent = shown.length ? `${shown.filter(x => x.ok).length}/${shown.length}` : "";
  }

  document.addEventListener("click", async e => {
    const ai = e.target.closest("[data-rv-ai]"), card = e.target.closest("[data-rv-card]");
    if (!ai && !card) return;
    const btn = ai || card, x = lastSteps[+(ai ? btn.dataset.rvAi : btn.dataset.rvCard)];
    if (!x) return;
    const f = new FormData();
    f.set("game", gameId() || ""); f.set("question", x.q); f.set("answer", x.answer); f.set("right", x.right); f.set("note", x.explain);
    btn.disabled = true;
    if (card) {
      const r = await post("/Games/Card", f).catch(() => null);
      btn.innerHTML = r?.ok ? `<i data-lucide="check" class="icon icon-sm"></i> ${esc(T.cardAdded || "")}` : esc(T.offline || "");
      window.eduIcons?.(); return;
    }
    const box = btn.closest(".rv").querySelector(".rv-ai");
    box.hidden = false; box.innerHTML = `<span class="typing"><i></i><i></i><i></i></span>`;
    owl.think();
    const r = await post("/Games/Explain", f).catch(() => null);
    box.innerHTML = r?.data?.ok ? r.data.html : esc(r?.data?.error || T.offline || "");
    if (!r?.data?.ok) btn.disabled = false;
  });

  document.addEventListener("click", e => {
    if (e.target.closest("[data-game-again]")) { $("#gameResult")?.classList.remove("open"); if (!round) beginRound(); againFn?.(); }
  });

  /* ---------- Option chips on the intro screen ---------- */
  document.addEventListener("click", e => {
    const b = e.target.closest("[data-opt]"); if (!b) return;
    const g = b.closest("[data-opt-group]");
    $$("[data-opt]", g).forEach(x => { x.classList.toggle("active", x === b); x.setAttribute("aria-checked", x === b); });
    sfx.click();
  });
  function option(group) { return $(`[data-opt-group="${group}"] [data-opt].active`)?.dataset.opt; }

  /* ---------- Intro screen helper: shows the stage when "Start" is pressed ---------- */
  function intro(onStart) {
    const start = $("[data-game-start]");
    start?.addEventListener("click", () => { $("[data-game-intro]").hidden = true; $("[data-game-stage]").hidden = false; if (!round && !practice) beginRound(); emit("start"); onStart(); });
    againFn = () => { $("[data-game-intro]").hidden = true; $("[data-game-stage]").hidden = false; if (!round) beginRound(); emit("start"); onStart(); };
  }
  function toIntro() { $("[data-game-intro]").hidden = false; $("[data-game-stage]").hidden = true; hud.hideAll(); }

  /* ---------- 3D (js/games/edu3d.js) — always on; 2D only when the device has no WebGL ---------- */
  try { localStorage.removeItem("edu_games_3d"); } catch { }   // the old on/off switch is gone
  let noticeShown = false;
  /** Resolves to window.Edu3D, or to null when WebGL is missing or the module failed (the game then uses its 2D board). */
  function ready3D() {
    const ok = () => {
      const E = window.Edu3D?.supported() ? window.Edu3D : null;
      if (!E && !noticeShown) { noticeShown = true; window.eduToast?.(T.no3d || "", "monitor-off"); }
      return E;
    };
    if (window.Edu3D) return Promise.resolve(ok());
    return new Promise(res => {
      const done = () => res(ok());
      window.addEventListener("edu3d-ready", done, { once: true });
      setTimeout(done, 5000);
    });
  }

  document.addEventListener("DOMContentLoaded", () => { renderSound(); importOnce(); restoreLevel(); });

  /* ---------- Tutorial: "How to play" + tips step by step, then a practice round (not scored) ---------- */
  let practice = false;
  function tutorial() {
    const box = $("[data-tutorial-box]"); if (!box) return;
    const steps = [...$$("[data-how] li"), ...$$("[data-tips] li")].map(li => li.innerText.trim()).filter(Boolean);
    if (!steps.length) return;
    let i = 0;
    const cat = box.querySelector("[data-owl]"), text = box.querySelector("[data-tut-text]");
    const prev = box.querySelector("[data-tut-prev]"), next = box.querySelector("[data-tut-next]"), play = box.querySelector("[data-tut-practice]");
    const show = () => {
      text.textContent = steps[i];
      box.querySelector("[data-tut-count]").textContent = `${i + 1}/${steps.length}`;
      box.querySelector("[data-tut-dots]").innerHTML = steps.map((_, k) => `<i class="${k === i ? "on" : k < i ? "done" : ""}"></i>`).join("");
      prev.disabled = i === 0; next.hidden = i === steps.length - 1; play.hidden = i !== steps.length - 1;
      window.eduOwl?.mood(cat, i === steps.length - 1 ? "is-cheer" : "is-happy", 800); window.eduOwl?.hop(cat);
      text.classList.remove("in"); void text.offsetWidth; text.classList.add("in");
    };
    const close = () => {
      box.hidden = true; document.removeEventListener("keydown", keys, true);
      try { localStorage.setItem("edu_tut_" + gameId(), "1"); } catch { }
    };
    const keys = e => {
      if (e.key === "Escape") { e.preventDefault(); close(); }
      else if (e.key === "ArrowRight" && i < steps.length - 1) { i++; show(); }
      else if (e.key === "ArrowLeft" && i > 0) { i--; show(); }
    };
    prev.onclick = () => { if (i > 0) { i--; show(); } };
    next.onclick = () => { if (i < steps.length - 1) { i++; show(); } };
    box.querySelector("[data-tut-skip]").onclick = close;
    play.onclick = () => { close(); practice = true; window.eduToast?.(T.practiceStart || "", "graduation-cap"); $("[data-game-start]")?.click(); };
    box.hidden = false; show(); next.focus();
    document.addEventListener("keydown", keys, true);
    sfx.click();
  }
  document.addEventListener("click", e => { if (e.target.closest("[data-tutorial]")) tutorial(); });
  document.addEventListener("DOMContentLoaded", () => {
    const intro = $("[data-game-intro]");
    let seen = false; try { seen = localStorage.getItem("edu_tut_" + gameId()) === "1"; } catch { }
    if (intro?.dataset.firstTime === "true" && !seen) setTimeout(tutorial, 600);
  });


  /**
   * The round ends because the player can't go on: out of lives, out of attempts, out of time or no move
   * left on the board. Same dialog as finish(), with the "Game over" look and the reason spelled out.
   */
  function gameOver(id, o = {}) {
    sfx.lose();
    return finish(id, { ...o, win: false, over: true, text: o.text || o.reason || T.overText });
  }

  window.EduGames = {
    LANG, T, tr, esc, plain, rnd, shuffle, sample, seeded, pick, todayKey, dayNumber,
    setBest, setStars, getStars, state: load, patch, sfx, hud, timer, owl, floatText, shake, highlight, beginRound, round: () => round,
    finish, gameOver, hints, intro, toIntro, option, level, emit, onAgain: (fn) => { againFn = fn; }, ready3D, tutorial, get practice() { return practice; },
  };
})();
