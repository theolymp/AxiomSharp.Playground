// The player of an animation (Animate in a cell). The engine sends the shapes once and the coordinates of all frames as
// 32-bit floats; the page only draws them. Time comes from the clock and places are interpolated between two frames, so a
// slow device drops frames but never slows the motion down.
window.axiomAnimation = (() => {
  const SPEEDS = [[0.125, "1/8×"], [0.25, "1/4×"], [0.5, "1/2×"], [1, "1×"], [2, "2×"], [4, "4×"]];
  const views = new Map(); // host element -> view
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)");
  const dark = window.matchMedia("(prefers-color-scheme: dark)");
  let colours = null;

  // time, playing and speed in one object, so that other views of the same run can follow it
  class Transport {
    constructor() {
      this.time = 0;
      this.playing = false;
      this.speed = 1;
      this.loop = true;
      this.duration = 0;
      this.listeners = new Set();
    }
    subscribe(listener) {
      this.listeners.add(listener);
      return () => this.listeners.delete(listener);
    }
    set(patch) {
      Object.assign(this, patch);
      this.time = Math.min(this.duration, Math.max(0, this.time));
      for (const listener of this.listeners) listener(this);
    }
  }

  const palette = () => {
    if (colours) return colours;
    const style = getComputedStyle(document.documentElement);
    const read = (name) => style.getPropertyValue(name).trim();
    colours = {
      ink: [read("--ink"), read("--s0"), read("--s1"), read("--s2"), read("--s3"), read("--s4"), read("--s5")],
      muted: read("--muted"), grid: read("--plot-grid"), font: read("--sans") || "sans-serif"
    };
    return colours;
  };

  const floats = (text) => {
    const bytes = Uint8Array.from(atob(text), (c) => c.charCodeAt(0));
    return new Float32Array(bytes.buffer);
  };

  const decode = (motion) => {
    let width = 0;
    const shapes = motion.shapes.map((shape) => {
      const at = width;
      width += shape.kind === "curve" ? 1 : 2 * shape.points;
      return { ...shape, at };
    });
    const values = floats(motion.data);
    const curves = shapes.filter((s) => s.kind === "curve").map((s) => {
      let low = 0, high = 0;
      for (let f = 0; f < motion.frames; f++) {
        const v = values[f * width + s.at];
        low = Math.min(low, v);
        high = Math.max(high, v);
      }
      if (low === high) high = low + 1;
      return { ...s, low, high };
    });
    return { ...motion, shapes, curves, width, values, duration: (motion.frames - 1) * motion.frameTime };
  };

  // the numbers at a time, between the two frames around it
  const sample = (run, time) => {
    const position = Math.min(run.frames - 1, Math.max(0, time / run.frameTime));
    const frame = Math.min(run.frames - 1, Math.floor(position + 1e-6));
    const next = Math.min(run.frames - 1, frame + 1);
    const part = Math.max(0, position - frame);
    const now = new Float32Array(run.width);
    for (let i = 0; i < run.width; i++) {
      const a = run.values[frame * run.width + i];
      now[i] = part < 1e-6 ? a : a + (run.values[next * run.width + i] - a) * part;
    }
    return { frame, now };
  };

  const el = (tag, attributes = {}, ...children) => {
    const node = document.createElement(tag);
    for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
    node.append(...children);
    return node;
  };

  const number = (v) => Number(v.toPrecision(3)).toString();

  class View {
    constructor(host, motion) {
      this.host = host;
      this.transport = new Transport();
      this.ghost = null;
      this.held = false;
      this.touched = false;
      this.visible = true;
      this.frameRequest = 0;
      this.drawMs = 0;
      this.build();
      this.load(motion);
      this.unsubscribe = this.transport.subscribe(() => this.changed());
      this.resize = new ResizeObserver(() => this.draw());
      this.resize.observe(host);
      this.watch = new IntersectionObserver((entries) => {
        this.visible = entries.at(-1).isIntersecting;
        this.schedule();
      });
      this.watch.observe(host);
    }

    build() {
      const button = (cls, label, text, action) => {
        const node = el("button", { type: "button", class: "btn small " + cls, "aria-label": label, title: label }, text);
        node.addEventListener("click", () => { this.touched = true; action(); });
        return node;
      };
      this.caption = el("p", { class: "anim-title" });
      this.canvas = el("canvas", { class: "anim-scene", role: "img" });
      this.plots = el("div", { class: "anim-curves" });
      this.playButton = button("anim-play", "Play", "▶", () => this.toggle());
      this.scrubber = el("input", { type: "range", class: "anim-scrubber", min: "0", step: "1", "aria-label": "Time" });
      this.scrubber.addEventListener("input", () => {
        this.touched = true;
        this.transport.set({ playing: false, time: Number(this.scrubber.value) * this.run.frameTime });
      });
      this.clock = el("span", { class: "anim-time" });
      this.speed = el("select", { class: "anim-speed", "aria-label": "Speed" });
      for (const [value, label] of SPEEDS) this.speed.append(el("option", { value: String(value) }, label));
      this.speed.value = "1";
      this.speed.addEventListener("change", () => this.transport.set({ speed: Number(this.speed.value) }));
      this.loop = el("input", { type: "checkbox" });
      this.loop.checked = true;
      this.loop.addEventListener("change", () => this.transport.set({ loop: this.loop.checked }));
      this.info = el("p", { class: "hint anim-info" });
      this.root = el("div", { class: "anim", tabindex: "0", role: "group", "aria-label": "Animation" },
        this.caption, this.canvas, this.plots,
        el("div", { class: "anim-bar" },
          this.playButton,
          button("anim-back", "One frame back", "‹", () => this.step(-1)),
          button("anim-forward", "One frame forward", "›", () => this.step(1)),
          this.scrubber, this.clock, this.speed,
          el("label", { class: "anim-loop" }, this.loop, " loop")),
        this.info);
      this.root.addEventListener("keydown", (e) => this.key(e));
      this.host.replaceChildren(this.root);
    }

    load(motion) {
      this.run = decode(motion);
      this.caption.textContent = this.run.title ?? "";
      this.caption.hidden = !this.run.title;
      this.scrubber.max = String(this.run.frames - 1);
      this.plots.replaceChildren();
      for (const curve of this.run.curves) {
        curve.canvas = el("canvas", { role: "img", "aria-label": `${curve.text} over time, from ${number(curve.low)} to ${number(curve.high)}` });
        this.plots.append(el("figure", {},
          el("figcaption", {}, `${curve.text ?? ""} (${number(curve.low)} to ${number(curve.high)})`), curve.canvas));
      }
      const parts = [];
      if (this.run.method) parts.push(`${this.run.method}, step ${number(this.run.step)} s`);
      if (this.run.drift != null) parts.push(`largest energy drift ${number(this.run.drift)}`);
      if (this.run.stopped) parts.push(this.run.stopped);
      this.info.textContent = parts.join(" · ");
      this.info.hidden = parts.length === 0;
      this.transport.duration = this.run.duration;
      this.transport.set({});
    }

    // a new run of the same cell: time, play state and speed stay
    update(motion) {
      if (this.held && !this.ghost) this.ghost = this.run;
      this.load(motion);
      this.changed();
    }

    toggle() {
      const playing = !this.transport.playing;
      if (playing) for (const other of views.values()) if (other !== this) other.transport.set({ playing: false });
      const atEnd = this.transport.time >= this.transport.duration - 1e-9;
      this.transport.set(playing && atEnd ? { playing, time: 0 } : { playing });
    }

    step(by) {
      const frame = Math.round(this.transport.time / this.run.frameTime) + by;
      this.transport.set({ playing: false, time: frame * this.run.frameTime });
    }

    key(e) {
      if (e.target instanceof HTMLButtonElement || e.target instanceof HTMLSelectElement || e.target instanceof HTMLInputElement) return;
      const actions = {
        " ": () => this.toggle(),
        ArrowLeft: () => this.step(-1),
        ArrowRight: () => this.step(1),
        Home: () => this.transport.set({ playing: false, time: 0 }),
        End: () => this.transport.set({ playing: false, time: this.transport.duration })
      };
      const action = actions[e.key];
      if (!action) return;
      e.preventDefault();
      this.touched = true;
      action();
    }

    changed() {
      const playing = this.transport.playing;
      this.playButton.textContent = playing ? "❚❚" : "▶";
      this.playButton.setAttribute("aria-label", playing ? "Pause" : "Play");
      this.playButton.title = playing ? "Pause" : "Play";
      this.draw();
      this.schedule();
    }

    schedule() {
      const wanted = this.transport.playing && this.visible && !document.hidden;
      if (!wanted) {
        cancelAnimationFrame(this.frameRequest);
        this.frameRequest = 0;
        this.last = undefined;
        return;
      }
      if (this.frameRequest) return;
      this.frameRequest = requestAnimationFrame((now) => this.tick(now));
    }

    tick(now) {
      this.frameRequest = 0;
      const passed = this.last === undefined ? 0 : (now - this.last) / 1000;
      this.last = now;
      const t = this.transport;
      let time = t.time + passed * t.speed;
      let playing = t.playing;
      if (time > t.duration) {
        if (t.loop && t.duration > 0) time %= t.duration;
        else [time, playing] = [t.duration, false];
      }
      t.set({ time, playing });
    }

    // a canvas as wide as its place, sharp on dense screens
    fit(canvas, height) {
      const width = canvas.clientWidth || this.host.clientWidth || 300;
      const ratio = window.devicePixelRatio || 1;
      const high = height(width);
      const w = Math.round(width * ratio), h = Math.round(high * ratio);
      if (canvas.width !== w || canvas.height !== h) {
        canvas.width = w;
        canvas.height = h;
        canvas.style.height = high + "px";
      }
      const context = canvas.getContext("2d");
      context.setTransform(ratio, 0, 0, ratio, 0, 0);
      context.clearRect(0, 0, width, high);
      return { context, width, height: high };
    }

    draw() {
      const started = performance.now();
      const run = this.run, t = this.transport.time;
      const [left, right, bottom, top] = run.bounds;
      const { context, width, height } = this.fit(this.canvas,
        (w) => Math.round(Math.min(440, Math.max(220, w * (top - bottom) / (right - left)))));
      const scale = Math.min(width / (right - left), height / (top - bottom));
      const map = {
        x: (x) => width / 2 + (x - (left + right) / 2) * scale,
        y: (y) => height / 2 - (y - (bottom + top) / 2) * scale,
        scale
      };
      if (this.ghost) this.scene(context, map, this.ghost, t, 0.2);
      const current = this.scene(context, map, run, t, 1);
      this.current = current;
      for (const curve of run.curves) this.curve(curve, current);
      this.scrubber.value = String(Math.round(t / run.frameTime));
      const shown = `${t.toFixed(2)} s`;
      this.scrubber.setAttribute("aria-valuetext", shown);
      this.clock.textContent = shown;
      if (!this.transport.playing)
        this.canvas.setAttribute("aria-label",
          `${run.title ?? "animation"}: a moving scene of ${run.duration.toFixed(1)} s, shown at ${shown}`);
      this.drawMs = performance.now() - started;
    }

    scene(context, map, run, time, strength) {
      const { frame, now } = sample(run, time);
      const colour = palette().ink;
      context.lineCap = "round";
      context.lineJoin = "round";
      for (const shape of run.shapes) {
        if (shape.kind === "curve") continue;
        const x = (i) => map.x(now[shape.at + 2 * i]), y = (i) => map.y(now[shape.at + 2 * i + 1]);
        context.globalAlpha = strength * (shape.pale ? 0.35 : 1);
        context.strokeStyle = context.fillStyle = colour[shape.ink];
        context.beginPath();
        switch (shape.kind) {
          case "mass":
            context.arc(x(0), y(0), Math.max(shape.size * map.scale, 2), 0, 2 * Math.PI);
            context.fill();
            continue;
          case "note":
            context.font = `14px ${palette().font}`;
            context.textAlign = "center";
            context.fillText(shape.text ?? "", x(0), y(0));
            continue;
          case "trail": {
            context.globalAlpha *= 0.6;
            context.lineWidth = 1.5;
            const from = Math.max(0, frame - shape.trail);
            for (let f = from; f <= frame; f++) {
              const at = f * run.width + shape.at;
              context.lineTo(map.x(run.values[at]), map.y(run.values[at + 1]));
            }
            context.lineTo(x(0), y(0));
            break;
          }
          case "spring": {
            context.lineWidth = 2;
            const dx = x(1) - x(0), dy = y(1) - y(0), length = Math.hypot(dx, dy);
            context.moveTo(x(0), y(0));
            if (length > 0)
              for (let i = 0; i <= 15; i++) {
                const along = 0.15 + 0.7 * i / 15, side = i === 0 || i === 15 ? 0 : i % 2 === 0 ? 7 : -7;
                context.lineTo(x(0) + dx * along - dy / length * side, y(0) + dy * along + dx / length * side);
              }
            context.lineTo(x(1), y(1));
            break;
          }
          default: {
            context.lineWidth = shape.kind === "rod" ? 3.5 : 2;
            for (let i = 0; i < shape.points; i++) context.lineTo(x(i), y(i));
            if (shape.kind === "arrow") {
              const angle = Math.atan2(y(1) - y(0), x(1) - x(0));
              context.moveTo(x(1) - 10 * Math.cos(angle - 0.45), y(1) - 10 * Math.sin(angle - 0.45));
              context.lineTo(x(1), y(1));
              context.lineTo(x(1) - 10 * Math.cos(angle + 0.45), y(1) - 10 * Math.sin(angle + 0.45));
            }
          }
        }
        context.stroke();
      }
      context.globalAlpha = 1;
      return { frame, now };
    }

    curve(curve, current) {
      const run = this.run;
      const { context, width, height } = this.fit(curve.canvas, () => 72);
      const x = (f) => f / (run.frames - 1) * (width - 8) + 4;
      const y = (v) => height - 5 - (v - curve.low) / (curve.high - curve.low) * (height - 10);
      context.strokeStyle = palette().grid;
      context.lineWidth = 1;
      context.beginPath();
      context.moveTo(x(0), y(0));
      context.lineTo(x(run.frames - 1), y(0));
      context.stroke();
      context.strokeStyle = context.fillStyle = palette().ink[curve.ink];
      context.lineWidth = 1.5;
      context.beginPath();
      for (let f = 0; f < run.frames; f++) context.lineTo(x(f), y(run.values[f * run.width + curve.at]));
      context.stroke();
      const at = x(this.transport.time / run.frameTime), value = current.now[curve.at];
      context.strokeStyle = palette().muted;
      context.beginPath();
      context.moveTo(at, 2);
      context.lineTo(at, height - 2);
      context.stroke();
      context.beginPath();
      context.arc(at, y(value), 3.5, 0, 2 * Math.PI);
      context.fill();
    }

    dispose() {
      cancelAnimationFrame(this.frameRequest);
      this.unsubscribe();
      this.resize.disconnect();
      this.watch.disconnect();
    }
  }

  const redraw = () => {
    colours = null;
    for (const view of views.values()) view.draw();
  };
  dark.addEventListener("change", redraw);
  document.addEventListener("visibilitychange", () => {
    for (const view of views.values()) view.schedule();
  });

  // while a control of the same panel is held, the run from before stays visible, pale
  const hold = (e) => {
    const panel = e.target instanceof Element ? e.target.closest(".controls")?.closest(".panel") : null;
    if (!panel) return;
    for (const view of views.values()) if (panel.contains(view.host)) view.held = true;
  };
  const release = () => {
    for (const view of views.values()) {
      if (!view.held) continue;
      view.held = false;
      view.ghost = null;
      view.draw();
    }
  };
  for (const [name, action] of [["pointerdown", hold], ["keydown", hold], ["pointerup", release], ["pointercancel", release], ["keyup", release]])
    document.addEventListener(name, action, true);

  return {
    mount(host, motion) {
      views.get(host)?.dispose();
      const view = new View(host, motion);
      views.set(host, view);
      // several animations on one page all wait, and nobody who asked for less motion gets it unasked
      if (views.size > 1) {
        for (const other of views.values()) if (!other.touched) other.transport.set({ playing: false });
        view.changed();
      } else view.transport.set({ playing: !reduced.matches });
    },
    update(host, motion) {
      views.get(host)?.update(motion);
    },
    dispose(host) {
      views.get(host)?.dispose();
      views.delete(host);
    },
    // what the browser check reads
    state(element) {
      const view = [...views.values()].find((v) => element === v.host || element.contains(v.host) || v.host.contains(element));
      return view ? {
        time: view.transport.time, playing: view.transport.playing, frame: view.current.frame, frames: view.run.frames,
        frameTime: view.run.frameTime, values: Array.from(view.current.now), drawMs: view.drawMs, ghost: view.ghost !== null,
        bytes: view.run.values.byteLength
      } : null;
    }
  };
})();
