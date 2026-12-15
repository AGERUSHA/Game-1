/* ==========================================================================
   EDU AI — Altybakan party games client (Views/Party/Room.cshtml).
   The server (Hubs/GameHub + Services/Party*) decides everything; this file renders the state it pushes
   and sends intents. Also: chat with quick phrases, WebRTC voice (mesh, push-to-talk on V), reconnects.
   ========================================================================== */
(function () {
  "use strict";
  const root = document.getElementById("party");
  if (!root) return;
  const T = window.PARTY_T || {};
  const CODE = root.dataset.code, GAME = root.dataset.game, ME = +root.dataset.me, WATCH = root.dataset.watch === "1", TOUR = root.dataset.tour || "";
  const $ = (s, r = document) => r.querySelector(s);
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const stage = $("#pStage"), hostText = $("#pHostText"), timerEl = $("#pTimer"), cat = $("#pCat");
  const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
  let S = null, skew = 0, lastPhase = "", lastHost = "", drafts = {};

  function toast(text) {
    const host = $("#pToast"); if (!host) return;
    const t = document.createElement("div"); t.className = "party-toast"; t.textContent = text;
    host.appendChild(t); setTimeout(() => t.remove(), 3200);
  }
  const err = e => toast(T["e_" + e] || T.e_phase || e);
  const nameOf = id => (S?.players || []).find(p => p.userId === id)?.name || "—";
  const initials = n => n.split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0]).join("").toUpperCase();

  // ------------------------------------------------------------------ connection
  const conn = new signalR.HubConnectionBuilder().withUrl("/hubs/game").withAutomaticReconnect([0, 1000, 2000, 5000, 10000, 20000]).configureLogging(signalR.LogLevel.Warning).build();
  conn.on("state", s => { if (s.code !== CODE) return; skew = new Date(s.now).getTime() - Date.now(); render(s); });
  conn.on("voice", m => Voice.signal(m));
  conn.onreconnecting(() => toast(T.reconnecting));
  conn.onreconnected(async () => { await enter(); toast(T.reconnected); Voice.rejoin(); });
  async function enter() {
    const r = WATCH ? await conn.invoke("Watch", CODE) : await conn.invoke("Join", CODE);
    if (!r.ok) { err(r.error); if (r.error === "started" || r.error === "private") await conn.invoke("Watch", CODE); }
  }
  async function act(kind, data) {
    try { const r = await conn.invoke("Act", kind, data || {}); if (!r.ok) err(r.error); return r.ok; }
    catch { toast(T.reconnecting); return false; }
  }
  conn.start().then(enter).catch(() => toast(T.reconnecting));
  window.addEventListener("beforeunload", () => { try { conn.invoke("Leave"); } catch { } });

  // ------------------------------------------------------------------ timer
  setInterval(() => {
    if (!S?.phaseEnds || S.status !== "playing") { timerEl.textContent = ""; return; }
    const left = Math.max(0, Math.ceil((new Date(S.phaseEnds).getTime() - (Date.now() + skew)) / 1000));
    timerEl.textContent = left + " " + T.sec;
    timerEl.classList.toggle("is-low", left <= 5);
  }, 250);

  // ------------------------------------------------------------------ render
  function render(s) {
    const phaseChanged = !S || s.phase !== lastPhase || (S.game?.round ?? 0) !== (s.game?.round ?? 0) || (S.game?.turn ?? 0) !== (s.game?.turn ?? 0);
    // keep what the player is typing across re-renders
    stage.querySelectorAll("[data-draft]").forEach(i => drafts[i.dataset.draft] = i.value);
    if (phaseChanged) drafts = {};
    S = s; lastPhase = s.phase;
    if (s.host && s.host !== lastHost) { lastHost = s.host; hostText.textContent = s.host; if (!reduce) { cat.classList.remove("is-hop"); void cat.offsetWidth; cat.classList.add("is-hop"); } }
    renderPlayers(); renderChat();
    $("#pVoiceBtn").hidden = WATCH || s.voiceOff === true;
    if (s.voiceOff) Voice.stop(T.voiceOff);
    const html = s.status === "lobby" ? lobby() : s.phase === "final" || s.status === "finished" ? final() : ({ fake, buzz, traitor, taboo, spy, dark, run, battle, memory, secret, whoami }[GAME] || (() => ""))();
    stage.innerHTML = html;
    stage.classList.toggle("is-enter", phaseChanged && !reduce);
    stage.querySelectorAll("[data-draft]").forEach(i => { if (drafts[i.dataset.draft]) i.value = drafts[i.dataset.draft]; });
    if (phaseChanged) stage.querySelector("[autofocus]")?.focus();
    if (window.lucide) lucide.createIcons();
  }

  function renderPlayers() {
    const isHost = S.hostId === ME;
    const list = [...S.players].sort((a, b) => b.score - a.score);
    $("#pPlayers").innerHTML = list.map(p => `
      <li class="pp ${p.connected ? "" : "is-off"} ${GAME === "dark" && S.game?.alive && S.status === "playing" && !p.isTeacher && !S.game.alive.includes(p.userId) ? "is-out" : ""} ${Voice.speaking.has(p.userId) ? "is-speaking" : ""}" data-uid="${p.userId}">
        <span class="avatar avatar-sm av-${(p.userId % 6 + 6) % 6 + 1}">${esc(initials(p.name))}</span>
        <span class="grow"><b>${esc(p.name)}</b>${p.userId === S.hostId ? ` <small class="subtle">· ${T.host}</small>` : ""}${(GAME === "taboo" || GAME === "battle") && S.status !== "lobby" ? ` <small class="badge">${p.team === 0 ? "A" : "Б"}</small>` : ""}${p.connected ? "" : ` <small class="subtle">· ${T.offline}</small>`}${p.voiceMuted ? ` <i data-lucide="mic-off" class="icon-sm"></i>` : ""}</span>
        <b class="tabular">${p.score}</b>
        ${p.userId !== ME && !WATCH ? `<details class="pp-menu"><summary aria-label="…"><i data-lucide="more-vertical" class="icon-sm"></i></summary><div class="menu-pop">
            ${Voice.on ? `<label class="text-xs">${T.volume}<input type="range" min="0" max="1" step="0.05" value="${Voice.volume(p.userId)}" data-vol="${p.userId}"></label>` : ""}
            ${isHost ? `<button type="button" data-mod="${p.chatMuted ? "unmute" : "mute"}" data-uid="${p.userId}">${p.chatMuted ? T.unmute : T.mute}</button>` : ""}
            ${isHost && S.status === "lobby" ? `<button type="button" data-mod="kick" data-uid="${p.userId}">${T.kick}</button>` : ""}
            <button type="button" data-report="${p.userId}">${T.report}</button></div></details>` : ""}
      </li>`).join("");
  }

  function renderChat() {
    const log = $("#pChat"), atBottom = log.scrollTop + log.clientHeight >= log.scrollHeight - 30;
    log.innerHTML = (S.chat || []).map(c => `<div class="pmsg ${c.userId === ME ? "is-me" : ""}"><b>${esc(c.name)}</b> ${c.phrase ? `<span class="badge badge-primary">${esc(T["q_" + c.phrase] || c.phrase)}</span>` : esc(c.text)}${c.channel === "team" ? ` <small class="subtle">(${T.team})</small>` : ""}</div>`).join("");
    if (atBottom) log.scrollTop = log.scrollHeight;
  }

  const head = (extra = "") => S.game?.round ? `<div class="pg-head"><span class="badge">${T.round} ${S.game.round} ${T.of} ${S.game.rounds}</span>${extra}</div>` : "";
  const question = q => q ? `<div class="pg-topic">${esc(q.topic)}</div><h2 class="pg-q">${esc(q.text)}</h2>` : "";

  /** Lobby card (prompt §5.4.4): seats with a voice ring, n / max, "Ready", voice and start buttons. */
  function lobby() {
    const isHost = S.hostId === ME, me = S.players.find(p => p.userId === ME);
    const seated = S.players;
    const max = S.max || seated.length, free = max <= 10 ? Math.max(0, max - seated.length) : 0;
    const allReady = seated.length > 1 && seated.every(p => p.ready || p.userId === S.hostId);
    const seat = p => `<li class="lb-seat ${p.connected ? "" : "is-off"} ${p.ready || p.userId === S.hostId ? "is-ready" : ""} ${Voice.speaking.has(p.userId) ? "is-speaking" : ""}" data-speak="${p.userId}">
        <span class="lb-ring"><span class="avatar av-${(p.userId % 6 + 6) % 6 + 1}">${esc(initials(p.name))}</span>${p.voiceMuted ? `<i data-lucide="mic-off" class="lb-mute"></i>` : ""}</span>
        <b class="truncate">${esc(p.name)}</b>
        <small>${p.userId === S.hostId ? `👑 ${T.host}` : p.ready ? `✓ ${T.ready}` : T.notReady}</small></li>`;
    return `<div class="pg-lobby lb-card">
      <div class="lb-head"><span class="lb-title">${T.roomNo} <b>#${esc(CODE)}</b></span><span class="lb-count"><i data-lucide="users" class="icon-sm"></i> ${seated.length}/${max}</span></div>
      <ul class="lb-seats" style="--cols:${max <= 4 ? max : max <= 6 ? 3 : max <= 8 ? 4 : 5}">${seated.map(seat).join("")}${`<li class="lb-seat is-free"><span class="lb-ring"><span class="avatar">+</span></span><b>${T.seatFree}</b><small>&nbsp;</small></li>`.repeat(free)}</ul>
      <p class="muted text-sm">${allReady ? T.allReady : T.waiting}</p>
      <div class="lb-actions">
        ${WATCH ? "" : `<button class="btn btn-outline" type="button" data-lobby-voice ${S.voiceOff ? "hidden" : ""}><i data-lucide="mic" class="icon-sm"></i> ${T.voice}</button>`}
        ${WATCH || isHost || !me ? "" : `<button class="btn ${me.ready ? "btn-outline" : "btn-jelly"}" type="button" data-ready="${me.ready ? 0 : 1}"><i data-lucide="${me.ready ? "x" : "check"}" class="icon-sm"></i> ${me.ready ? T.notReady : T.imReady}</button>`}
        ${isHost ? `<button class="btn btn-jelly btn-gold btn-lg" type="button" data-start><i data-lucide="play" class="icon-sm"></i> ${T.start}</button>` : `<p class="text-sm subtle">${T.onlyHost}</p>`}
      </div></div>`;
  }

  function final() {
    const list = [...S.players].filter(p => !p.isTeacher || GAME === "buzz").sort((a, b) => b.score - a.score);
    const medal = i => ["🥇", "🥈", "🥉"][i] || (i + 1);
    return `<div class="pg-final"><h2>${T.final}</h2><ol class="pg-podium">${list.map((p, i) => `<li class="${p.userId === ME ? "is-me" : ""}" style="--i:${i}"><span>${medal(i)}</span><b>${esc(p.name)}</b><b class="tabular">${p.score}</b></li>`).join("")}</ol>
      <div class="flex gap-2 justify-center wrap mt-4">${TOUR ? `<a class="btn btn-primary" href="/Tournaments/${esc(TOUR)}">${T.bracket}</a>` : `<a class="btn btn-primary" href="/Party">${T.again}</a>`}<a class="btn btn-outline" href="/Party/History">${T.review}</a></div></div>`;
  }

  // ---- False answer
  function fake() {
    const g = S.game; if (!g) return "";
    if (S.phase === "write") {
      const done = g.myFake != null;
      return head(`<span class="text-xs subtle">${g.submitted.length}/${S.players.length}</span>`) + question(g.question) + (WATCH ? "" : done
        ? `<p class="pg-done">✓ ${T.submitted}<br><b>${esc(g.myFake)}</b></p>`
        : `<form class="pg-form" data-form="fake"><label class="label">${T.writeFake}</label><input class="input input-lg" data-draft="fake" maxlength="120" required autofocus autocomplete="off"><button class="btn btn-primary" type="submit">${T.submit}</button></form>`);
    }
    if (S.phase === "vote" || S.phase === "reveal") {
      const rev = S.phase === "reveal";
      return head() + question(g.question) + `<p class="muted">${rev ? "" : T.pick}</p><div class="pg-options">${g.options.map(o => `
        <button type="button" class="pg-opt ${o.mine ? "is-mine" : ""} ${g.myVote === o.i ? "is-picked" : ""} ${rev ? (o.correct ? "is-right" : "is-wrong") : ""}" ${rev || o.mine || WATCH ? "disabled" : ""} data-vote="${o.i}">
          <span>${esc(o.text)}</span>${o.mine ? `<small class="badge">${T.yours}</small>` : ""}
          ${rev ? `<small class="pg-meta">${o.correct ? "✓ " + T.right : (o.owners || []).map(nameOf).map(esc).join(", ")}${o.voters?.length ? ` · ${T.fooled}: ${o.voters.map(nameOf).map(esc).join(", ")}` : ""}</small>` : ""}
        </button>`).join("")}</div>` + (rev && g.explanation ? `<p class="pg-expl"><b>${T.explanation}:</b> ${esc(g.explanation)}</p>` : "");
    }
    return "";
  }

  // ---- Interception
  function buzz() {
    const g = S.game; if (!g?.question) return "";
    const rev = S.phase === "reveal", mineTurn = S.phase === "answer" && g.buzzer === ME, locked = g.locked.includes(ME);
    let action = "";
    if (S.phase === "question" && !WATCH) action = locked ? `<p class="subtle">${T.locked}</p>` : `<button class="pg-buzz" type="button" data-buzz autofocus>${T.buzz}</button>`;
    if (S.phase === "answer" && !mineTurn) action = `<p class="pg-done">${esc(nameOf(g.buzzer))} ${T.answering}…</p>`;
    return head() + question(g.question) + `<div class="pg-options">${g.question.options.map((o, i) => `
      <button type="button" class="pg-opt ${rev && i === g.correct ? "is-right" : ""} ${rev && (g.tries || []).some(t => t.choice === i) && i !== g.correct ? "is-wrong" : ""}" ${mineTurn ? "" : "disabled"} data-answer="${i}"><span>${esc(o)}</span></button>`).join("")}</div>` +
      action + (rev && g.explanation ? `<p class="pg-expl"><b>${T.explanation}:</b> ${esc(g.explanation)}</p>` : "");
  }

  // ---- Traitor in the code
  function traitor() {
    const g = S.game; if (!g) return "";
    const card = g.card ? `<div class="pg-card ${g.isTraitor ? "is-traitor" : ""}"><small>${T.yourCard}</small><b>${esc(g.card)}</b>${g.isTraitor ? `<p>${T.traitor}</p>` : ""}</div>` : "";
    const clues = `<ul class="pg-clues">${g.clues.map(c => `<li><b>${esc(nameOf(c.userId))}:</b> ${esc(c.clue)}</li>`).join("")}</ul>`;
    if (S.phase === "clue") {
      const mine = g.clueGiver === ME;
      return card + `<p class="muted">${T.round} ${g.clueRound}/${g.clueRounds} · ${T.cluesBy}: <b>${esc(nameOf(g.clueGiver))}</b></p>` + clues +
        (mine && !WATCH ? `<form class="pg-form" data-form="clue"><label class="label">${T.clueTurn}</label><input class="input input-lg" data-draft="clue" maxlength="40" required autofocus autocomplete="off"><button class="btn btn-primary" type="submit">${T.submit}</button></form>` : "");
    }
    if (S.phase === "discuss") return card + clues + `<p class="pg-done">${T.discuss}</p>` + (S.hostId === ME ? `<button class="btn btn-outline" type="button" data-skipdiscuss>${T.skipDiscuss}</button>` : "");
    if (S.phase === "vote") {
      return card + clues + `<h3>${T.voteWho}</h3><div class="pg-options">${S.players.filter(p => p.userId !== ME && !p.isTeacher).map(p => `
        <button type="button" class="pg-opt ${g.myVote === p.userId ? "is-picked" : ""}" data-accuse="${p.userId}" ${WATCH ? "disabled" : ""}>${esc(p.name)}</button>`).join("")}
        <button type="button" class="pg-opt ${g.myVote === 0 ? "is-picked" : ""}" data-accuse="0" ${WATCH ? "disabled" : ""}>${T.skipVote}</button></div>`;
    }
    if (S.phase === "guess") {
      return card + (g.guessOptions ? `<h3>${T.guess}</h3><div class="pg-options">${g.guessOptions.map((o, i) => `<button type="button" class="pg-opt" data-guessidx="${i}">${esc(o)}</button>`).join("")}</div>`
        : `<p class="pg-done">${esc(nameOf(g.accused))} — ${T.guess}…</p>`);
    }
    if (S.phase === "reveal") {
      return `<div class="pg-reveal ${reduce ? "" : "is-drama"}"><small>${T.wasTraitor}</small><b>${esc(nameOf(g.traitor))}</b><p>${T.concept}: <b>${esc(g.conceptA)}</b> / <b>${esc(g.conceptB || "—")}</b></p></div>` + clues;
    }
    return card;
  }

  // ---- Spy: everyone knows the concept but the spy; questions go along the chain
  function spy() {
    const g = S.game; if (!g) return "";
    const card = g.isSpy
      ? `<div class="pg-card is-traitor is-spy"><small>${T.yourCard}</small><b>🕵️ ${T.youSpy}</b><p>${T.spyHelp}</p></div>`
      : g.card ? `<div class="pg-card"><small>${T.yourCard}</small><b>${esc(g.card)}</b><p>${T.spyKnow}</p></div>` : "";
    const chain = g.chain?.length ? `<ul class="pg-clues pg-chain">${g.chain.map(c => `<li><b>${esc(nameOf(c.asker))} → ${esc(nameOf(c.target))}:</b> ${esc(c.q)}${c.a != null ? `<br><span class="subtle">↳ ${esc(c.a)}</span>` : ""}</li>`).join("")}</ul>` : "";
    const left = g.secondsLeft ? `<span class="badge">${T.questionsLeft}: ${Math.floor(g.secondsLeft / 60)}:${String(g.secondsLeft % 60).padStart(2, "0")}</span>` : "";
    const tools = WATCH || S.phase === "vote" && !g.isSpy ? "" : `<div class="flex gap-2 wrap mt-4">
        ${g.canAccuse && S.phase !== "vote" ? `<button class="btn btn-outline" type="button" data-spyaccuse><i data-lucide="siren" class="icon-sm"></i> ${T.iKnow}</button>` : ""}
        ${g.guessOptions ? `<button class="btn btn-primary" type="button" data-spyopen><i data-lucide="glasses" class="icon-sm"></i> ${T.nameIt}</button>` : ""}
      </div>
      ${g.guessOptions ? `<div class="pg-options pg-spyguess" data-spyguess hidden><p class="muted">${T.spyGuessWarn}</p>${g.guessOptions.map((o, i) => `<button type="button" class="pg-opt" data-guessidx="${i}">${esc(o)}</button>`).join("")}</div>` : ""}`;

    if (S.phase === "ask") {
      const mine = g.asker === ME && !WATCH;
      const others = S.players.filter(p => p.userId !== ME && !p.isTeacher && p.connected);
      return card + `<div class="pg-head">${left}</div><p class="muted">${T.asks}: <b>${esc(nameOf(g.asker))}</b></p>` + chain +
        (mine ? `<form class="pg-form" data-form="ask"><label class="label">${T.askWho}</label>
            <select class="select" name="target" required>${others.map(p => `<option value="${p.userId}">${esc(p.name)}</option>`).join("")}</select>
            <input class="input input-lg" data-draft="ask" maxlength="140" required autofocus autocomplete="off" placeholder="${T.askPh}">
            <button class="btn btn-primary" type="submit">${T.submit}</button></form>` : "") + tools;
    }
    if (S.phase === "answer") {
      const mine = g.target === ME && !WATCH;
      return card + `<div class="pg-head">${left}</div><div class="pg-q-box"><small>${esc(nameOf(g.asker))} → ${esc(nameOf(g.target))}</small><h2 class="pg-q">${esc(g.question)}</h2></div>` + chain +
        (mine ? `<form class="pg-form" data-form="answer"><label class="label">${T.yourAnswer}</label><input class="input input-lg" data-draft="answer" maxlength="140" required autofocus autocomplete="off"><button class="btn btn-primary" type="submit">${T.submit}</button></form>`
              : `<p class="pg-done">${esc(nameOf(g.target))} ${T.answering}…</p>`) + tools;
    }
    if (S.phase === "vote") {
      return card + (g.calledBy ? `<p class="pg-done">🚨 ${esc(nameOf(g.calledBy))}: ${T.iKnow}</p>` : "") + `<h3>${T.voteSpy}</h3><div class="pg-options">${S.players.filter(p => p.userId !== ME && !p.isTeacher).map(p => `
        <button type="button" class="pg-opt ${g.myVote === p.userId ? "is-picked" : ""}" data-accuse="${p.userId}" ${WATCH ? "disabled" : ""}>${esc(p.name)}</button>`).join("")}
        <button type="button" class="pg-opt ${g.myVote === 0 ? "is-picked" : ""}" data-accuse="0" ${WATCH ? "disabled" : ""}>${T.skipVote}</button></div>` + chain + tools;
    }
    if (S.phase === "reveal") {
      return `<div class="pg-reveal ${reduce ? "" : "is-drama"}"><small>${T.wasSpy}</small><b>🕵️ ${esc(nameOf(g.spy))}</b>
          <p>${T.concept}: <b>${esc(g.concept)}</b>${g.spyGuess ? ` · ${T.spyNamed}: <b>${esc(g.spyGuess)}</b>` : ""}</p></div>` +
        (g.note ? `<p class="pg-expl"><b>🐱 ${T.aboutConcept}:</b> ${esc(g.note)}</p>` : "") + chain;
    }
    return card;
  }

  // ---- Dark session: secret roles, a night task for everyone, evidence in the cell log
  function dark() {
    const g = S.game; if (!g) return "";
    const alive = new Set(g.alive || []), meAlive = alive.has(ME);
    const R = { hacker: ["🦊", T.r_hacker, T.d_hacker], admin: ["🛡️", T.r_admin, T.d_admin], auditor: ["🔍", T.r_auditor, T.d_auditor], tester: ["🦔", T.r_tester, T.d_tester], student: ["🎓", T.r_student, T.d_student] };
    const roleName = r => (R[r] || ["", r])[1];
    const others = S.players.filter(p => alive.has(p.userId) && p.userId !== ME && !p.isTeacher);
    const btns = (list, attr, picked, extra = "") => `<div class="pg-options dk-targets">${list.map(p => `<button type="button" class="pg-opt ${picked === p.userId ? "is-picked" : ""}" data-${attr}="${p.userId}" ${WATCH ? "disabled" : ""}>${esc(p.name)}${extra && (g.partners || []).includes(p.userId) ? " 🦊" : ""}</button>`).join("")}</div>`;
    const card = g.role ? `<div class="pg-card dk-role dk-${g.role} ${meAlive ? "" : "is-out"}"><small>${T.yourRole}${g.myCell ? ` · ${T.cell} <b class="dk-cell">${g.myCell}</b>` : ""}</small>
        <b>${R[g.role][0]} ${R[g.role][1]}</b><p>${R[g.role][2]}</p>
        ${g.partners?.length ? `<p class="text-sm">${T.partners}: <b>${g.partners.map(nameOf).map(esc).join(", ")}</b></p>` : ""}
        ${meAlive ? "" : `<p class="dk-outnote">💤 ${T.youOut}</p>`}</div>` : "";
    const sky = `<div class="dk-sky ${S.phase === "night" ? "is-night" : "is-day"}" aria-hidden="true"><span class="dk-moon"></span><span class="dk-win"></span><span class="dk-win"></span><span class="dk-win"></span><span class="dk-win"></span></div>`;
    const hchat = g.hackerChat ? `<div class="dk-hchat"><small>🦊 ${T.hackersChannel}</small><ul>${g.hackerChat.map(m => `<li><b>${esc(nameOf(m.userId))}:</b> ${esc(m.text)}</li>`).join("") || `<li class="subtle">—</li>`}</ul>
        ${meAlive || S.phase === "reveal" ? `<form class="pg-form dk-hform" data-form="hchat"><input class="input" data-draft="hchat" maxlength="200" required autocomplete="off" placeholder="${T.hackersPh}"><button class="btn btn-outline btn-sm" type="submit">${T.send}</button></form>` : ""}</div>` : "";

    const log = () => {
      const l = g.last; if (!l) return "";
      return `<div class="dk-log"><h3>${T.cellLog} · ${T.night} ${l.night}</h3><p class="text-sm">${esc(l.question)} <span class="badge badge-success">✓ ${esc(l.right)}</span></p>
        <div class="dk-cells">${l.cells.map(c => `<span class="dk-c ${c.ok ? "ok" : "no"} ${c.edited ? "edited" : ""} ${(l.dirty || []).includes(c.cell) ? "dirty" : ""}"><b>${c.cell}</b><small>${esc(c.answer)}</small>${c.edited ? `<i title="${T.edited}">✎</i>` : ""}</span>`).join("")}</div>
        ${l.swapTo ? `<p class="dk-evidence">🧩 ${T.evidence.replace("{from}", `<b>${l.swapFrom}</b>`).replace("{to}", `<b>${l.swapTo}</b>`)}</p>` : `<p class="text-sm subtle">${T.noEdit}</p>`}
        ${l.audit ? `<p class="dk-private">🔍 ${T.auditRes.replace("{n}", esc(nameOf(l.audit.target)))} <b>${l.audit.isHacker ? T.isHacker : T.notHacker}</b></p>` : ""}
        ${l.dirty?.length ? `<p class="dk-private">🧪 ${T.dirty}: <b>${l.dirty.join(", ")}</b></p>` : ""}
        ${g.testerReport != null ? `<p class="dk-evidence">🦔 ${T.testsRes}: <b>${g.testerReport}</b></p>` : ""}</div>`;
    };

    if (S.phase === "night") {
      if (!meAlive && g.role) return sky + card + `<p class="pg-done">${T.nightOut}</p>` + hchat;
      const q = g.question;
      const task = q ? `<div class="dk-task"><div class="pg-topic">${esc(q.topicTitle)}</div><h2 class="pg-q">${esc(q.text)}</h2>
          <div class="pg-options">${q.options.map((o, i) => `<button type="button" class="pg-opt ${g.myAnswer === i ? "is-picked" : ""}" data-answer="${i}" ${g.myAnswer != null || WATCH ? "disabled" : ""}><span>${esc(o)}</span></button>`).join("")}</div>
          <p class="text-xs subtle mt-2">${T.answered}: ${g.answered}/${alive.size}${g.role === "admin" || g.role === "auditor" ? " · " + T.powerNeedsRight : ""}</p></div>` : "";
      let act = "";
      if (g.role === "hacker") {
        const victims = others.filter(p => !(g.partners || []).includes(p.userId));
        const cells = (g.cellLetters || []).filter(c => !(g.hackerCells || []).includes(c));
        act = `<h3>${T.hackWho}</h3>${btns(victims, "dkhack", g.myTarget)}` +
          (g.hackPicks?.length ? `<p class="text-xs subtle">${g.hackPicks.map(h => `${esc(nameOf(h.by))} → ${esc(nameOf(h.target))}`).join(" · ")}</p>` : "") +
          `<h3>${T.swapWhich}</h3><div class="dk-swap">${cells.map(c => `<button type="button" class="chip ${g.swapCell === c ? "active" : ""}" data-dkswap="${c}">${c}</button>`).join("")}</div><p class="text-xs subtle">${T.swapHelp}</p>`;
      }
      if (g.role === "admin") {
        const list = S.players.filter(p => alive.has(p.userId) && !p.isTeacher && (p.userId !== ME || !g.adminSelfUsed));
        act = `<h3>${T.protectWho}</h3>${btns(list, "dkprot", g.myTarget)}`;
      }
      if (g.role === "auditor") act = `<h3>${T.checkWho}</h3>${btns(others, "dkcheck", g.myTarget)}`;
      return sky + card + task + act + hchat;
    }
    if (S.phase === "morning" || S.phase === "discuss") {
      const l = g.last;
      const news = l?.victim ? `<div class="dk-lock ${l.saved ? "saved" : ""} ${reduce ? "" : "is-drama"}"><span>${l.saved ? "🛡️" : "🔒"}</span><b>${esc(nameOf(l.victim))}</b><small>${l.saved ? T.saved : T.hacked}</small></div>` : "";
      return sky + card + news + log() +
        (g.role === "tester" && meAlive && !g.testerUsed ? `<button class="btn btn-outline mt-3" type="button" data-dktests>🦔 ${T.runTests}</button>` : "") +
        (S.phase === "discuss" ? `<p class="pg-done">${T.discuss}</p>${S.hostId === ME ? `<button class="btn btn-outline" type="button" data-skipdiscuss>${T.skipDiscuss}</button>` : ""}` : "") + hchat;
    }
    if (S.phase === "vote") {
      const tally = g.tally || {};
      return sky + card + `<h3>${T.voteOut}</h3>` + (meAlive ? `<div class="pg-options dk-vote">${others.map(p => `
          <button type="button" class="pg-opt ${g.myVote === p.userId ? "is-picked" : ""}" data-accuse="${p.userId}" ${WATCH ? "disabled" : ""}><span>${esc(p.name)}</span><span class="dk-stack">${"📄".repeat(tally[p.userId] || 0)}</span></button>`).join("")}
          <button type="button" class="pg-opt ${g.myVote === 0 ? "is-picked" : ""}" data-accuse="0" ${WATCH ? "disabled" : ""}>${T.skipVote}</button></div>` : `<p class="pg-done">${T.nightOut}</p>`) + log() + hchat;
    }
    if (S.phase === "lastword") {
      return sky + card + `<div class="dk-lock ${reduce ? "" : "is-drama"}"><span>🎓</span><b>${esc(nameOf(g.expelled))}</b><small>${T.expelledNow}</small></div>` +
        (g.expelled === ME && !WATCH ? `<form class="pg-form" data-form="word"><label class="label">${T.lastWord}</label><input class="input input-lg" data-draft="word" maxlength="200" required autofocus autocomplete="off"><button class="btn btn-primary" type="submit">${T.submit}</button></form>` : `<p class="pg-done">${T.lastWordWait}</p>`) + hchat;
    }
    if (S.phase === "role") {
      return sky + `<div class="pg-reveal dk-flip ${reduce ? "" : "is-drama"}"><small>${esc(nameOf(g.expelled))}</small><b>${(R[g.expelledRole] || [""])[0]} ${roleName(g.expelledRole)}</b>${g.lastWord ? `<p>«${esc(g.lastWord)}»</p>` : ""}</div>` + card + hchat;
    }
    if (S.phase === "reveal") {
      const roles = g.roles || {};
      return `<div class="pg-reveal ${reduce ? "" : "is-drama"} dk-end ${g.winner}"><small>${T.winnerIs}</small><b>${g.winner === "students" ? "🎓 " + T.winStudents : "🦊 " + T.winHackers}</b></div>
        <ul class="dk-roles">${S.players.filter(p => roles[p.userId]).map(p => `<li class="${alive.has(p.userId) ? "" : "is-out"}"><span>${R[roles[p.userId]][0]}</span><b>${esc(p.name)}</b><small>${roleName(roles[p.userId])}</small></li>`).join("")}</ul>` + log() + hchat;
    }
    return sky + card;
  }

  // ---- Explain without words
  function taboo() {
    const g = S.game; if (!g) return "";
    const me = S.players.find(p => p.userId === ME);
    const score = `<div class="pg-teams"><span class="${g.team === 0 ? "is-on" : ""}">${T.teamA}: <b>${g.teamScore[0]}</b></span><span class="${g.team === 1 ? "is-on" : ""}">${T.teamB}: <b>${g.teamScore[1]}</b></span></div>`;
    const feed = `<ul class="pg-feed">${g.feed.map(f => `<li class="${f.userId === g.explainer ? "is-hint" : f.ok ? "is-ok" : ""}"><b>${esc(nameOf(f.userId))}:</b> ${esc(f.text)} ${f.ok && f.userId !== g.explainer ? "✓" : ""}</li>`).join("")}</ul>`;
    let body = `<p class="muted">${T.explainer}: <b>${esc(nameOf(g.explainer))}</b> (${g.team === 0 ? T.teamA : T.teamB})</p>`;
    if (g.card) body += `<div class="pg-card"><small>${T.concept}</small><b>${esc(g.card.title)}</b><p class="text-sm">${T.forbidden}: ${g.card.forbidden.map(esc).join(", ") || "—"}</p></div>`;
    if (S.phase === "explain" && !WATCH) {
      if (g.explainer === ME) body += `<form class="pg-form" data-form="hint"><input class="input input-lg" data-draft="hint" maxlength="200" required autofocus autocomplete="off" placeholder="${T.hint}"><button class="btn btn-primary" type="submit">${T.send}</button><button class="btn btn-ghost" type="button" data-skipcard>${T.skip}</button></form>`;
      else if (g.canGuess) body += `<form class="pg-form" data-form="guess"><input class="input input-lg" data-draft="guess" maxlength="60" required autofocus autocomplete="off" placeholder="${T.guessIt}"><button class="btn btn-primary" type="submit">${T.send}</button></form>`;
      else if (me && me.team !== g.team) body += `<p class="subtle">${T.watchTeam}</p>`;
    }
    return score + body + feed;
  }

  // ---- Code Run: lanes on a track, my own question stream
  function run() {
    const g = S.game; if (!g) return "";
    const lanes = [...g.lanes].sort((a, b) => b.pos - a.pos || a.userId - b.userId);
    const track = `<div class="run-track" style="--n:${g.track}">${lanes.map(l => `
      <div class="run-lane ${l.userId === ME ? "is-me" : ""} ${l.done ? "is-done" : ""}">
        <span class="run-name">${esc(l.userId === ME ? T.runYou : nameOf(l.userId))}</span>
        <div class="run-road"><i class="run-steps"></i><span class="run-car av-${l.userId % 6 + 1}" style="--p:${l.pos / g.track}">${l.done ? (["🥇", "🥈", "🥉"][l.place - 1] || "🏁") : esc(initials(nameOf(l.userId)))}</span><b class="run-flag">🏁</b></div>
        <small class="tabular">${l.pos}/${g.track}</small>
      </div>`).join("")}</div>`;
    const mine = g.lanes.find(l => l.userId === ME);
    if (WATCH || !mine) return track;
    if (mine.done) return track + `<p class="pg-done">🏁 ${T.runDone} <b>${mine.place}</b></p>`;
    const locked = g.lockedUntil && new Date(g.lockedUntil).getTime() > Date.now() + skew;
    if (locked) setTimeout(() => S && render(S), new Date(g.lockedUntil).getTime() - (Date.now() + skew) + 50);
    const flash = g.last == null ? "" : `<div class="run-flash ${g.last ? "ok" : "bad"}">${g.last ? T.runRight : T.runWrong}</div>`;
    return track + (g.question ? `<div class="run-q ${locked ? "is-locked" : ""}" data-n="${g.question.n}">${flash}${question(g.question)}
      <div class="pg-options">${g.question.options.map((o, i) => `<button type="button" class="pg-opt" data-answer="${i}" ${locked ? "disabled" : ""}><span>${esc(o)}</span></button>`).join("")}</div>
      ${locked ? `<p class="run-pen">⏳ ${T.runPenalty}</p>` : `<p class="text-xs subtle">⚡ ${T.runFast} (${g.fastSec} ${T.sec})</p>`}</div>` : "");
  }

  // ---- Code Battle 3×3: two teams answer together
  function battle() {
    const g = S.game; if (!g?.question) return "";
    const rev = S.phase === "reveal";
    const me = S.players.find(p => p.userId === ME);
    const team = t => S.players.filter(p => p.team === t && (!p.isTeacher)).map(p => `<span class="bt-mate ${g.answered.includes(p.userId) ? "is-in" : ""} ${rev && (g.picks || []).some(x => x.userId === p.userId && x.choice === g.correct) ? "is-ok" : ""}" title="${esc(p.name)}">${esc(initials(p.name))}</span>`).join("");
    const board = `<div class="bt-board">
      <div class="bt-team a ${me?.team === 0 ? "is-mine" : ""}"><small>${T.teamA}</small><b class="tabular">${g.teamScore[0]}</b>${rev && g.lastGain?.[0] > 0 ? `<em>+${g.lastGain[0]}</em>` : ""}<div class="bt-mates">${team(0)}</div></div>
      <span class="bt-vs">VS</span>
      <div class="bt-team b ${me?.team === 1 ? "is-mine" : ""}"><small>${T.teamB}</small><b class="tabular">${g.teamScore[1]}</b>${rev && g.lastGain?.[1] > 0 ? `<em>+${g.lastGain[1]}</em>` : ""}<div class="bt-mates">${team(1)}</div></div></div>`;
    const opts = `<div class="pg-options">${g.question.options.map((o, i) => {
      const who = rev ? (g.picks || []).filter(x => x.choice === i).map(x => nameOf(x.userId)) : [];
      return `<button type="button" class="pg-opt ${g.myAnswer === i ? "is-picked" : ""} ${rev && i === g.correct ? "is-right" : ""} ${rev && g.myAnswer === i && i !== g.correct ? "is-wrong" : ""}" data-answer="${i}" ${g.myAnswer != null || rev || WATCH ? "disabled" : ""}>
        <span>${esc(o)}</span>${who.length ? `<small class="pg-meta">${who.map(esc).join(", ")}</small>` : ""}</button>`;
    }).join("")}</div>`;
    return board + head(`<span class="text-xs subtle">${T.answeredN}: ${g.answered.length}</span>`) + question(g.question) + opts
      + (!rev && g.myAnswer != null ? `<p class="pg-done">✓ ${T.yourPick}</p>` : "")
      + (rev && g.explanation ? `<p class="pg-expl"><b>${T.explanation}:</b> ${esc(g.explanation)}</p>` : "");
  }

  // ---- Memory duel
  function memory() {
    const g = S.game; if (!g) return "";
    const [a, b] = g.duelists, mine = g.current === ME;
    const side = id => { const p = S.players.find(x => x.userId === id); return p ? `<div class="md-side ${g.current === id && S.phase !== "final" ? "is-turn" : ""} ${id === ME ? "is-me" : ""}"><span class="avatar av-${(id % 6 + 6) % 6 + 1}">${esc(initials(p.name))}</span><b>${esc(p.name)}</b><b class="tabular">${p.score}</b></div>` : ""; };
    const status = WATCH || !g.duelists.includes(ME) ? `${T.duelWait} <b>${esc(nameOf(g.current))}</b>` : mine ? `<b>${T.duelTurn}</b>` : `${T.duelWait} <b>${esc(nameOf(g.current))}</b>`;
    return `<div class="md-top">${side(a)}<span class="md-left"><small>${T.pairsLeft}</small><b>${g.left}</b></span>${side(b)}</div>
      <p class="md-status ${mine ? "is-mine" : ""}">${status}</p>
      <div class="md-grid">${g.cards.map(c => `<button type="button" class="md-card ${c.up ? "up" : ""} ${c.done ? "done" : ""} ${c.done && c.by === ME ? "mine" : ""}" data-flip="${c.i}" ${!mine || c.up || S.phase !== "turn" || WATCH ? "disabled" : ""} style="--d:${c.i * 25}ms">
        <span class="md-back">?</span><span class="md-face ${c.kind || ""}">${c.up ? `<small>${c.kind === "a" ? T.cardA : T.cardQ}</small>${esc(c.text)}` : ""}</span></button>`).join("")}</div>`;
  }

  // ---- Secret word
  function secret() {
    const g = S.game; if (!g) return "";
    const lead = g.leader === ME, done = g.solved.includes(ME), rev = S.phase === "reveal";
    let top = head(`<span class="text-xs subtle">${T.leader}: <b>${esc(nameOf(g.leader))}</b></span>`);
    top += g.word ? `<div class="pg-card sw-word ${rev ? "is-rev" : ""}"><small>${lead && !rev ? T.yourWord : T.concept}</small><b>${esc(g.word)}</b></div>`
      : `<div class="sw-blanks" aria-label="${g.letters} ${T.letters}">${Array.from({ length: Math.min(g.letters, 24) }, () => "<i></i>").join("")}<small>${g.letters} ${T.letters}</small></div>`;
    const feed = `<ul class="pg-feed sw-feed">${g.feed.map(f => `<li class="${f.clue ? "is-hint" : f.ok ? "is-ok" : ""}"><b>${esc(nameOf(f.userId))}:</b> ${f.ok ? "✓ " + T.gotIt : esc(f.text)}</li>`).join("")}</ul>`;
    let form = "";
    if (S.phase === "clue" && !WATCH) {
      if (lead) form = `<form class="pg-form" data-form="hint"><input class="input input-lg" data-draft="hint" maxlength="80" required autofocus autocomplete="off" placeholder="${T.clueHere}"><button class="btn btn-primary" type="submit">${T.send}</button></form>`;
      else if (done) form = `<p class="pg-done">✓ ${T.solvedYou}</p>`;
      else form = `<form class="pg-form" data-form="guess"><input class="input input-lg" data-draft="guess" maxlength="80" required autofocus autocomplete="off" placeholder="${T.guessHere}"><button class="btn btn-primary" type="submit">${T.send}</button></form>`;
    }
    return top + form + feed;
  }

  // ---- Who am I?
  function whoami() {
    const g = S.game; if (!g) return "";
    const hero = g.hero === ME, rev = S.phase === "reveal";
    let top = head(`<span class="text-xs subtle">${T.tries}: <b>${g.triesLeft}</b></span>`);
    top += `<div class="wa-hero ${hero ? "is-me" : ""}"><span class="avatar av-${g.hero % 6 + 1}">${esc(initials(nameOf(g.hero)))}</span><div><small>${T.hero}</small><b>${esc(nameOf(g.hero))}</b></div>
      <span class="wa-sticker ${g.word ? "" : "is-hidden"}">${g.word ? esc(g.word) : "?"}</span></div>`;
    if (hero && !rev) top += `<p class="muted text-center">${T.youHero}</p>`;
    else if (!rev && g.word) top += `<p class="muted text-center">${T.heroIs} <b>${esc(g.word)}</b></p>`;
    const qs = [...g.questions].reverse();
    const list = `<ul class="wa-qs">${qs.map((q, n) => `<li class="${n === 0 && !rev ? "is-last" : ""}"><span class="wa-q">❓ ${esc(q.q)}</span>
      <span class="wa-tally"><b class="y">👍 ${q.yes}</b><b class="n">👎 ${q.no}</b><b class="m">🤔 ${q.maybe}</b></span>
      ${n === 0 && !hero && !rev && !WATCH ? `<span class="wa-reply">${["yes", "no", "maybe"].map(v => `<button type="button" class="btn btn-sm ${q.mine === v ? "btn-primary" : "btn-secondary"}" data-reply="${v}">${T[v]}</button>`).join("")}</span>` : ""}</li>`).join("")}</ul>`;
    let form = "";
    if (S.phase === "play" && hero && !WATCH) form = `<form class="pg-form" data-form="ask"><input class="input input-lg" data-draft="ask" maxlength="120" required autofocus autocomplete="off" placeholder="${T.askHere}"><button class="btn btn-primary" type="submit">${T.ask}</button></form>
      <form class="pg-form" data-form="guess"><input class="input" data-draft="guessw" maxlength="60" required autocomplete="off" placeholder="${T.guessWho}"><button class="btn btn-secondary" type="submit">${T.send}</button></form>
      ${g.guesses.length ? `<p class="text-xs subtle">✗ ${g.guesses.map(esc).join(", ")}</p>` : ""}`;
    if (S.phase === "play" && !hero && !g.questions.length) form = `<p class="subtle text-center">${T.waitQ}</p>`;
    return top + form + list;
  }

  // ------------------------------------------------------------------ events
  stage.addEventListener("submit", async e => {
    const f = e.target.closest("[data-form]"); if (!f) return;
    e.preventDefault();
    const input = f.querySelector("input"), text = input.value.trim(); if (!text) return;
    const kind = f.dataset.form, sel = f.querySelector("select[name=target]");
    if (await act(kind, sel ? { text, target: +sel.value } : { text })) { input.value = ""; drafts[kind] = ""; }
  });
  stage.addEventListener("click", async e => {
    const b = e.target.closest("button"); if (!b || b.disabled) return;
    if (b.dataset.start !== undefined) { const r = await conn.invoke("Start"); if (!r.ok) err(r.error); }
    else if (b.dataset.ready !== undefined) { b.disabled = true; await conn.invoke("Ready", b.dataset.ready === "1"); }
    else if (b.dataset.lobbyVoice !== undefined) $("#pVoiceBtn").click();
    else if (b.dataset.vote !== undefined) act("vote", { index: +b.dataset.vote });
    else if (b.dataset.buzz !== undefined) { if (!reduce) b.classList.add("is-press"); act("buzz"); }
    else if (b.dataset.answer !== undefined) act("answer", { index: +b.dataset.answer });
    else if (b.dataset.accuse !== undefined) act("vote", { target: +b.dataset.accuse });
    else if (b.dataset.guessidx !== undefined) act("guess", { index: +b.dataset.guessidx });
    else if (b.dataset.skipdiscuss !== undefined) act("skip_discuss");
    else if (b.dataset.skipcard !== undefined) act("skip");
    else if (b.dataset.spyaccuse !== undefined) act("accuse");
    else if (b.dataset.dkhack !== undefined) act("hack", { target: +b.dataset.dkhack });
    else if (b.dataset.dkswap !== undefined) act("swap", { cell: b.dataset.dkswap });
    else if (b.dataset.dkprot !== undefined) act("protect", { target: +b.dataset.dkprot });
    else if (b.dataset.dkcheck !== undefined) act("check", { target: +b.dataset.dkcheck });
    else if (b.dataset.dktests !== undefined) act("tests");
    else if (b.dataset.flip !== undefined) act("flip", { index: +b.dataset.flip });
    else if (b.dataset.reply !== undefined) act("reply", { value: b.dataset.reply });
    else if (b.dataset.spyopen !== undefined) { const box = stage.querySelector("[data-spyguess]"); if (box) box.hidden = !box.hidden; }
  });
  // space bar = buzzer (projector mode)
  document.addEventListener("keydown", e => {
    if (e.code === "Space" && GAME === "buzz" && S?.phase === "question" && !/INPUT|TEXTAREA/.test(document.activeElement?.tagName)) { e.preventDefault(); act("buzz"); }
  });

  $("#pChatForm").addEventListener("submit", async e => {
    e.preventDefault();
    const i = e.target.querySelector("input"), text = i.value.trim(); if (!text) return;
    const r = await conn.invoke("Say", text, null, "all"); if (!r.ok) err(r.error); else i.value = "";
  });
  $("#pPhrases").addEventListener("click", async e => {
    const b = e.target.closest("[data-phrase]"); if (!b) return;
    const r = await conn.invoke("Say", null, b.dataset.phrase, "all"); if (!r.ok) err(r.error);
  });
  $("#pPlayers").addEventListener("click", async e => {
    const m = e.target.closest("[data-mod]"), rep = e.target.closest("[data-report]");
    if (m) { await conn.invoke("Moderate", +m.dataset.uid, m.dataset.mod); }
    if (rep) { const r = await conn.invoke("Report", +rep.dataset.report, "chat", null); if (r.ok) toast(T.reported); }
  });
  $("#pPlayers").addEventListener("input", e => { const v = e.target.closest("[data-vol]"); if (v) Voice.setVolume(+v.dataset.vol, +v.value); });

  // ------------------------------------------------------------------ voice (WebRTC mesh)
  const Voice = (() => {
    const peers = new Map(), gains = new Map(), speaking = new Set();
    let stream = null, on = false, open = false, talking = false, deaf = false;
    const ice = window.PARTY_ICE || [{ urls: "stun:stun.l.google.com:19302" }];
    const send = (to, type, payload) => conn.invoke("Voice", to, type, payload ?? {}).catch(() => { });
    const consented = () => localStorage.getItem("edu_voice_ok") === "1";

    function setTalk(v) {
      talking = v;
      stream?.getAudioTracks().forEach(t => t.enabled = (open || talking));
      $("#pPtt")?.classList.toggle("is-on", talking);
      send(0, "state", { talking: open || talking });
      mark(ME, open || talking);
    }
    function mark(uid, v) { if (v) speaking.add(uid); else speaking.delete(uid); document.querySelectorAll(`.pp[data-uid="${uid}"], .lb-seat[data-speak="${uid}"]`).forEach(x => x.classList.toggle("is-speaking", v)); }

    async function start() {
      if (!consented() && !confirm(T.consent)) return;
      localStorage.setItem("edu_voice_ok", "1");
      try { stream = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true } }); }
      catch { toast(T.micFail); return; }
      on = true; setTalk(false);
      $("#pVoiceBar").hidden = false; $("#pVoiceBtn span").textContent = T.leaveVoice;
      send(0, "hello");
    }
    function stop(msg) {
      if (!on) return;
      peers.forEach(p => p.close()); peers.clear(); gains.clear(); speaking.clear();
      stream?.getTracks().forEach(t => t.stop()); stream = null; on = false;
      $("#pVoiceBar").hidden = true; $("#pVoiceBtn span").textContent = T.joinVoice;
      document.querySelectorAll("audio[data-peer]").forEach(a => a.remove());
      if (msg) toast(msg);
    }
    function peer(uid) {
      let pc = peers.get(uid);
      if (pc) return pc;
      pc = new RTCPeerConnection({ iceServers: ice });
      stream.getTracks().forEach(t => pc.addTrack(t, stream));
      pc.onicecandidate = e => { if (e.candidate) send(uid, "ice", e.candidate.toJSON()); };
      pc.ontrack = e => {
        let a = document.querySelector(`audio[data-peer="${uid}"]`);
        if (!a) { a = document.createElement("audio"); a.dataset.peer = uid; a.autoplay = true; document.body.appendChild(a); }
        a.srcObject = e.streams[0]; a.volume = deaf ? 0 : (gains.get(uid) ?? 1);
      };
      pc.onconnectionstatechange = () => { if (["failed", "closed"].includes(pc.connectionState)) { peers.delete(uid); document.querySelector(`audio[data-peer="${uid}"]`)?.remove(); } };
      peers.set(uid, pc);
      return pc;
    }
    async function signal(m) {
      if (m.type === "state") { mark(m.from, !!m.payload?.talking); return; }
      if (m.type === "bye") { peers.get(m.from)?.close(); peers.delete(m.from); document.querySelector(`audio[data-peer="${m.from}"]`)?.remove(); mark(m.from, false); return; }
      if (!on) return;
      try {
        if (m.type === "hello") {
          // the newcomer said hello: the one with the smaller id makes the offer (no glare)
          const pc = peer(m.from);
          const offer = await pc.createOffer(); await pc.setLocalDescription(offer); send(m.from, "offer", offer);
        } else if (m.type === "offer") {
          const pc = peer(m.from);
          await pc.setRemoteDescription(m.payload);
          const ans = await pc.createAnswer(); await pc.setLocalDescription(ans); send(m.from, "answer", ans);
        } else if (m.type === "answer") { await peers.get(m.from)?.setRemoteDescription(m.payload); }
        else if (m.type === "ice") { await peers.get(m.from)?.addIceCandidate(m.payload); }
      } catch (e) { console.warn("voice", e); }
    }
    $("#pVoiceBtn").addEventListener("click", () => on ? stop() : start());
    $("#pOpenMic").addEventListener("change", e => { open = e.target.checked; setTalk(talking); });
    const ptt = $("#pPtt");
    ["pointerdown"].forEach(ev => ptt.addEventListener(ev, () => setTalk(true)));
    ["pointerup", "pointerleave", "pointercancel"].forEach(ev => ptt.addEventListener(ev, () => talking && setTalk(false)));
    $("#pDeafen").addEventListener("click", e => { deaf = !deaf; e.currentTarget.classList.toggle("is-on", deaf); document.querySelectorAll("audio[data-peer]").forEach(a => a.volume = deaf ? 0 : (gains.get(+a.dataset.peer) ?? 1)); });
    document.addEventListener("keydown", e => { if (on && e.code === "KeyV" && !e.repeat && !/INPUT|TEXTAREA/.test(document.activeElement?.tagName)) setTalk(true); });
    document.addEventListener("keyup", e => { if (on && e.code === "KeyV") setTalk(false); });
    document.addEventListener("visibilitychange", () => { if (document.hidden && talking) setTalk(false); });
    return {
      get on() { return on; }, speaking, signal, stop,
      rejoin() { if (on) { peers.forEach(p => p.close()); peers.clear(); send(0, "hello"); } },
      volume: uid => gains.get(uid) ?? 1,
      setVolume(uid, v) { gains.set(uid, v); const a = document.querySelector(`audio[data-peer="${uid}"]`); if (a && !deaf) a.volume = v; },
    };
  })();
})();
