// Development version of the service worker: no caching, so that a changed file is always loaded from the dev server.
// The published build uses service-worker.published.js instead (see AxiomPlayground.Web.csproj).
self.addEventListener('fetch', () => { });
