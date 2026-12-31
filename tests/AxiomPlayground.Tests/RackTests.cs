using System.Diagnostics;
using System.Text.Json;
using AxiomPlayground.Engine;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomPlayground.Tests;

public class RackTests
{
    private const string Desk = """
        var noise = ToneGenerator.WhiteNoise(48000, 4800, 1, 0.25);
        var mid = Knob("mid", -15, 15, 6, unit: "dB");
        Rack(noise, mid, v => [EqualizerBand.Peaking(1000, v.Exact(mid), 2), Gain(-6)])
        """;

    private static double[] LibraryPeaking(Rational gain)
    {
        var c = BiquadCoefficients.From(EqualizerBand.Peaking(1000, gain, 2).Digital(48000, 17));
        return [c.B0, c.B1, c.B2, c.A1, c.A2];
    }

    [Fact]
    public async Task Rack_SendsTheCoefficientsOfTheLibrary()
    {
        var session = new PlaygroundSession();
        var result = await session.RunCellAsync("a", Desk, ["a"]);

        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        var panel = result.Picture!.Panel!;
        Assert.Equal(48000, panel.Source!.SampleRate);
        Assert.NotEmpty(panel.Source.Wav);
        Assert.Contains("<svg", result.Picture.Svg);
        Assert.Equal(["sos", "gain"], panel.Output.Chain!.Stages.Select(op => op.Kind));
        Assert.Equal(LibraryPeaking(6), panel.Output.Chain.Stages[0].Data);
        // -6 dB is a factor of 10^(-6/20)
        Assert.Equal(Math.Pow(10, -0.3), panel.Output.Chain.Stages[1].P[0], 12);

        var moved = session.Live("a", new Dictionary<string, double> { ["mid"] = -4.5 })!;
        Assert.Equal(LibraryPeaking(new Rational(-9, 2)), moved.Chain!.Stages[0].Data);
    }

    [Theory]
    [InlineData("Butterworth.LowPassAt(5, 0.1)", "order 5")]
    [InlineData("Delay(3)", "2 seconds")]
    [InlineData("Delay(0.1, 1)", "grows forever")]
    public void Rack_RefusesWhatItCannotPlaySafely(string stage, string message)
    {
        var result = new NotebookRunner().Run($"Rack(ToneGenerator.Sine(8000, 800, 440), Knob(\"k\", 0, 1, 0), v => [{stage}])");

        // a rack that cannot be built shows the message and no panel
        Assert.Contains(message, string.Join(";", result.Errors));
        Assert.Null(result.Picture);
    }

    // a burst of two tones with clicks, loud enough for the compressor, the limiter and the clippers to act
    private static double[] Signal() => [.. Enumerable.Range(0, 4096).Select(i =>
        (i < 2500 ? 1 : 0.1) * (0.4 * Math.Sin(i * 0.137) + 0.2 * Math.Sin(i * 0.011)) + (i % 701 == 0 ? 0.3 : 0))];

    // every kind of stage, the settings chosen so that each one visibly acts within 4096 samples
    public static TheoryData<string> Stages => new()
    {
        "EqualizerBand.Peaking(1000, -9, 2)", "Gain(-6)", "Delay(0.01, 0.6, 0.25)",
        "Fx.Tremolo(40, 0.8)", "Fx.Tremolo(100, 1, triangle: true)", "Fx.Pan(-0.5)", "Fx.Pan(-0.5), Fx.Width(1.3)",
        "Fx.HardClip(0.2, 2, 1)", "Fx.HardClip(0.2, 2, 4)", "Fx.SoftClip(4, 2)", "Fx.Polynomial([0, 1, -0.25], 1, 8)",
        "Fx.Crush(4, 6, dither: true, shaping: true)", "Fx.Crush(6, 2.5, antiAlias: true)", "Fx.Reverb(0.5, 0.4)",
        "Fx.Reverb(0.5, 1, 0.1, 0)", "Fx.PingPong(0.008, 0.5, 0.5), Fx.Reverb(0.5, 0.4)",
        "Fx.DelayNetwork(0.5, 0.4)", "Fx.DelayNetwork(0.5, 1, [400, 500])", "Fx.Chorus(2)", "Fx.Vibrato()", "Fx.Flanger(3)", "Fx.PingPong(0.008, 0.5, 0.5)",
        "Fx.Compressor(-18, 4, 6, 3, 0.002, 0.02)", "Fx.Limiter(-9, 0.002, 0.02)",
    };

    // the audio thread does what the library does: the same samples, later by the latency of the stage
    [Theory]
    [MemberData(nameof(Stages))]
    public void Worklet_MatchesTheLibrary(string stage)
    {
        var cell = new NotebookRunner().Run($"Rack(ToneGenerator.Sine(48000, 4800, 440), Knob(\"k\", 0, 1, 0), v => [{stage}])");
        Assert.True(cell.Succeeded && cell.Picture!.Panel!.Output.Error is null, cell.Picture?.Panel?.Output.Error ?? string.Join(";", cell.Errors));
        var pieces = cell.Live!.Pieces;
        var input = Signal();
        var expected = RackStage.Render(pieces, [input]);
        var actual = RunWorklet(RackStage.Chain(pieces), null);

        int latency = pieces.Sum(p => p.Latency);
        for (int c = 0; c < 2; c++)
        {
            var library = expected[c % expected.Length];
            // the audio thread computes in double and hands out single precision
            for (int i = 0; i + latency < input.Length; i++) Assert.Equal(library[i], actual[c][i + latency], 1e-6);
        }
        Assert.NotEqual(input.Select(v => (float)v), expected[0].Take(input.Length).Select(v => (float)v));
    }

    // the rack's reverb is the room of the library, dry sound on both sides
    [Fact]
    public void Reverb_IsTheRoomOfTheLibrary()
    {
        var cell = new NotebookRunner().Run("Rack(ToneGenerator.Sine(48000, 4800, 440), Knob(\"k\", 0, 1, 0), v => [Fx.Reverb(2, 0.25, 0.5, 0.02)])");
        var input = Signal();
        var actual = RackStage.Render(cell.Live!.Pieces, [input]);
        var expected = new RoomReverb<double>(48000, 2, new Rational(1, 2), new Rational(1, 50)).Mix(new Rational(1, 4)).Render(input);

        Assert.Equal(expected.Length, 2 * actual[0].Length);
        for (int i = 0; i < actual[0].Length; i++)
        {
            Assert.Equal(expected[2 * i], actual[0][i], 1e-12);
            Assert.Equal(expected[2 * i + 1], actual[1][i], 1e-12);
        }
    }

    [Fact]
    public void Worklet_CrossfadesAChangeAndLimitsAtFullScale()
    {
        var input = Signal();
        RackChain Times(double g) => new([new RackOp("gain", "gain", [g])]);
        // from unit gain to a gain of 100 after 512 samples: 20 ms at 48 kHz are 960 samples
        var actual = RunWorklet(Times(1), Times(100))[0];

        for (int i = 0; i < 512; i++) Assert.Equal(input[i], actual[i], 1e-6);
        for (int i = 512; i < 520; i++) Assert.Equal(input[i] * (1 + 99 * (i - 511) / 960.0), actual[i], 1e-5);
        Assert.All(actual, y => Assert.InRange(Math.Abs(y), 0, 1.000001));
    }

    // the source instead of the result, at the loudness of the result
    [Fact]
    public async Task Rack_WaveformShowsShortPeaksWhole()
    {
        // one click of height 0.9 in quiet noise: a range without outliers would leave it outside the plot
        const string code = """
            var samples = new double[24000];
            for (int i = 0; i < samples.Length; i++) samples[i] = 0.01 * Math.Sin(i);
            for (int i = 12000; i < 12100; i++) samples[i] = 0.9;
            Rack(AudioBuffer<double>.Mono(48000, samples), v => [Fx.Limiter(-1)])
            """;
        var result = await new PlaygroundSession().RunCellAsync("a", code, ["a"]);

        Assert.True(result.Succeeded, string.Join(";", result.Errors));
        var heights = System.Text.RegularExpressions.Regex.Matches(result.Picture!.Svg, "<path d=\"([^\"]*)\" fill=\"none\"")
            .SelectMany(m => System.Text.RegularExpressions.Regex.Matches(m.Groups[1].Value, @"[ML ]-?[\d.]+[ ,](-?[\d.]+)"))
            .Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.NotEmpty(heights);
        Assert.All(heights, y => Assert.InRange(y, 0, 260));
    }

    [Fact]
    public void Worklet_BypassKeepsTheLoudness()
    {
        var input = Signal();
        var actual = RunWorklet(new RackChain([new RackOp("gain", "gain", [0.5])]), null, bypass: true)[0];

        // the matching factor is the ratio of the two levels, here exactly one half
        for (int i = 0; i < 2500; i++) Assert.Equal(0.5 * input[i], actual[i], 1e-6);
    }

    // loads the worklet file in node with stand-ins for the audio thread's globals
    private static double[][] RunWorklet(RackChain first, RackChain? after512, bool bypass = false)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "../../../../..", "src/AxiomPlayground.Web/wwwroot/js/rack-worklet.js");
        var script = """
            const fs = require("fs");
            const job = JSON.parse(fs.readFileSync(0, "utf8"));
            globalThis.sampleRate = 48000;
            globalThis.AudioWorkletProcessor = class { constructor() { this.port = {}; } };
            let Processor;
            globalThis.registerProcessor = (name, type) => Processor = type;
            eval(fs.readFileSync(job.path.replace("rack-worklet", "rack-meters"), "utf8"));
            eval(fs.readFileSync(job.path, "utf8"));
            const rack = new Processor(), out = [[], []];
            rack.port.onmessage({ data: { chain: job.first, bypass: job.bypass } });
            for (let at = 0; at < job.input.length; at += 128) {
              if (at === 512 && job.after) rack.port.onmessage({ data: { chain: job.after } });
              const left = new Float32Array(128), right = new Float32Array(128);
              rack.process([[Float64Array.from(job.input.slice(at, at + 128))]], [[left, right]]);
              out[0].push(...left);
              out[1].push(...right);
            }
            process.stdout.write(JSON.stringify(out));
            """;
        var start = new ProcessStartInfo("node") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(script);
        using var node = Process.Start(start)!;
        var error = node.StandardError.ReadToEndAsync();
        node.StandardInput.Write(JsonSerializer.Serialize(new { path = Path.GetFullPath(path), input = Signal(), first, after = after512, bypass }, JsonSerializerOptions.Web));
        node.StandardInput.Close();
        var output = node.StandardOutput.ReadToEnd();
        node.WaitForExit();
        Assert.True(node.ExitCode == 0, error.Result);
        return JsonSerializer.Deserialize<double[][]>(output)!;
    }
}
