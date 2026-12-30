using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using AxiomPlayground.Engine;
using AxiomSharp.Audio;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomPlayground.Tests;

// The meters of a rack run in the page (js/rack-meters.js); here they run in node and are compared with the meters of the
// library on the same samples.
public class MeterTests
{
    private sealed record Channel(double Peak, double TruePeak, double Held, double Rms, double? Crest, long Clipped);

    private sealed record Report(Channel[] Channels, double? Correlation, double? Balance, double Mid, double Side,
        double? Momentary, double? ShortTerm, double? Integrated, double? Gain, double Reduction, double LargestReduction);

    private static double[] Sine(int rate, double seconds, double frequency, double amplitude, double phase = 0)
        => [.. Enumerable.Range(0, (int)(rate * seconds) / 128 * 128)
            .Select(n => amplitude * Math.Sin(2 * Math.PI * frequency * n / rate + phase))];

    // the samples through the meter alone, or through the worklet with a chain of stages in front of it
    private static Report Run(int rate, double[] left, double[] right, bool mono = false, RackChain? chain = null)
    {
        var folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../..", "src/AxiomPlayground.Web/wwwroot/js"));
        var script = """
            const fs = require("fs");
            const job = JSON.parse(fs.readFileSync(0, "utf8"));
            globalThis.sampleRate = job.rate;
            globalThis.AudioWorkletProcessor = class { constructor() { this.port = {}; } };
            let Processor;
            globalThis.registerProcessor = (name, type) => Processor = type;
            eval(fs.readFileSync(job.folder + "/rack-meters.js", "utf8"));
            eval(fs.readFileSync(job.folder + "/rack-worklet.js", "utf8"));
            let meter;
            if (job.chain) {
              const rack = new Processor();
              rack.port.onmessage({ data: { chain: job.chain, mono: job.mono } });
              for (let at = 0; at < job.left.length; at += 128)
                rack.process([[Float64Array.from(job.left.slice(at, at + 128)), Float64Array.from(job.right.slice(at, at + 128))]],
                  [[new Float32Array(128), new Float32Array(128)]]);
              meter = rack.meter;
            } else {
              meter = new AxiomMeter(job.rate);
              meter.setMono(job.mono);
              job.left.forEach((l, i) => meter.add(l, job.right[i], l, job.right[i], 0));
            }
            const report = meter.read();
            delete report.points;
            process.stdout.write(JSON.stringify(report, (key, v) => typeof v === "number" && !Number.isFinite(v) ? String(v) : v));
            """;
        var start = new ProcessStartInfo("node") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(script);
        using var node = Process.Start(start)!;
        var error = node.StandardError.ReadToEndAsync();
        node.StandardInput.Write(JsonSerializer.Serialize(new { folder, rate, left, right, mono, chain }, JsonSerializerOptions.Web));
        node.StandardInput.Close();
        var output = node.StandardOutput.ReadToEnd();
        node.WaitForExit();
        Assert.True(node.ExitCode == 0, error.Result);
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
        return JsonSerializer.Deserialize<Report>(output, options)!;
    }

    private static void Close(double? expected, double? actual, double tolerance = 1e-9)
    {
        Assert.Equal(expected is null, actual is null);
        if (expected is { } e && double.IsFinite(e)) Assert.Equal(e, actual!.Value, tolerance);
        else Assert.Equal(expected, actual);
    }

    private static void Agrees(int rate, double[] left, double[] right, Report report)
    {
        var levels = new LevelMeter(rate);
        var stereo = new StereoMeter(rate);
        var loudness = new LiveLoudness(rate);
        var audio = AudioBuffer<double>.Stereo(rate, left, right);
        levels.Process(audio);
        stereo.Process(audio);
        loudness.Process(audio);

        for (var c = 0; c < 2; c++)
        {
            var (e, a) = (levels[c], report.Channels[c]);
            Close(e.SamplePeak, a.Peak);
            Close(e.TruePeak, a.TruePeak);
            Close(e.HeldPeak, a.Held);
            Close(e.Rms, a.Rms);
            Close(e.CrestFactor, a.Crest);
            Assert.Equal(e.Clipped, a.Clipped);
        }
        var reading = stereo.Read();
        Close(reading.Correlation, report.Correlation);
        Close(reading.Balance, report.Balance);
        Close(reading.Mid, report.Mid, 1e-6);
        Close(reading.Side, report.Side, 1e-6);
        Close(loudness.Momentary, report.Momentary);
        Close(loudness.ShortTerm, report.ShortTerm);
        Close(loudness.Integrated, report.Integrated);
    }

    // a sine of amplitude 1/2: RMS 1/(2 sqrt 2), crest sqrt 2; a shift of 0, 90 and 180 degrees gives correlation 1, 0 and -1
    [Theory]
    [InlineData(0, 1)]
    [InlineData(90, 0)]
    [InlineData(180, -1)]
    public void Meters_AgreeWithTheLibraryOnSines(int degrees, int correlation)
    {
        double[] left = Sine(48000, 4, 1000, 0.5), right = Sine(48000, 4, 1000, 0.5, degrees * Math.PI / 180);

        var report = Run(48000, left, right);

        Agrees(48000, left, right, report);
        Assert.Equal(0.5 / Math.Sqrt(2), report.Channels[0].Rms, 1e-4);
        Assert.Equal(Math.Sqrt(2), report.Channels[0].Crest!.Value, 1e-3);
        Assert.Equal(correlation, report.Correlation!.Value, 1e-3);
    }

    // another rate (computed K-weighting), a quiet part that the gates leave out and unequal channels
    [Fact]
    public void Meters_AgreeWithTheLibraryOnAGatedSignal()
    {
        const int rate = 44100;
        double[] left = [.. Sine(rate, 2, 440, 0.8), .. Sine(rate, 2, 440, 0.001), .. Sine(rate, 2, 3000, 0.1)];
        double[] right = [.. left.Select((v, n) => n % 3 == 0 ? v / 2 : v)];

        Agrees(rate, left, right, Run(rate, left, right));
    }

    [Fact]
    public void AMonoSound_IsAsLoudAsItsBuffer()
    {
        var x = Sine(48000, 1, 1000, 0.25);
        var library = new LiveLoudness(48000, 1);
        library.Process(AudioBuffer<double>.Mono(48000, x));

        var report = Run(48000, x, x, mono: true);

        Assert.Equal(library.Integrated, report.Integrated!.Value, 1e-9);
        Assert.Equal(library.Momentary!.Value, report.Momentary!.Value, 1e-9);
        Assert.Equal(1, report.Correlation!.Value, 1e-12);
    }

    [Theory]
    [InlineData("Fx.Compressor(-20, 4, 6, 0, 0.005, 0.1)", false)]
    [InlineData("Fx.Limiter(-6, 0.002, 0.05)", true)]
    public async Task TheGainReduction_IsThatOfTheLibrary(string stage, bool limiter)
    {
        var session = new PlaygroundSession();
        var cell = await session.RunCellAsync("a", $"var x = ToneGenerator.Sine(48000, 480, 100);\nRack(x, [], v => [{stage}])", ["a"]);
        Assert.True(cell.Succeeded, string.Join(";", cell.Errors));
        // loud, then quiet: the reduction at the end is smaller than the largest one
        double[] x = [.. Sine(48000, 0.3, 200, 0.9), .. Sine(48000, 0.05, 200, 0.1)];
        AudioEffect<double> effect = limiter
            ? new LookAheadLimiter<double>(48000, -6, new Rational(2, 1000), new Rational(5, 100), 2)
            : new DynamicsProcessor<double>(48000, DynamicsCurve.Compressor(-20, 4, 6, 0), new Rational(5, 1000), new Rational(1, 10), 2);
        effect.Process([.. x.SelectMany(v => new[] { v, v })], new double[2 * x.Length]);
        var library = (IGainReduction)effect;

        var report = Run(48000, x, x, chain: cell.Picture!.Panel!.Output.Chain);

        Assert.True(library.GainReduction > 1);
        Assert.Equal(library.GainReduction, report.Reduction, 1e-9);
        Assert.Equal(library.ReadMaxGainReduction(), report.LargestReduction, 1e-9);
        Assert.True(report.Gain < -1, "the result is quieter than the source");
    }
}
