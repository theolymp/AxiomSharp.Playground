// Runs finished filter coefficients on the audio thread. The recursion is the transposed direct form II of the library's
// BiquadCascade; a change is crossfaded over 20 ms from the old cascade to the new one, so that nothing clicks.
const IDENTITY = { sections: [], gain: 1, delays: [] };
const tidy = (s) => (Math.abs(s) < 1e-30 || !Number.isFinite(s) ? 0 : s);

// a cascade with its own state, taken over from the one it replaces where the shapes agree
function build(chain, channels, old) {
  return {
    sections: chain.sections,
    gain: chain.gain,
    state: Array.from({ length: channels }, (_, c) => old && old.sections.length === chain.sections.length
      ? Float64Array.from(old.state[c]) : new Float64Array(2 * chain.sections.length)),
    delays: chain.delays.map(([length, feedback, mix], i) => {
      const before = old && old.delays[i];
      const lines = Array.from({ length: channels }, (_, c) => {
        const line = new Float64Array(length);
        // the newest samples of the old line stay the newest ones of the new line
        if (before)
          for (let k = 1; k <= Math.min(length, before.length); k++)
            line[length - k] = before.lines[c][(before.at - k + before.length) % before.length];
        return line;
      });
      return { length, feedback, mix, lines, at: 0 };
    }),
  };
}

// one sample of one channel; the delay positions move once per frame, in step()
function run(cascade, c, x) {
  const state = cascade.state[c];
  for (let k = 0; k < cascade.sections.length; k++) {
    const [b0, b1, b2, a1, a2] = cascade.sections[k];
    const y = b0 * x + state[2 * k];
    state[2 * k] = tidy(b1 * x - a1 * y + state[2 * k + 1]);
    state[2 * k + 1] = tidy(b2 * x - a2 * y);
    x = y;
  }
  x *= cascade.gain;
  for (const delay of cascade.delays) {
    const line = delay.lines[c], late = line[delay.at];
    line[delay.at] = tidy(x + delay.feedback * late);
    x = (1 - delay.mix) * x + delay.mix * late;
  }
  return x;
}

function step(cascade) {
  for (const delay of cascade.delays) delay.at = (delay.at + 1) % delay.length;
}

class RackProcessor extends AudioWorkletProcessor {
  constructor() {
    super();
    this.fadeLength = Math.max(1, Math.round(sampleRate * 0.02));
    this.current = null;
    this.next = null;
    this.waiting = null;
    this.faded = 0;
    this.level = 1;
    this.channels = 2;
    this.port.onmessage = ({ data }) => this.change(data.bypass ? IDENTITY : data.chain);
  }

  change(chain) {
    if (!this.current) this.current = build(chain, this.channels);
    else if (this.next) this.waiting = chain; // only the newest setting waits for the running fade
    else {
      this.next = build(chain, this.channels, this.current);
      this.faded = 0;
    }
  }

  process(inputs, outputs) {
    const input = inputs[0], output = outputs[0];
    if (!this.current) this.current = build(IDENTITY, this.channels);
    const channels = Math.min(this.channels, output.length);
    for (let n = 0; n < output[0].length; n++) {
      const a = this.next ? (this.faded + 1) / this.fadeLength : 0;
      let peak = 0;
      for (let c = 0; c < channels; c++) {
        const x = input.length ? input[Math.min(c, input.length - 1)][n] : 0;
        let y = run(this.current, c, x);
        if (this.next) y += a * (run(this.next, c, x) - y);
        output[c][n] = y;
        peak = Math.max(peak, Math.abs(y));
      }
      // limiter: down at once, so that nothing passes full scale, and slowly up again
      const target = peak > 1 ? 1 / peak : 1;
      this.level = target < this.level ? target : this.level + (target - this.level) * 0.0005;
      for (let c = 0; c < channels; c++) output[c][n] *= this.level;
      step(this.current);
      if (this.next) {
        step(this.next);
        if (++this.faded >= this.fadeLength) {
          this.current = this.next;
          this.next = null;
          if (this.waiting) {
            const chain = this.waiting;
            this.waiting = null;
            this.change(chain);
          }
        }
      }
    }
    return true;
  }
}

registerProcessor("axiom-rack", RackProcessor);
