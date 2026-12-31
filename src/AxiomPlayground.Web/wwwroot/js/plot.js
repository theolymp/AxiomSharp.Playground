// Function plots that are zoomed, panned, read out and re-evaluated in the page. The formulas arrive as postfix programs.
(function () {
  "use strict";
  const colors = ["#1f6fb2", "#c2410c", "#15803d", "#7e22ce", "#b45309", "#0f766e"].map((c, i) => `var(--s${i},${c})`);
  const binary = {
    "+": (a, b) => a + b, "-": (a, b) => a - b, "*": (a, b) => a * b, "/": (a, b) => a / b, "^": (a, b) => Math.pow(a, b),
  };
  const unary = {
    neg: (a) => -a, sin: Math.sin, cos: Math.cos, tan: Math.tan, asin: Math.asin, arcsin: Math.asin, acos: Math.acos,
    arccos: Math.acos, atan: Math.atan, arctan: Math.atan, sinh: Math.sinh, cosh: Math.cosh, tanh: Math.tanh, exp: Math.exp,
    ln: Math.log, log: Math.log, sqrt: Math.sqrt, abs: Math.abs, floor: Math.floor, ceil: Math.ceil, sign: Math.sign,
  };

  // returns f(x, y, parameters)
  function compile(program) {
    const code = program.split(" ").map((t) => {
      if (t === "x") return (s, x) => s.push(x);
      if (t === "y") return (s, x, y) => s.push(y);
      if (/^p\d$/.test(t)) return (s, x, y, p) => s.push(p[+t[1]]);
      if (t in binary) return (s) => { const b = s.pop(); s.push(binary[t](s.pop(), b)); };
      if (t in unary) return (s) => s.push(unary[t](s.pop()));
      if (t.startsWith("root:")) {
        const [, n, d] = t.split(":").map(Number);
        return (s) => { const a = s.pop(), r = Math.pow(Math.abs(a), n / d); s.push(a < 0 && n % 2 ? -r : r); };
      }
      const v = Number(t);
      return (s) => s.push(v);
    });
    const stack = [];
    return (x, y, p) => { stack.length = 0; for (const c of code) c(stack, x, y, p); return stack[0]; };
  }

  function ticks(min, max, target) {
    const raw = (max - min) / target, unit = Math.pow(10, Math.floor(Math.log10(raw)));
    const step = unit * (raw / unit < 1.5 ? 1 : raw / unit < 3.5 ? 2 : raw / unit < 7.5 ? 5 : 10);
    const list = [];
    for (let k = Math.ceil(min / step); k * step <= max + step * 1e-9 && list.length < 50; k++) list.push(k * step);
    return list;
  }

  const num = (v) => (Number.isFinite(v) ? String(+v.toPrecision(5)) : "undefined");
  const esc = (s) => s.replace(/&/g, "&amp;").replace(/</g, "&lt;");

  function autoRange(fs, params, xMin, xMax) {
    const ys = [];
    for (const f of fs) for (let i = 0; i <= 400; i++) {
      const y = f(xMin + (xMax - xMin) * i / 400, 0, params);
      if (Number.isFinite(y)) ys.push(y);
    }
    if (!ys.length) return [-1, 1];
    ys.sort((a, b) => a - b);
    let lo = ys[Math.floor((ys.length - 1) * 0.02)], hi = ys[Math.floor((ys.length - 1) * 0.98)];
    if (ys[0] >= lo - 1e-12 * Math.abs(lo) && ys[ys.length - 1] <= hi + 1e-12 * Math.abs(hi)) { lo = ys[0]; hi = ys[ys.length - 1]; }
    if (hi - lo < 1e-9) { lo -= 1; hi += 1; }
    const pad = (hi - lo) * 0.08;
    return [lo - pad, hi + pad];
  }

  let count = 0;

  // a surface z = f(x, y) that is turned by dragging or with the arrow keys; the same view as the static drawing
  function surface(host, plot) {
    const f = compile(plot.curves[0].program), n = 36, lo = plot.xMin, hi = plot.xMax;
    const z = [];
    let min = Infinity, max = -Infinity;
    for (let i = 0; i <= n; i++) for (let j = 0; j <= n; j++) {
      const v = f(lo + (hi - lo) * i / n, lo + (hi - lo) * j / n, []);
      z.push(v);
      if (Number.isFinite(v)) { min = Math.min(min, v); max = Math.max(max, v); }
    }
    if (max - min < 1e-9) { min -= 1; max += 1; }
    let azimuth = 0.6, elevation = 0.5, zoom = 1;
    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    svg.setAttribute("class", "plot-svg");
    svg.setAttribute("viewBox", "60 0 520 440");
    svg.setAttribute("role", "img");
    svg.setAttribute("tabindex", "0");
    svg.setAttribute("aria-label", "Surface plot. Arrow keys turn it, plus and minus zoom.");
    svg.style.maxWidth = "36rem";
    svg.style.touchAction = "none"; // a vertical drag tilts the surface instead of scrolling the page
    const hint = document.createElement("div");
    hint.className = "live-read";
    hint.textContent = `x, y: ${num(lo)} to ${num(hi)}, z: ${num(min)} to ${num(max)}. Drag to turn, pinch or wheel to zoom.`;
    host.textContent = "";
    host.append(svg, hint);

    function project(x, y, h) {
      const u = x * Math.cos(azimuth) - y * Math.sin(azimuth), w = x * Math.sin(azimuth) + y * Math.cos(azimuth);
      return [320 + 165 * zoom * u, 220 - 165 * zoom * (h * Math.cos(elevation) + w * Math.sin(elevation)),
        w * Math.cos(elevation) - h * Math.sin(elevation)];
    }

    function draw() {
      const points = z.map((v, k) => Number.isFinite(v)
        ? project(2 * Math.floor(k / (n + 1)) / n - 1, 2 * (k % (n + 1)) / n - 1, 1.2 * (v - min) / (max - min) - 0.6) : null);
      const faces = [];
      for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) {
        const at = [i * (n + 1) + j, (i + 1) * (n + 1) + j, (i + 1) * (n + 1) + j + 1, i * (n + 1) + j + 1];
        if (at.some((k) => !points[k])) continue;
        const hue = 210 - 190 * (at.reduce((s, k) => s + z[k], 0) / 4 - min) / (max - min);
        faces.push([at.reduce((s, k) => s + points[k][2], 0),
          `<path d="M${at.map((k) => points[k][0].toFixed(1) + " " + points[k][1].toFixed(1)).join("L")}Z" fill="hsl(${hue.toFixed(0)},62%,50%)" class="face"/>`]);
      }
      const corners = [[-1, -1], [1, -1], [1, 1], [-1, 1]].map(([x, y]) => project(x, y, -0.6));
      const label = (x, y, text) => {
        const p = project(x, y, -0.6);
        return `<text x="${p[0]}" y="${p[1] + 4}" class="plot-tick axis-name" text-anchor="middle">${text}</text>`;
      };
      svg.innerHTML = `<path d="M${corners.map((p) => p[0] + " " + p[1]).join("L")}Z" class="plot-grid" fill="none"/>` +
        faces.sort((a, b) => b[0] - a[0]).map((face) => face[1]).join("") +
        label(1.18, -1, "x") + label(-1, 1.18, "y");
    }

    function turn(a, e) {
      azimuth += a;
      elevation = Math.max(-1.5, Math.min(1.5, elevation + e));
      draw();
    }
    const scale = (k) => { zoom = Math.max(0.5, Math.min(3, zoom * k)); draw(); };
    const pointers = new Map();
    svg.addEventListener("pointerdown", (e) => { svg.setPointerCapture(e.pointerId); pointers.set(e.pointerId, [e.clientX, e.clientY]); });
    svg.addEventListener("pointermove", (e) => {
      const old = pointers.get(e.pointerId);
      if (!old) return;
      pointers.set(e.pointerId, [e.clientX, e.clientY]);
      if (pointers.size === 1) turn((e.clientX - old[0]) * 0.01, (e.clientY - old[1]) * 0.01);
      else {
        const other = [...pointers].find(([id]) => id !== e.pointerId)[1];
        const before = Math.hypot(old[0] - other[0], old[1] - other[1]);
        if (before > 0) scale(Math.hypot(e.clientX - other[0], e.clientY - other[1]) / before);
      }
    });
    for (const type of ["pointerup", "pointercancel"]) svg.addEventListener(type, (e) => pointers.delete(e.pointerId));
    svg.addEventListener("wheel", (e) => { e.preventDefault(); scale(Math.exp(-Math.max(-100, Math.min(100, e.deltaY)) * 0.002)); }, { passive: false });
    svg.addEventListener("keydown", (e) => {
      const step = { ArrowLeft: [-0.15, 0], ArrowRight: [0.15, 0], ArrowUp: [0, -0.15], ArrowDown: [0, 0.15] }[e.key];
      if (step) turn(...step);
      else if (e.key === "+" || e.key === "=") scale(1.2);
      else if (e.key === "-") scale(1 / 1.2);
      else return;
      e.preventDefault();
    });
    draw();
  }

  const el = (tag, cls, text) => {
    const e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text) e.textContent = text;
    return e;
  };
  const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));

  // One drawing with its own view, which is moved, zoomed and read by pointer, wheel and keyboard. The options say what is
  // drawn inside the frame; changed() is told about every move so that linked drawings and the readout can follow.
  function pane(parent, o) {
    const clip = "live-clip-" + ++count;
    // a title "A over B" names the axes and is written there; any other title stands above the plot
    const axes = o.title && o.title.includes(" over ") ? o.title.split(" over ") : null;
    const margin = { l: axes ? 64 : 48, r: 12, t: o.title && !axes ? 20 : 10, b: axes ? 40 : 24 };
    const self = { view: null, cursor: null };
    let size = { w: 640, h: 380 };
    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    svg.setAttribute("class", "plot-svg");
    svg.setAttribute("role", "img");
    svg.setAttribute("aria-label", o.label);
    svg.setAttribute("tabindex", "0");
    parent.append(svg);

    const sx = (x) => margin.l + (x - self.view.x0) / (self.view.x1 - self.view.x0) * (size.w - margin.l - margin.r);
    const sy = (y) => margin.t + (self.view.y1 - y) / (self.view.y1 - self.view.y0) * (size.h - margin.t - margin.b);
    const ux = (px) => self.view.x0 + (px - margin.l) / (size.w - margin.l - margin.r) * (self.view.x1 - self.view.x0);
    const uy = (py) => self.view.y1 - (py - margin.t) / (size.h - margin.t - margin.b) * (self.view.y1 - self.view.y0);
    const line = (x1, y1, x2, y2, cls, extra = "") => `<line x1="${x1}" y1="${y1}" x2="${x2}" y2="${y2}" class="${cls}"${extra}/>`;
    const tick = (x, y, anchor, text) => `<text x="${x}" y="${y}" class="plot-tick" style="font-size:11px" text-anchor="${anchor}">${text}</text>`;

    self.draw = () => {
      const max = o.maxWidth || 720;
      const w = clamp(parent.clientWidth || 640, 240, max);
      size = { w, h: Math.round(o.height(w)) };
      if (o.fit) o.fit(self.view);
      const v = self.view;
      svg.setAttribute("viewBox", `0 0 ${size.w} ${size.h}`);
      svg.style.maxWidth = size.w + "px";
      const yTicks = o.yTicks ? o.yTicks(v) : ticks(v.y0, v.y1, 6);
      // 11 px digits are about 6.6 px wide; long labels move the frame to the right
      margin.l = Math.max(axes ? 64 : 48, Math.ceil(6.6 * Math.max(0, ...yTicks.map((t) => num(t).length))) + (axes ? 28 : 8));
      const right = size.w - margin.r, bottom = size.h - margin.b;
      let s = `<rect x="${margin.l}" y="${margin.t}" width="${right - margin.l}" height="${bottom - margin.t}" class="plot-frame"/>`;
      const xTicks = o.xTicks ? o.xTicks(v, w) : ticks(v.x0, v.x1, Math.max(3, Math.round(w / 80))).map((t) => [t, num(t)]);
      for (const [t, text] of xTicks) s += line(sx(t), margin.t, sx(t), bottom, "plot-grid") + (sx(t) > size.w - 20 ? tick(size.w - 1, bottom + 16, "end", text) : tick(sx(t), bottom + 16, "middle", text));
      for (const t of yTicks)
        s += line(margin.l, sy(t), right, sy(t), "plot-grid") + tick(margin.l - 6, sy(t) + 4, "end", num(t));
      if (!o.xTicks && v.x0 < 0 && v.x1 > 0) s += line(sx(0), margin.t, sx(0), bottom, "plot-axis");
      if (v.y0 < 0 && v.y1 > 0) s += line(margin.l, sy(0), right, sy(0), "plot-axis");
      if (axes) {
        const mid = (margin.t + bottom) / 2;
        s += `<text x="13" y="${mid}" transform="rotate(-90 13 ${mid})" class="plot-title" style="font-size:12px" text-anchor="middle">${axes[0]}</text>`
          + `<text x="${(margin.l + right) / 2}" y="${bottom + 34}" class="plot-title" style="font-size:12px" text-anchor="middle">${axes[1]}</text>`;
      } else if (o.title) s += `<text x="${margin.l}" y="${margin.t - 6}" class="plot-title" style="font-size:12px">${o.title}</text>`;
      s += `<clipPath id="${clip}"><rect x="${margin.l}" y="${margin.t}" width="${right - margin.l}" height="${bottom - margin.t}"/></clipPath><g clip-path="url(#${clip})">`;
      const g = { view: v, size, sx, sy };
      s += o.content(g);
      const c = self.cursor;
      if (c && c.x >= v.x0 && c.x <= v.x1) {
        s += line(sx(c.x), margin.t, sx(c.x), bottom, "plot-axis", ' stroke-dasharray="4 3"');
        if (o.crosshair && c.y >= v.y0 && c.y <= v.y1) s += line(margin.l, sy(c.y), right, sy(c.y), "plot-axis", ' stroke-dasharray="4 3"');
        if (o.marks) s += o.marks(g, c);
      }
      svg.innerHTML = s + "</g>";
    };

    const changed = () => { self.draw(); o.changed(self); };

    self.zoom = (factor, cx = (self.view.x0 + self.view.x1) / 2, cy = (self.view.y0 + self.view.y1) / 2) => {
      const v = self.view, width = (v.x1 - v.x0) * factor;
      if (width < 1e-6 || width > o.maxSpan) return;
      self.view = { x0: cx + (v.x0 - cx) * factor, x1: cx + (v.x1 - cx) * factor, y0: cy + (v.y0 - cy) * factor, y1: cy + (v.y1 - cy) * factor };
      if (o.moved) o.moved();
      changed();
    };

    function move(dx, dy) {
      const v = self.view, x = dx * (v.x1 - v.x0) / (size.w - margin.l - margin.r), y = dy * (v.y1 - v.y0) / (size.h - margin.t - margin.b);
      self.view = { x0: v.x0 - x, x1: v.x1 - x, y0: v.y0 + y, y1: v.y1 + y };
      if (o.moved) o.moved();
      changed();
    }

    const read = (p) => { self.cursor = { x: ux(p.x), y: uy(p.y) }; changed(); };
    const at = (e) => {
      const r = svg.getBoundingClientRect(), k = size.w / r.width;
      return { x: (e.clientX - r.left) * k, y: (e.clientY - r.top) * k };
    };
    const pointers = new Map();
    let travelled = 0;
    svg.addEventListener("pointerdown", (e) => {
      svg.setPointerCapture(e.pointerId);
      pointers.set(e.pointerId, at(e));
      travelled = pointers.size === 1 ? 0 : 100;
    });
    svg.addEventListener("pointermove", (e) => {
      const p = at(e), old = pointers.get(e.pointerId);
      if (!old) {
        if (e.pointerType === "mouse") read(p);
        return;
      }
      if (pointers.size === 1) {
        travelled += Math.abs(p.x - old.x) + Math.abs(p.y - old.y);
        pointers.set(e.pointerId, p);
        if (travelled > 4) move(p.x - old.x, p.y - old.y);
      } else {
        const other = [...pointers].find(([id]) => id !== e.pointerId)[1];
        const before = Math.hypot(old.x - other.x, old.y - other.y), after = Math.hypot(p.x - other.x, p.y - other.y);
        pointers.set(e.pointerId, p);
        move((p.x - old.x) / 2, (p.y - old.y) / 2);
        if (before > 0 && after > 0) self.zoom(before / after, ux((p.x + other.x) / 2), uy((p.y + other.y) / 2));
      }
    });
    const release = (e) => {
      if (e.type === "pointerup" && pointers.size === 1 && travelled <= 4) {
        const p = at(e);
        if (o.tap) o.tap(ux(p.x), uy(p.y));
        read(p);
      }
      pointers.delete(e.pointerId);
    };
    svg.addEventListener("pointerup", release);
    svg.addEventListener("pointercancel", release);
    svg.addEventListener("wheel", (e) => {
      e.preventDefault();
      const p = at(e);
      self.zoom(Math.exp(clamp(e.deltaY, -100, 100) * 0.002), ux(p.x), uy(p.y));
    }, { passive: false });
    svg.addEventListener("keydown", (e) => {
      const step = { ArrowLeft: [40, 0], ArrowRight: [-40, 0], ArrowUp: [0, 40], ArrowDown: [0, -40] }[e.key];
      if (step) move(...step);
      else if (e.key === "+" || e.key === "=") self.zoom(0.8);
      else if (e.key === "-") self.zoom(1.25);
      else if (e.key === "Enter" && o.tap) {
        const c = self.cursor || { x: (self.view.x0 + self.view.x1) / 2, y: (self.view.y0 + self.view.y1) / 2 };
        o.tap(c.x, c.y);
        changed();
      } else return;
      e.preventDefault();
    });
    return self;
  }

  // the readout line and the buttons under the drawings
  function frame(host, hint) {
    host.textContent = "";
    const box = el("div"), read = el("div", "live-read"), bar = el("div", "live-bar");
    read.setAttribute("aria-live", "polite");
    host.append(box, read, bar);
    const button = (text, action) => {
      const b = el("button", "btn small", text);
      b.type = "button";
      b.onclick = action;
      bar.append(b);
    };
    const show = (html) => { read.innerHTML = html || hint; };
    return { box, button, show };
  }

  function standardButtons(button, zoom, reset) {
    button("Zoom in", () => zoom(0.7));
    button("Zoom out", () => zoom(1 / 0.7));
    button("Reset view", reset);
  }

  function whenResized(box, draw) {
    let last = box.clientWidth;
    new ResizeObserver(() => { if (box.clientWidth !== last) { last = box.clientWidth; draw(); } }).observe(box);
  }

  const span = (text, color) => `<span${color ? ` style="color:${color}"` : ""}>${text}</span>`;

  // the path of y = f(x) over the view, broken at poles and gaps
  function graph(g, f, color) {
    const v = g.view, samples = Math.round(g.size.w * 1.5), jump = (v.y1 - v.y0) * 1.5;
    let d = "", prev = null;
    for (let k = 0; k <= samples; k++) {
      const x = v.x0 + (v.x1 - v.x0) * k / samples, y = f(x);
      if (!Number.isFinite(y)) { prev = null; continue; }
      const move = prev === null || Math.abs(y - prev) > jump;
      d += (move ? "M" : "L") + g.sx(x).toFixed(2) + " " + clamp(g.sy(y), -1e5, 1e5).toFixed(2);
      prev = y;
    }
    return `<path d="${d}" fill="none" style="stroke:${color}" stroke-width="2" stroke-linejoin="round"/>`;
  }

  const dot = (g, x, y, color, r = 4) => `<circle cx="${g.sx(x)}" cy="${g.sy(y)}" r="${r}" style="fill:${color}"/>`;

  function curves(host, plot) {
    const params = plot.parameters.map((p) => p.value);
    const from = plot.from ?? -Infinity;
    const fs = plot.curves.map((c) => compile(c.program)).map((f) => (x) => (x < from ? NaN : f(x, 0, params)));
    let manual = false;
    const ui = frame(host, "Drag to move, pinch or use the buttons to zoom, tap to read a value.");
    // a response has no poles to cut off: show every value, so that its start at 0 stays in view
    const fitted = plot.from == null
      ? (x0, x1) => autoRange(fs.map((f) => (x) => f(x)), params, x0, x1)
      : (x0, x1) => {
        let lo = 0, hi = 0;
        for (let i = 0; i <= 600; i++) for (const f of fs) {
          const y = f(Math.max(x0, from) + (x1 - Math.max(x0, from)) * i / 600);
          if (Number.isFinite(y)) { lo = Math.min(lo, y); hi = Math.max(hi, y); }
        }
        const pad = (hi - lo || 1) * 0.06;
        return [lo - pad, hi + pad];
      };
    const p = pane(ui.box, {
      label: "Function plot. Arrow keys move it, plus and minus zoom.",
      height: (w) => Math.max(220, w * 0.6),
      maxSpan: 1e7,
      moved: () => { manual = true; },
      content: (g) => fs.map((f, i) => graph(g, f, colors[i % colors.length])).join(""),
      marks: (g, c) => fs.map((f, i) => (Number.isFinite(f(c.x)) ? dot(g, c.x, f(c.x), colors[i % colors.length]) : "")).join(""),
      changed: () => show(),
    });
    function show() {
      const c = p.cursor;
      ui.show(c && c.x >= p.view.x0 && c.x <= p.view.x1
        ? span(`${esc(plot.variable)} = ${num(c.x)}`) + fs.map((f, i) => span(num(f(c.x)), colors[i % colors.length])).join("")
        : "");
    }
    function reset() {
      const [y0, y1] = fitted(plot.xMin, plot.xMax);
      p.view = { x0: plot.xMin, x1: plot.xMax, y0, y1 };
      p.cursor = null;
      manual = false;
      p.draw();
      show();
    }
    standardButtons(ui.button, (k) => p.zoom(k), reset);
    plot.parameters.forEach((q, i) => sliderRow(host, q, (value) => {
      params[i] = value;
      if (!manual) [p.view.y0, p.view.y1] = fitted(p.view.x0, p.view.x1);
      p.draw();
      show();
    }));
    if (plot.curves.length > 1) {
      const legend = el("ul", "live-legend");
      plot.curves.forEach((c, i) => {
        const item = el("li"), mark = el("i");
        mark.style.background = colors[i % colors.length];
        item.append(mark, document.createTextNode(c.label));
        legend.append(item);
      });
      host.append(legend);
    }
    reset();
    whenResized(ui.box, p.draw);
  }

  // magnitude and phase over log10 of the frequency; both share the horizontal view and the cursor
  function bode(host, plot) {
    const b = plot.bode;
    // p(jw) by Horner's scheme, coefficients from the constant term up
    const at = (c, w) => {
      let re = 0, im = 0;
      for (let k = c.length - 1; k >= 0; k--) [re, im] = [c[k] - im * w, re * w];
      return [re, im];
    };
    const response = (e) => {
      const w = Math.pow(10, e), n = at(b.numerator, w), d = at(b.denominator, w);
      return { db: 20 * Math.log10(Math.hypot(...n) / Math.hypot(...d)), arg: (Math.atan2(n[1], n[0]) - Math.atan2(d[1], d[0])) * 180 / Math.PI };
    };
    const magnitude = (e) => response(e).db;
    const phase = (e) => {
      const last = b.anchor.length - 1, t = clamp((e - b.anchorFrom) / (b.anchorTo - b.anchorFrom) * last, 0, last);
      const i = Math.min(last - 1, Math.floor(t)), near = b.anchor[i] + (t - i) * (b.anchor[i + 1] - b.anchor[i]);
      const arg = response(e).arg;
      return arg + 360 * Math.round((near - arg) / 360);
    };

    // 1-2-5 frequencies per decade, decades only when zoomed out, plain steps when zoomed far in
    const frequencies = (v, w) => {
      const room = Math.max(3, Math.round(w / 60)), decades = v.x1 - v.x0;
      if (decades < 0.5) return ticks(Math.pow(10, v.x0), Math.pow(10, v.x1), room - 1).filter((t) => t > 0).map((t) => [Math.log10(t), num(t)]);
      const units = decades * 3 <= room ? [1, 2, 5] : [1], every = Math.max(1, Math.ceil(decades / room)), list = [];
      for (let k = Math.floor(v.x0); k <= v.x1; k++)
        for (const u of units) {
          const e = k + Math.log10(u);
          if (e >= v.x0 - 1e-9 && e <= v.x1 + 1e-9 && k % every === 0) list.push([e, num(u * Math.pow(10, k))]);
        }
      return list;
    };

    // the vertical range always follows what is visible
    const fit = (f, least) => (v) => {
      let lo = Infinity, hi = -Infinity;
      for (let i = 0; i <= 600; i++) {
        const y = f(v.x0 + (v.x1 - v.x0) * i / 600);
        if (Number.isFinite(y)) { lo = Math.min(lo, y); hi = Math.max(hi, y); }
      }
      if (lo > hi) { lo = -1; hi = 1; }
      const pad = Math.max((hi - lo) * 0.08, least);
      v.y0 = lo - pad;
      v.y1 = hi + pad;
    };
    const degrees = (v) => {
      const step = [1, 2, 5, 15, 30, 45, 90, 180, 360, 720].find((s) => (v.y1 - v.y0) / s <= 6) || 1440, list = [];
      for (let k = Math.ceil(v.y0 / step); k * step <= v.y1; k++) list.push(k * step);
      return list;
    };

    const ui = frame(host, "Drag to move, pinch or use the buttons to zoom, tap to read a value.");
    const panes = [];
    const follow = (source) => {
      for (const p of panes) if (p !== source) { p.view.x0 = source.view.x0; p.view.x1 = source.view.x1; p.cursor = source.cursor; p.draw(); }
      const c = source.cursor;
      ui.show(c && c.x >= source.view.x0 && c.x <= source.view.x1
        ? span(`ω = ${num(Math.pow(10, c.x))} rad/s`) + span(`${num(magnitude(c.x))} dB`, colors[0]) + span(`${num(phase(c.x))}°`, colors[1])
        : "");
    };
    [[magnitude, "magnitude (dB) over ω (rad/s)", 1, colors[0]], [phase, "phase (degrees) over ω (rad/s)", 3, colors[1], degrees]]
      .forEach(([f, title, least, color, yTicks]) => panes.push(pane(ui.box, {
        label: `Bode plot, ${title}. Arrow keys move it, plus and minus zoom.`,
        title, yTicks, xTicks: frequencies, fit: fit(f, least),
        height: (w) => Math.max(180, w * 0.39),
        maxSpan: 12,
        content: (g) => graph(g, f, color),
        marks: (g, c) => (Number.isFinite(f(c.x)) ? dot(g, c.x, f(c.x), color) : ""),
        changed: follow,
      })));
    function reset() {
      for (const p of panes) { p.view = { x0: plot.xMin, x1: plot.xMax, y0: 0, y1: 1 }; p.cursor = null; p.draw(); }
      ui.show("");
    }
    standardButtons(ui.button, (k) => panes[0].zoom(k), reset);
    reset();
    whenResized(ui.box, () => panes.forEach((p) => p.draw()));
  }

  const home = (plot) => ({ x0: plot.xMin, x1: plot.xMax, y0: plot.yMin, y1: plot.yMax });

  // level lines of f(x, y) by marching squares; the levels stay, so that a colour keeps its meaning while moving
  function contour(host, plot) {
    const f = compile(plot.curves[0].program), levels = plot.levels;
    const values = [];
    for (let i = 0; i <= 60; i++) for (let j = 0; j <= 60; j++) {
      const v = f(plot.xMin + (plot.xMax - plot.xMin) * i / 60, plot.yMin + (plot.yMax - plot.yMin) * j / 60, []);
      if (Number.isFinite(v)) values.push(v);
    }
    values.sort((a, b) => a - b);
    const low = values[Math.floor((values.length - 1) * 0.02)], high = values[Math.floor((values.length - 1) * 0.98)];
    const hue = (level) => `hsl(${Math.round(210 - 190 * clamp((level - low) / (high - low || 1), 0, 1))},62%,50%)`;

    function content(g) {
      const n = 120, v = g.view, z = [];
      const x = (i) => v.x0 + (v.x1 - v.x0) * i / n, y = (j) => v.y0 + (v.y1 - v.y0) * j / n;
      for (let i = 0; i <= n; i++) for (let j = 0; j <= n; j++) z.push(f(x(i), y(j), []));
      const d = levels.map(() => "");
      for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) {
        const corners = [[i, j], [i + 1, j], [i + 1, j + 1], [i, j + 1]];
        const at = corners.map(([a, b]) => z[a * (n + 1) + b]);
        if (!at.every(Number.isFinite)) continue;
        levels.forEach((level, l) => {
          const cuts = [];
          for (let k = 0; k < 4; k++) {
            const m = (k + 1) % 4;
            if ((at[k] < level) === (at[m] < level)) continue;
            const t = (level - at[k]) / (at[m] - at[k]);
            cuts.push(g.sx(x(corners[k][0] + t * (corners[m][0] - corners[k][0]))).toFixed(1) + " " +
              g.sy(y(corners[k][1] + t * (corners[m][1] - corners[k][1]))).toFixed(1));
          }
          for (let k = 0; k + 1 < cuts.length; k += 2) d[l] += `M${cuts[k]}L${cuts[k + 1]}`;
        });
      }
      return levels.map((level, l) => `<path d="${d[l]}" fill="none" stroke="${hue(level)}" stroke-width="1.8"><title>f = ${num(level)}</title></path>`).join("");
    }

    const ui = frame(host, "Point at or tap the picture to read the value. Drag to move, pinch or use the buttons to zoom.");
    const p = pane(ui.box, {
      label: "Contour plot. Arrow keys move it, plus and minus zoom.",
      height: (w) => w, maxWidth: 482, maxSpan: 1e7, crosshair: true, content,
      marks: (g, c) => dot(g, c.x, c.y, "var(--ink)", 3),
      changed: () => show(),
    });
    function show() {
      const c = p.cursor;
      ui.show(c ? span(`x = ${num(c.x)}`) + span(`y = ${num(c.y)}`) + span(`f = ${num(f(c.x, c.y, []))}`) : "");
    }
    function reset() { p.view = home(plot); p.cursor = null; p.draw(); show(); }
    standardButtons(ui.button, (k) => p.zoom(k), reset);
    reset();
    whenResized(ui.box, p.draw);
  }

  // slope field (y' = f) or phase portrait (x' = f, y' = g); a tap starts another trajectory there
  function field(host, plot) {
    const arrows = plot.kind === "phase";
    const fs = plot.curves.map((c) => compile(c.program));
    const flow = arrows ? (x, y) => [fs[0](x, y, []), fs[1](x, y, [])] : (x, y) => [1, fs[0](x, y, [])];
    let starts = plot.starts.slice(), traced = new Map(), bounds = home(plot);

    // classical Runge-Kutta, forwards and backwards until the curve leaves the widened window (as in the static drawing)
    function trace([x0, y0]) {
      const b = bounds, mx = b.x1 - b.x0, my = b.y1 - b.y0, h = arrows ? 0.01 : mx / 600;
      const run = (step) => {
        const points = [];
        let x = x0, y = y0;
        for (let i = 0; i < 2000; i++) {
          const k1 = flow(x, y), k2 = flow(x + step / 2 * k1[0], y + step / 2 * k1[1]);
          const k3 = flow(x + step / 2 * k2[0], y + step / 2 * k2[1]), k4 = flow(x + step * k3[0], y + step * k3[1]);
          x += step / 6 * (k1[0] + 2 * k2[0] + 2 * k3[0] + k4[0]);
          y += step / 6 * (k1[1] + 2 * k2[1] + 2 * k3[1] + k4[1]);
          if (!Number.isFinite(x) || !Number.isFinite(y) || x < b.x0 - mx || x > b.x1 + mx || y < b.y0 - my || y > b.y1 + my) break;
          points.push([x, y]);
        }
        return points;
      };
      return [...run(-h).reverse(), [x0, y0], ...run(h)];
    }

    function content(g) {
      const v = g.view;
      // trace again only when the view has left the window the curves were traced for, or has become much smaller
      if (v.x0 < bounds.x0 || v.x1 > bounds.x1 || v.y0 < bounds.y0 || v.y1 > bounds.y1 || v.x1 - v.x0 < (bounds.x1 - bounds.x0) / 4) {
        bounds = { ...v };
        traced = new Map();
      }
      const columns = Math.max(11, Math.round(g.size.w / 28)), rows = Math.max(9, Math.round(g.size.h / 28));
      const cx = (v.x1 - v.x0) / columns, cy = (v.y1 - v.y0) / rows;
      const length = 0.65 * Math.min(g.sx(v.x0 + cx) - g.sx(v.x0), g.sy(v.y0) - g.sy(v.y0 + cy));
      let d = "";
      for (let i = 0; i < columns; i++) for (let j = 0; j < rows; j++) {
        const x = v.x0 + (i + 0.5) * cx, y = v.y0 + (j + 0.5) * cy, [a, b] = flow(x, y);
        let px = a * (g.sx(1) - g.sx(0)), py = b * (g.sy(1) - g.sy(0));
        const norm = Math.hypot(px, py);
        if (!Number.isFinite(norm) || norm === 0) continue;
        px *= length / norm;
        py *= length / norm;
        const ex = g.sx(x) + px / 2, ey = g.sy(y) + py / 2;
        const to = (u, w) => u.toFixed(1) + " " + w.toFixed(1);
        d += `M${to(ex - px, ey - py)}L${to(ex, ey)}`;
        if (arrows) d += `M${to(ex - 0.35 * px - 0.2 * py, ey - 0.35 * py + 0.2 * px)}L${to(ex, ey)}L${to(ex - 0.35 * px + 0.2 * py, ey - 0.35 * py - 0.2 * px)}`;
      }
      let s = `<path d="${d}" class="field-mark"/>`;
      starts.forEach((start, i) => {
        if (!traced.has(start)) traced.set(start, trace(start));
        const color = colors[i % colors.length];
        const path = traced.get(start).map(([x, y], k) => (k ? "L" : "M") + g.sx(x).toFixed(1) + " " + clamp(g.sy(y), -1e5, 1e5).toFixed(1)).join("");
        s += `<path d="${path}" fill="none" style="stroke:${color}" stroke-width="2" class="field-curve"/>` + dot(g, start[0], start[1], color, 3.5);
      });
      return s;
    }

    const ui = frame(host, "Tap or click to add a curve through that point. Drag to move, pinch or use the buttons to zoom.");
    const p = pane(ui.box, {
      label: `${arrows ? "Phase portrait" : "Slope field"}. Arrow keys move it, plus and minus zoom, Enter adds a curve.`,
      height: (w) => Math.max(260, w * 0.66), maxSpan: 1e5, crosshair: true, content,
      tap: (x, y) => { if (starts.length < 60) starts.push([x, y]); },
      changed: () => show(),
    });
    function show() {
      const c = p.cursor;
      if (!c) { ui.show(""); return; }
      const [a, b] = flow(c.x, c.y);
      ui.show(span(`x = ${num(c.x)}`) + span(`y = ${num(c.y)}`) + (arrows ? span(`x' = ${num(a)}`) + span(`y' = ${num(b)}`) : span(`y' = ${num(b)}`)));
    }
    function reset() { p.view = home(plot); p.cursor = null; p.draw(); show(); }
    standardButtons(ui.button, (k) => p.zoom(k), reset);
    ui.button("Reset curves", () => { starts = plot.starts.slice(); p.draw(); });
    reset();
    whenResized(ui.box, p.draw);
  }

  // magnitude of a transfer function whose coefficients are formulas in the sliders, over log10 of the frequency in Hz
  function response(host, plot) {
    const params = plot.parameters.map((p) => p.value);
    const numerator = plot.response.numerator.map(compile), denominator = plot.response.denominator.map(compile);
    // p(jw) by Horner's scheme, coefficients from the constant term up
    const at = (c, w) => {
      let re = 0, im = 0;
      for (let k = c.length - 1; k >= 0; k--) [re, im] = [c[k](0, 0, params) - im * w, re * w];
      return Math.hypot(re, im);
    };
    const magnitude = (e) => {
      const w = 2 * Math.PI * Math.pow(10, e);
      return Math.max(-200, 20 * Math.log10(at(numerator, w) / at(denominator, w)));
    };
    const frequencies = (v, w) => {
      const list = [];
      for (let k = Math.floor(v.x0); k <= v.x1; k++)
        for (const u of (v.x1 - v.x0) * 3 <= Math.max(3, w / 60) ? [1, 2, 5] : [1]) {
          const e = k + Math.log10(u);
          if (e >= v.x0 - 1e-9 && e <= v.x1 + 1e-9) list.push([e, num(u * Math.pow(10, k))]);
        }
      return list;
    };
    // the range covers the curve, at most 60 dB below its top
    const fit = (v) => {
      let lo = Infinity, hi = -Infinity;
      for (let i = 0; i <= 600; i++) {
        const y = magnitude(v.x0 + (v.x1 - v.x0) * i / 600);
        if (Number.isFinite(y)) { lo = Math.min(lo, y); hi = Math.max(hi, y); }
      }
      if (lo > hi) { lo = -1; hi = 1; }
      lo = Math.max(lo, hi - 60);
      const pad = Math.max((hi - lo) * 0.08, 1);
      v.y0 = lo - pad;
      v.y1 = hi + pad;
    };

    const ui = frame(host, "Drag to move, pinch or use the buttons to zoom, tap to read a value.");
    const p = pane(ui.box, {
      label: "Magnitude response in dB over frequency in Hz. Arrow keys move it, plus and minus zoom.",
      title: "magnitude (dB) over frequency (Hz)", xTicks: frequencies, fit, maxSpan: 12,
      height: (w) => Math.max(220, w * 0.5),
      content: (g) => graph(g, magnitude, colors[0]),
      marks: (g, c) => (Number.isFinite(magnitude(c.x)) ? dot(g, c.x, magnitude(c.x), colors[0]) : ""),
      changed: () => show(),
    });
    function show() {
      const c = p.cursor;
      ui.show(c && c.x >= p.view.x0 && c.x <= p.view.x1
        ? span(`f = ${num(Math.pow(10, c.x))} Hz`) + span(`${num(magnitude(c.x))} dB`, colors[0])
        : "");
    }
    function reset() {
      p.view = { x0: plot.xMin, x1: plot.xMax, y0: 0, y1: 1 };
      p.cursor = null;
      p.draw();
      show();
    }
    standardButtons(ui.button, (k) => p.zoom(k), reset);
    plot.parameters.forEach((q, i) => sliderRow(host, q, (value) => {
      params[i] = value;
      p.draw();
      show();
    }));
    reset();
    whenResized(ui.box, p.draw);
  }

  // a labelled range input; a logarithmic one moves over the exponent
  function sliderRow(host, q, moved) {
    const row = el("label", "live-slider"), input = el("input"), out = el("output", null, num(q.value));
    const to = q.log ? Math.log10 : (v) => v, from = q.log ? (v) => +Math.pow(10, v).toPrecision(3) : (v) => v;
    input.type = "range";
    input.min = String(to(q.min));
    input.max = String(to(q.max));
    input.step = q.log ? "any" : String((q.max - q.min) / 100);
    input.value = to(q.value);
    input.setAttribute("aria-label", q.name);
    input.oninput = () => {
      const value = from(+input.value);
      out.textContent = num(value);
      input.setAttribute("aria-valuetext", num(value));
      moved(value);
    };
    // "any" leaves the arrow keys without a step of their own
    if (q.log) input.onkeydown = (e) => {
      const step = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1 }[e.key];
      if (!step) return;
      e.preventDefault();
      input.value = +input.value + step * (to(q.max) - to(q.min)) / 100;
      input.oninput();
    };
    row.append(el("span", null, q.name), input, out);
    host.append(row);
  }

  function attach(host, plot) {
    if (!host) return;
    const kinds = { surface, bode, contour, slope: field, phase: field, response };
    (kinds[plot.kind] || curves)(host, plot);
  }

  window.axiomPlot = { attach, compile };
})();
