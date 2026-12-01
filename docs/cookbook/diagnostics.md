---
title: "Chart diagnostics in C#: what MatPlotLibNet skipped, refused, and why"
description: "Listen to what a C# chart skipped instead of throwing, and look up each message by its id: the part of the library that says it and the words it says."
---

# Diagnostics

> **Install:** `dotnet add package MatPlotLibNet`

Some input cannot be drawn as it was given: a linked axis whose transform cannot show the range of its primary, a kind of series
a newer release wrote. The library draws the rest and says what it left out through one process-wide event,
`ChartDiagnostics.Emitted`, so nothing throws while a chart is drawn. A call that cannot be done at all is refused with an
exception instead.

## Listening

A diagnostic carries the name of the part that said it (`Source`), the message, the exception that caused it when one did, and the
id of its reason (`Id`), which stays the same when the wording of a message is improved, so a handler can tell one reason from
another without reading the text:

```csharp
using MatPlotLibNet;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Models;

void Report(ChartDiagnostic diagnostic) =>
    Console.Error.WriteLine($"{diagnostic.Id} {diagnostic.Source}: {diagnostic.Message}");

ChartDiagnostics.Emitted += Report;
try
{
    Plt.Create()
        .AddSubPlot(1, 1, 1, ax => ax
            .Plot([-1.0, 0, 1], [1.0, 2, 3])
            .SetXLim(-1, 1)
            .WithAddBottomXAxis(period => period.Link(AxisTransform.Reciprocal())))
        .Save("reciprocal_across_zero.svg");
}
finally
{
    ChartDiagnostics.Emitted -= Report;
}
```

The reciprocal cannot show a range that crosses 0, so the linked axis draws no ticks, the rest of the chart is written, and the
handler prints the message of `MPL0001`. The event is static, so unsubscribe when you are done, as the `finally` above does. A
handler that throws stops neither the other handlers nor the draw.

A diagnostic you make yourself with its constructor has no id: `Id` is `null`.

## Refusals

A refusal of a reason in the table is an `InvalidOperationException` whose message is the reason's text and whose `HelpLink`
holds the same id, so the id can be looked up here whichever way the reason reached you. A call that threw an exception of its own
for the case before it had a reason keeps that type, so a `catch` written for it still catches it (`MPL0027`, an
`HttpRequestException`; `MPL0028`, an `ArgumentException`).

`Save(path)` is the call refused most: it picks the format from the extension and writes a file only in a format it can write.

| Extension | Written by | Without it |
|---|---|---|
| `.svg`, `.json` | MatPlotLibNet | never refused |
| `.png`, `.pdf` | MatPlotLibNet.Skia | `MPL0021` |
| `.gif` | no figure: an animation, `SaveGif` of its builder | `MPL0022` |
| any other | nothing, unless you register a transform for it | `MPL0026` |

A program that references `MatPlotLibNet.Skia` needs no setup: the first `.png` or `.pdf` save loads the package by its name, and
the package registers its exporters as it loads, so the program calls none of its members. Trimming can drop a package the program
uses no member of: a program published trimmed roots it (`<TrimmerRootAssembly Include="MatPlotLibNet.Skia" />`). A path with no
extension gets `.svg` added, and an extension you register a transform for with `FigureExtensions.RegisterTransform` is written by
it. A refused save writes nothing, so a file that was there stays.

## The messages

Each row is one reason: its id, the part of the library that says it (the diagnostic's `Source`; `several` where a reason is said by more than one part, each naming itself), and its words. A number in braces
stands for a value filled in when the message is said; the lines under the table say which values they are.

| Id | Source | What it says |
|---|---|---|
| `MPL0001` | CartesianAxesRenderer | A linked {0} axis draws no ticks: its transform cannot show the primary range {1}..{2} (a reciprocal across 0, a logarithm or a power reaching below 0, or a function that is no number at an end or maps both ends to one value). |
| `MPL0002` | CartesianAxesRenderer | The primary {0} axis carries a link, which it does not draw: a link belongs to an axis that shows the primary's range in other units (the top X axis, a Y axis stacked past the primary, a linked X axis below the plot). |
| `MPL0003` | MosaicFigureBuilder | Panel '{0}' is not in the mosaic pattern "{1}" and was left out. |
| `MPL0004` | SignalREventSink | A {0} was not sent: the figure has no chart id, so no server could place it. Give the figure the id it is registered under. |
| `MPL0005` | several | {0} failed and was skipped: {1} |
| `MPL0006` | StreamingFigure | A render the streaming clock asked for threw; that frame was skipped and the clock goes on. |
| `MPL0007` | BulletGraphSeriesRenderer | Bullet graph bands are not in ascending order (band {0} threshold {1} is below band {2} threshold {3}); the bands overpaint each other and the qualitative ranges read backwards. |
| `MPL0008` | WordCloudSeries | {0} of {1} words did not fit in the plot and were not drawn, even at the smallest size: {2}{3}. |
| `MPL0009` | ChartSerializer | The '{0}' series was skipped during deserialization: its data is unreadable: {1}. |
| `MPL0010` | ChartSerializer | Unknown series discriminator '{0}' was skipped during deserialization. |
| `MPL0011` | ChartSerializer | {0} of a kind this build does not know was skipped during deserialization{1}. |
| `MPL0012` | ChartSerializer | Unknown {0} '{1}' was ignored during deserialization; the setting keeps the value it has without it. |
| `MPL0013` | ChartHub | A {0} for the chart '{1}' went nowhere: no chart is registered under that id, or it is ending. A chart takes gestures once FigureRegistry.Register (or RegisterStreaming) holds it under that id; a chart that is only published takes none. |
| `MPL0014` | ChartSubscriptionClient | Subscribing to '{0}' on the connection failed: {1} |
| `MPL0015` | ChartSubscriptionClient | Hub dispose raced during teardown and was suppressed: {0} |
| `MPL0016` | MplLiveChart | The live chart '{0}' could not connect to its hub, so it shows no updates: {1} |
| `MPL0017` | MplLiveChart | The live chart could not {0} '{1}': {2} |
| `MPL0018` | MplLiveChart | The live chart could not attach to the page, so it will not send gestures: {0} |
| `MPL0019` | SkiaFonts | Font family '{0}' ({1}, {2}) replaces the bundled face of that family. |
| `MPL0020` | SkiaFonts | Font family '{0}' is not bundled, registered or installed on this machine; '{1}' is used instead. Register the font file with SkiaFonts.Register to use it here. |
| `MPL0021` | RefusingTransform | A {0} file needs the exporters of MatPlotLibNet.Skia, which this program does not reference: add the package, and Save loads it the first time it needs it. Core writes SVG and JSON. |
| `MPL0022` | RefusingTransform | A .gif file is an animation, not a figure: build it with an AnimationBuilder and call SaveGif(path) from MatPlotLibNet.Skia. |
| `MPL0023` | Indicator | {0} was given {1} bars and needs at least {2} before it has a value on every line; a line without one is not drawn. |
| `MPL0024` | AxesBuilder | {0} changed nothing: it changes a series of kind {1}, and the axes holds none it can change (last added: {2}). |
| `MPL0025` | AxesRenderer | A {0} has no value its axes can place (each is NaN or infinite, or not above 0 on a log axis), so nothing of it is drawn. |
| `MPL0026` | RefusingTransform | A {0} file is no format Save writes: it writes {1}. Save under one of those extensions, or register a transform for {0} with FigureExtensions.RegisterTransform. |
| `MPL0027` | ChartSubscriptionClient | No chart hub is mapped at {0}: the server answered, but not as a hub. Map it on the server with app.MapChartHub(), or connect to the path it is mapped at. |
| `MPL0028` | ArrayLengthExtensions | {0} has {1} values and {2} has {3}; there must be one value of {2} for each value of {0}. |

- `MPL0001` is filled in with the axis (`Y`, `top X` or `bottom X`) and the two ends of the range the primary shows.
- `MPL0002` is filled in with the axis (`X` or `Y`).
- `MPL0003` is filled in with the panel's letter and the pattern.
- `MPL0004` is filled in with the name of the kind of event.
- `MPL0005` is filled in with what failed (`Regression fit`, `Residual fit` or `Residual range computation`) and the message of the exception; the reason is said by each of those parts, so its source is the part that said it.
- `MPL0006` has nothing filled in.
- `MPL0007` is filled in with the index and the threshold of the band that is too low, then those of the band before it.
- `MPL0008` is filled in with how many words did not fit, how many there are, the words named (the lightest first) and, when more were left out, how many more.
- `MPL0009` is filled in with the kind of the series and the reason its reader gives.
- `MPL0010` is filled in with the kind of the series (`unknown` when the document names none).
- `MPL0011` is filled in with what it is with its article (`A tick locator`, `A colour map`, ...) and what follows from the skip (`; the axis keeps its own ticks`, or nothing).
- `MPL0012` is filled in with the name of the enum and the text that names no member.
- `MPL0013` is filled in with the name of the kind of event and the chart id.
- `MPL0014` is filled in with the chart id and the message of the exception.
- `MPL0015` is filled in with the message of the exception.
- `MPL0016` is filled in with the chart id and the message of the exception; when the server maps no hub, that message is the text of
  `MPL0027`, and the diagnostic's `Exception` is that refusal. The component then says nothing more: it does not attach to the page.
- `MPL0017` is filled in with what the component was doing (`watch` or `stop watching`), the chart id and the message of the exception.
- `MPL0018` is filled in with the message of the exception.
- `MPL0019` is filled in with the family, the weight and the slant.
- `MPL0020` is filled in with the family asked for and the family used instead.
- `MPL0021` is filled in with the extension (`.png` or `.pdf`); a refusal, so the text is the message of an `InvalidOperationException` whose `HelpLink` is the id.
  The save looked for the package by its name and the program does not reference it.
- `MPL0022` is filled in with nothing; a refusal, as `MPL0021`.
- `MPL0023` is filled in with the kind of the indicator (`Sma`, `Macd`, ...), the bars it was given and the fewest it needs; it is
  said once each time an indicator is placed on an axes, whether by its verb (`.Sma(20)`) or by `AddIndicator`.
- `MPL0024` is filled in with the verb (`WithBarLabels`, `WithDownsampling`, `WithColorMap` or `WithNormalizer`), the kind of series it
  changes (`BarSeries`, `XYSeries`, `IColormappable` or `INormalizable`) and the kind of the series added last (`none` when the axes
  holds none). The verb leaves the chart as it was.
- `MPL0025` is filled in with the kind of the series (`LineSeries`, `PieSeries`, `Scatter3DSeries`, ...). It is said once each time
  the chart is drawn, for a series that holds values but none it can place, on any axes: two- or three-dimensional, polar, ternary,
  or drawn without axes (a pie, a funnel, a sparkline). A series that holds no values says nothing.
- `MPL0026` is filled in with the extension and the formats that are written (`.svg, .json, .png (with MatPlotLibNet.Skia), .pdf
  (with MatPlotLibNet.Skia)`); a refusal, as `MPL0021`.
- `MPL0027` is filled in with the address the client connected to. It refuses `ConnectAsync` of the Blazor client when the server
  answers the hub's negotiation with 404: it runs, but `app.MapChartHub()` is not called, or maps the hub at another path. The
  refusal is the `HttpRequestException` SignalR throws for it (status 404, SignalR's own exception as its `InnerException`), with
  the reason's text and the id in its `HelpLink`. The client of the npm packages refuses its `connect` with the same words, the id
  as the error's `name` and SignalR's error as its `cause`.
- `MPL0028` is filled in with the name of the array the other pairs with and its length, then the name of the other and its
  length. It refuses a call that takes two arrays that pair value by value when their lengths differ: an x and its y (`Plot`,
  `Scatter`, `Step`, `Stem`, the 3-D and the field verbs, ...), categories and their values (`Bar`, `Waffle`, `Lollipop`, ...), the
  opens and the other prices of bars (`Candlestick`, `OhlcvBars.Ohlc`, ...), the values of a group and the categories it is drawn
  over (`GroupedBar`, `Dumbbell`, ...). The refusal is an `ArgumentException` naming the second array's parameter (the one that holds
  the groups, for a group), with the id in its `HelpLink`. An array held to a count that is no array of the call (one callback per
  subplot, one edge more than the values, a setting given per point after the series was made, a row as long as the first) is refused
  in the words `Array lengths must match. Got 2 and 3.`, which name no reason.

## While the program is compiled

The package carries an analyzer, so a project that references MatPlotLibNet, directly or through another package of the library,
hears some of these reasons from the compiler, as a warning with the same id and words, before the program runs. The warning links
to this page.

`MPL0028` is said at the second array of a call whose two arrays pair, when both are written with their length in the call and the
lengths differ:

```csharp
using MatPlotLibNet;

Plt.Create().Plot([1.0, 2, 3], [1.0, 2]);       // MPL0028: x has 3 values and y has 2; there must be one value of y for each value of x.
Plt.Create().Scatter(new double[4], [1.0, 2]);  // MPL0028: x has 4 values and y has 2; there must be one value of y for each value of x.
```

A length is written by a collection expression whose every element is a value (`[1.0, 2, 3]`), by an array made with its elements
(`new double[] { 1, 2 }`, `new[] { 1.0, 2.0 }`) or by an array made with a size that is an `int` constant (`new double[3]`). An array
held in a variable, one made by a method, a collection expression with a spread (`[.. values, 4]`) or a size known only when the
program runs is not judged, so the warning stands only where the call would be refused. `Plot` and `Scatter` over dates
(`DateTime[]`) are not judged either: their x is converted to numbers before it is held to y, and the values of a group are inside the
group, not an array of the call.

`MPL0021` and `MPL0022` are said at the path of a save (`Save` of a figure, of its builder or of a mosaic) whose extension is written
in the call and is one the program cannot write, read from the same table as the save: `.png` or `.pdf` while the project does not
reference `MatPlotLibNet.Skia`, and `.gif` always.

```csharp
using MatPlotLibNet;

Plt.Create().Plot([1.0, 2], [3.0, 4]).Save("chart.png");  // MPL0021 while the project does not reference MatPlotLibNet.Skia
Plt.Create().Plot([1.0, 2], [3.0, 4]).Save("chart.gif");  // MPL0022: A .gif file is an animation, not a figure: ...
```

The extension is read from the end of the path the call writes: a constant (`"out/chart.png"`, a `const string`), the last text of
an interpolation (`$"{dir}/chart.png"`), the right side of a `+` (`dir + "/chart.png"`) or the last argument of `Path.Combine`. A path
held in a variable or made by another method is not judged. An extension the table does not hold (`.jpg`, `.webp`, ...) is not
judged either: only a transform registered while the program runs writes one, and the registration can stand in any assembly of the
program, where the compiler of this project does not see it, so a warning there could stand beside a save that works. The save
refuses it with `MPL0026` when it runs.
