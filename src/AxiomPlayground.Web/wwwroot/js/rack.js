// The player of a rack: loops the source through the worklet and draws what comes out. Sound starts only by a click.
window.axiomRack = (() => {
  const racks = new Map();
  // the stages of each rack on the page, as they are now: a rack behind it plays these
  const current = new Map();
  const el = (tag, attributes = {}, ...children) => {
    const node = document.createElement(tag);
    for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
    node.append(...children);
    return node;
  };

  // the stages a rack plays: those of the racks before it, then its own, each with a name of its own
  const stages = (rack) => [...(rack.source.links ?? []).map((l) => [l.id, current.get(l.id)?.stages ?? l.chain.stages]),
    [rack.source.id, rack.chain?.stages ?? []]]
    .flatMap(([id, list]) => list.map((stage, i) => ({ ...stage, key: id + ":" + i })));

  // the signal path as a row: source > stage > stage, every stage a switch
  function path(rack) {
    const list = stages(rack), shape = list.map((s) => s.key + s.name).join("|");
    if (shape === rack.shape) return;
    rack.shape = shape;
    rack.path.replaceChildren(el("li", {}, rack.source.name ?? "source"), ...list.map((stage) => {
      const button = el("button", { type: "button", class: "rack-stage" }, stage.name);
      const show = () => {
        const on = !rack.off.has(stage.key);
        button.setAttribute("aria-pressed", String(on));
        button.title = on ? "Bypass " + stage.name : "Switch " + stage.name + " on";
      };
      button.addEventListener("click", () => {
        if (!rack.off.delete(stage.key)) rack.off.add(stage.key);
        show();
        send(rack);
      });
      show();
      return el("li", {}, button);
    }));
  }

  // a rack has new stages: it and every rack behind it play and show them
  function publish(rack) {
    const id = rack.source.id;
    current.set(id, { key: rack.key, stages: rack.chain?.stages ?? [] });
    for (const other of racks.values())
      if (other === rack || (other.source.links ?? []).some((l) => l.id === id)) {
        path(other);
        send(other);
      }
  }

  function mount(key, host, source, chain) {
    if (!host) return;
    const play = el("button", { type: "button", class: "btn primary rack-play", "aria-pressed": "false" }, "Play");
    const bypass = el("button", { type: "button", class: "btn rack-bypass", "aria-pressed": "false", title: "Hear the source without the chain, at the loudness of the result" }, "Bypass");
    const volume = el("input", { type: "range", min: 0, max: 1, step: 0.01, value: 0.3, "aria-label": "volume" });
    const message = el("p", { class: "rack-message", role: "status" });
    const canvas = el("canvas", { class: "rack-view", role: "img", "aria-label": "Live view: spectrum and waveform" });
    const note = el("p", { class: "rack-note" }, "Thin line: the source before the chain. A live view for the eye, not an exact measurement.");
    const meters = axiomMeterBridge.create(() => {
      rack.meters.restart();
      rack.audio?.node?.port.postMessage({ reset: true });
    });
    canvas.hidden = note.hidden = meters.element.hidden = true;
    const row = el("ol", { class: "rack-path", "aria-label": "signal path" });
    host.replaceChildren(row, el("div", { class: "rack-bar" }, play, bypass, el("label", {}, "Volume ", volume)), message, canvas, note, meters.element);
    const rack = { key, host, source, chain, path: row, off: new Set(), message, canvas, note, play, meters, bypass: false, audio: null, visible: true, frame: 0, last: 0 };
    racks.set(key, rack);

    if (!window.AudioContext || !window.AudioWorkletNode) {
      publish(rack);
      play.disabled = bypass.disabled = true;
      message.textContent = "This browser cannot play through live filters (no AudioWorklet). The response above still follows the controls.";
      return;
    }
    play.addEventListener("click", () => {
      if (rack.audio) stop(rack);
      else {
        for (const other of racks.values()) stop(other); // one rack plays at a time
        const started = start(rack, Number(volume.value));
        const audio = rack.audio; // a Stop or a newer start replaces it
        started.then(
          () => { if (rack.audio === audio) message.textContent = ""; },
          (error) => {
            if (rack.audio !== audio) return;
            stop(rack);
            message.textContent = "The sound could not be started: " + error.message;
          });
      }
    });
    bypass.addEventListener("click", () => {
      rack.bypass = !rack.bypass;
      bypass.setAttribute("aria-pressed", String(rack.bypass));
      send(rack);
    });
    volume.addEventListener("input", () => rack.audio?.gain && (rack.audio.gain.gain.value = Number(volume.value)));
    rack.observer = new IntersectionObserver(([entry]) => rack.visible = entry.isIntersecting);
    rack.observer.observe(host);
    play.disabled = !chain; // nothing is played before the library has computed a chain
    publish(rack);
  }

  const playing = (rack) => stages(rack).filter((s) => !rack.off.has(s.key));
  // a mono sound stays mono unless a stage places it between the channels
  const send = (rack) => rack.audio?.node?.port.postMessage({
    chain: { stages: playing(rack) }, bypass: rack.bypass,
    mono: rack.audio.mono && !playing(rack).some((s) => ["pan", "pingpong", "room"].includes(s.kind)),
  });

  async function start(rack, volume) {
    const context = new AudioContext({ sampleRate: rack.source.sampleRate });
    const audio = rack.audio = { context };
    rack.play.textContent = "Stop";
    rack.play.setAttribute("aria-pressed", "true");
    await context.resume();
    await context.audioWorklet.addModule(axiomUrl("js/rack-meters.js"));
    await context.audioWorklet.addModule(axiomUrl("js/rack-worklet.js"));
    const bytes = Uint8Array.from(atob(rack.source.wav), (c) => c.charCodeAt(0));
    const buffer = await context.decodeAudioData(bytes.buffer);
    if (rack.audio !== audio) return; // stopped while loading
    audio.player = new AudioBufferSourceNode(context, { buffer, loop: true });
    audio.mono = buffer.numberOfChannels === 1;
    audio.node = new AudioWorkletNode(context, "axiom-rack", { outputChannelCount: [2] });
    audio.node.port.onmessage = ({ data }) => {
      if (rack.audio !== audio || !data.meters) return;
      rack.meters.show(data.meters, {
        bypass: rack.bypass,
        dynamics: playing(rack).some((s) => s.kind === "compressor" || s.kind === "limiter"),
      });
    };
    audio.analyser = new AnalyserNode(context, { fftSize: 4096, smoothingTimeConstant: 0.7, minDecibels: -96, maxDecibels: 0 });
    audio.dry = new AnalyserNode(context, { fftSize: 4096, smoothingTimeConstant: 0.7, minDecibels: -96, maxDecibels: 0 });
    audio.gain = new GainNode(context, { gain: volume });
    audio.player.connect(audio.dry);
    audio.player.connect(audio.node).connect(audio.analyser).connect(audio.gain).connect(context.destination);
    send(rack);
    audio.player.start();
    rack.canvas.hidden = rack.note.hidden = rack.meters.element.hidden = false;
    rack.meters.restart();
    rack.frame = requestAnimationFrame((time) => draw(rack, time));
  }

  function stop(rack) {
    const audio = rack.audio;
    if (!audio) return;
    rack.audio = null;
    cancelAnimationFrame(rack.frame);
    audio.context.close();
    rack.play.textContent = "Play";
    rack.play.setAttribute("aria-pressed", "false");
  }

  // spectrum on a logarithmic frequency axis and the waveform from a rising zero crossing
  function draw(rack, time) {
    const audio = rack.audio;
    if (!audio) return;
    // a rack that left the page (another tab of the playground) does not keep playing unseen
    if (!rack.host.isConnected || rack.host.offsetParent === null) return stop(rack);
    rack.frame = requestAnimationFrame((t) => draw(rack, t));
    if (document.hidden || !rack.visible || time - rack.last < 16) return;
    rack.last = time;
    const canvas = rack.canvas, ratio = window.devicePixelRatio || 1;
    const width = canvas.clientWidth, height = canvas.clientHeight;
    if (canvas.width !== Math.round(width * ratio)) {
      canvas.width = Math.round(width * ratio);
      canvas.height = Math.round(height * ratio);
    }
    const g = canvas.getContext("2d"), style = getComputedStyle(canvas);
    const color = (name) => style.getPropertyValue(name).trim();
    g.setTransform(ratio, 0, 0, ratio, 0, 0);
    g.clearRect(0, 0, width, height);
    g.font = "11px sans-serif";

    const analyser = audio.analyser, rate = audio.context.sampleRate;
    const levels = new Float32Array(analyser.frequencyBinCount);
    analyser.getFloatFrequencyData(levels);
    const samples = new Float32Array(analyser.fftSize);
    analyser.getFloatTimeDomainData(samples);

    const top = Math.round(height * 0.56), plot = width;
    const nyquist = rate / 2, x = (f) => plot * Math.log(f / 20) / Math.log(nyquist / 20);
    g.strokeStyle = color("--line");
    g.fillStyle = color("--muted");
    g.lineWidth = 1;
    for (const f of [100, 1000, 10000]) {
      if (f >= nyquist) continue;
      g.beginPath(); g.moveTo(x(f), 0); g.lineTo(x(f), top); g.stroke();
      g.fillText(f < 1000 ? f + " Hz" : f / 1000 + " kHz", x(f) + 3, 11);
    }
    // the loudest bin of every second pixel
    const trace = (bins) => {
      g.beginPath();
      g.moveTo(0, top);
      for (let px = 0; px <= plot; px += 2) {
        const from = 20 * Math.pow(nyquist / 20, px / plot), to = 20 * Math.pow(nyquist / 20, (px + 2) / plot);
        const first = Math.min(bins.length - 1, Math.round(from / nyquist * bins.length));
        let level = bins[first];
        for (let i = first + 1; i < to / nyquist * bins.length && i < bins.length; i++) level = Math.max(level, bins[i]);
        g.lineTo(px, top - Math.max(0, Math.min(1, (level + 96) / 96)) * top);
      }
    };
    const before = new Float32Array(analyser.frequencyBinCount);
    audio.dry.getFloatFrequencyData(before);
    trace(before);
    g.strokeStyle = color("--muted");
    g.stroke();
    trace(levels);
    g.lineTo(plot, top);
    g.fillStyle = color("--amber");
    g.globalAlpha = 0.35;
    g.fill();
    g.globalAlpha = 1;
    g.strokeStyle = color("--amber");
    g.stroke();

    let peak = 0;
    for (const s of samples) peak = Math.max(peak, Math.abs(s));

    const span = Math.min(samples.length / 2, Math.round(rate * 0.02));
    let start = 0;
    while (start < samples.length - span - 1 && !(samples[start] < 0 && samples[start + 1] >= 0)) start++;
    const middle = top + (height - top) / 2, half = (height - top) / 2 - 2;
    g.strokeStyle = color("--line");
    g.beginPath(); g.moveTo(0, middle); g.lineTo(plot, middle); g.stroke();
    g.strokeStyle = color("--s0");
    g.lineWidth = 1.5;
    g.beginPath();
    for (let i = 0; i <= span; i++) g.lineTo(i / span * plot, middle - Math.max(-1, Math.min(1, samples[start + i])) * half);
    g.stroke();
    canvas.dataset.peak = Math.max(-60, 20 * Math.log10(peak || 1e-9)).toFixed(1);
  }

  return {
    mount,
    update(key, chain) {
      const rack = racks.get(key);
      if (!rack || !chain) return;
      rack.chain = chain;
      rack.play.disabled = !window.AudioWorkletNode;
      publish(rack);
    },
    // the cell was removed: racks behind it say so and fall silent
    removed(cell) {
      for (const rack of racks.values())
        if ((rack.source.links ?? []).some((l) => l.id.startsWith(cell + "#"))) {
          stop(rack);
          rack.play.disabled = true;
          rack.message.textContent = "A cell of this signal path was removed. Run this cell again.";
        }
    },
    dispose(key) {
      const rack = racks.get(key);
      if (!rack) return;
      stop(rack);
      rack.observer?.disconnect();
      if (current.get(rack.source.id)?.key === key) current.delete(rack.source.id);
      racks.delete(key);
    },
  };
})();
