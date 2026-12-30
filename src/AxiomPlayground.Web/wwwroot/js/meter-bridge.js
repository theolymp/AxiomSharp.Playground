// The meter bridge under a rack: draws what the audio thread measured (rack-meters.js). One line that opens into bars,
// numbers and a goniometer. Every value is written as a number or a word, so that no colour is needed to read it.
window.axiomMeterBridge = (() => {
  const el = (tag, attributes = {}, ...children) => {
    const node = document.createElement(tag);
    for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
    node.append(...children);
    return node;
  };

  const HELP = {
    level: "Level of each output channel before the volume: the bar is the RMS of the last 0.3 s, the mark the held sample peak.",
    truePeak: "dBTP, true peak: the largest level of the waveform, between the samples too (estimated by 4 times oversampling). 0 is full scale.",
    lufs: "LUFS: loudness, weighted roughly as hearing is. M over the last 0.4 s, S over 3 s, I over everything since the start without quiet passages.",
    correlation: "Correlation of left and right: +1 both equal, 0 unrelated, below 0 parts cancel when the channels are added to mono.",
    goniometer: "Goniometer: every point is a pair of samples. Upright is what both channels share, sideways what differs. Scaled to the peak.",
  };

  const db = (v, digits = 1) => v === null || v === undefined || Number.isNaN(v) ? "–"
    : v === -Infinity ? "-∞" : v === Infinity ? "+∞" : (Math.abs(v) < 0.05 ? 0 : v).toFixed(digits);
  const signed = (v) => (v > 0.05 ? "+" : "") + db(v);
  const toDb = (v) => 20 * Math.log10(v);
  const part = (value, low, high) => Math.max(0, Math.min(1, (value - low) / (high - low))) || 0;
  const words = (c) => c === null ? "silent" : c > 0.99 ? "equal" : c > 0.5 ? "close" : c > 0 ? "wide" : "cancels in mono";

  // a row: name, bar with a fill and a mark, number
  function row(name, title, number = el("span", { class: "meter-number" })) {
    const fill = el("i", { class: "meter-fill" }), mark = el("i", { class: "meter-mark" });
    const node = el("div", { class: "meter-row", title }, el("span", { class: "meter-name" }, name),
      el("span", { class: "meter-bar", "aria-hidden": "true" }, fill, mark), number);
    return { node, fill, mark, number };
  }

  function create(reset) {
    const line = el("span", { class: "meters-line" });
    const summary = el("summary", {}, el("span", { class: "meters-title" }, "Meters"), line);
    const levels = ["L", "R"].map((name) => row(name, HELP.level + " " + HELP.truePeak));
    const restart = el("button", { type: "button", class: "meter-reset meter-number", title: "Start the integrated loudness, the peaks and the counts again" });
    restart.addEventListener("click", reset);
    const loud = [row("M", HELP.lufs), row("S", HELP.lufs), row("I", HELP.lufs, restart)];
    const target = el("select", { "aria-label": "target loudness in LUFS" },
      ...[-14, -16, -23].map((v) => el("option", { value: v }, v + " LUFS")));
    const distance = el("span", { class: "meter-distance" });
    const correlation = row("Corr", HELP.correlation);
    correlation.node.classList.add("centred");

    const facts = el("dl", { class: "meter-facts" });
    const fact = (name, title) => {
      const value = el("dd"), group = el("div", title ? { title } : {}, el("dt", {}, name), value);
      facts.append(group);
      return { group, value };
    };
    const peak = fact("True peak", HELP.truePeak), change = fact("Out - in", "Level of the result against the source, over the same 0.3 s"),
      held = fact("Reduction", "Gain reduction of the compressors and limiters: now, and the largest since the start"),
      crest = fact("Crest", "Peak divided by RMS of the last 0.3 s; a sine has 1.41"),
      balance = fact("Balance", "Right against left"), midSide = fact("Mid / side", "Level of (L+R)/2 and of (L-R)/2 in dB");

    const scope = el("canvas", { class: "meter-scope", role: "img", title: HELP.goniometer, "aria-label": "goniometer" });
    const channels = el("span", { class: "meter-channels" });
    const help = el("details", { class: "meter-help" }, el("summary", {}, "What the numbers mean"),
      ...Object.values(HELP).map((text) => el("p", {}, text)));
    const root = el("details", { class: "meters" }, summary, el("div", { class: "meters-body" },
      el("div", { class: "meters-rows" },
        ...levels.map((l) => l.node),
        el("div", { class: "meter-head" }, el("span", {}, "Loudness ", channels), el("label", {}, "Target ", target), distance),
        ...loud.map((l) => l.node),
        correlation.node),
      scope, facts, help));
    root.open = window.matchMedia("(min-width: 40rem)").matches;
    const still = window.matchMedia("(prefers-reduced-motion: reduce)");
    let drawn = 0, written = 0, largest = 0;

    const lufsAt = (v) => part(v ?? -Infinity, -40, 0);

    function goniometer(points, scale) {
      const ratio = window.devicePixelRatio || 1, size = scope.clientWidth;
      if (!size) return;
      if (scope.width !== Math.round(size * ratio)) scope.width = scope.height = Math.round(size * ratio);
      const g = scope.getContext("2d"), style = getComputedStyle(scope), color = (name) => style.getPropertyValue(name).trim();
      g.setTransform(ratio, 0, 0, ratio, 0, 0);
      g.clearRect(0, 0, size, size);
      const middle = size / 2, half = size / 2 - 3;
      g.strokeStyle = color("--line");
      g.beginPath();
      g.moveTo(middle, 0); g.lineTo(middle, size); g.moveTo(0, middle); g.lineTo(size, middle);
      g.moveTo(0, 0); g.lineTo(size, size); g.moveTo(size, 0); g.lineTo(0, size);
      g.stroke();
      g.fillStyle = color("--muted");
      g.font = "10px sans-serif";
      g.fillText("L", 3, 11);
      g.fillText("R", size - 10, 11);
      g.fillStyle = color("--ink");
      for (let i = 0; i < points.length; i += 2) {
        const left = points[i] / scale, right = points[i + 1] / scale;
        g.fillRect(middle + (right - left) / 2 * half - 0.75, middle - (left + right) / 2 * half - 0.75, 1.5, 1.5);
      }
    }

    function show(report, { dynamics, bypass }) {
      const now = performance.now();
      largest = Math.max(largest, report.largestReduction);
      // without motion: two pictures a second
      if (still.matches && now - drawn < 500) return;
      drawn = now;
      const [left, right] = report.channels, truePeak = toDb(Math.max(left.truePeak, right.truePeak));
      report.channels.forEach((c, i) => {
        levels[i].fill.style.transform = `scaleX(${part(toDb(c.rms), -60, 0)})`;
        levels[i].mark.style.left = `${100 * part(toDb(c.held), -60, 0)}%`;
      });
      [report.momentary, report.shortTerm, report.integrated].forEach((v, i) => loud[i].fill.style.transform = `scaleX(${lufsAt(v)})`);
      const aim = Number(target.value);
      for (const l of loud) l.mark.style.left = `${100 * lufsAt(aim)}%`;
      correlation.mark.style.left = `${100 * part(report.correlation ?? 0, -1, 1)}%`;
      if (root.open) goniometer(report.points, Math.max(0.05, left.held, right.held));
      root.dataset.integrated = db(report.integrated, 2);
      root.dataset.truePeak = db(truePeak, 2);
      root.dataset.correlation = report.correlation === null ? "" : report.correlation.toFixed(2);
      root.dataset.reduction = largest.toFixed(2);

      // numbers eight times a second, so that they can be read
      if (now - written < 120) return;
      written = now;
      const c = report.correlation, over = left.clipped + right.clipped > 0 || truePeak > 0;
      const correlated = c === null ? "–" : (c > 0 ? "+" : "") + c.toFixed(2);
      // a phone has room for the integrated loudness only
      const momentary = root.clientWidth < 480 ? "" : `  M ${db(report.momentary)}`;
      line.textContent = `I ${db(report.integrated)}${momentary} LUFS · TP ${db(truePeak)}${over ? " over" : ""} · corr ${correlated}`
        + (dynamics ? ` · red. ${db(report.reduction)} dB` : "");
      report.channels.forEach((channel, i) => levels[i].number.textContent = db(toDb(channel.rms)) + " dB");
      [report.momentary, report.shortTerm, report.integrated].forEach((v, i) => loud[i].number.textContent = db(v) + (i === 2 ? " · reset" : ""));
      restart.setAttribute("aria-label", `integrated loudness ${db(report.integrated)} LUFS; press to start again`);
      channels.textContent = report.mono ? "(mono)" : "(stereo)";
      distance.textContent = Number.isFinite(report.integrated) ? `I is ${signed(report.integrated - aim)} LU from it` : "";
      correlation.number.textContent = correlated + " " + words(c);
      peak.value.textContent = db(truePeak) + " dBTP" + (over ? " over" : "");
      change.value.textContent = bypass ? "bypassed" : report.gain === null ? "–" : signed(report.gain) + " dB";
      held.group.hidden = !dynamics;
      held.value.textContent = bypass ? "bypassed" : `${db(report.reduction)} dB, max ${db(largest)}`;
      crest.value.textContent = [left, right].map((ch) => ch.crest === null ? "–" : ch.crest.toFixed(2)).join(" / ");
      balance.value.textContent = report.balance === null ? "–" : Math.abs(report.balance) < 0.05 ? "centre"
        : (report.balance > 0 ? "R +" : "L +") + db(Math.abs(report.balance)) + " dB";
      midSide.value.textContent = `${db(report.mid)} / ${db(report.side)} dB`;
    }

    return { element: root, show, restart: () => largest = 0 };
  }

  return { create };
})();
