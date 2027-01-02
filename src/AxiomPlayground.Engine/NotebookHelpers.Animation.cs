using AxiomSharp.Physics;

namespace AxiomPlayground.Engine;

public static partial class NotebookHelpers
{
    /// <summary>
    /// An animation of a closed solution: <paramref name="draw"/> gives the shapes at the time $t = kT$ of frame $k$, with the
    /// frame time $T$ = 1/<paramref name="framesPerSecond"/>; nothing is summed up.
    /// <c>Animate(10, t => [Mass((Math.Cos(t), Math.Sin(t)))])</c>.
    /// </summary>
    public static Picture Animate(double seconds, Func<double, SceneShape[]> draw, string? title = null, int framesPerSecond = 60)
    {
        ArgumentNullException.ThrowIfNull(draw);
        double frameTime = 1.0 / Rate(seconds, framesPerSecond);
        int frames = MotionBuilder.Count(seconds, frameTime);
        var builder = new MotionBuilder();
        string? stopped = null;
        for (int k = 0; k < frames; k++)
        {
            CheckBudget();
            if (builder.Add(draw(k * frameTime), frames)) continue;
            stopped = NotFinite(k * frameTime);
            break;
        }
        return builder.Build(frameTime, title, stopped: stopped);
    }

    /// <summary>
    /// One picture that does not move, from the same shapes as an animation, without a player:
    /// <c>Scene([Rod((0, 0), (1, 1)), Mass((1, 1))], title: "a rod")</c>.
    /// </summary>
    public static Picture Scene(SceneShape[] shapes, string? title = null)
    {
        // a trail and a value below the picture only exist in time
        if (shapes is not null && shapes.Any(s => s is { Kind: "trail" or "curve" }))
            throw new PlainMessageException("A still picture holds no Trail and no Curve: use Animate for those.");
        var builder = new MotionBuilder();
        builder.Add(shapes, 1);
        return builder.Build(1, title) with { Motion = null };
    }

    /// <summary>
    /// An animation of a simulation that was just started: whole steps $h$ per frame, so the frame time is the nearest multiple of
    /// $h$ to 1/<paramref name="framesPerSecond"/>. <paramref name="draw"/> gets the coordinates after those steps:
    /// <c>Animate(run, 10, q => [Rod((0, 0), (Math.Sin(q[0]), -Math.Cos(q[0])))])</c>.
    /// </summary>
    public static Picture Animate(MechanicalSimulator<double> run, double seconds, Func<IReadOnlyList<double>, SceneShape[]> draw,
        string? title = null, int framesPerSecond = 60)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(draw);
        return Animate([run], seconds, q => draw(q[0]), title, framesPerSecond);
    }

    /// <summary>
    /// Several simulations in step with each other, all with the same step: <paramref name="draw"/> gets the coordinates of each,
    /// <c>q[2][0]</c> is the first coordinate of the third one.
    /// </summary>
    public static Picture Animate(IReadOnlyList<MechanicalSimulator<double>> runs, double seconds,
        Func<IReadOnlyList<IReadOnlyList<double>>, SceneShape[]> draw, string? title = null, int framesPerSecond = 60)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(draw);
        if (runs.Count == 0) throw new PlainMessageException("There is no simulation to animate.");
        if (runs.Any(r => r.Time != 0))
            throw new PlainMessageException("Animate needs simulations at time 0: call Start(...) on each one just before, inside Live where there are controls.");
        if (runs.Distinct().Count() != runs.Count) throw new PlainMessageException("Every simulation may appear only once.");
        double rate = Rate(seconds, framesPerSecond);
        var positions = runs.Select(r => new double[r.Position.Length]).ToArray();
        SceneShape[] Draw()
        {
            for (int i = 0; i < runs.Count; i++) runs[i].Position.CopyTo(positions[i]);
            return draw(positions);
        }
        var start = Draw();
        // the simulator does not tell its step: the time after the first one does
        foreach (var run in runs) run.Step();
        double h = runs[0].Time;
        if (runs.Any(r => r.Time != h)) throw new PlainMessageException("All simulations of one animation need the same step.");
        double perFrame = Math.Max(1, Math.Round(1 / rate / h));
        int frames = MotionBuilder.Count(seconds, perFrame * h);
        if (perFrame * (frames - 1) * runs.Count > MaxSimulationSteps)
            throw new PlainMessageException($"That is more than {MaxSimulationSteps} simulation steps: take a larger step, a shorter run or fewer simulations.");
        int steps = (int)perFrame;
        double frameTime = steps * h;
        var builder = new MotionBuilder();
        builder.Add(start, frames);
        string? stopped = null;
        int done = 1; // the step taken above belongs to frame 1
        for (int k = 1; k < frames && stopped is null; k++)
        {
            CheckBudget();
            try
            {
                for (; done < k * steps; done++)
                    foreach (var run in runs) run.Step();
            }
            catch (InvalidOperationException ex)
            {
                stopped = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Stopped before t = {k * frameTime:0.##} s. {ex.Message}");
                break;
            }
            if (!builder.Add(Draw(), frames)) stopped = NotFinite(k * frameTime);
        }
        return builder.Build(frameTime, title, runs[0].Method, h, runs.Max(r => r.EnergyDrift), steps, stopped);
    }

    /// <summary>A rigid rod from <paramref name="a"/> to <paramref name="b"/>.</summary>
    public static SceneShape Rod(ScenePoint a, ScenePoint b, Ink ink = Ink.Plain, bool pale = false) => new("rod", [a, b], ink, pale);

    /// <summary>A round mass; <paramref name="size"/> is its radius in the units of the scene (0: chosen to fit the scene).</summary>
    public static MassShape Mass(ScenePoint at, double size = 0, Ink ink = Ink.Plain, bool pale = false)
        => size >= 0 && double.IsFinite(size) ? new(at, size, ink, pale) : throw new PlainMessageException("The size of a mass cannot be negative.");

    /// <summary>A coil spring between two places.</summary>
    public static SceneShape Spring(ScenePoint a, ScenePoint b, Ink ink = Ink.Plain) => new("spring", [a, b], ink);

    /// <summary>A line through the points; the same number of them in every frame.</summary>
    public static SceneShape Path(IReadOnlyList<ScenePoint> points, Ink ink = Ink.Plain, bool pale = false)
        => points is { Count: >= 2 } ? new("path", [.. points], ink, pale) : throw new PlainMessageException("A path needs at least two points.");

    /// <summary>The way a moving point took in the last <paramref name="seconds"/>: <c>Trail(bob, 2)</c>.</summary>
    public static SceneShape Trail(ScenePoint at, double seconds, Ink ink = Ink.Blue)
        => seconds > 0 ? new("trail", [at], ink) { Seconds = seconds } : throw new PlainMessageException("A trail needs a positive number of seconds.");

    /// <summary>The trail of a mass, in its colour unless another one is given.</summary>
    public static SceneShape Trail(MassShape mass, double seconds, Ink? ink = null)
    {
        ArgumentNullException.ThrowIfNull(mass);
        return Trail(mass.At, seconds, ink ?? (mass.Colour == Ink.Plain ? Ink.Blue : mass.Colour));
    }

    /// <summary>An arrow from <paramref name="a"/> to <paramref name="b"/>.</summary>
    public static SceneShape Arrow(ScenePoint a, ScenePoint b, Ink ink = Ink.Plain) => new("arrow", [a, b], ink);

    /// <summary>A short text at a place of the scene.</summary>
    public static SceneShape Note(ScenePoint at, string text, Ink ink = Ink.Plain) => new("note", [at], ink) { Text = text };

    /// <summary>
    /// A quantity of the run, listed with the shapes: the page plots its values over time below the scene and marks the current
    /// time. <c>Curve("energy error", run.Energy - run.InitialEnergy)</c>
    /// </summary>
    public static SceneShape Curve(string caption, double value, Ink ink = Ink.Orange) => new("curve", [], ink) { Text = caption, Value = value };

    private const int MaxSimulationSteps = 500_000;

    private static int Rate(double seconds, int framesPerSecond)
    {
        if (!(seconds > 0) || !double.IsFinite(seconds)) throw new PlainMessageException("The length of an animation must be a positive number of seconds.");
        return framesPerSecond is >= 1 and <= 120 ? framesPerSecond : throw new PlainMessageException("Frames per second lie between 1 and 120.");
    }

    private static string NotFinite(double time) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"Stopped at t = {time:0.##} s: a number is no longer finite.");
}
