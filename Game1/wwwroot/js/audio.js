/* EduAudio — music and sound effects for the games, all generated with Web Audio (no audio files, nothing to license).
   Two channels with their own volume: music (a short procedural loop per game mood) and effects.
   Settings live in localStorage ("edu_audio"): global music / effects switches, volumes and per-game music off.
   Music starts only after a user gesture (browser autoplay rules), pauses while the tab is hidden and is
   ducked while something speaks (speechSynthesis). */
(() => {
  const KEY = "edu_audio", OLD_SFX = "edu_games_sound";
  const defaults = { music: false, sfx: false, musicVol: .35, sfxVol: .7, off: {} };
  let cfg;
  try { cfg = { ...defaults, ...JSON.parse(localStorage.getItem(KEY) || "{}") }; } catch { cfg = { ...defaults }; }
  try { if (localStorage.getItem(KEY) == null && localStorage.getItem(OLD_SFX) === "1") cfg.sfx = true; } catch { }
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(cfg)); localStorage.setItem(OLD_SFX, cfg.sfx ? "1" : "0"); } catch { } emit(); };
  const listeners = new Set();
  const emit = () => listeners.forEach(f => { try { f(cfg); } catch { } });

  let ctx, master, musicBus, sfxBus, duck;
  function audio() {
    if (ctx) return ctx;
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return null;
    ctx = new AC();
    master = ctx.createGain(); master.connect(ctx.destination);
    duck = ctx.createGain(); duck.connect(master);
    musicBus = ctx.createGain(); musicBus.connect(duck);
    sfxBus = ctx.createGain(); sfxBus.connect(master);
    applyVolumes();
    return ctx;
  }
  function applyVolumes() {
    if (!ctx) return;
    musicBus.gain.setTargetAtTime(cfg.music ? cfg.musicVol * .5 : 0, ctx.currentTime, .05);
    sfxBus.gain.setTargetAtTime(cfg.sfx ? cfg.sfxVol : 0, ctx.currentTime, .02);
  }

  /* ---------- music: a scheduler plays a 4-chord loop with bass, pad and a gentle arpeggio ---------- */
  const MOODS = {
    calm:   { bpm: 76,  root: 57, scale: [0, 2, 4, 7, 9],     chords: [0, 5, 3, 4], wave: "sine" },
    focus:  { bpm: 92,  root: 55, scale: [0, 2, 3, 7, 10],    chords: [0, 3, 4, 3], wave: "triangle" },
    upbeat: { bpm: 118, root: 60, scale: [0, 2, 4, 7, 9],     chords: [0, 4, 5, 3], wave: "square" },
    tense:  { bpm: 104, root: 52, scale: [0, 1, 3, 7, 8],     chords: [0, 1, 0, 6], wave: "sawtooth" },
  };
  const GAME_MOOD = {
    match3: "upbeat", blitz: "upbeat", truefalse: "upbeat", pairs: "upbeat", scramble: "upbeat", oddone: "upbeat", algorace: "upbeat",
    garden: "calm", puzzle: "calm", robot: "calm", sort: "calm", kodl: "calm",
    bughunt: "focus", output: "focus", sqldet: "focus", regex: "focus",
    cyberlock: "tense",
  };
  const midi = n => 440 * Math.pow(2, (n - 69) / 12);
  let mood = null, game = null, timer = 0, step = 0, nextAt = 0;

  function note(freq, at, dur, type, vol) {
    const o = ctx.createOscillator(), g = ctx.createGain();
    o.type = type; o.frequency.value = freq;
    g.gain.setValueAtTime(0, at);
    g.gain.linearRampToValueAtTime(vol, at + Math.min(.04, dur / 4));
    g.gain.exponentialRampToValueAtTime(.0001, at + dur);
    o.connect(g).connect(musicBus); o.start(at); o.stop(at + dur + .05);
  }
  function schedule() {
    const m = MOODS[mood]; if (!m || !ctx) return;
    const beat = 60 / m.bpm / 2;   // eighth notes
    while (nextAt < ctx.currentTime + .25) {
      const bar = Math.floor(step / 8) % m.chords.length, pos = step % 8;
      const chordRoot = m.root + m.scale[m.chords[bar] % m.scale.length] + (m.chords[bar] >= m.scale.length ? 12 : 0);
      if (pos === 0) {
        note(midi(chordRoot - 24), nextAt, beat * 7.5, "sine", .22);                         // bass
        [0, 4, 7].forEach(i => note(midi(chordRoot + i), nextAt, beat * 7.8, "sine", .045)); // pad
      }
      if (pos === 4 && m.bpm > 100) note(midi(chordRoot - 12), nextAt, beat * 1.5, "sine", .12);
      if (pos % 2 === 0 || m.bpm > 100) {
        const deg = m.scale[(pos * 3 + bar) % m.scale.length];
        note(midi(m.root + 12 + deg), nextAt, beat * .9, m.wave, m.wave === "sine" ? .07 : .025);   // arpeggio
      }
      nextAt += beat; step++;
    }
  }
  function startMusic() {
    if (!mood || !cfg.music || (game && cfg.off[game]) || document.hidden) return;
    if (!audio()) return;
    if (ctx.state === "suspended") ctx.resume().catch(() => { });
    if (timer) return;
    nextAt = ctx.currentTime + .1; step = 0;
    timer = setInterval(schedule, 100); schedule();
  }
  function stopMusic() { clearInterval(timer); timer = 0; }

  document.addEventListener("visibilitychange", () => {
    if (document.hidden) { stopMusic(); ctx?.suspend?.().catch(() => { }); }
    else { ctx?.resume?.().catch(() => { }); startMusic(); }
  });
  // ducking: music goes quiet while the page speaks
  setInterval(() => {
    if (!ctx || !window.speechSynthesis) return;
    duck.gain.setTargetAtTime(speechSynthesis.speaking ? .25 : 1, ctx.currentTime, .15);
  }, 300);
  // browsers start audio only after a gesture
  const unlock = () => { if (cfg.music) startMusic(); else if (cfg.sfx) audio()?.resume?.(); };
  ["pointerdown", "keydown"].forEach(t => document.addEventListener(t, unlock, { once: true, capture: true }));

  window.EduAudio = {
    get settings() { return { ...cfg, off: { ...cfg.off } }; },
    onChange(f) { listeners.add(f); return () => listeners.delete(f); },
    /** Destination node for effects, or null when effects are off. */
    sfxOut() { if (!cfg.sfx) return null; audio(); if (ctx?.state === "suspended") ctx.resume().catch(() => { }); return sfxBus; },
    get ctx() { return audio(); },
    /** Sets the music of the page: by game id or mood name ("calm" | "focus" | "upbeat" | "tense"). */
    setScene(id) { game = id; mood = GAME_MOOD[id] || MOODS[id] && id || "calm"; stopMusic(); startMusic(); },
    set(patch) {
      Object.assign(cfg, patch); save(); applyVolumes();
      if (cfg.music) startMusic(); else stopMusic();
    },
    toggleMusic() { this.set({ music: !cfg.music }); },
    toggleSfx() { this.set({ sfx: !cfg.sfx }); },
    /** Music on/off for one game only. */
    toggleGame(id) { const off = { ...cfg.off }; if (off[id]) delete off[id]; else off[id] = true; cfg.off = off; save(); stopMusic(); startMusic(); },
    musicPlaying: () => !!timer,
  };
})();
