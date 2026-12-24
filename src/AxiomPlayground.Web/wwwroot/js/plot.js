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

  function attach(host, plot) {
    if (!host) return;
    if (plot.kind === "surface") { surface(host, plot); return; }
    const fs = plot.curves.map((c) => compile(c.program));
    const params = plot.parameters.map((p) => p.value);
    const clip = "live-clip-" + ++count;
    let view, manual, cursor = null;

    const el = (tag, cls, text) => {
      const e = document.createElement(tag);
      if (cls) e.className = cls;
      if (text) e.textContent = text;
      return e;
    };
    host.textContent = "";
    const box = el("div"), bar = el("div", "live-bar"), read = el("div", "live-read");
    read.setAttribute("aria-live", "polite");
    const button = (text, label, action) => {
      const b = el("button", "btn small", text);
      b.type = "button";
      b.setAttribute("aria-label", label);
      b.onclick = action;
      bar.append(b);
    };
    button("Zoom in", "Zoom in", () => zoom(0.7));
    button("Zoom out", "Zoom out", () => zoom(1 / 0.7));
    button("Reset view", "Reset view", () => { reset(); draw(); });
    host.append(box, read, bar);
    plot.parameters.forEach((p, i) => {
      const row = el("label", "live-slider"), input = el("input"), out = el("output", null, num(p.value));
      input.type = "range"; input.min = "-5"; input.max = "5"; input.step = "0.1"; input.value = p.value;
      input.oninput = () => {
        params[i] = +input.value;
        out.textContent = num(params[i]);
        if (!manual) [view.y0, view.y1] = autoRange(fs, params, view.x0, view.x1);
        draw();
      };
      row.append(el("span", null, p.name), input, out);
      host.append(row);
    });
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

    function reset() {
      const [y0, y1] = autoRange(fs, params, plot.xMin, plot.xMax);
      view = { x0: plot.xMin, x1: plot.xMax, y0, y1 };
      manual = false;
      cursor = null;
    }

    let size = { w: 640, h: 380 };
    const margin = { l: 48, r: 12, t: 10, b: 24 };
    const sx = (x) => margin.l + (x - view.x0) / (view.x1 - view.x0) * (size.w - margin.l - margin.r);
    const sy = (y) => margin.t + (view.y1 - y) / (view.y1 - view.y0) * (size.h - margin.t - margin.b);
    const ux = (px) => view.x0 + (px - margin.l) / (size.w - margin.l - margin.r) * (view.x1 - view.x0);
    const uy = (py) => view.y1 - (py - margin.t) / (size.h - margin.t - margin.b) * (view.y1 - view.y0);

    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    svg.setAttribute("class", "plot-svg");
    svg.setAttribute("role", "img");
    svg.setAttribute("aria-label", "Function plot. Arrow keys move it, plus and minus zoom.");
    svg.setAttribute("tabindex", "0");
    box.append(svg);

    function draw() {
      const w = Math.max(240, Math.min(box.clientWidth || 640, 720));
      size = { w, h: Math.round(Math.max(220, w * 0.6)) };
      svg.setAttribute("viewBox", `0 0 ${size.w} ${size.h}`);
      svg.style.maxWidth = size.w + "px";
      const right = size.w - margin.r, bottom = size.h - margin.b;
      let s = `<rect x="${margin.l}" y="${margin.t}" width="${right - margin.l}" height="${bottom - margin.t}" class="plot-frame"/>`;
      for (const t of ticks(view.x0, view.x1, Math.max(3, Math.round(w / 80)))) {
        s += `<line x1="${sx(t)}" y1="${margin.t}" x2="${sx(t)}" y2="${bottom}" class="plot-grid"/>` +
          `<text x="${sx(t)}" y="${bottom + 16}" class="plot-tick" style="font-size:11px" text-anchor="middle">${num(t)}</text>`;
      }
      for (const t of ticks(view.y0, view.y1, 6)) {
        s += `<line x1="${margin.l}" y1="${sy(t)}" x2="${right}" y2="${sy(t)}" class="plot-grid"/>` +
          `<text x="${margin.l - 6}" y="${sy(t) + 4}" class="plot-tick" style="font-size:11px" text-anchor="end">${num(t)}</text>`;
      }
      if (view.x0 < 0 && view.x1 > 0) s += `<line x1="${sx(0)}" y1="${margin.t}" x2="${sx(0)}" y2="${bottom}" class="plot-axis"/>`;
      if (view.y0 < 0 && view.y1 > 0) s += `<line x1="${margin.l}" y1="${sy(0)}" x2="${right}" y2="${sy(0)}" class="plot-axis"/>`;
      s += `<clipPath id="${clip}"><rect x="${margin.l}" y="${margin.t}" width="${right - margin.l}" height="${bottom - margin.t}"/></clipPath><g clip-path="url(#${clip})">`;
      const jump = (view.y1 - view.y0) * 1.5, samples = Math.round(w * 1.5);
      fs.forEach((f, i) => {
        let d = "", prev = null;
        for (let k = 0; k <= samples; k++) {
          const x = view.x0 + (view.x1 - view.x0) * k / samples, y = f(x, 0, params);
          if (!Number.isFinite(y)) { prev = null; continue; }
          const move = prev === null || Math.abs(y - prev) > jump;
          d += (move ? "M" : "L") + sx(x).toFixed(2) + " " + Math.max(-1e5, Math.min(1e5, sy(y))).toFixed(2);
          prev = y;
        }
        s += `<path d="${d}" fill="none" style="stroke:${colors[i % colors.length]}" stroke-width="2" stroke-linejoin="round"/>`;
      });
      let text = "";
      if (cursor !== null && cursor >= view.x0 && cursor <= view.x1) {
        s += `<line x1="${sx(cursor)}" y1="${margin.t}" x2="${sx(cursor)}" y2="${bottom}" class="plot-axis" stroke-dasharray="4 3"/>`;
        text = `<span>${esc(plot.variable)} = ${num(cursor)}</span>`;
        fs.forEach((f, i) => {
          const y = f(cursor, 0, params);
          if (Number.isFinite(y)) s += `<circle cx="${sx(cursor)}" cy="${sy(y)}" r="4" style="fill:${colors[i % colors.length]}"/>`;
          text += `<span style="color:${colors[i % colors.length]}">${num(y)}</span>`;
        });
      }
      svg.innerHTML = s + "</g>";
      read.innerHTML = text || "Drag to move, pinch or use the buttons to zoom, tap to read a value.";
    }

    function zoom(factor, cx = (view.x0 + view.x1) / 2, cy = (view.y0 + view.y1) / 2) {
      const width = (view.x1 - view.x0) * factor;
      if (width < 1e-6 || width > 1e7) return;
      view = { x0: cx + (view.x0 - cx) * factor, x1: cx + (view.x1 - cx) * factor, y0: cy + (view.y0 - cy) * factor, y1: cy + (view.y1 - cy) * factor };
      manual = true;
      draw();
    }

    function move(dx, dy) {
      const x = dx * (view.x1 - view.x0) / (size.w - margin.l - margin.r), y = dy * (view.y1 - view.y0) / (size.h - margin.t - margin.b);
      view = { x0: view.x0 - x, x1: view.x1 - x, y0: view.y0 + y, y1: view.y1 + y };
      manual = true;
      draw();
    }

    const at = (e) => {
      const r = svg.getBoundingClientRect(), k = size.w / r.width;
      return { x: (e.clientX - r.left) * k, y: (e.clientY - r.top) * k };
    };
    const pointers = new Map();
    let travelled = 0;
    svg.addEventListener("pointerdown", (e) => {
      svg.setPointerCapture(e.pointerId);
      pointers.set(e.pointerId, at(e));
      if (pointers.size === 1) travelled = 0;
    });
    svg.addEventListener("pointermove", (e) => {
      const p = at(e), old = pointers.get(e.pointerId);
      if (!old) {
        if (e.pointerType === "mouse") { cursor = ux(p.x); draw(); }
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
        travelled = 100;
        move((p.x - old.x) / 2, (p.y - old.y) / 2);
        if (before > 0 && after > 0) zoom(before / after, ux((p.x + other.x) / 2), uy((p.y + other.y) / 2));
      }
    });
    const release = (e) => {
      if (e.type === "pointerup" && pointers.size === 1 && travelled <= 4) { cursor = ux(at(e).x); draw(); }
      pointers.delete(e.pointerId);
    };
    svg.addEventListener("pointerup", release);
    svg.addEventListener("pointercancel", release);
    svg.addEventListener("wheel", (e) => {
      e.preventDefault();
      const p = at(e);
      zoom(Math.exp(Math.max(-100, Math.min(100, e.deltaY)) * 0.002), ux(p.x), uy(p.y));
    }, { passive: false });
    svg.addEventListener("keydown", (e) => {
      const step = { ArrowLeft: [40, 0], ArrowRight: [-40, 0], ArrowUp: [0, 40], ArrowDown: [0, -40] }[e.key];
      if (step) move(...step);
      else if (e.key === "+" || e.key === "=") zoom(0.8);
      else if (e.key === "-") zoom(1.25);
      else return;
      e.preventDefault();
    });

    reset();
    draw();
    let last = box.clientWidth;
    new ResizeObserver(() => { if (box.clientWidth !== last) { last = box.clientWidth; draw(); } }).observe(box);
  }

  window.axiomPlot = { attach, compile };
})();
