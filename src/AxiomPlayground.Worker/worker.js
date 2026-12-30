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

// the documentation index (docs/index.json lists the files), loaded by the warm-up or before the first language request
const languageOps = ['complete', 'signature', 'info', 'doc', 'members', 'colors'];
let docFiles = null; // the files not added yet
async function loadDocFile(host) {
    const read = async file => {
        const response = await fetch(new URL('./docs/' + file, import.meta.url));
        if (!response.ok) throw new Error(response.statusText);
        return response.text();
    };
    docFiles ??= JSON.parse(await read('index.json'));
    if (docFiles.length) {
        host.AddDocs(await read(docFiles[0]));
        docFiles.shift();
    }
    return docFiles.length > 0;
}
async function loadDocs(host) {
    try {
        while (await loadDocFile(host));
    } catch { /* completion works without documentation; the next request tries again */ }
}

// The warm-up: what the first completion and the first cell run would otherwise wait for, in steps while no request
// waits. A request posted during a step runs after it and before the next one.
let waiting = 0;
let step = 0;
let docsWarm = false;
let timer = 0;
function warmLater() {
    clearTimeout(timer);
    timer = setTimeout(() => {
        if (waiting) return; // the request that waits schedules the warm-up again
        queue = queue.then(async host => {
            try {
                if (!docsWarm) docsWarm = !await loadDocFile(host);
                else if (!host.Warm(step++)) return host;
                warmLater();
            } catch { /* the requests do this work themselves */ }
            return host;
        });
    }, 50);
}
const failure = text => JSON.stringify({ op: 'error', id: null, cell: null, query: null, error: text });

// a start-up failure is reported once with no id; the page then takes the worker down
ready.then(warmLater, error => postMessage({ type: 'failed', text: 'The engine did not start: ' + (error && error.message || error) }));

onmessage = event => {
    const { id, json, file } = event.data;
    waiting++;
    queue = queue.then(async host => {
        let reply;
        try {
            if (file) reply = host.OpenFile(file.cell, file.name, new Uint8Array(file.bytes), file.decoded);
            else {
                if (languageOps.includes(JSON.parse(json).op)) await loadDocs(host);
                reply = await host.Handle(json);
            }
        }
        catch (error) { reply = failure('The engine failed: ' + (error && error.message || error)); }
        postMessage({ id, json: reply });
        if (--waiting === 0) warmLater();
        return host;
    }).catch(() => { /* the start-up failure is reported above */ });
};
