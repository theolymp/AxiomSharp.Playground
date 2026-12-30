// The meters of a rack, on the audio thread: the arithmetic of the library's LiveLoudness, LevelMeter, StereoMeter and
// IGainReduction, sample by sample. The tests compare both on the same signals. Loaded before rack-worklet.js.
globalThis.AxiomMeter = (() => {
  const TAPS = 32, HALF = 16;
  // 4 times oversampling: a Hann-windowed sinc of 32 taps for each of the positions 1/4, 2/4 and 3/4 between two samples
  const PHASES = [1, 2, 3].map((j) => {
    const taps = Float64Array.from({ length: TAPS }, (_, i) => {
      const t = i - (HALF - 1) - j / 4;
      return Math.sin(Math.PI * t) / (Math.PI * t) * (0.5 + 0.5 * Math.cos(Math.PI * t / HALF));
    });
    const sum = taps.reduce((a, b) => a + b, 0);
    return taps.map((v) => v / sum);
  });

  // the two sections of the K-weighting, [b0, b1, b2, a1, a2]
  function kWeighting(rate) {
    if (rate === 48000)
      return [[1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585],
        [1, -2, 1, -1.99004745483398, 0.99007225036621]];
    let k = Math.tan(Math.PI * 1681.974450955533 / rate), q = 0.7071752369554196;
    const vh = Math.pow(10, 3.999843853973347 / 20), vb = Math.pow(vh, 0.4996667741545416);
    let a0 = 1 + k / q + k * k;
    const shelf = [(vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0,
      2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0];
    k = Math.tan(Math.PI * 38.13547087602444 / rate);
    q = 0.5003270373238773;
    a0 = 1 + k / q + k * k;
    return [shelf, [1, -2, 1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]];
  }

  const lufs = (power) => -0.691 + 10 * Math.log10(power);

  // the mean of the block powers above -70 LUFS and above a tenth of the mean of those; -Infinity if none is left
  function gated(powers, count) {
    let loud = 0, sum = 0;
    for (let i = 0; i < count; i++)
      if (lufs(powers[i]) > -70) { sum += powers[i]; loud++; }
    if (!loud) return -Infinity;
    const threshold = sum / loud * 0.1;
    let kept = 0, total = 0;
    for (let i = 0; i < count; i++)
      if (lufs(powers[i]) > -70 && powers[i] > threshold) { total += powers[i]; kept++; }
    return kept ? lufs(total / kept) : -Infinity;
  }

  class Channel {
    constructor(window) {
      this.ring = new Float64Array(window);
      this.history = new Float64Array(2 * TAPS);
      this.state = new Float64Array(4);
      this.reset();
    }
    reset() {
      this.ring.fill(0);
      this.history.fill(0);
      this.state.fill(0);
      this.at = 0;
      this.samples = 0;
      this.peak = this.truePeak = this.held = 0;
      this.holdLeft = 0;
      this.clipped = 0;
    }
  }

  return class {
    constructor(rate) {
      this.rate = rate;
      this.window = Math.floor(0.3 * rate + 0.5);
      this.hold = Math.floor(rate + 0.5);
      this.fall = Math.pow(10, -(20 / rate) / 20);
      this.filters = rate >= 8000 ? kWeighting(rate) : null;
      this.channels = [new Channel(this.window), new Channel(this.window)];
      this.input = new Float64Array(this.window);
      this.block = Math.round(0.4 * rate);
      this.hop = Math.round(0.1 * rate);
      this.energy = new Float64Array(Math.round(3 * rate));
      this.blocks = new Float64Array(36000);
      this.mono = false;
      // pairs of samples for the goniometer: about 12000 a second
      this.stride = Math.max(1, Math.round(rate / 12000));
      this.points = new Float32Array(1024);
      this.reset();
    }

    reset() {
      for (const channel of this.channels) channel.reset();
      this.input.fill(0);
      this.at = 0;
      this.count = 0;
      this.pointCount = 0;
      this.reduction = this.largestReduction = 0;
      this.restartLoudness();
    }

    restartLoudness() {
      for (const channel of this.channels) channel.state.fill(0);
      this.energy.fill(0);
      this.energyAt = 0;
      this.frames = 0;
      this.blockCount = 0;
      this.momentary = this.shortTerm = null;
      this.integrated = -Infinity;
    }

    // a mono sound is measured as one channel for loudness, as the library measures its buffer
    setMono(mono) {
      if (mono === this.mono) return;
      this.mono = mono;
      this.restartLoudness();
    }

    level(channel, x) {
      const magnitude = Math.abs(x);
      channel.ring[this.at] = x;
      const history = channel.history;
      history[channel.at] = history[channel.at + TAPS] = x;
      channel.at = channel.at + 1 === TAPS ? 0 : channel.at + 1;
      let truePeak = Math.max(channel.truePeak, magnitude);
      if (channel.samples++ >= HALF - 1)
        for (const taps of PHASES) {
          let sum = 0;
          for (let i = 0; i < TAPS; i++) sum += history[channel.at + i] * taps[i];
          truePeak = Math.max(truePeak, Math.abs(sum));
        }
      channel.truePeak = truePeak;
      channel.peak = Math.max(channel.peak, magnitude);
      if (magnitude >= 1) channel.clipped++;
      const held = channel.holdLeft > 0 ? channel.held : channel.held * this.fall;
      if (magnitude >= held) {
        channel.held = magnitude;
        channel.holdLeft = this.hold;
        return;
      }
      channel.held = held < 1e-30 ? 0 : held;
      if (channel.holdLeft > 0) channel.holdLeft--;
    }

    weighted(channel, x) {
      const s = channel.state;
      for (let i = 0; i < 2; i++) {
        const c = this.filters[i], k = 2 * i, y = c[0] * x + s[k];
        s[k] = c[1] * x - c[3] * y + s[k + 1];
        s[k + 1] = c[2] * x - c[4] * y;
        if (Math.abs(s[k]) < 1e-200) s[k] = 0;
        if (Math.abs(s[k + 1]) < 1e-200) s[k + 1] = 0;
        x = y;
      }
      return x * x;
    }

    meanOfLast(size) {
      let sum = 0, i = this.energyAt - size;
      if (i < 0) i += this.energy.length;
      for (let n = 0; n < size; n++) {
        sum += this.energy[i];
        i = i + 1 === this.energy.length ? 0 : i + 1;
      }
      return sum / size;
    }

    loudness(left, right) {
      let energy = this.weighted(this.channels[0], left);
      if (!this.mono) energy += this.weighted(this.channels[1], right);
      this.energy[this.energyAt] = energy;
      this.energyAt = this.energyAt + 1 === this.energy.length ? 0 : this.energyAt + 1;
      this.frames++;
      if (this.frames >= this.block && (this.frames - this.block) % this.hop === 0) {
        const power = this.meanOfLast(this.block);
        if (this.blockCount === this.blocks.length) {
          const larger = new Float64Array(2 * this.blocks.length);
          larger.set(this.blocks);
          this.blocks = larger;
        }
        this.blocks[this.blockCount++] = power;
        this.momentary = lufs(power);
        this.integrated = gated(this.blocks, this.blockCount);
      }
      if (this.frames >= this.energy.length && (this.frames - this.energy.length) % this.hop === 0)
        this.shortTerm = lufs(this.meanOfLast(this.energy.length));
    }

    // one output frame, the input frame it came from and the gain reduction in dB applied to it
    add(left, right, inLeft, inRight, reduction) {
      left = Number.isFinite(left) ? left : 0;
      right = Number.isFinite(right) ? right : 0;
      this.input[this.at] = (inLeft * inLeft + inRight * inRight) || 0;
      this.level(this.channels[0], left);
      this.level(this.channels[1], right);
      this.at = this.at + 1 === this.window ? 0 : this.at + 1;
      if (this.count < this.window) this.count++;
      if (this.filters) this.loudness(left, right);
      this.reduction = reduction;
      this.largestReduction = Math.max(this.largestReduction, reduction);
      if (this.frameOfPoint === 0 || this.frameOfPoint === undefined) {
        if (this.pointCount < this.points.length / 2) {
          this.points[2 * this.pointCount] = left;
          this.points[2 * this.pointCount + 1] = right;
          this.pointCount++;
        }
        this.frameOfPoint = this.stride;
      }
      this.frameOfPoint--;
    }

    // everything the page shows; the largest reduction and the points start again
    read() {
      const n = this.count, [a, b] = this.channels;
      let xx = 0, yy = 0, xy = 0, mid = 0, side = 0, input = 0;
      for (let i = 0; i < n; i++) {
        const x = a.ring[i], y = b.ring[i], sum = (x + y) / 2, difference = (x - y) / 2;
        xx += x * x;
        yy += y * y;
        xy += x * y;
        mid += sum * sum;
        side += difference * difference;
        input += this.input[i];
      }
      const channel = (c, squares) => {
        const rms = n ? Math.sqrt(squares / n) : 0;
        let peak = 0;
        for (let i = 0; i < n; i++) peak = Math.max(peak, Math.abs(c.ring[i]));
        return { peak: c.peak, truePeak: c.truePeak, held: c.held, rms, crest: rms > 0 ? peak / rms : null, clipped: c.clipped };
      };
      const report = {
        channels: [channel(a, xx), channel(b, yy)],
        mono: this.mono,
        correlation: xx > 0 && yy > 0 ? Math.min(1, Math.max(-1, xy / (Math.sqrt(xx) * Math.sqrt(yy)))) : null,
        balance: xx === 0 && yy === 0 ? null : 10 * Math.log10(yy / xx),
        mid: 10 * Math.log10(mid / (n || 1)),
        side: 10 * Math.log10(side / (n || 1)),
        momentary: this.momentary,
        shortTerm: this.shortTerm,
        integrated: this.filters ? this.integrated : null,
        // the level of the result against that of the source over the same 0.3 s
        gain: input > 0 && xx + yy > 0 ? 10 * Math.log10((xx + yy) / input) : null,
        reduction: this.reduction,
        largestReduction: this.largestReduction,
        points: this.points.slice(0, 2 * this.pointCount),
      };
      this.largestReduction = 0;
      this.pointCount = 0;
      return report;
    }
  };
})();
