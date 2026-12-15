/* Installable app: registers the service worker and shows the "Install" button when the browser offers it. */
(function () {
  "use strict";
  if ("serviceWorker" in navigator && (location.protocol === "https:" || location.hostname === "localhost")) {
    window.addEventListener("load", () => navigator.serviceWorker.register("/sw.js").catch(() => { }));
  }
  let offer = null;
  window.addEventListener("beforeinstallprompt", e => {
    e.preventDefault(); offer = e;
    document.querySelectorAll("[data-install]").forEach(b => b.hidden = false);
  });
  window.addEventListener("appinstalled", () => document.querySelectorAll("[data-install]").forEach(b => b.hidden = true));
  document.addEventListener("click", async e => {
    if (!e.target.closest("[data-install]") || !offer) return;
    offer.prompt(); await offer.userChoice.catch(() => null); offer = null;
    document.querySelectorAll("[data-install]").forEach(b => b.hidden = true);
  });
})();
