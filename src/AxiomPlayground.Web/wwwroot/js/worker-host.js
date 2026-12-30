// Page side of the engine worker (worker.js in the folder named by the meta element engine-worker, built from
// src/AxiomPlayground.Worker). Its address carries the content hash of the publish: the engine always belongs to this page.
// Requests go to the worker one at a time; restart() terminates it, which rejects the pending request. Relative URLs
// resolve against <base href>, so the playground works below any base path.
window.axiomWorker = (() => {
  const folder = document.querySelector('meta[name="engine-worker"]').content;
  let worker = null;
  let seq = 0;
  let crashes = 0; // workers lost without a Stop: the page then replays its cells
  const pending = new Map();
  // the files of the file cells by cell id, kept in the page so that a new worker gets them again
  const files = new Map();
  // the hint about publishing is for whoever builds the page, not for a visitor
  const stopped = 'The engine stopped unexpectedly. Reload the page and try again.'
    + (['localhost', '127.0.0.1'].includes(location.hostname) ? ' While developing: publish the playground first, a development server has no engine.' : '');

  const failAll = reason => {
    for (const request of pending.values()) request.reject(new Error(reason));
    pending.clear();
  };

  const stopWorker = () => {
    if (worker) worker.terminate();
    worker = null;
  };

  const start = () => {
    if (worker) return;
    worker = new Worker(new URL(axiomUrl(folder + '/worker.js'), document.baseURI), { type: 'module' });
    worker.onmessage = event => {
      if (event.data.id === undefined) {
        // the runtime did not start: report it to the waiting requests and let the next request try again
        stopWorker();
        crashes++;
        failAll(event.data.text);
        return;
      }
      const request = pending.get(event.data.id);
      pending.delete(event.data.id);
      if (request) request.resolve(event.data.json);
    };
    worker.onerror = event => {
      event.preventDefault();
      stopWorker();
      crashes++;
      failAll(stopped);
    };
    for (const [cell, file] of files) sendFile(cell, file).catch(() => {});
  };

  const post = message => new Promise((resolve, reject) => {
    const id = ++seq;
    pending.set(id, { resolve, reject });
    worker.postMessage({ id, ...message });
  });
  // a copy goes to the worker, the page keeps the file
  const sendFile = (cell, file) => post({ file: { cell, ...file } });

  return {
    start,
    crashes: () => crashes,
    request(json) {
      start();
      return post({ json });
    },
    // hands a file to the file cell of this id; answers with the engine's OpenedFile as JSON
    async openFile(cell, file) {
      // a new worker is given the files it lacks first, so this one is remembered only afterwards
      start();
      const reply = await sendFile(cell, file);
      if (!JSON.parse(reply).error) files.set(cell, file);
      return reply;
    },
    forgetFile(cell) {
      files.delete(cell);
    },
    // Stop: the run is lost with the worker; the next request starts a new one
    restart() {
      stopWorker();
      failAll('Stopped.');
    },
  };
})();
