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
        Assert.Equal(LibraryPeaking(6), Assert.Single(panel.Output.Chain!.Sections));
        // -6 dB is a factor of 10^(-6/20)
        Assert.Equal(Math.Pow(10, -0.3), panel.Output.Chain.Gain, 12);

        var moved = session.Live("a", new Dictionary<string, double> { ["mid"] = -4.5 })!;
        Assert.Equal(LibraryPeaking(new Rational(-9, 2)), Assert.Single(moved.Chain!.Sections));
    }

    [Theory]
    [InlineData("Butterworth.LowPassAt(5, 0.1)", "order 5")]
    [InlineData("Delay(3)", "2 seconds")]
    [InlineData("Delay(0.1, 1)", "grows forever")]
    public void Rack_RefusesWhatItCannotPlaySafely(string stage, string message)
    {
        var result = new NotebookRunner().Run($"Rack(ToneGenerator.Sine(8000, 800, 440), Knob(\"k\", 0, 1, 0), v => [{stage}])");

        Assert.Contains(message, result.Picture!.Panel!.Output.Error);
        Assert.Null(result.Picture.Panel.Output.Chain);
    }

    private static readonly double[][] Sections = [[0.2, 0.4, 0.2, -0.5, 0.3], [1.5, -0.7, 0.1, 0.2, 0.05]];

    private static double[] Signal() => [.. Enumerable.Range(0, 2048).Select(i => 0.05 * Math.Sin(i * 0.37) + (i % 97 == 0 ? 0.1 : 0))];

    [Fact]
    public void Worklet_MatchesTheCascadeOfTheLibrary()
    {
        var expected = Signal();
        new BiquadCascade<double>([.. Sections.Select(s => new BiquadCoefficients(s[0], s[1], s[2], s[3], s[4]))]).Process(expected);

        var actual = RunWorklet(new RackChain(Sections, 1, []), null);

        // the audio thread computes in double and hands out single precision
        for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], actual[i], 1e-6);
    }

    [Fact]
    public void Worklet_DelayIsTheDifferenceEquation()
    {
        var input = Signal();
        var line = new double[input.Length];
        var expected = new double[input.Length];
        for (int n = 0; n < input.Length; n++)
        {
            var late = n >= 100 ? line[n - 100] : 0;
            line[n] = input[n] + 0.6 * late;
            expected[n] = 0.75 * input[n] + 0.25 * late;
        }

        var actual = RunWorklet(new RackChain([], 1, [[100, 0.6, 0.25]]), null);

        for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], actual[i], 1e-6);
    }

    [Fact]
    public void Worklet_CrossfadesAChangeAndLimitsAtFullScale()
    {
        var input = Signal();
        // from unit gain to a gain of 100 after 512 samples: 20 ms at 48 kHz are 960 samples
        var actual = RunWorklet(new RackChain([], 1, []), new RackChain([], 100, []));

        for (int i = 0; i < 512; i++) Assert.Equal(input[i], actual[i], 1e-6);
        for (int i = 512; i < 560; i++) Assert.Equal(input[i] * (1 + 99 * (i - 511) / 960.0), actual[i], 1e-5);
        Assert.All(actual, y => Assert.InRange(Math.Abs(y), 0, 1.000001));
    }

    // loads the worklet file in node with stand-ins for the audio thread's globals
    private static double[] RunWorklet(RackChain first, RackChain? after512)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "../../../../..", "src/AxiomPlayground.Web/wwwroot/js/rack-worklet.js");
        var script = """
            const fs = require("fs");
            const job = JSON.parse(fs.readFileSync(0, "utf8"));
            globalThis.sampleRate = 48000;
            globalThis.AudioWorkletProcessor = class { constructor() { this.port = {}; } };
            let Processor;
            globalThis.registerProcessor = (name, type) => Processor = type;
            eval(fs.readFileSync(job.path, "utf8"));
            const rack = new Processor(), out = [];
            rack.port.onmessage({ data: { chain: job.first } });
            for (let at = 0; at < job.input.length; at += 128) {
              if (at === 512 && job.after) rack.port.onmessage({ data: { chain: job.after } });
              const left = new Float32Array(128), right = new Float32Array(128);
              rack.process([[Float64Array.from(job.input.slice(at, at + 128))]], [[left, right]]);
              out.push(...left);
            }
            process.stdout.write(JSON.stringify(out));
            """;
        var start = new ProcessStartInfo("node") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(script);
        using var node = Process.Start(start)!;
        var error = node.StandardError.ReadToEndAsync();
        node.StandardInput.Write(JsonSerializer.Serialize(new { path = Path.GetFullPath(path), input = Signal(), first, after = after512 }, JsonSerializerOptions.Web));
        node.StandardInput.Close();
        var output = node.StandardOutput.ReadToEnd();
        node.WaitForExit();
        Assert.True(node.ExitCode == 0, error.Result);
        return JsonSerializer.Deserialize<double[]>(output)!;
    }
}
