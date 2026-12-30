// Offline support and caching. The publish (tools/Stamp) gives every file an address with its content hash and lists
// those addresses in service-worker-assets.js, so what is cached under an address never has to be asked for again.
// Only index.html keeps its address: it comes from the network first and from the cache when the network does not
// answer in time. All versions share one cache; a file is deleted once no open page belongs to a version that names it.
// Pages ask for the deleting after they have loaded: during activation their requests would have to wait for it.
// Paths are resolved against the scope of this worker, so the app works under any base path
// (the docs site serves it below /<repository>/playground/ and rewrites <base href> in index.html after the build).
self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('message', event => {
    if (event.data === 'activate') self.skipWaiting();
    else if (event.data === 'version') event.ports[0].postMessage(self.assetsManifest.version);
    else if (event.data === 'tidy') event.waitUntil(tidy());
});

const cacheName = 'axiom-playground';
const oldCachePrefix = 'offline-cache-'; // the caches of the releases before this scheme, one per version
const version = self.assetsManifest.version;
const offlineAssets = [/\.wasm$/, /\.pdb$/, /\.js$/, /\.json$/, /\.md$/, /\.css$/, /\.woff2$/, /\.png$/, /\.svg$/];
const indexWait = 2000; // milliseconds the network has to answer before the cached page is shown

const baseUrl = new URL(self.registration.scope);
const address = url => new URL(url, baseUrl).href;
const indexUrl = address('index.html');
const recordUrl = name => address(`cached-versions/${name}`); // never fetched: the list of the files of one version
const listed = self.assetsManifest.assets.map(asset => address(asset.url));
const known = new Set(listed);

// "name.<10 character content hash>.wasm" has the same content wherever it was cached
const hashedName = url => /[^/]+\.[a-z0-9]{10}\.[a-z0-9]+$/.exec(new URL(url).pathname)?.[0];

// true unless the address names a content hash (?v=) that the response does not have
async function matches(url, response) {
    const expected = new URL(url).searchParams.get('v');
    if (!expected) return true;
    const digest = await crypto.subtle.digest('SHA-256', await response.clone().arrayBuffer());
    return Array.from(new Uint8Array(digest, 0, 5), byte => byte.toString(16).padStart(2, '0')).join('') === expected;
}

// The browser may answer from its own cache: what is kept there under a hashed address is right, else it is asked again.
async function download(url) {
    for (const cache of ['default', 'reload']) {
        const response = await fetch(url, { cache });
        if (!response.ok) throw new Error(`${url}: ${response.status}`);
        if (await matches(url, response)) return response;
    }
    throw new Error(`${url}: the server has another content`);
}

async function onInstall() {
    console.info('Service worker: install', version);
    const cache = await caches.open(cacheName);
    await cache.put(recordUrl(version), new Response(JSON.stringify(listed)));
    const earlier = new Map();
    for (const key of (await caches.keys()).filter(key => key.startsWith(oldCachePrefix))) {
        const old = await caches.open(key);
        for (const request of await old.keys()) {
            const name = hashedName(request.url);
            if (name) earlier.set(name, () => old.match(request));
        }
    }
    const wanted = listed.filter(url => offlineAssets.some(pattern => pattern.test(new URL(url).pathname)));
    await Promise.all(wanted.map(async url => {
        if (await cache.match(url)) return;
        await cache.put(url, await earlier.get(hashedName(url))?.() ?? await download(url));
    }));
    // last, so that the cached page never names files that are not there
    const index = await fetch(indexUrl, { cache: 'no-cache' });
    if (!index.ok || !(await index.clone().text()).includes(`content="${version}"`))
        throw new Error('index.html belongs to another version');
    await cache.put(indexUrl, index);
}

// the version each open page belongs to; undefined for a page that does not say (one of an earlier release)
async function openVersions() {
    const pages = (await self.clients.matchAll({ type: 'window', includeUncontrolled: true }))
        .filter(client => client.url.startsWith(baseUrl.href));
    return Promise.all(pages.map(client => new Promise(resolve => {
        const channel = new MessageChannel();
        channel.port1.onmessage = event => resolve(event.data);
        client.postMessage('version?', [channel.port2]);
        setTimeout(() => resolve(undefined), 2000);
    })));
}

// Deletes what neither this version nor the version of an open page names. Nothing is deleted while a newer version
// is on its way, or while a page does not say where it belongs: its files cannot be told from the others.
async function tidy() {
    if (self.registration.installing || self.registration.waiting) return;
    const cache = await caches.open(cacheName);
    const keep = new Set([indexUrl]);
    for (const name of new Set([version, ...await openVersions()])) {
        const record = name && await cache.match(recordUrl(name));
        if (!record) return;
        keep.add(recordUrl(name));
        for (const url of await record.json()) keep.add(url);
    }
    await Promise.all((await cache.keys()).filter(request => !keep.has(request.url)).map(request => cache.delete(request)));
    await Promise.all((await caches.keys()).filter(key => key.startsWith(oldCachePrefix)).map(key => caches.delete(key)));
}

self.addEventListener('fetch', event => {
    const { request } = event;
    if (request.method !== 'GET' || !request.url.startsWith(baseUrl.href)) return;
    event.respondWith(request.mode === 'navigate' ? page(event) : file(event));
});

// single-page app: every navigation inside the scope is answered with index.html
async function page(event) {
    const cached = (await caches.open(cacheName)).match(indexUrl);
    const network = fetch(indexUrl, { cache: 'no-cache' }).then(response => response.ok ? response : Promise.reject(new Error(response.status)));
    const late = new Promise(resolve => setTimeout(resolve, indexWait));
    try {
        return await Promise.race([network, late.then(async () => await cached ?? network)]);
    } catch {
        return await cached ?? fetch(event.request);
    }
}

// a hashed address is answered from the cache; a file that is not there is fetched and kept
async function file(event) {
    const { request } = event;
    const cache = await caches.open(cacheName);
    const cached = await cache.match(request.url);
    if (cached) return cached;
    for (const key of (await caches.keys()).filter(key => key.startsWith(oldCachePrefix))) {
        const old = await (await caches.open(key)).match(request.url);
        if (old) return old;
    }
    const response = await fetch(request);
    const url = new URL(request.url);
    const hashed = url.searchParams.has('v') || hashedName(request.url) !== undefined;
    if (hashed && response.status === 200) {
        const copy = response.clone();
        event.waitUntil(matches(request.url, copy).then(right => right ? cache.put(request.url, copy) : undefined));
    }
    return response;
}
