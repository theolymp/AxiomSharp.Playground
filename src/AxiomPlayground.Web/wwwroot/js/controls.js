// The controls of a live cell: knobs, sliders, switches, choices and number fields. The page only draws them and reports
// positions and field states;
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
  // a knob or slider with a number of decimals shows exactly that many
  const plain = (c, v) => c.decimals != null && !c.log ? v.toFixed(c.decimals) : number(v);
  const text = (c, v) => plain(c, v) + (c.unit ? " " + c.unit : "");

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

  let ids = 0;

  // the number under a knob or slider: click it to type a value; the engine reads the text, as in a number field
  function readout(c, set, host) {
    const button = el("button", { type: "button", class: "control-value", title: "Click to type a value" });
    button.addEventListener("click", () => {
      const id = `control-error-${++ids}`;
      const input = el("input", { class: "control-input", inputmode: "decimal", "aria-label": c.name, "aria-describedby": id });
      input.value = plain(c, c.value);
      const error = el("span", { class: "control-error", id, role: "alert" });
      let done = false;
      const close = async (keep, leaving) => {
        if (done) return;
        if (keep && input.value.trim() !== plain(c, c.value)) {
          const [problem, value] = await host.listener.invokeMethodAsync("Read", c.name, input.value);
          if (done) return;
          if (problem) {
            error.textContent = problem;
            input.setAttribute("aria-invalid", "true");
            if (!leaving) return;
          } else set(snap(c, value));
        }
        done = true;
        // a refused text is not taken over silently: the message stays until the next movement
        const refused = input.getAttribute("aria-invalid") === "true" && keep;
        input.replaceWith(button);
        if (!refused) error.remove();
        else button.addEventListener("click", () => error.remove(), { once: true });
      };
      input.addEventListener("keydown", async (e) => {
        if (e.key !== "Enter" && e.key !== "Escape") return;
        e.preventDefault();
        await close(e.key === "Enter", false);
        if (done) button.focus();
      });
      input.addEventListener("blur", () => close(true, true));
      button.parentNode.querySelector(".control-error")?.remove();
      button.replaceWith(input);
      input.after(error);
      input.focus();
      input.select();
    });
    return button;
  }

  // a number field or an amount: the text is read, stepped and written by the engine (NumberEntry), exactly
  function field(c, set, host) {
    const id = `control-field-${++ids}`;
    const input = el("input", { class: "number-input", id, type: "text", autocomplete: "off", spellcheck: "false", enterkeyhint: "done",
      // the decimal keypad of a phone has no minus sign
      inputmode: c.min < 0 ? "text" : "decimal", "aria-describedby": id + "-error" });
    const minus = el("button", { type: "button", class: "number-step", "aria-label": `Decrease ${c.name}`, "aria-controls": id }, "\u2212");
    const plus = el("button", { type: "button", class: "number-step", "aria-label": `Increase ${c.name}`, "aria-controls": id }, "+");
    const unit = el("span", { class: "number-unit" });
    const error = el("p", { class: "control-error", id: id + "-error", role: "alert" });
    let shown = "", timer = 0, queue = Promise.resolve(), menu = null;

    const show = (view, keepText) => {
      if (!view) return;
      c.state = view.state;
      shown = view.text;
      if (!keepText && !view.error) input.value = view.text;
      input.title = `Allowed: ${view.range}`;
      error.textContent = view.error ?? "";
      input.setAttribute("aria-invalid", view.error ? "true" : "false");
      minus.setAttribute("aria-disabled", view.atMin ? "true" : "false");
      plus.setAttribute("aria-disabled", view.atMax ? "true" : "false");
      if (view.units.length === 0) unit.textContent = view.unit ?? "";
      else {
        if (!menu) {
          menu = el("select", { class: "number-units", "aria-label": `Unit of ${c.name}` }, ...view.units.map((u) => el("option", { value: u }, u)));
          menu.addEventListener("change", () => act("unit", menu.value));
          unit.replaceChildren(menu);
        }
        if (![...menu.options].some((o) => o.value === view.unit)) menu.append(el("option", { value: view.unit }, view.unit));
        menu.value = view.unit;
      }
    };
    // one request after the other, so that a later answer never overtakes an earlier one
    const act = (action, argument) => {
      clearTimeout(timer);
      return queue = queue.then(async () => {
        const before = c.state, view = await host.listener.invokeMethodAsync("Field", c.name, action, argument);
        show(view, action === "type" && document.activeElement === input);
        if (view && before !== undefined && c.state !== before) set();
      }).catch(() => { });
    };
    // the text that stands there already is not read again: a cut value (≈) would replace the exact one
    const take = (action) => {
      clearTimeout(timer);
      if (input.value.trim() !== shown || error.textContent) act(action, input.value);
    };
    const step = (e, direction) => act("step", String(direction * (e.shiftKey ? 100 : e.altKey ? 1 : 10)));
    input.addEventListener("input", () => {
      clearTimeout(timer);
      error.textContent = "";
      input.setAttribute("aria-invalid", "false");
      timer = setTimeout(() => take("type"), 900);
    });
    input.addEventListener("blur", () => take("commit"));
    input.addEventListener("keydown", (e) => {
      if (e.key === "Enter") take("commit");
      else if (e.key === "ArrowUp" || e.key === "ArrowDown") step(e, e.key === "ArrowUp" ? 1 : -1);
      else if (e.key === "Escape") { input.value = shown; act("show", ""); }
      else return;
      e.preventDefault();
    });
    minus.addEventListener("click", (e) => { if (minus.getAttribute("aria-disabled") !== "true") step(e, -1); });
    plus.addEventListener("click", (e) => { if (plus.getAttribute("aria-disabled") !== "true") step(e, 1); });
    act("show", "");
    return {
      node: el("div", { class: "control control-number" }, el("label", { class: "control-name", for: id }, c.name),
        el("div", { class: "number-box" }, minus, input, unit, plus), error),
      show() { },
    };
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

  function knob(c, set, host) {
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
    const shown = readout(c, set, host);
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

  function slider(c, set, host) {
    const input = el("input", { type: "range", min: 0, max: 1000, step: 1, "aria-label": c.name });
    input.addEventListener("input", () => set(valueAt(c, input.value / 1000), true));
    input.addEventListener("dblclick", () => set(c.start));
    // one key press moves at least one step of the value, not one of the thousand positions of the track
    input.addEventListener("keydown", (e) => {
      const keys = { ArrowUp: [1, .01], ArrowRight: [1, .01], ArrowDown: [-1, .01], ArrowLeft: [-1, .01], PageUp: [1, .1], PageDown: [-1, .1] };
      if (keys[e.key]) set(stepped(c, ...keys[e.key]));
      else if (e.key === "Home") set(c.min);
      else if (e.key === "End") set(c.max);
      else return;
      e.preventDefault();
    });
    const shown = readout(c, set, host);
    return {
      node: el("div", { class: "control control-slider" }, el("div", { class: "slider-head" }, el("span", { class: "control-name" }, c.name), shown),
        input, el("div", { class: "slider-limits", "aria-hidden": "true" }, el("span", {}, text(c, c.min)), el("span", {}, text(c, c.max)))),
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

  const kinds = { knob, slider, switch: toggle, choice, number: field, amount: field };

  return {
    // reports { name: value } and the time of the movement, at most once per frame
    mount(host, controls, listener) {
      if (!host) return;
      let queued = false, stamp = 0;
      host.listener = listener;
      const all = [];
      const send = () => {
        queued = false;
        const fields = (c) => c.kind === "number" || c.kind === "amount";
        listener.invokeMethodAsync("Moved", Object.fromEntries(all.filter((c) => !fields(c)).map((c) => [c.name, c.value])),
          Object.fromEntries(all.filter((c) => fields(c) && c.state).map((c) => [c.name, c.state])), stamp).catch(() => { });
      };
      // a control that a later result reads for the first time is appended; the ones on screen stay as they are
      host.addControls = (list) => {
        for (const c of list) {
          if (all.some((known) => known.name === c.name)) continue;
          all.push(c);
          const moved = () => {
            stamp = performance.now();
            if (!queued) { queued = true; requestAnimationFrame(send); }
          };
          const view = kinds[c.kind](c, (value, moving) => {
            // a field keeps its value in c.state and only says that it changed
            if (value === undefined) return moved();
            if (value === c.value) return;
            c.value = value;
            view.show(moving);
            moved();
          }, host);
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
