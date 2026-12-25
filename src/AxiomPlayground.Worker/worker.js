// Engine worker of the playground. It loads its own .NET runtime (dotnet.js from ./_framework, next to this file) and
// answers JSON requests from the page (see AxiomPlayground.Engine/Protocol.cs). Requests run one after another.
// Relative URLs only: import maps do not apply in workers, and the page's base path is not known here.
import { dotnet } from './_framework/dotnet.js';

const ready = (async () => {
    const { getAssemblyExports, getConfig } = await dotnet.create();
    const exports = await getAssemblyExports(getConfig().mainAssemblyName);
    return exports.AxiomPlayground.Worker.EngineHost;
})();

let queue = ready;

// the documentation index (docs/index.json lists the files), fetched before the first language request
const languageOps = ['complete', 'signature', 'info', 'doc'];
let documented = false;
async function loadDocs(host) {
    if (documented) return;
    const read = async file => {
        const response = await fetch(new URL('./docs/' + file, import.meta.url));
        if (!response.ok) throw new Error(response.statusText);
        return response.text();
    };
    try {
        for (const file of JSON.parse(await read('index.json'))) host.AddDocs(await read(file));
        documented = true;
    } catch { /* completion works without documentation; the next request tries again */ }
}
const failure = text => JSON.stringify({ op: 'error', id: null, cell: null, query: null, error: text });

// a start-up failure is reported once with no id; the page then takes the worker down
ready.catch(error => postMessage({ type: 'failed', text: 'The engine did not start: ' + (error && error.message || error) }));

onmessage = event => {
    const { id, json } = event.data;
    queue = queue.then(async host => {
        let reply;
        try {
            if (languageOps.includes(JSON.parse(json).op)) await loadDocs(host);
            reply = await host.Handle(json);
        }
        catch (error) { reply = failure('The engine failed: ' + (error && error.message || error)); }
        postMessage({ id, json: reply });
        return host;
    }).catch(() => { /* the start-up failure is reported above */ });
};
