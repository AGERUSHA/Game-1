/* Small behaviours shared by the university / invitations / dean / party-game pages:
   copy buttons, confirm before submit, "select all" checkboxes, the group tree picker. */
(function () {
  "use strict";
  const $$ = (s, r = document) => Array.from(r.querySelectorAll(s));
  const T = (window.EDU_STRINGS && window.EDU_STRINGS.campus) || {};

  document.addEventListener("click", async e => {
    const copy = e.target.closest("[data-copy]");
    if (copy) {
      e.preventDefault();
      try {
        await navigator.clipboard.writeText(copy.dataset.copy);
        const old = copy.innerHTML;
        copy.textContent = T.copied || "✓";
        setTimeout(() => { copy.innerHTML = old; if (window.lucide) lucide.createIcons(); }, 1400);
      } catch { window.prompt("", copy.dataset.copy); }
    }
  });

  // <button formaction=… data-confirm-click="Are you sure?">
  document.addEventListener("click", e => {
    const b = e.target.closest("[data-confirm-click]");
    if (b && !window.confirm(b.dataset.confirmClick)) { e.preventDefault(); e.stopPropagation(); }
  }, true);

  // <form data-confirm="Are you sure?">
  document.addEventListener("submit", e => {
    const f = e.target.closest("form[data-confirm]");
    if (f && !window.confirm(f.dataset.confirm)) e.preventDefault();
  }, true);

  // <input type="checkbox" data-check-all="#table">
  document.addEventListener("change", e => {
    const all = e.target.closest("[data-check-all]");
    if (all) {
      const scope = document.querySelector(all.dataset.checkAll);
      if (scope) $$("tbody input[type=checkbox]", scope).forEach(c => { if (!c.disabled) c.checked = all.checked; });
    }
    // group tree: ticking a faculty ticks its groups; a group updates its faculty's state
    const fac = e.target.closest("[data-gp-faculty]");
    if (fac) {
      const box = fac.closest(".gp-faculty");
      $$("[data-gp-group]", box).forEach(c => c.checked = fac.checked);
    }
    const grp = e.target.closest("[data-gp-group]");
    if (grp) {
      const box = grp.closest(".gp-faculty");
      const head = box && box.querySelector("[data-gp-faculty]");
      if (head) {
        const groups = $$("[data-gp-group]", box);
        const on = groups.filter(c => c.checked).length;
        head.checked = on === groups.length && on > 0;
        head.indeterminate = on > 0 && on < groups.length;
      }
    }
  });

  // filter inside a group picker
  document.addEventListener("input", e => {
    const q = e.target.closest("[data-gp-search]");
    if (!q) return;
    const box = q.closest(".group-picker");
    const term = q.value.trim().toLowerCase();
    $$(".gp-group", box).forEach(g => g.hidden = term.length > 0 && !g.textContent.toLowerCase().includes(term));
  });
})();
