// Page side of the engine worker (worker.js in the folder named by the meta element engine-worker, built from
// src/AxiomPlayground.Worker). The publish puts a content hash into that folder name: the engine always belongs to this page.
// Requests go to the worker one at a time; restart() terminates it, which rejects the pending request. Relative URLs
// resolve against <base href>, so the playground works below any base path.
window.axiomWorker = (() => {
  const folder = document.querySelector('meta[name="engine-worker"]').content;
  let worker = null;
  let seq = 0;
  let crashes = 0; // workers lost without a Stop: the page then replays its cells
  const pending = new Map();
  let wavFile = null; // the opened file, kept in the page so that a new worker gets it again
  const maxFileBytes = 20 * 1024 * 1024;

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
    worker = new Worker(new URL(folder + '/worker.js', document.baseURI), { type: 'module' });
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
      failAll('The engine stopped unexpectedly. Its files may be missing: publish the playground first.');
    };
    if (wavFile) sendWav(wavFile).catch(() => {});
  };

  const post = message => new Promise((resolve, reject) => {
    const id = ++seq;
    pending.set(id, { resolve, reject });
    worker.postMessage({ id, ...message });
  });
  // a copy goes to the worker, the page keeps the file
  const sendWav = bytes => post({ wav: bytes });

  return {
    start,
    crashes: () => crashes,
    request(json) {
      start();
      return post({ json });
    },
    // reads the chosen file in the browser and hands the bytes to the worker; answers with the engine's WavInfo as JSON
    async openWav(input) {
      const file = input.files && input.files[0];
      input.value = '';
      if (!file) return null;
      const failed = error => JSON.stringify({ seconds: 0, channels: 0, rate: '', cut: false, error, name: file.name });
      if (file.size > maxFileBytes) return failed('The file is larger than 20 MB.');
      try {
        const bytes = await file.arrayBuffer();
        start();
        const info = JSON.parse(await sendWav(bytes));
        if (!info.error) wavFile = bytes;
        return JSON.stringify({ ...info, name: file.name });
      } catch (e) {
        return failed(String(e && e.message || e));
      }
    },
    // Stop: the run is lost with the worker; the next request starts a new one
    restart() {
      stopWorker();
      failAll('Stopped.');
    },
  };
})();
