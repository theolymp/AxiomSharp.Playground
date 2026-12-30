// Offline support: caches every published asset listed in the generated manifest (service-worker-assets.js).
// The cache name carries the manifest version, which changes with every deployment whose files differ, so a new
// deployment installs a fresh cache and the activate step deletes the old ones.
// Paths are resolved against the scope of this worker, so the app works under any base path
// (the docs site serves it below /<repository>/playground/ and rewrites <base href> in index.html after the build).
self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall(event)));
self.addEventListener('activate', event => event.waitUntil(onActivate(event)));
self.addEventListener('fetch', event => event.respondWith(onFetch(event)));
// the page's Reload button: take over now instead of after the last tab was closed
self.addEventListener('message', event => { if (event.data === 'activate') self.skipWaiting(); });

const engineWorker = 'worker'; // the publish appends the content hash (tools/version-worker.sh)
const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}-${engineWorker}`;
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm$/, /\.html$/, /\.js$/, /\.json$/, /\.md$/, /\.css$/, /\.woff2?$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.ico$/, /\.svg$/, /\.blat$/, /\.dat$/, /\.webmanifest$/];
const offlineAssetsExclude = [/^service-worker\.js$/];

const baseUrl = new URL(self.registration.scope);
const manifestUrlList = self.assetsManifest.assets.map(asset => new URL(asset.url, baseUrl).href);

async function onInstall(event) {
    console.info('Service worker: install', cacheName);
    // No integrity check: index.html is rewritten (base path) after the manifest was generated, and the framework files
    // carry their content hash in their names.
    const assetsRequests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(new URL(asset.url, baseUrl), { cache: 'no-cache' }));
    const cache = await caches.open(cacheName);
    // the engine worker's files are not in the manifest: the publish lists them in assets.txt of the worker folder.
    // The folder name changes with their content, and with it this script and the cache name.
    const requests = [...assetsRequests, ...await engineWorkerRequests()];
    const known = await hashedResponses();
    await Promise.all(requests.map(async request => {
        const response = await known.get(hashedName(request.url))?.() ?? await fetch(request);
        if (!response.ok) throw new Error(`${request.url}: ${response.status}`);
        await cache.put(request, response);
    }));
}

// "name.<10 character content hash>.wasm" has the same content in every version and folder; undefined for other files
function hashedName(url) {
    return /[^/]+\.[a-z0-9]{10}\.[a-z0-9]+$/.exec(new URL(url).pathname)?.[0];
}

// The hashed files of the versions already cached, so an update downloads only what has changed.
async function hashedResponses() {
    const known = new Map();
    for (const key of (await caches.keys()).filter(key => key.startsWith(cacheNamePrefix))) {
        const old = await caches.open(key);
        for (const request of await old.keys()) {
            const name = hashedName(request.url);
            if (name) known.set(name, () => old.match(request));
        }
    }
    return known;
}

async function engineWorkerRequests() {
    const list = await (await fetch(new URL(`${engineWorker}/assets.txt`, baseUrl), { cache: 'no-cache' })).text();
    return list.split('\n').map(line => line.trim()).filter(Boolean)
        .map(path => new Request(new URL(path, baseUrl), { cache: 'no-cache' }));
}

async function onActivate(event) {
    console.info('Service worker: activate', cacheName);
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
}

async function onFetch(event) {
    if (event.request.method !== 'GET') return fetch(event.request);
    let request = event.request;
    if (request.mode === 'navigate') {
        // single-page app: every navigation inside the scope is answered with the cached index.html
        const url = new URL(request.url);
        if (url.href.startsWith(baseUrl.href)) request = new Request(new URL('index.html', baseUrl));
    }
    const cache = await caches.open(cacheName);
    const cached = await cache.match(request);
    return cached || fetch(event.request);
}
