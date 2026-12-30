// The controls of a live cell: knobs, sliders, switches and choices. The page only draws them and reports positions;
// every result is computed by the engine in the worker.
window.axiomControls = (() => {
  const NS = "http://www.w3.org/2000/svg";
  const START = 135, SWEEP = 270; // the dial opens downwards, angles in degrees clockwise from the right
  const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

  // the same rounding as the engine (PanelControl.Snap), so the page shows exactly the value that is computed with
  const snap = (c, v) => {
    if (!Number.isFinite(v) || v === c.start) return c.start;
    v = clamp(v, c.min, c.max);
    if (v === c.min || v === c.max) return v;
    const step = c.log ? Math.pow(10, Math.floor(Math.log10(Math.abs(v))) - 2) : c.step;
    return clamp(Number((Math.round(v / step) * step).toFixed(10)), c.min, c.max);
  };
  const position = (c, v) => c.log ? Math.log(v / c.min) / Math.log(c.max / c.min) : (v - c.min) / (c.max - c.min);
  const valueAt = (c, p) => {
    p = clamp(p, 0, 1);
    return snap(c, c.log ? c.min * Math.pow(c.max / c.min, p) : c.min + (c.max - c.min) * p);
  };
  const number = (v) => Number(v.toPrecision(6)).toString();
  const text = (c, v) => number(v) + (c.unit ? " " + c.unit : "");

  const el = (tag, attributes = {}, ...children) => {
    const node = tag === "svg" || tag === "path" || tag === "circle" || tag === "line"
      ? document.createElementNS(NS, tag) : document.createElement(tag);
    for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
    node.append(...children);
    return node;
  };

  const arc = (from, to, r = 34) => {
    const point = (p) => {
      const a = (START + SWEEP * p) * Math.PI / 180;
      return `${(40 + r * Math.cos(a)).toFixed(2)} ${(40 + r * Math.sin(a)).toFixed(2)}`;
    };
    return to - from < 1e-4 ? "" : `M ${point(from)} A ${r} ${r} 0 ${(to - from) * SWEEP > 180 ? 1 : 0} 1 ${point(to)}`;
  };

  // the number under a knob or slider: click it to type a value
  function readout(c, set) {
    const button = el("button", { type: "button", class: "control-value", title: "Click to type a value" });
    button.addEventListener("click", () => {
      const input = el("input", { class: "control-input", inputmode: "decimal", "aria-label": c.name, value: number(c.value) });
      let done = false;
      const close = (keep) => {
        if (done) return;
        done = true;
        const m = input.value.trim().replace(",", ".").match(/^([-+]?(\d+\.?\d*|\.\d+)(e[-+]?\d+)?)\s*(k?)/i);
        input.replaceWith(button);
        if (keep && m) set(snap(c, Number(m[1]) * (m[4] ? 1000 : 1)));
      };
      input.addEventListener("keydown", (e) => {
        if (e.key === "Enter" || e.key === "Escape") { e.preventDefault(); close(e.key === "Enter"); button.focus(); }
      });
      input.addEventListener("blur", () => close(true));
      button.replaceWith(input);
      input.focus();
      input.select();
    });
    return button;
  }

  // arrow and page keys move by a hundredth and a tenth of the travel, and always by at least one step
  function stepped(c, direction, amount) {
    let p = position(c, c.value), v = c.value;
    for (let i = 0; i < 200 && v === c.value && p > -0.01 && p < 1.01; i++) {
      p += direction * amount;
      v = valueAt(c, p);
    }
    return v;
  }

  function knob(c, set) {
    const value = el("path", { class: "knob-value" });
    const pointer = el("line", { class: "knob-pointer", x1: 40, y1: 40, x2: 40, y2: 40 });
    const dial = el("div", { class: "knob", tabindex: 0, role: "slider", "aria-label": c.name, "aria-valuemin": c.min, "aria-valuemax": c.max,
      title: "Drag up or down, scroll or use the arrow keys; double click resets" },
      el("svg", { viewBox: "0 0 80 80", "aria-hidden": "true" },
        el("path", { class: "knob-track", d: arc(0, 1) }), value,
        el("circle", { class: "knob-cap", cx: 40, cy: 40, r: 25 }), pointer));
    let drag = null;
    dial.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      dial.focus({ preventScroll: true });
      dial.setPointerCapture(e.pointerId);
      drag = { y: e.clientY, x: e.clientX, p: position(c, c.value) };
    });
    dial.addEventListener("pointermove", (e) => {
      if (!drag) return;
      drag.p = clamp(drag.p + (drag.y - e.clientY + (e.clientX - drag.x) * 0.5) / (e.shiftKey ? 1200 : 200), 0, 1);
      drag.y = e.clientY;
      drag.x = e.clientX;
      set(valueAt(c, drag.p));
    });
    for (const type of ["pointerup", "pointercancel", "lostpointercapture"]) dial.addEventListener(type, () => drag = null);
    dial.addEventListener("dblclick", () => set(c.start));
    dial.addEventListener("wheel", (e) => {
      e.preventDefault();
      const d = e.deltaY || e.deltaX;
      if (d) set(stepped(c, d < 0 ? 1 : -1, e.shiftKey ? 0.002 : 0.02));
    }, { passive: false });
    dial.addEventListener("keydown", (e) => {
      const keys = { ArrowUp: [1, .01], ArrowRight: [1, .01], ArrowDown: [-1, .01], ArrowLeft: [-1, .01], PageUp: [1, .1], PageDown: [-1, .1] };
      if (keys[e.key]) set(stepped(c, ...keys[e.key]));
      else if (e.key === "Home") set(c.min);
      else if (e.key === "End") set(c.max);
      else if (e.key === "Delete" || e.key === "Backspace") set(c.start);
      else return;
      e.preventDefault();
    });
    const shown = readout(c, set);
    return {
      node: el("div", { class: "control control-knob" }, dial, shown, el("span", { class: "control-name" }, c.name)),
      show() {
        const p = position(c, c.value), a = (START + SWEEP * p) * Math.PI / 180;
        // a range around zero fills from zero, not from the left end
        const zero = !c.log && c.min < 0 && c.max > 0 ? position(c, 0) : 0;
        value.setAttribute("d", arc(Math.min(p, zero), Math.max(p, zero)));
        pointer.setAttribute("x1", 40 + 9 * Math.cos(a));
        pointer.setAttribute("y1", 40 + 9 * Math.sin(a));
        pointer.setAttribute("x2", 40 + 22 * Math.cos(a));
        pointer.setAttribute("y2", 40 + 22 * Math.sin(a));
        dial.setAttribute("aria-valuenow", c.value);
        dial.setAttribute("aria-valuetext", text(c, c.value));
        shown.textContent = text(c, c.value);
      },
    };
  }

  function slider(c, set) {
    const input = el("input", { type: "range", min: 0, max: 1000, step: 1, "aria-label": c.name });
    input.addEventListener("input", () => set(valueAt(c, input.value / 1000), true));
    input.addEventListener("dblclick", () => set(c.start));
    const shown = readout(c, set);
    return {
      node: el("div", { class: "control control-slider" }, el("span", { class: "control-name" }, c.name), input, shown),
      show(moving) {
        const p = position(c, c.value);
        if (!moving) input.value = Math.round(p * 1000);
        input.style.setProperty("--fill", (100 * p).toFixed(1) + "%");
        input.setAttribute("aria-valuetext", text(c, c.value));
        shown.textContent = text(c, c.value);
      },
    };
  }

  function toggle(c, set) {
    const button = el("button", { type: "button", class: "switch", role: "switch", "aria-label": c.name }, el("span"));
    button.addEventListener("click", () => set(c.value ? 0 : 1));
    return {
      node: el("div", { class: "control control-switch" }, button, el("span", { class: "control-name" }, c.name)),
      show() { button.setAttribute("aria-checked", c.value ? "true" : "false"); },
    };
  }

  function choice(c, set) {
    const buttons = c.options.map((option, i) => {
      const button = el("button", { type: "button", role: "radio" }, option);
      button.addEventListener("click", () => set(i));
      button.addEventListener("keydown", (e) => {
        const d = e.key === "ArrowRight" || e.key === "ArrowDown" ? 1 : e.key === "ArrowLeft" || e.key === "ArrowUp" ? -1 : 0;
        if (!d) return;
        e.preventDefault();
        const next = (i + d + c.options.length) % c.options.length;
        set(next);
        buttons[next].focus();
      });
      return button;
    });
    return {
      node: el("div", { class: "control control-choice" }, el("div", { class: "segments", role: "radiogroup", "aria-label": c.name }, ...buttons),
        el("span", { class: "control-name" }, c.name)),
      show() {
        buttons.forEach((b, i) => {
          b.setAttribute("aria-checked", i === c.value ? "true" : "false");
          b.tabIndex = i === c.value ? 0 : -1;
        });
      },
    };
  }

  const kinds = { knob, slider, switch: toggle, choice };

  return {
    // reports { name: value } and the time of the movement, at most once per frame
    mount(host, controls, listener) {
      if (!host) return;
      let queued = false, stamp = 0;
      const all = [];
      const send = () => {
        queued = false;
        listener.invokeMethodAsync("Moved", Object.fromEntries(all.map((c) => [c.name, c.value])), stamp).catch(() => { });
      };
      // a control that a later result reads for the first time is appended; the ones on screen stay as they are
      host.addControls = (list) => {
        for (const c of list) {
          if (all.some((known) => known.name === c.name)) continue;
          all.push(c);
          const view = kinds[c.kind](c, (value, moving) => {
            if (value === c.value) return;
            c.value = value;
            view.show(moving);
            stamp = performance.now();
            if (!queued) { queued = true; requestAnimationFrame(send); }
          });
          view.show();
          host.append(view.node);
        }
      };
      host.replaceChildren();
      host.addControls(controls);
    },
    add(host, controls) { host?.addControls?.(controls); },
    // time from the movement until the frame with the new result is on screen
    painted(element, stamp) {
      requestAnimationFrame(() => setTimeout(() => { if (element) element.dataset.latency = Math.round(performance.now() - stamp); }));
    },
  };
})();
