// Precaches the app shell, so the application starts without a network connection after the first visit.
// Based on the service worker of the Blazor WebAssembly PWA template, see https://aka.ms/blazor-offline-considerations

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('fetch', event => event.respondWith(onFetch(event)));
self.addEventListener('message', onMessage);

const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.js$/, /\.json$/, /\.css$/, /\.woff2?$/, /\.png$/, /\.svg$/, /\.jpe?g$/, /\.gif$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.webmanifest$/];
const offlineAssetsExclude = [/^service-worker\.js$/];

// Navigations to these paths are handled by the server (sign-in, sign-out, API, health) and never answered with the app shell.
const serverPaths = [/^\/account\//, /^\/api\//, /^\/signin-oidc/, /^\/signout-callback-oidc/, /^\/health/];

const base = '/';
const baseUrl = new URL(base, self.origin);
const manifestUrlList = self.assetsManifest.assets.map(asset => new URL(asset.url, baseUrl).href);

async function onInstall() {
    const assetsRequests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(asset.url, { integrity: asset.hash, cache: 'no-cache' }));

    const cache = await caches.open(cacheName);

    await cache.addAll(assetsRequests);
}

async function onActivate() {
    const cacheKeys = await caches.keys();

    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
}

function onMessage(event) {
    // Sent by the update notice of the application to activate the new version.
    if (event.data && event.data.type === 'SKIP_WAITING') {
        self.skipWaiting();
    }
}

async function onFetch(event) {
    let cachedResponse = null;

    if (event.request.method === 'GET') {
        const url = new URL(event.request.url);
        const isServerPath = url.origin === self.origin && serverPaths.some(pattern => pattern.test(url.pathname));
        const shouldServeIndexHtml = event.request.mode === 'navigate'
            && !isServerPath
            && !manifestUrlList.some(manifestUrl => manifestUrl === event.request.url);

        const request = shouldServeIndexHtml ? 'index.html' : event.request;
        const cache = await caches.open(cacheName);

        cachedResponse = await cache.match(request);
    }

    if (cachedResponse && cachedResponse.redirected) {
        const clonedResponse = cachedResponse.clone();

        cachedResponse = new Response(clonedResponse.body, {
            headers: clonedResponse.headers,
            status: clonedResponse.status,
            statusText: clonedResponse.statusText
        });
    }

    return cachedResponse || fetch(event.request);
}
