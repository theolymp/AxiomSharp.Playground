// The files of the notebook: chosen, dropped or pasted by the user, or one of the supplied sounds. They are read in the
// browser and handed to the engine worker; nothing is sent anywhere.
window.axiomFiles = (() => {
  const waiting = new Map(); // chosen files by token until a cell takes them
  let seq = 0;
  let page = null;
  let player = null;
  const maxBytes = 20 * 1024 * 1024;
  const answer = error => JSON.stringify({ error });

  const keep = list => [...list].map(file => {
    const token = 'f' + ++seq;
    waiting.set(token, file);
    return { token, name: file.name || 'pasted' };
  });

  // a sound of another format is decoded by the browser and handed over as 32-bit floating point WAV
  const asWav = buffer => {
    const channels = buffer.numberOfChannels, frames = buffer.length, rate = buffer.sampleRate;
    const bytes = new ArrayBuffer(44 + 4 * channels * frames), view = new DataView(bytes);
    const text = (at, t) => [...t].forEach((c, i) => view.setUint8(at + i, c.charCodeAt(0)));
    text(0, 'RIFF'); view.setUint32(4, 36 + 4 * channels * frames, true); text(8, 'WAVE');
    text(12, 'fmt '); view.setUint32(16, 16, true); view.setUint16(20, 3, true); view.setUint16(22, channels, true);
    view.setUint32(24, rate, true); view.setUint32(28, rate * channels * 4, true); view.setUint16(32, channels * 4, true);
    view.setUint16(34, 32, true); text(36, 'data'); view.setUint32(40, 4 * channels * frames, true);
    const samples = new Float32Array(bytes, 44);
    for (let c = 0; c < channels; c++) {
      const data = buffer.getChannelData(c);
      for (let i = 0; i < frames; i++) samples[i * channels + c] = data[i];
    }
    return bytes;
  };

  const read = async (cell, name, bytes) => {
    const magic = String.fromCharCode(...new Uint8Array(bytes.slice(0, 4)));
    if (/\.(csv|txt|tsv|dat)$/i.test(name) || magic === 'RIFF' || magic === 'FORM')
      return window.axiomWorker.openFile(cell, { name, bytes, decoded: false });
    let buffer;
    try {
      // the context decodes at its own rate
      buffer = await new OfflineAudioContext(1, 1, 48000).decodeAudioData(bytes);
    } catch {
      return answer('This browser cannot decode the file. WAV and AIFF always work.');
    }
    // no more than the engine keeps, and one second to know that there was more
    if (buffer.duration > 61) {
      const cut = new AudioBuffer({ numberOfChannels: buffer.numberOfChannels, length: 61 * buffer.sampleRate, sampleRate: buffer.sampleRate });
      for (let c = 0; c < buffer.numberOfChannels; c++) cut.copyToChannel(buffer.getChannelData(c).subarray(0, cut.length), c);
      buffer = cut;
    }
    return window.axiomWorker.openFile(cell, { name, bytes: asWav(buffer), decoded: true });
  };

  const inNotebook = () => document.querySelector('.notebook');
  const hasFiles = transfer => transfer && [...transfer.types].includes('Files');
  // the file lands before the first cell whose middle is below the pointer
  const indexAt = y => [...document.querySelectorAll('.notebook > .cell')].filter(c => {
    const r = c.getBoundingClientRect();
    return r.top + r.height / 2 < y;
  }).length;

  document.addEventListener('dragover', e => {
    if (!inNotebook() || !hasFiles(e.dataTransfer)) return;
    e.preventDefault();
    e.dataTransfer.dropEffect = 'copy';
  }, true);
  document.addEventListener('drop', e => {
    if (!inNotebook() || !hasFiles(e.dataTransfer) || !page) return;
    e.preventDefault();
    e.stopPropagation();
    page.invokeMethodAsync('AddDroppedFiles', indexAt(e.clientY), keep(e.dataTransfer.files));
  }, true);
  document.addEventListener('paste', e => {
    if (!inNotebook() || !e.clipboardData || !e.clipboardData.files.length || !page) return;
    e.preventDefault();
    e.stopPropagation();
    const cells = [...document.querySelectorAll('.notebook > .cell')];
    const current = cells.indexOf(document.activeElement && document.activeElement.closest('.cell'));
    page.invokeMethodAsync('AddDroppedFiles', current < 0 ? cells.length : current + 1, keep(e.clipboardData.files));
  }, true);

  return {
    watch(reference) { page = reference; },
    // the files of a file input, which is emptied so that the same file can be chosen again
    take(input) {
      const chosen = keep(input.files || []);
      input.value = '';
      return chosen;
    },
    async open(cell, token) {
      const file = waiting.get(token);
      if (!file) return answer('The file is gone; choose it again.');
      if (file.size > maxBytes) return answer('The file is larger than 20 MB.');
      try {
        return await read(cell, file.name || 'pasted', await file.arrayBuffer());
      } catch (e) {
        return answer(String(e && e.message || e));
      }
    },
    async openSample(cell, url, name) {
      let bytes;
      try {
        const response = await fetch(new URL(url, document.baseURI));
        if (!response.ok) throw new Error('status ' + response.status);
        bytes = await response.arrayBuffer();
      } catch {
        return answer('The sound could not be downloaded. Check the connection and try again.');
      }
      try {
        return await read(cell, name, bytes);
      } catch (e) {
        return answer(String(e && e.message || e));
      }
    },
    // the play button of the list of supplied sounds; a second press stops
    preview(url) {
      const same = player && player.dataset.url === url && !player.paused;
      if (player) player.pause();
      if (same) return;
      player = new Audio(new URL(url, document.baseURI));
      player.dataset.url = url;
      player.play().catch(() => {});
    },
  };
})();
