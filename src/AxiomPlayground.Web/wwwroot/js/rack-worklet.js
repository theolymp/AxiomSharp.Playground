// Runs the stages of a rack on the audio thread. Each stage does the arithmetic of the library effect it stands for, on a
// stereo frame; the numbers come from the library. A change is crossfaded over 20 ms from the old stages to the new ones,
// so that nothing clicks.
const tidy = (s) => (Math.abs(s) < 1e-30 || !Number.isFinite(s) ? 0 : s);

// a ring of the last samples; read(d) is the sample written d writes ago, between two samples in a straight line
class Line {
  constructor(size, old) {
    this.data = new Float64Array(size);
    this.next = 0;
    if (!old) return;
    for (let k = Math.min(size, old.data.length); k >= 1; k--)
      this.data[(size - k) % size] = old.data[(old.next - k + old.data.length) % old.data.length];
  }
  read(delay) {
    const whole = Math.floor(delay), f = delay - whole, n = this.data.length;
    let i = this.next - whole;
    if (i < 0) i += n;
    const a = this.data[i];
    return f === 0 ? a : a + f * (this.data[i === 0 ? n - 1 : i - 1] - a);
  }
  write(value) {
    this.data[this.next] = tidy(value);
    this.next = this.next + 1 === this.data.length ? 0 : this.next + 1;
  }
}

// the library's oscillator: the phase is a fraction of a turn in 64 bits, kept as two halves
class Oscillator {
  constructor(high, low, triangle, old) {
    this.stepHigh = high;
    this.stepLow = low;
    this.triangle = triangle;
    this.high = old ? old.high : 0;
    this.low = old ? old.low : 0;
  }
  at(offset) {
    let p = (this.high * 4294967296 + this.low) / 18446744073709551616 + offset;
    p -= Math.floor(p);
    if (!this.triangle) return Math.sin(2 * Math.PI * p);
    return p < 0.25 ? 4 * p : p < 0.75 ? 2 - 4 * p : 4 * p - 4;
  }
  advance() {
    const low = this.low + this.stepLow;
    this.low = low % 4294967296;
    this.high = (this.high + this.stepHigh + (low >= 4294967296 ? 1 : 0)) % 4294967296;
  }
}

// the low 64 bits of a product of two 64-bit numbers, both as halves
function multiply(aHigh, aLow, bHigh, bLow) {
  const a0 = aLow & 0xffff, a1 = aLow >>> 16, b0 = bLow & 0xffff, b1 = bLow >>> 16;
  const low = a0 * b0, mid = a1 * b0 + a0 * b1 + Math.floor(low / 65536);
  const high = a1 * b1 + Math.floor(mid / 65536) + (Math.imul(aHigh, bLow) >>> 0) + (Math.imul(aLow, bHigh) >>> 0);
  return [high >>> 0, ((mid % 65536) * 65536 + (low % 65536)) >>> 0];
}

// SplitMix64 as in the library, the upper 53 bits mapped to [-1/2, 1/2)
class Noise {
  constructor(old) {
    this.high = old ? old.high : 0;
    this.low = old ? old.low : 1;
  }
  uniform() {
    const low = this.low + 0x7f4a7c15;
    this.low = low >>> 0;
    this.high = (this.high + 0x9e3779b9 + (low >= 4294967296 ? 1 : 0)) >>> 0;
    let h = this.high, l = this.low;
    const mix = (shift) => {
      l = (l ^ ((l >>> shift) | (h << (32 - shift)))) >>> 0;
      h = (h ^ (h >>> shift)) >>> 0;
    };
    mix(30);
    [h, l] = multiply(h, l, 0xbf58476d, 0x1ce4e5b9);
    mix(27);
    [h, l] = multiply(h, l, 0x94d049bb, 0x133111eb);
    mix(31);
    return (h * 2097152 + (l >>> 11)) / 9007199254740992 - 0.5;
  }
}

// second-order sections of one channel, transposed direct form II as in the library's BiquadCascade
class Cascade {
  constructor(sections, old) {
    this.c = sections;
    this.state = old && old.state.length * 5 === sections.length * 2 ? Float64Array.from(old.state) : new Float64Array(sections.length / 5 * 2);
  }
  run(x) {
    const c = this.c, s = this.state;
    for (let i = 0, k = 0; i < c.length; i += 5, k += 2) {
      const y = c[i] * x + s[k];
      s[k] = tidy(c[i + 1] * x - c[i + 3] * y + s[k + 1]);
      s[k + 1] = tidy(c[i + 2] * x - c[i + 4] * y);
      x = y;
    }
    return x;
  }
}

// a stage that treats the two channels alone: make(channel, old) gives the function of one sample
function perChannel(old, make) {
  const channels = [0, 1].map((c) => make(old && old.channels[c]));
  return {
    channels,
    process(f) {
      f[0] = channels[0].run(f[0]);
      f[1] = channels[1].run(f[1]);
    },
  };
}

// the curve of the library's DynamicsCurve.Compressor, in dB
function compression(level, threshold, ratio, knee, makeup) {
  const over = level - threshold, slope = 1 / ratio;
  if (2 * over <= -knee) return makeup;
  if (2 * over >= knee) return (slope - 1) * over + makeup;
  return (slope - 1) * (over + knee / 2) * (over + knee / 2) / (2 * knee) + makeup;
}

// windowed sinc of the oversampling filter, as in the library's Drive
function lowPass(factor) {
  const h = new Float64Array(32 * factor + 1);
  let sum = 0;
  for (let i = 0; i < h.length; i++) {
    const t = i - 16 * factor, fc = 0.45 / factor, a = 2 * Math.PI * i / (h.length - 1);
    const sinc = t === 0 ? 2 * fc : Math.sin(2 * Math.PI * fc * t) / (Math.PI * t);
    h[i] = sinc * (0.42 - 0.5 * Math.cos(a) + 0.08 * Math.cos(2 * a));
    sum += h[i];
  }
  for (let i = 0; i < h.length; i++) h[i] /= sum;
  return h;
}

const STAGES = {
  sos: ({ data }, old) => perChannel(old, (before) => new Cascade(data, before)),

  gain: ({ p: [g] }) => ({ process(f) { f[0] *= g; f[1] *= g; } }),

  delay: ({ p: [samples, feedback, mix] }, old) => perChannel(old, (before) => {
    const line = new Line(samples + 2, before && before.line);
    return {
      line,
      run(x) {
        const late = line.read(samples);
        line.write(x + feedback * late);
        return (1 - mix) * x + mix * late;
      },
    };
  }),

  pingpong({ p: [samples, feedback, mix] }, old) {
    const left = new Line(samples + 2, old && old.left), right = new Line(samples + 2, old && old.right);
    return {
      left,
      right,
      process(f) {
        const l = f[0], r = f[1], vl = left.read(samples), vr = right.read(samples);
        left.write((l + r) / 2 + feedback * vr);
        right.write(feedback * vl);
        f[0] = (1 - mix) * l + mix * vl;
        f[1] = (1 - mix) * r + mix * vr;
      },
    };
  },

  tremolo({ p: [high, low, depth, triangle] }, old) {
    const lfo = new Oscillator(high, low, triangle, old && old.lfo);
    return {
      lfo,
      process(f) {
        const gain = 1 - depth * (1 - lfo.at(0)) / 2;
        lfo.advance();
        f[0] *= gain;
        f[1] *= gain;
      },
    };
  },

  pan({ p: [position] }) {
    const angle = (position + 1) * (Math.PI / 4), left = Math.cos(angle), right = Math.sin(angle);
    return {
      process(f) {
        const x = (f[0] + f[1]) / 2;
        f[0] = left * x;
        f[1] = right * x;
      },
    };
  },

  width: ({ p: [width] }) => ({
    process(f) {
      const mid = (f[0] + f[1]) / 2, side = width * ((f[0] - f[1]) / 2);
      f[0] = mid + side;
      f[1] = mid - side;
    },
  }),

  modulated({ p: [base, sweep, high, low, voices, feedback, mix, triangle] }, old) {
    const lfo = new Oscillator(high, low, triangle, old && old.lfo);
    const lines = [0, 1].map((c) => new Line(Math.ceil(base + sweep) + 2, old && old.lines[c]));
    const delays = new Float64Array(voices);
    return {
      lfo,
      lines,
      process(f) {
        for (let k = 0; k < voices; k++) delays[k] = base + sweep * lfo.at(k / voices);
        lfo.advance();
        for (let c = 0; c < 2; c++) {
          let sum = 0;
          for (let k = 0; k < voices; k++) sum += lines[c].read(delays[k]);
          const x = f[c], v = sum / voices;
          lines[c].write(x + feedback * v);
          f[c] = (1 - mix) * x + mix * v;
        }
      },
    };
  },

  drive({ p: [kind, gain, level, factor], data }, old) {
    const shape = (v) => {
      if (kind === 0) return Math.min(level, Math.max(-level, v));
      if (kind === 1) {
        v = Math.min(1, Math.max(-1, v));
        return v - v * v * v / 3;
      }
      let y = 0;
      for (let k = data.length - 1; k >= 0; k--) y = y * v + data[k];
      return y;
    };
    if (factor === 1) return perChannel(old, () => ({ run: (x) => shape(gain * x) }));
    const kernel = lowPass(factor);
    return perChannel(old, (before) => {
      const same = before && before.down && before.down.length === kernel.length;
      const state = {
        up: same ? Float64Array.from(before.up) : new Float64Array(33),
        down: same ? Float64Array.from(before.down) : new Float64Array(kernel.length),
        upAt: same ? before.upAt : 0,
        downAt: same ? before.downAt : 0,
        run(x) {
          const { up, down } = state;
          up[state.upAt] = gain * x;
          let result = 0;
          for (let phase = 0; phase < factor; phase++) {
            let sum = 0;
            for (let k = phase, at = state.upAt; k < kernel.length; k += factor) {
              sum += kernel[k] * up[at];
              at = at === 0 ? up.length - 1 : at - 1;
            }
            down[state.downAt] = shape(factor * sum);
            if (phase === 0)
              for (let k = 0, at = state.downAt; k < kernel.length; k++) {
                result += kernel[k] * down[at];
                at = at === 0 ? down.length - 1 : at - 1;
              }
            state.downAt = (state.downAt + 1) % down.length;
          }
          state.upAt = (state.upAt + 1) % up.length;
          return result;
        },
      };
      return state;
    });
  },

  crush({ p: [q, levels, period, advance, dither, shaping], data }, old) {
    return perChannel(old, (before) => {
      const noise = new Noise(before && before.noise);
      const filters = data && data.length ? [0, 1].map((i) => new Cascade(data, before && before.filters[i])) : [];
      const state = {
        noise,
        filters,
        held: before ? before.held : 0,
        phase: before ? before.phase % period : 0,
        error: before ? before.error : 0,
        run(x) {
          for (const filter of filters) x = filter.run(x);
          if (state.phase < advance) {
            const v = shaping ? x - state.error : x;
            const d = dither === 0 ? 0 : (dither === 1 ? noise.uniform() : noise.uniform() + noise.uniform()) * q;
            const y = Math.min(levels - 1, Math.max(-levels, Math.floor((v + d) / q + 0.5))) * q;
            state.error = Math.min(4 * q, Math.max(-4 * q, y - v));
            state.held = y;
          }
          state.phase = (state.phase + advance) % period;
          return state.held;
        },
      };
      return state;
    });
  },

  reverb({ p: [mix, count], data }, old) {
    const delays = data.slice(0, count), gains = data.slice(count);
    return perChannel(old, (before) => {
      const lines = delays.map((d, i) => new Line(d + 2, before && before.lines[i]));
      const v = new Float64Array(count);
      return {
        lines,
        run(x) {
          let out = 0, loop = 0;
          for (let i = 0; i < count; i++) {
            const late = lines[i].read(delays[i]);
            out += late;
            v[i] = late * gains[i];
            loop += v[i];
          }
          const shift = 2 * loop / count;
          for (let i = 0; i < count; i++) lines[i].write(x + v[i] - shift);
          return (1 - mix) * x + mix * (out / count);
        },
      };
    });
  },

  // the room of the library: pre-delay, four all-pass filters in series, eight damped lines coupled by a reflection;
  // it listens to the mean of both channels and answers in stereo
  room({ p: [mix, before], data }, old) {
    const count = 8, passes = 4;
    const delays = data.slice(0, count), steps = data.slice(count, count + passes);
    const b = data.slice(count + passes, 2 * count + passes), p = data.slice(2 * count + passes);
    const early = new Line(sampleRate + 2, old && old.early);
    const passed = steps.map((d, i) => new Line(d + 2, old && old.passed[i]));
    const lines = delays.map((d, i) => new Line(d + 2, old && old.lines[i]));
    const filtered = old ? Float64Array.from(old.filtered) : new Float64Array(count);
    return {
      early, passed, lines, filtered,
      process(f) {
        early.write((f[0] + f[1]) / 2);
        let x = early.read(before + 1);
        for (let k = 0; k < passes; k++) {
          const late = passed[k].read(steps[k]), w = x + 0.6 * late;
          passed[k].write(w);
          x = late - 0.6 * w;
        }
        let left = 0, right = 0, sum = 0;
        for (let i = 0; i < count; i++) {
          const y = tidy(b[i] * lines[i].read(delays[i]) + p[i] * filtered[i]);
          filtered[i] = y;
          sum += y;
          left += (i & 1) === 0 ? y : -y;
          right += (i & 2) === 0 ? y : -y;
        }
        const shift = 2 * sum / count;
        for (let i = 0; i < count; i++) lines[i].write((i < 4 ? x : -x) + filtered[i] - shift);
        f[0] = (1 - mix) * f[0] + mix * (5 / 36) * left;
        f[1] = (1 - mix) * f[1] + mix * (5 / 36) * right;
      },
    };
  },

  // one envelope for both channels, driven by the louder one
  compressor({ p: [threshold, ratio, knee, makeup, up, down] }, old) {
    const state = {
      envelope: old ? old.envelope : 0,
      // the gain reduction of the last frame in dB
      reduction: 0,
      process(f) {
        const magnitude = Math.max(Math.abs(f[0]), Math.abs(f[1])) || 0;
        const alpha = magnitude > state.envelope ? up : down;
        const e = alpha * state.envelope + (1 - alpha) * magnitude;
        state.envelope = e >= 1e-30 ? e : 0;
        const decibels = e >= 1e-30 ? compression(20 * Math.log10(e), threshold, ratio, knee, makeup) : 0;
        const gain = e >= 1e-30 ? Math.pow(10, decibels / 20) : 0;
        state.reduction = e >= 1e-30 ? Math.max(0, makeup - decibels) : 0;
        f[0] *= gain;
        f[1] *= gain;
      },
    };
    return state;
  },

  limiter({ p: [ahead, ceiling, release] }, old) {
    const same = old && old.average && old.average.length === ahead;
    const size = ahead + 1;
    const state = {
      delay: same ? Float64Array.from(old.delay) : new Float64Array(2 * ahead),
      average: same ? Float64Array.from(old.average) : new Float64Array(ahead).fill(1),
      queue: same ? Float64Array.from(old.queue) : new Float64Array(size),
      queueAt: same ? Float64Array.from(old.queueAt) : new Float64Array(size),
      first: same ? old.first : 0,
      count: same ? old.count : 0,
      at: same ? old.at : 0,
      averageAt: same ? old.averageAt : 0,
      time: same ? old.time : 0,
      held: same ? old.held : 1,
      sum: same ? old.sum : ahead,
      reduction: 0,
      process(f) {
        const s = state, peak = Math.max(Math.abs(f[0]), Math.abs(f[1])) || 0;
        const needed = peak > ceiling ? ceiling / peak : 1;
        // the smallest gain needed by the last ahead + 1 samples: increasing values in a ring
        if (s.count > 0 && s.queueAt[s.first] <= s.time - size) {
          s.first = (s.first + 1) % size;
          s.count--;
        }
        while (s.count > 0 && s.queue[(s.first + s.count - 1) % size] >= needed) s.count--;
        s.queue[(s.first + s.count) % size] = needed;
        s.queueAt[(s.first + s.count) % size] = s.time++;
        s.count++;
        const low = s.queue[s.first];
        s.held = low < s.held ? low : release * s.held + (1 - release) * low;
        s.sum += s.held - s.average[s.averageAt];
        s.average[s.averageAt] = s.held;
        if (++s.averageAt === ahead) {
          s.averageAt = 0;
          s.sum = 0;
          for (const v of s.average) s.sum += v;
        }
        const gain = s.sum / ahead;
        s.reduction = gain < 1 ? -20 * Math.log10(gain) : 0;
        for (let c = 0; c < 2; c++) {
          const slot = 2 * s.at + c, late = s.delay[slot];
          s.delay[slot] = Number.isFinite(f[c]) ? f[c] : 0;
          f[c] = Math.min(ceiling, Math.max(-ceiling, gain * late));
        }
        s.at = s.at + 1 === ahead ? 0 : s.at + 1;
      },
    };
    return state;
  },
};

// the stages with their own state, taken over from a stage of the same key and kind
function build(chain, old) {
  return chain.stages.map((op, i) => {
    const key = op.key ?? i + ":" + op.kind;
    const before = old && old.find((s) => s.key === key && s.kind === op.kind);
    return { key, kind: op.kind, stage: STAGES[op.kind](op, before && before.stage) };
  });
}

function run(stages, frame) {
  for (const { stage } of stages) stage.process(frame);
}

// the gain reduction of all compressors and limiters of a chain; dB add
function reduction(stages) {
  let sum = 0;
  for (const { stage } of stages) sum += stage.reduction || 0;
  return sum;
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
    // the source instead of the result, at the loudness of the result
    this.dry = 0;
    this.wantDry = 0;
    this.before = 0;
    this.after = 0;
    this.smooth = Math.exp(-1 / (0.4 * sampleRate));
    this.old = new Float64Array(2);
    this.new = new Float64Array(2);
    // meters of what goes out, reported 25 times a second
    this.meter = new AxiomMeter(sampleRate);
    this.every = Math.max(1, Math.round(sampleRate / 25));
    this.since = 0;
    this.port.onmessage = ({ data }) => {
      if (data.reset) return this.meter.reset();
      this.meter.setMono(!!data.mono);
      this.wantDry = data.bypass ? 1 : 0;
      this.change(data.chain);
    };
  }

  change(chain) {
    if (!this.current) this.current = build(chain);
    else if (this.next) this.waiting = chain; // only the newest setting waits for the running fade
    else {
      this.next = build(chain, this.current);
      this.faded = 0;
    }
  }

  process(inputs, outputs) {
    const input = inputs[0], output = outputs[0];
    if (!this.current) {
      this.current = [];
      this.dry = this.wantDry;
    }
    for (let n = 0; n < output[0].length; n++) {
      const left = input.length ? input[0][n] : 0, right = input.length > 1 ? input[1][n] : left;
      const wet = this.old;
      wet[0] = left;
      wet[1] = right;
      run(this.current, wet);
      if (this.next) {
        const a = (this.faded + 1) / this.fadeLength, later = this.new;
        later[0] = left;
        later[1] = right;
        run(this.next, later);
        wet[0] += a * (later[0] - wet[0]);
        wet[1] += a * (later[1] - wet[1]);
      }
      this.before = this.smooth * this.before + (1 - this.smooth) * (left * left + right * right);
      this.after = this.smooth * this.after + (1 - this.smooth) * (wet[0] * wet[0] + wet[1] * wet[1]);
      this.dry += Math.max(-1 / this.fadeLength, Math.min(1 / this.fadeLength, this.wantDry - this.dry));
      if (this.dry > 0) {
        const match = this.before > 1e-12 ? Math.min(10, Math.max(0.1, Math.sqrt(this.after / this.before))) : 1;
        wet[0] += this.dry * (match * left - wet[0]);
        wet[1] += this.dry * (match * right - wet[1]);
      }
      const peak = Math.max(Math.abs(wet[0]), Math.abs(wet[1]));
      // limiter: down at once, so that nothing passes full scale, and slowly up again
      const target = peak > 1 ? 1 / peak : 1;
      this.level = target < this.level ? target : this.level + (target - this.level) * 0.0005;
      output[0][n] = wet[0] * this.level;
      if (output.length > 1) output[1][n] = wet[1] * this.level;
      this.meter.add(wet[0] * this.level, wet[1] * this.level, left, right,
        this.dry > 0.5 ? 0 : reduction(this.next ?? this.current));
      if (++this.since >= this.every) {
        this.since = 0;
        if (this.port.postMessage) {
          const meters = this.meter.read();
          this.port.postMessage({ meters }, [meters.points.buffer]);
        }
      }
      if (this.next && ++this.faded >= this.fadeLength) {
        this.current = this.next;
        this.next = null;
        if (this.waiting) {
          const chain = this.waiting;
          this.waiting = null;
          this.change(chain);
        }
      }
    }
    return true;
  }
}

registerProcessor("axiom-rack", RackProcessor);
