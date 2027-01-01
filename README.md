# Axiom Playground

A browser playground for [AxiomSharp](https://github.com/theolymp/AxiomSharp), the C# computer-algebra and numerics library. It runs
entirely client-side (Blazor WebAssembly, .NET 10): no server, so it can be hosted as static files.

* **Ask** tab: a formula line. Type `x^2 sin x`, `integrate x^2 sin x`, `derivative of e^x cos x`,
  `solve x^2 - 5x + 6 = 0`, `plot sin x from 0 to 2pi`, `factor x^4 - 1`, `expand (x+1)^5`,
  `limit sin(x)/x as x -> 0` (also `lim_{x->0} ...`, `limit of ... at 0`, `... from the right`),
  `sum k^2 from k = 1 to 10`, `sum 2^n/n! from n = 0 to infinity` (finite sums exactly, infinite series with a convergence test),
  `sum k^2 from k = 1 to n` or `sum(k, k, 1, n)` (a closed form for polynomials, powers such as `2^k` or `x^k`, their products and
  telescoping sums such as `1/(k(k+1))` or `k k!`, with the conditions of validity and the special cases such as `x = 1`; a few periodic
  terms such as `cos(pi k)` are solved with the Z-transform), `product (1 - 1/k^2) from k = 2 to 10` or `product(k, k, 1, 5)` (finite products),
  `product (2k-1)/(2k) from k = 1 to n` (a closed form with factorials or gamma values and its conditions),
  `product (1 - 1/(4k^2)) from k = 1 to infinity` (convergence and exact value for rational factors), `taylor series of e^x at 0 to order 5`, `solve x + y = 3, x - y = 1` (a system of equations),
  `det [[1, 2], [3, 4]]`, `inverse [[1, 2], [3, 4]]`, `eigenvalues [[2, 1], [1, 2]]` (matrices),
  `[[1, 2], [3, 4]] * [[0, 1], [1, 0]]`, `[[1, 1], [0, 1]]^5`, `inverse([[a, b], [c, d]]) * [[1], [2]]`, `det([[1, 2], [3, 4]])^2`
  (matrix arithmetic: `+ - * / ^`, parentheses, `^T`, det, inverse, transpose, trace, rank, rref; `det A^2` is det(A^2)),
  `y'' + y = 0, y(0) = 1, y'(0) = 0` (a differential equation: `y'`, `y''`, ... or `dy/dx`, with optional initial or boundary values, also written
  `y' = y with y(0) = 1`). Input that the formula line cannot serve (matrices of different sizes, a sum without a range, ...) gets a message saying what to write instead. A small rule-based intent
  detector picks the AxiomSharp call; the result card shows the interpreted input, the result typeset with KaTeX,
  a collapsed Typst source to copy under each formula, worked steps (from `Steps.Capture`), a collapsible expression tree of the result (node kind and operands, leaves with their values;
  built by `ExprTree` in the engine), a decimal approximation and an SVG plot where it fits.
* **Notebook** tab: C# cells compiled with Roslyn in the browser. The last expression is the cell value and is
  typeset when it is an `Expression`, with the same collapsible expression tree below it. A `KarnaughMap` is shown as its SVG plot
  with copyable Typst and LaTeX source. Plot helpers return pictures: `BodePlot(g)` and `StepPlot(g)` for a transfer
  function, `SlopeField(x - y, [(0, 1)])`, `PhasePlot(dx, dy, starts)` and `GraphPlot(graph, highlight)` (a `Graph<int>` or
  `Graph<string>` value is drawn without it); plots carry the source of the plotted formula, and other typeset values have
  a collapsed Typst source where the library can write one (also lists of values). When `Simplify()` changes the form,
  the value shows `original = simplified` (the long forms only the simplified one); the value itself is unchanged. `x`, `y`, `z`, `t`, `n` and the short function forms of `Fn` (`Sin(x)`, `Exp(x)`, `Sqrt(x)`, `Pi`, ...) are predefined, so
  formulas are written as C# expressions (`P("x^2 sin x")` reads plain math text where that is what one has); the namespaces of Core, Calculus,
  LinearAlgebra, Statistics, Units, Logic, Streaming, SignalProcessing, Audio, Control, GraphTheory, Combinatorics, Geometry, NumberTheory, Quantum, Optimization and AlgebraicStructures are imported. Cells are C# 14 (Roslyn 5), so extension members such as
  `Solver.Differential(...)` work.
  Shift+Enter (or Ctrl+Enter) runs a cell, Tab inserts four spaces or accepts a completion, Esc then Tab leaves the editor.
* **Worksheet** - a cell has no box: its number stands in the margin, the code beside it and the result next to the code
  (from 1100 px width; below that the result follows under the code). Plots, racks and players use the whole result column,
  which stays in view while a long cell is edited. A mark at the left edge shows the active (solid), running (dotted),
  failed (double) and outdated (dashed) cell, the last three also in a word. Run, Move up, Move down, Remove and the run time
  appear for the cell under the pointer or with the focus (a tap on a cell gives it the focus).
* **Scrubbable numbers** - drag a number of a cell sideways (a long press first on touch) or press Alt with the left or right
  arrow key: it changes by one unit of its last digit (`0.05` by 0.01, `3` by 1) and the cell runs again, one run at a time
  with the latest value. One drag is one step of undo. Numbers in strings and comments stay put.
* **Dependent cells** - after a run, the cells that use its variables or functions (also through each other, and after a
  value was changed in place, as with `list.Add`) run again. "Run dependants" switches that off; a cell that takes over a
  second or plays sound is only marked "outdated".
* **Next steps** - under a result at most four actions that fit its type (expression: differentiate, integrate, factor, plot;
  matrix: determinant, eigenvalues, inverse; transfer function: Bode plot, poles, step response; signal: spectrum, play).
  Each adds a cell with the C# call below.
* **A first notebook** - a new notebook shows three short cells that work: an exact result, a plot with a number to drag, a
  knob. "Start empty" removes them, an example takes their place; a share link with cells is shown as it is.
* **Keys and names**: `?` or its button opens the shortcuts and the ready names; the symbols table lists your own names first.
* **Search**: `Ctrl+K` finds examples, functions and actions by words, in one list.
* **Exact and rounded** - a result underlined twice in amber is exact; a rounded one has a sign of approximation and one
  dashed line. The type of the value decides (`Exactness` in the engine), never its text: integers, `Rational`, expressions
  over them and results that report `IsExact` are exact; anything holding `double`, `float`, `decimal` or `Complex` numbers
  is rounded. A `Rational` that a method computed to a number of digits counts as exact by its type.
* **Editor assistance** - cells and the formula line complete names (while typing or with Ctrl+Space), show the parameters
  of the call being typed with the active one marked, and describe a name on hover, Shift+click or the Explain button
  (on phones: the `i` button of a completion entry shows its documentation). Cells are answered by a small language
  service on Roslyn's semantic model in the engine worker; while a cell runs these requests are dropped, and variables
  of the cells above are known after those cells ran. The formula line is answered in the page from the command
  catalogue. A description is a card: the coloured signature (leaf through the overloads), the documentation of the
  library with its formulas typeset, an example to insert or try in a new cell, a link to the documentation site, the value
  of a variable of the cells above (with a small plot for a function of one variable) and "What can I do with this?", the
  documented members grouped by purpose. Parts without a source are left out. The editor is CodeMirror 6 (`wwwroot/js/editor.js` over the bundle in `wwwroot/lib/codemirror`); Monaco was
  rejected as too large for the offline cache.
* **Colours by meaning** - keywords, types, functions and methods, own variables, parameters, strings, numbers and
  comments each have a colour in both themes. A small tokenizer colours while you type; after a short pause the engine's
  classification (Roslyn) lies over it. A dotted underline marks the names with a hover card worth opening: documented
  library members and variables of the cells above that have a value. The formula line marks the functions and commands it
  knows; examples in cards use the same colours.
* **Symbols** panel (below the formula line and the notebook cells): the predefined names and every top-level variable and
  local function the notebook cells define, with type, short value (typeset when it is an expression) and defining cell.
  Variables that hold an expression can be used by name in the formula line: after a cell `var f = x * x * Sin(x);`,
  `derivative of f` differentiates it and the card lists the symbols used. Values are a snapshot from the cell's last run.
* **Loading and caching**: see below. After one visit the playground starts without a network. The page looks for a new
  version when it loads, when its tab becomes visible or the network returns, and every five minutes, and offers it; it
  never reloads by itself. A reload shows the newest version. `dotnet run` uses a development worker that caches nothing.
* **Share link**: the current input (formula line or notebook cells) is stored in the URL fragment (`#s=...`).
  Opening such a link restores the state and runs a formula-line query. Notebook cells are never run automatically.
* **Examples** tab: a catalogue of areas and topics. The overview shows the areas and a few examples worth seeing first; a
  topic lists its examples from simple to advanced. Every example has a page with its code, "Open", related examples and
  the documentation of the types it uses. The search looks in titles, sentences, tags, code and type names, knows synonyms
  and abbreviations, forgives a typing error and marks what matched; kind and level filters carry counts. Every place has
  its own address, so back and forward work.
* **Writing an example**: one entry in `src/AxiomPlayground.Web/wwwroot/examples/<area>/<topic>.md` (`## Title`, a
  sentence, `level:`, `kinds:`, `tags:`, `library:`, `expect:` and the code in an `ask` or `csharp` fence). The heads are
  collected in `src/AxiomPlayground.Engine/examples.index`, which loads with the page; rewrite it with
  `WRITE_EXAMPLE_INDEX=1 dotnet test`. The code of a topic is fetched when it is needed. A new topic is a line
  `@ area/topic` in the index, in the order shown, before the rewrite. The tests run every example and check its `expect:` line.

## Sound, own files and sliders

* **Players**: a cell whose value is an `AudioBuffer`, or `Listen(samples, rate)`, shows the waveform and a play control;
  `Compare(("before", a), ("after", b))` puts two below each other. The engine writes a 16-bit WAV with the library's writer:
  at most 10 s, 2 channels and 48 kHz (longer, wider or faster signals are cut or resampled and the card says so). Nothing is
  normalised, clipping samples are counted, nothing plays by itself and the player starts at volume 0.3.
* **Files are cells**: "Add" in the notebook offers "Code" or "Sound or data"; a file can also be dropped on the notebook or
  pasted. A file cell has a variable name of its own and shows length, rate, waveform and player, or the first rows of a
  table. `audio` (and the older `wav`) is the sound of the nearest file cell above, `data` the table. A cell that uses one
  without a file offers to add it. WAV and AIFF are read by the library at their own rate; other formats are decoded by the
  browser, which may resample them. CSV and text files become a table with columns by name or number, read exactly
  (decimal point or comma). Limits: 20 MB and the first 60 s for sound, 2 MB and 100000 rows for tables. Cells below a sound may run for 60 s instead of 10 s: analysing seconds of
  samples takes a while in the browser (`Analyze` of the piano, 9.5 s of sound,
  takes about 3 s). Your files stay on
  the device: nothing is uploaded or stored, and share links do not contain them.
* **Supplied sounds**: piano, speech, bird, bell, percussion (public domain or CC0 recordings, loaded on demand, see
  `src/AxiomPlayground.Web/wwwroot/sounds/CREDITS.txt`) and a computed tune; examples use them and share links keep them by
  name.
* **`Analyze(audio)`**: peak, RMS, integrated loudness (from 0.4 s on), spectrum and spectrogram on one card.
  `SpectrogramPlot(x, rate)` draws the spectrogram of any evenly sampled signal, a function of time, a `Sequence` or a sound as an
  image with axes and a colour bar; `unit: "day"` labels the axes for samples a day.
* **Sliders**: `SliderResponse(EqualizerBand.LowPass(f, q), (f, 1000, 50, 10000), (q, 0.7, 0.3, 8))` draws the magnitude of an
  analog equaliser band; the page redraws it from the coefficients of the library's transfer function.

## Controls, live results and live sound

* **Controls**: `Knob("cut-off", 20, 20000, 1000, unit: "Hz", log: true)`, `Slider(...)`, `Switch(...)` and `Choice(...)` in a
  notebook cell. Drag a knob up and down, turn the wheel, use the arrow and page keys, double click for the start value, click
  the number to type one. Share links keep the values.
* **Running cells** show "Computing..." and the seconds where the result stands, from one second on; an old result stays, dimmed.
* **Live results**: `Live(controls, v => result)` computes any result again while a control moves; `v[control]` is a double in
  the base unit (a knob with `unit: "ms"` that shows 300 gives 0.3, `"kHz"` gives hertz, `"%"` a fraction, `"deg"` radians),
  `v.Exact(control)` the same value as an exact rational, `v.Quantity(control)` the value with its unit and
  `v.Shown(control)` the number on the knob. Labels such as `dB` are left alone. Only the newest setting is computed.
* **Live sound**: `Rack(source, controls, v => [stages])` loops a sound through filters, `Gain(dB)` and
  `Delay(seconds, feedback, mix)`. The library designs the coefficients; an AudioWorklet runs them, crossfades every change and
  limits at full scale. At most 24 second-order sections and two delays of up to 2 seconds. Sound starts only by a click. A response curve
  follows the controls; the live spectrum shows the source as a thin line behind the filtered sound. The
  spectrum and waveform on screen are for the eye.
* **Meters**: under a playing rack one line (on a wide screen opened) shows integrated and momentary loudness in LUFS, true
  peak, correlation and, with a compressor or limiter, the gain reduction. Opened: level with held peak, momentary,
  short-term and integrated loudness with a target line, goniometer, output against input level, crest, balance, mid and
  side. They measure what the rack puts out before the volume. The arithmetic runs on the audio thread
  (`js/rack-meters.js`) and tests compare it with `LiveLoudness`, `LevelMeter`, `StereoMeter` and the gain reduction of the
  library. A press on the integrated value starts it again.

## Animations

A cell whose value is `Animate(...)` is a moving scene. Everything is sampled with a fixed step: the time of frame k is k times
the frame time, nothing is summed up.

* `Animate(10, t => [Rod((0, 0), (Math.Sin(t), -Math.Cos(t))), Mass((Math.Sin(t), -Math.Cos(t)))])` evaluates a closed
  solution at the time of each frame (60 a second, `framesPerSecond:` changes it).
* `Animate(run, 10, q => [...])` runs a `MechanicalSimulator<double>` that was just started: whole steps per frame (the frame
  time is the nearest multiple of the step), `q` are the coordinates. A list of simulators runs in step, `q[i]` are those of
  the i-th. The result names the method, the step and the largest energy drift; a run that leaves the finite numbers ends
  there and says so.
* Shapes: `Rod(a, b)`, `Mass(at, size)`, `Spring(a, b)`, `Path(points)`, `Trail(mass, seconds)`, `Arrow(a, b)`,
  `Note(at, text)`, and `Curve("energy error", value)` for a quantity plotted over time below the scene. A mass is a value
  that `Rod` and `Trail` take as a place. `Ink.Blue`, `Ink.Orange`, ... colour a shape. Every frame has the same shapes;
  only places and curve values change.
* At most 3601 frames, 500 shapes and 600000 numbers a run. With `Live(controls, v => Animate(...))` a control computes the
  whole run again.
* The page plays it on a canvas: play and pause, one frame back and forward, a time slider, speed 1/8 to 4 and loop; on the
  focused animation Space, the arrow keys and Home/End do the same. Places are interpolated between frames, so a slow device
  drops frames and never slows the motion. It starts paused when the system asks for reduced motion or a page has several
  animations; only one plays at a time. A knob computes a new run and keeps the current time; the previous run stays visible,
  pale, while the knob is held. Printing shows a still picture.

## Plots and pictures

The formula line draws as well as computes:

| Command | Result |
|---|---|
| `plot sin(a x), x/4 from 0 to 6` | curves; every letter besides the plot variable becomes a slider |
| `plot3d sin(x) cos(y)` | surface that can be turned and zoomed |
| `contour x^2 - y^2 from -3 to 3` | level lines |
| `vectorfield -y, x` | arrows of a plane field |
| `bode 10/(s^2+s+10)`, `step 10/(s^2+s+10) to 12` | Bode diagram and step response |
| `slopefield x - y through (0, 1)`, `phase x' = y, y' = -x` | direction field and phase portrait |
| `karnaugh 0,1,2,5 vars a,b,c,d` | Karnaugh map |
| `graph A-B:4, B-C:2` | graph drawing (`A->B` for directed edges) |

Further commands: `eigenvalues [[1, 1], [1, 0]]` also reports irrational and complex eigenvalues (exact radicals where they
exist); `sum k binom(n,k) from k = 0 to n` (`binom`, `binomial` or `C`) gives closed forms of binomial sums;
`recurrence binom(n,k)^3` (optionally `over j in m`) finds a recurrence with certificate by creative telescoping;
`integrate x^2 y over [0,1] x [0,2]` (or `... for x from 0 to 1, y from 0 to 2`) integrates over a box, exactly where the
iterated integral works, always with a quasi-Monte Carlo estimate and its standard error.

Function plots are redrawn in the page (`wwwroot/js/plot.js`, no third-party code): drag to move, pinch, wheel or the
buttons to zoom, hover or tap to read values, arrow keys and `+`/`-` with the keyboard. The same works for step
responses, Bode diagrams (magnitude and phase move together), contour plots (value readout), slope fields and phase
portraits, in results and in notebook cells; in the last two a tap or click (or Enter) adds a curve through that point.
Vector fields, graphs, Karnaugh maps and expression trees are static SVG. Long formulas, code and results scroll inside
their box.

The pictures of the catalogue are files in
`wwwroot/thumbs`; after adding or changing a visual example, rewrite them with `WRITE_THUMBNAILS=1 dotnet test`.

The page follows `prefers-color-scheme`. Pictures take their colours from CSS variables (series colours `--s0` to `--s5`);
the thumbnails carry the same values in an embedded style, and the library's Karnaugh map colours are overridden in dark mode.
At widths up to 600px the header is compact and the input has its own line.

## Build

AxiomSharp is consumed as NuGet packages from a local feed (`local-feed/`, not committed; see `nuget.config`).
Clone [AxiomSharp](https://github.com/theolymp/AxiomSharp) next to this repository (`../AxiomSharp`; it needs the .NET 11 SDK)
and create the feed from its sources:

```bash
export MSBUILDDISABLENODEREUSE=1
cd ../AxiomSharp
for p in Core AlgebraicStructures LinearAlgebra Units AdvancedFunctions Statistics Optimization Calculus Logic Streaming SignalProcessing Audio Control GraphTheory Combinatorics NumericalAnalysis Geometry NumberTheory Finance Dynamics Astronomy Biology Languages Earth Quantum Circuits Antennas Optics Chemistry Physics Formulas Algorithms FunctionalAnalysis NumberSystems.Conversion Topology Visualization Sets Realtime Color; do
  dotnet pack src/AxiomSharp.$p/AxiomSharp.$p.csproj -c Release -nodeReuse:false \
    -p:EnablePackageValidation=false -p:IncludeSymbols=false -o ../AxiomSharp.Playground/local-feed
done
```

Then, in this repository:

```bash
dotnet build
dotnet test                                   # parser, intent detector, engine, Roslyn runner, share links
dotnet run --project src/AxiomPlayground.Web  # http://localhost:5000 (see the console for the port)
dotnet publish src/AxiomPlayground.Web -c Release -o out   # static files in out/wwwroot
```

`bash tools/check-offline.sh out/wwwroot` verifies the addresses and the offline parts of a publish; CI runs it after the
tests.

`PLAYWRIGHT=<path of playwright-core> node tools/check-cache.js --version <AxiomSharp version>` publishes a copy of the
repository twice and counts what a browser loads: first visit, reload, reload after a change, offline, and a tab that
stays open across a change (`--old <wwwroot>` adds the move from a previous release).

`PLAYWRIGHT=<path of playwright-core> node tools/check-sound.js http://127.0.0.1:8000/` checks a served publish in headless
Chromium: the equaliser example plays and follows its knob, and `Analyze(piano)` shows its progress and its result.

`PLAYWRIGHT=<path of playwright-core> node tools/check-examples.js http://127.0.0.1:8000/` opens every example of the
catalogue, runs its cells and lists errors, missing results and pages that scroll sideways; a part of a title as the
second argument limits it. `tools/check-layout.js` takes the same address and checks the layout of the tabs.
`tools/check-animation.js` takes the address and a folder for screenshots and checks the player of animations.

### Loading and caching

Only `index.html`, `service-worker.js` and `service-worker-assets.js` keep their names. `tools/Stamp`, run by the publish,
gives everything else an address with its content hash: the framework files carry it in their names (also the two
`dotnet.js`, the page's resolved through the import map), all other files as `?v=<hash>`, in `index.html`, in the style
sheets, and in the map `axiomVersions` that scripts (`axiomUrl`) and the C# code (`Address.Of`) use. A file added under
`wwwroot` is in the map without further work, but code that asks for a file by name has to go through one of the two.

The service worker takes `index.html` from the network and falls back to the cache after two seconds; hashed addresses
come from the cache. It has one cache for all versions and deletes a file once no open page belongs to a version that
names it. So a reload shows the newest version and loads only the files that changed, and an older tab keeps working.

A server should send, for a copy of the site (GitHub Pages sends `max-age=600` for everything, which is harmless here):

| Path | `Cache-Control` |
| --- | --- |
| `index.html`, `service-worker.js`, `service-worker-assets.js` | `no-cache` |
| everything else | `public, max-age=31536000, immutable` |

`global.json` pins SDK 10. The wasm-tools workload is not needed (no AOT).
When hosting below a path, change `<base href="/" />` in `out/wwwroot/index.html` to the sub-path.
The published playground is part of the AxiomSharp documentation site, at https://theolymp.github.io/AxiomSharp/playground/:
the docs workflow of the library builds it against the library of the same commit and sets the base path.
`.github/workflows/ci.yml` here runs the tests against the current library on every push and then triggers that
rebuild, if the secret `AXIOMSHARP_DISPATCH_TOKEN` is set.

## Layout

* `src/AxiomPlayground.Engine` - everything testable without a browser: `IFormulaParser` (the single seam for the
  text parser), `ExpressionParseAdapter`, `IntentDetector`, `QueryEngine`, `SvgPlot`, `DoubleEvaluator`
  (fast double evaluation for plots), `NotebookRunner` (Roslyn), `LanguageService` (completion, signature help and symbol
  information for cell code from Roslyn's semantic model, over the same usings, helpers and inherited variables as a run),
  `Documentation`, `CommandCatalog` (every command of the formula line with syntax, parameters, result and example) with
  `FormulaAssist` (the same three features for the formula line, without the compiler), `ExprTree`, `SymbolTable`,
  `ShareLink`, `Catalogue` (the examples, their addresses and the search).
* `src/AxiomPlayground.Web` - the Blazor WebAssembly UI. KaTeX 0.16 is vendored under `wwwroot/lib/katex` (MIT),
  CodeMirror 6 under `wwwroot/lib/codemirror` (MIT, the licence file names every bundled package and version).
  The abbreviations (`wwwroot/lib/abbreviations`: list and lookup) are copies of the files in `docs/template/public` of
  AxiomSharp; `js/abbreviations.js` shows what they stand for on hover, focus and tap, also in the cards of the editor.
* `tools/codemirror` - pinned versions, lockfile and build script of the CodeMirror bundle (`npm ci && npm run build`);
  Node is only needed to update the bundle.
* `tools/DocPack` - writes the documentation index of the editor assistance (`docs/*.json` of the worker folder, one file per assembly,
  from the XML files of the AxiomSharp packages and of the engine) during `dotnet publish`; about 2.5 MB, about 440 KB
  compressed, loaded in the background after the start (see below).
* `tools/Stamp` - puts the content hashes into the addresses of a publish.
* `tests/AxiomPlayground.Tests` - xUnit.

### Parser

`IFormulaParser` is the seam; the default is `ExpressionParseAdapter`, a thin wrapper over AxiomSharp's
`Expression.Parse` (which reads `e^t` as `exp(t)`, so derivatives carry no `ln(e)`). The intent detector
strips keywords (`integrate`, `from a to b`, `=`) before the text reaches the parser.

## Known limits of this first version

* A first cell run or completion right after the page has loaded waits for the engine to start and do its Roslyn setup;
  a few seconds later both are warmed up. Later runs take a few hundred ms. Stop ends a
  run by terminating the worker; the cells are then replayed in a fresh one (see below).
* A changed cell does not re-run the cells below it (see [Shared state between cells](#shared-state-between-cells)).
* Download size is about 20 MB on the first visit (Roslyn and AxiomSharp, untrimmed).
* Editor assistance for cells needs the engine worker: during a run it offers nothing.
* Function plots accept up to four extra letters as sliders (range -5 to 5). Surfaces are painted back to front, so very
  steep surfaces can overlap slightly wrongly. Vector fields are not zoomable. Level lines keep the levels chosen for the
  first view. Pictures whose formula the page cannot evaluate stay static.
* The `AxiomSharp.Visualization` module is not used: it depends on SkiaSharp and System.Drawing, which do not run in
  WebAssembly. Plots are drawn by `SvgPlot` instead.
* Compiler error messages for cells that end in an unfinished expression can mention the generated `return`.
* Results are only as good as the alpha library.

## Shared state between cells

A cell sees the top-level variables and local functions of the cells above it, as they were the last time those
cells ran successfully (the symbol table shows them). Rules: later cells override earlier ones; a name a cell
declares itself shadows the inherited one; assignments to an inherited variable stay local to the cell; a failed or
never-run cell contributes nothing and does not disturb the others. Changing a cell does not re-run the cells below it:
run them again to pick up the change (they stay stale until then).

## Engine worker, time budget and Stop

The engine runs in a Web Worker of its own (`src/AxiomPlayground.Worker`, a second .NET runtime with its own `dotnet.js`
and wasm files; `worker/worker.js` is its script). The page (`src/AxiomPlayground.Web`) keeps only the DTOs of
`AxiomPlayground.Engine/Protocol.cs` (JSON, one request at a time through `PlaygroundClient`). The whole session lives in
the worker: the cells' results with their live objects (the formula line uses the expression-valued symbols), keyed by
stable cell ids in notebook order (`PlaygroundSession`).

Stop terminates the worker, so a runaway loop, deep recursion or a long library call stops at once, including code that
never polls. The page then starts a new worker and replays the cells whose last run succeeded (`CellLedger`), in notebook
order and with the source of that last run; a request made meanwhile waits for the replay. Cells that failed or were
stopped contribute nothing, as before. Runs have a soft time budget of 10 s (`RunBudget.DefaultLimit`): code that polls
`CheckBudget()` in its loops (inserted into every loop of a cell) ends at the budget; a run that exceeds the budget while
inside a library call is reported after it returns.

Warm-up: once the runtime is up and no request waits, the worker loads the documentation index, binds the symbols of
the references for the editor assistance and compiles one small cell (`WarmUp`), so that the first completion and the
first run do not wait for this. It goes in short steps: a request posted meanwhile runs after the step in progress and
before the next one. The warm-up cell is not part of the session.

Engine worker files: `publish` builds the worker and copies its script and runtime to `wwwroot/worker/` (the nested build
output of `AxiomPlayground.Worker`). `tools/Stamp` then moves the runtime into the page's `_framework`, so that equal
assemblies are one file, loaded once; the engine keeps its own `dotnet.engine.<hash>.js` with its boot configuration.
`worker.js` names that file and the documentation index by hash, and the page asks for `worker.js` by its hash: a page
never starts the engine of another version. Import maps do not apply in workers, so the worker and the page use relative
URLs only (resolved against `<base href>`). A `dotnet run` without a publish has no worker folder: the notebook and the
formula line report the missing engine.

## Next

* Domains and guards in the symbol table (it lists names, types and values only), embeddable "try it" links for the AxiomSharp docs.
* Infinite products of factors other than rational functions, and parameters in infinite products (they need library support).
* Trimming once the library is trim-safe.

## License

MIT, see [LICENSE](LICENSE). The typeface Familjen Grotesk under `wwwroot/fonts` is licensed under the SIL Open Font License 1.1
(`OFL.txt` next to it). KaTeX under `wwwroot/lib/katex` and CodeMirror under `wwwroot/lib/codemirror` keep their own
MIT licenses. The AxiomSharp library that the
playground runs has its own license (Business Source License 1.1, see the library repository).
