self.importScripts('./service-worker-assets.js');
const cacheName = 'campuscare-' + self.assetsManifest.version;
const paths = self.assetsManifest.assets.filter(asset =>
    /\.(?:html|css|js|wasm|woff2|dat|png|webmanifest|json)$/.test(asset.url) &&
    !asset.url.startsWith('service-worker')).map(asset => asset.url);
self.addEventListener('install', event => event.waitUntil(caches.open(cacheName).then(cache => cache.addAll(paths))));
self.addEventListener('activate', event => event.waitUntil(
    caches.keys().then(keys => Promise.all(keys.filter(k => k.startsWith('campuscare-') && k !== cacheName).map(k => caches.delete(k))))));
self.addEventListener('fetch', event => {
    const url = new URL(event.request.url);
    if (event.request.method !== 'GET' || url.origin !== self.location.origin ||
        url.pathname.startsWith('/api/') || url.pathname.startsWith('/hubs/')) return;
    if (event.request.mode === 'navigate') {
        event.respondWith(fetch(event.request).catch(() => caches.match('index.html')));
    } else {
        event.respondWith(caches.open(cacheName).then(async cache => await cache.match(event.request) || fetch(event.request)));
    }
});
