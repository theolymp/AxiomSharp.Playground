# Sound effects
Effects on a sound, with knobs to turn while it plays.

## Echo
A delay with feedback: each repeat comes back quieter.
level: first
kinds: interactive sound plot
tags: echo, delay
file: drum
expect: plot "response of the chain (dB)"

```csharp
// listen for the strokes coming back between the played ones
// press Play, then turn the knobs
var time = Knob("time", 0.05, 0.8, 0.3, unit: "s");
var again = Knob("feedback", 0, 0.9, 0.45);
Rack(drum, [time, again], v => [Delay(v[time], v[again], 0.4)])
```

## Reverb
A room in stereo, in which the high tones die away before the low ones.
level: first
kinds: interactive sound plot
tags: reverb, room, stereo
file: drum
expect: plot "source and result"

```csharp
// the tail after each stroke: how long it takes to fade, and how dull it gets
// press Play, then turn the knobs
var seconds = Knob("decay", 0.3, 6, 1.6, unit: "s", log: true);
var share = Knob("high decay / decay", 0.1, 1, 0.35);
var mix = Knob("wet", 0, 1, 0.3);
Rack(drum, [seconds, share, mix], v => [Fx.Reverb(v[seconds], v[mix], v[share] * v[seconds])])
```

## A hall in stereo
One click, and what a large room makes of it on the left and on the right.
level: first
kinds: interactive sound plot
tags: reverb, stereo, hall
library: Audio.AudioBuffer-1
expect: plot "source and result"

```csharp
// a single sample of 0.8, then half a second of silence
var samples = new double[24000];
samples[0] = 0.8;
var click = AudioBuffer<double>.Mono(48000, samples);
// press Play, then turn the knobs; headphones show how the two sides differ
var seconds = Knob("decay", 0.5, 8, 3, unit: "s", log: true);
var share = Knob("high decay / decay", 0.1, 1, 0.3);
var mix = Knob("wet", 0, 1, 0.7);
Rack(click, [seconds, share, mix], v => [Fx.Reverb(v[seconds], v[mix], v[share] * v[seconds])])
```

## Why the high tones fade first
Two decay times fix a small low-pass in every loop of the room, and its pole is an exact number.
level: further
kinds: interactive sound plot
tags: reverb, damping, low-pass, exact
library: Audio.RoomReverb-1, Core.NumberSystems.Rational
file: voice
expect: plot "source and result"

```csharp
// cell 1: low tones fall by 60 dB in 2 s, the highest ones in half a second
var room = new RoomReverb<double>(48000, seconds: 2, highSeconds: new Rational(1, 2));
// the pole (g - gh)/(g + gh) of the first delay line, from its gains g and gh per pass
room.LinePole(0)
// --- next cell ---
// cell 2: the same room around a voice; the same decay at both ends turns the low-pass off
var high = Knob("high decay", 0.1, 2, 0.5, unit: "s", log: true);
var mix = Knob("wet", 0, 1, 0.35);
Rack(voice, [high, mix], v => [Fx.Reverb(2, v[mix], v[high])])
```

## A voice with a pause before the room
A short silence between a word and its reverberation keeps the word clear and makes the room sound larger.
level: further
kinds: interactive sound plot
tags: reverb, pre-delay, voice
file: voice
expect: plot "source and result"

```csharp
// from 0 to a quarter of a second between the direct sound and the room
// press Play, then turn the knobs
var pause = Knob("pre-delay", 0, 0.25, 0.08, unit: "s");
var seconds = Knob("decay", 0.3, 5, 1.8, unit: "s", log: true);
var mix = Knob("wet", 0, 1, 0.35);
Rack(voice, [pause, seconds, mix], v => [Fx.Reverb(v[seconds], v[mix], v[seconds] / 3, v[pause])])
```

## Chorus
Three slightly moving copies make one player sound like several.
level: first
kinds: interactive sound plot
tags: chorus, modulation
file: piano
expect: plot "source and result"

```csharp
// a shimmer on the held notes
// press Play, then turn the knobs
var rate = Knob("rate", 0.1, 5, 0.9, unit: "Hz", log: true);
var mix = Knob("mix", 0, 1, 0.5);
Rack(piano, [rate, mix], v => [Fx.Chorus(v[rate], v[mix])])
```

## Drum bus
Compressor, room and limiter in three cells that play through each other.
level: further
kinds: interactive sound plot
tags: drum, mixing, bus
file: drum
expect: plot "source and result"

```csharp
// cell 1: even out the strokes
var threshold = Knob("threshold", -40, 0, -22, unit: "dB");
var tight = Rack(drum, threshold, v => [Fx.Compressor(v[threshold], 4, 6, 6, 0.01, 0.1)]);
// --- next cell ---
// cell 2: a small room around them
var mix = Knob("room", 0, 1, 0.2);
var room = Rack(tight, mix, v => [Fx.Reverb(0.7, v[mix])]);
// --- next cell ---
// cell 3: the last guard against full scale
var ceiling = Knob("ceiling", -18, 0, -1, unit: "dB");
Rack(room, ceiling, v => [Fx.Limiter(v[ceiling])])
```

## Ping-pong echo
Echoes that jump from one side to the other.
level: first
kinds: interactive sound plot
tags: echo, delay, stereo
file: drum
expect: plot "source and result"

```csharp
// with headphones the repeats travel left, right, left
// press Play, then turn the knobs
var time = Knob("time", 0.05, 0.8, 0.28, unit: "s");
var again = Knob("feedback", 0, 0.9, 0.55);
Rack(drum, [time, again], v => [Fx.PingPong(v[time], v[again], 0.45)])
```

## Tremolo
The volume swings up and down at a steady rate.
level: first
kinds: interactive sound plot
tags: tremolo, modulation
library: Audio.Tremolo-1
file: piano
expect: plot "source and result"

```csharp
// above about 15 Hz the swinging turns into roughness
// press Play, then turn the knobs
var rate = Knob("rate", 0.5, 20, 5, unit: "Hz", log: true);
var depth = Knob("depth", 0, 1, 0.7);
Rack(piano, [rate, depth], v => [Fx.Tremolo(v[rate], v[depth])])
```

## Panner
Place a mono recording between the two loudspeakers at equal power.
level: first
kinds: interactive sound plot
tags: panning, stereo
file: voice
expect: plot "source and result"

```csharp
// the voice moves, but never gets quieter in the middle
// press Play, then turn the knobs
var position = Knob("position", -1, 1, -0.6);
Rack(voice, [position], v => [Fx.Pan(v[position])])
```

## Stereo width
Ping-pong echoes, then more or less difference between left and right.
level: first
kinds: interactive sound plot
tags: stereo, width
file: drum
expect: plot "source and result"

```csharp
// at 0 the echoes sit in the middle, above 1 they spread out
// press Play, then turn the knobs
var width = Knob("width", 0, 3, 1.8);
Rack(drum, [width], v => [Fx.PingPong(0.22, 0.4, 0.5), Fx.Width(v[width])])
```

## Hard clipping
Everything above the level is cut off flat.
level: first
kinds: interactive sound plot
tags: clipping, distortion
file: piano
expect: plot "source and result"

```csharp
// quiet notes stay clean, loud ones turn harsh
// press Play, then turn the knobs
var drive = Knob("drive", 1, 20, 6);
var level = Knob("level", 0.05, 1, 0.3);
Rack(piano, [drive, level], v => [Fx.HardClip(v[level], v[drive]), Gain(-3)])
```

## Soft clipping
The peaks are bent round instead of cut off.
level: first
kinds: interactive sound plot
tags: clipping, distortion, overdrive
file: piano
expect: plot "source and result"

```csharp
// a warmer distortion than hard clipping, growing with the drive
// press Play, then turn the knobs
var drive = Knob("drive", 1, 20, 5, log: true);
Rack(piano, [drive], v => [Fx.SoftClip(v[drive]), Gain(-6)])
```

## Polynomial waveshaper
A curve x + a x^2 adds the second harmonic.
level: further
kinds: interactive sound plot
tags: waveshaper, distortion
library: Core.Algebra.Polynomial
file: bell
expect: plot "source and result"

```csharp
// new tones an octave above the ones of the bell
// press Play, then turn the knobs
var amount = Knob("a", 0, 1, 0.6);
Rack(bell, [amount], v => [Fx.Polynomial([0, 1, v[amount]]), Gain(-4)])
```

## Vibrato
A moving delay alone bends the pitch up and down.
level: first
kinds: interactive sound plot
tags: vibrato, modulation
file: voice
expect: plot "source and result"

```csharp
// the voice wavers; a larger sweep bends further
// press Play, then turn the knobs
var rate = Knob("rate", 0.5, 12, 5, unit: "Hz");
var sweep = Knob("sweep", 0.0002, 0.004, 0.002, unit: "s");
Rack(voice, [rate, sweep], v => [Fx.Vibrato(v[rate], v[sweep])])
```

## Flanger
A very short moving delay with feedback: notches that sweep through the sound.
level: further
kinds: interactive sound plot
tags: flanger, modulation
file: drum
expect: plot "source and result"

```csharp
// the jet-like sweep; more feedback makes it ring
// press Play, then turn the knobs
var rate = Knob("rate", 0.05, 3, 0.3, unit: "Hz", log: true);
var again = Knob("feedback", 0, 0.9, 0.7);
Rack(drum, [rate, again], v => [Fx.Flanger(v[rate], v[again])])
```

## Compressor on drums
Loud strokes are turned down, so that the quiet ones come forward.
level: further
kinds: interactive sound plot
tags: compressor, dynamics, drum
file: drum
expect: plot "source and result"

```csharp
// lower the threshold and the loop gets denser
// press Play, then turn the knobs
var threshold = Knob("threshold", -40, 0, -24, unit: "dB");
var makeup = Knob("makeup", 0, 18, 8, unit: "dB");
Rack(drum, [threshold, makeup], v => [Fx.Compressor(v[threshold], 6, 6, v[makeup])])
```

## Limiter
Turn the piano up as far as you like: nothing passes the ceiling.
level: further
kinds: interactive sound plot
tags: limiter, dynamics
file: piano
expect: plot "source and result"

```csharp
// louder, yet without the crackle of clipping
// press Play, then turn the knobs
var push = Knob("push", 0, 24, 12, unit: "dB");
var ceiling = Knob("ceiling", -24, 0, -3, unit: "dB");
Rack(piano, [push, ceiling], v => [Gain(v[push]), Fx.Limiter(v[ceiling])])
```

## A voice on an old radio
Band limit, then distortion, over two cells: cell 2 plays what cell 1 sends it.
level: further
kinds: interactive sound plot
tags: radio, voice, band-pass
library: SignalProcessing.EqualizerBand
file: voice
expect: plot "source and result"

```csharp
// cell 1: keep only the middle of the voice
var low = Knob("from", 100, 1500, 500, unit: "Hz", log: true);
var band = Rack(voice, low, v => [EqualizerBand.HighPass(v.Exact(low)), EqualizerBand.LowPass(3000)]);
// --- next cell ---
// cell 2: plays cell 1, then clips and adds hiss-like grain; switch single stages off in the row
var grit = Knob("drive", 1, 20, 6);
Rack(band, grit, v => [Fx.SoftClip(v[grit]), Fx.Crush(9, 3), Gain(-6)])
```

## Wide and far
Chorus, echo and width on the piano, one cell each.
level: further
kinds: interactive sound plot
tags: stereo, depth, reverb
file: piano
expect: plot "source and result"

```csharp
var rate = Knob("chorus rate", 0.1, 5, 0.8, unit: "Hz", log: true);
var choir = Rack(piano, rate, v => [Fx.Chorus(v[rate])]);
// --- next cell ---
var time = Knob("echo", 0.05, 0.8, 0.33, unit: "s");
var far = Rack(choir, time, v => [Fx.PingPong(v[time], 0.4, 0.35)]);
// --- next cell ---
// listen: the echoes stand beside the player; turn the knobs of any cell while this one plays
var width = Knob("width", 0, 3, 1.6);
Rack(far, width, v => [Fx.Width(v[width]), Gain(-3)])
```
