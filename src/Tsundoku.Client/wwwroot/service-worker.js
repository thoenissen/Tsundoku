// Development service worker: everything is fetched from the network, so changes are visible on the next load.
// The published application uses service-worker.published.js, which precaches the app shell.
self.addEventListener('message', event => {
    if (event.data && event.data.type === 'SKIP_WAITING') {
        self.skipWaiting();
    }
});

self.addEventListener('fetch', () => { });
