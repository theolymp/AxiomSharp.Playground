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
// waits. A request posted during a step runs after it and before the next one. Right after a request the page is in use
// (a knob is turned next), and a step can take seconds on a slow device: the next one then waits for a pause.
const pause = 8000;
let waiting = 0;
let step = 0;
let docsWarm = false;
let timer = 0;
function warmLater(delay = 50) {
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
    }, delay);
}
const failure = text => JSON.stringify({ op: 'error', id: null, cell: null, query: null, error: text });

// a start-up failure is reported once with no id; the page then takes the worker down
ready.then(warmLater, error => postMessage({ type: 'failed', text: 'The engine did not start: ' + (error && error.message || error) }));

// The first colours are cold and can take seconds: they wait until the page is quiet, so that a knob turned right
// after an example was opened does not stand behind them. Anything else that asks about the code releases them.
let coloured = false;
let release = 0;
const held = [];
function releaseColours(delay) {
    clearTimeout(release);
    release = setTimeout(() => {
        if (waiting) return releaseColours(delay);
        coloured = true;
        held.splice(0).forEach(handle);
    }, delay);
}
onmessage = event => {
    const op = event.data.json ? JSON.parse(event.data.json).op : null;
    if (!coloured && op === 'colors') { held.push(event); releaseColours(2500); return; }
    if (held.length) releaseColours(languageOps.includes(op) ? 0 : 2500);
    handle(event);
};
function handle(event) {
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
        if (--waiting === 0) warmLater(pause);
        return host;
    }).catch(() => { /* the start-up failure is reported above */ });
}
