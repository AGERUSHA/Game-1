/* Island life: buys restoration steps without a page reload and animates the place. The server decides everything
   (balance, unlocks, price); this file only shows its answer. Without JS the forms post and the page reloads. */
(function () {
  "use strict";
  const D = window.ISL; if (!D) return;
  const $ = (s, r = document) => r.querySelector(s);
  const toast = (t, icon) => window.eduToast ? window.eduToast(t, icon) : alert(t);

  document.addEventListener("submit", async e => {
    const f = e.target.closest("[data-isl-form]"); if (!f) return;
    e.preventDefault();
    const btn = f.querySelector("[data-isl-buy]"); if (btn.disabled) return;
    btn.disabled = true;
    const id = f.location.value;
    let r;
    try {
      const res = await fetch("/Island/Restore", { method: "POST", body: new FormData(f), headers: { Accept: "application/json" }, credentials: "same-origin" });
      r = await res.json();
    } catch { r = { ok: false, error: "net" }; }
    if (!r.ok) { toast(D.t[r.error] || D.t.stars, "alert-circle"); btn.disabled = false; return; }
    apply(id, r);
  });

  function apply(id, r) {
    const place = D.places.find(p => p.id === id);
    const card = $(`[data-isl-place="${id}"]`);
    // the art grows to the new stage, on the map and on the card
    document.querySelectorAll(`[data-isl-art="${id}"]`).forEach(el => {
      el.textContent = place.art[r.stage];
      el.classList.remove("grow-in"); void el.offsetWidth; el.classList.add("grow-in");
    });
    card.querySelectorAll("[data-isl-dots] i").forEach((d, i) => d.classList.toggle("on", i < r.stage));
    card.querySelectorAll("[data-isl-step]").forEach((li, i) => { li.classList.toggle("done", i < r.stage); li.classList.toggle("next", i === r.stage); });
    $("[data-isl-balance]").textContent = r.balance;
    const next = place.steps[r.stage];
    const form = card.querySelector("[data-isl-form]");
    if (next) {
      form.querySelector("[data-isl-next]").textContent = next.name;
      form.querySelector("[data-isl-cost]").textContent = next.cost;
      form.querySelector("[data-isl-buy]").dataset.cost = next.cost;
    } else {
      form.outerHTML = `<p class="isl-done">✨ ${D.t.full}</p>`;
      $(`[data-isl-spot="${id}"]`)?.classList.add("is-done");
    }
    // every buy button: affordable or not with the new balance
    document.querySelectorAll("[data-isl-buy]").forEach(b => {
      const ok = r.balance >= +b.dataset.cost;
      b.disabled = !ok; b.classList.toggle("btn-primary", ok); b.classList.toggle("btn-secondary", !ok);
    });
    // stage 2 of a place opens the next one: reload to show it unlocked (the server is the source of truth)
    const idx = D.places.findIndex(p => p.id === id);
    if (r.stage === 2 && idx < D.places.length - 1 && $(`[data-isl-place="${D.places[idx + 1].id}"]`)?.classList.contains("is-locked")) {
      toast(D.t.opened, "sparkles"); setTimeout(() => location.reload(), 1400);
    } else toast(r.locationDone ? D.t.full : D.t.restored, "sparkles");
    if (r.xp > 0) setTimeout(() => window.eduCelebrate?.({ xp: r.xp }), 300);
  }

  // a tap on the map scrolls to the place's card
  document.addEventListener("click", e => {
    const s = e.target.closest("[data-isl-spot]"); if (!s) return;
    const c = $(`[data-isl-place="${s.dataset.islSpot}"]`);
    c?.scrollIntoView({ behavior: "smooth", block: "center" });
    c?.classList.remove("flash"); void c?.offsetWidth; c?.classList.add("flash");
  });
})();
