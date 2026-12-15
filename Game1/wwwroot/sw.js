/* EDU AI service worker: makes the site installable and keeps the app shell (styles, scripts, icons) cached so it
   opens fast on a phone. Pages and API answers are personal, so they are never cached — only the offline page is. */
const CACHE = "edu-shell-v2";
const SHELL = ["/offline.html", "/img/icon-192.png", "/lib/lucide/lucide.min.js"];

self.addEventListener("install", e => { e.waitUntil(caches.open(CACHE).then(c => c.addAll(SHELL)).then(() => self.skipWaiting())); });
self.addEventListener("activate", e => {
  e.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(k => k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim()));
});
self.addEventListener("fetch", e => {
  const req = e.request, url = new URL(req.url);
  if (req.method !== "GET" || url.origin !== location.origin || url.pathname.startsWith("/hubs/")) return;
  // static files: from the cache first, refreshed in the background
  if (/^\/(css|js|lib|img|fonts)\//.test(url.pathname)) {
    e.respondWith(caches.open(CACHE).then(async c => {
      const hit = await c.match(req);
      const net = fetch(req).then(r => { if (r.ok) c.put(req, r.clone()); return r; }).catch(() => hit);
      return hit || net;
    }));
    return;
  }
  // pages: always the network; without it, the offline page
  if (req.mode === "navigate") e.respondWith(fetch(req).catch(() => caches.match("/offline.html")));
});
