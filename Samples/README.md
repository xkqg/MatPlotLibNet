# MatPlotLibNet Samples

Runnable sample projects that demonstrate the MatPlotLibNet charting library. All samples use `<ProjectReference>` to build from source, so no NuGet packages are required.

> **Browser interactions are automatic.** Calling `FigureBuilder.WithBrowserInteraction()`
> (or, in WPF/Avalonia/Uno, ticking the **Interactive** checkbox) enables every interaction
> the chart needs at once: pan/zoom, **legend toggle + press-and-hold legend drag**,
> treemap drilldown, sankey hover, 3D rotation, rich tooltips,
> highlight, brush selection. The library detects which scripts each chart needs and
> emits only those. There is no per-feature toggle for the user to manage. (A native control's `ControllerFactory` can still change which gestures it has; see [Interactive Controls](https://github.com/xkqg/MatPlotLibNet/wiki/Interactive-Controls).)

## Playground

A Blazor WebAssembly interactive explorer with 22 example charts, among them a Pareto chart drawn by one call. You can flip themes, toggle series styling, and copy the generated C# to paste into your own project. It is also hosted live at [xkqg.github.io/MatPlotLibNet/playground](https://xkqg.github.io/MatPlotLibNet/playground/).

```
dotnet run --project MatPlotLibNet.Playground
```

Browse to <http://localhost:5000>. The `<base href="/">` setting in `wwwroot/index.html` is auto-detected for localhost; the GitHub Pages deploy uses the `/MatPlotLibNet/playground/` subpath.

## Console

A console app that creates every sample image shipped with the wiki and cookbook: 112 SVG/PNG pairs covering every chart family, the charts drawn by one call (Pareto, lollipop, dumbbell, slope graph, dot plot, parallel coordinates, Marimekko, ridgeline, Q-Q plot and probability plot, Kaplan-Meier with its risk table, bump chart, control chart and X-bar chart, stream graph, calendar heatmap and spy plot) among them, a volume profile with an anchored VWAP, a colour bar under a log normaliser, a Likert chart of bars stacked on both sides of zero, a wind rose stacked by speed, a filled contour cut to a window, a stack plot with named layers and the maps (a choropleth, bubbles, flows, a cartogram and a Dorling map) too, a waffle chart, a calendar of events, Point and Figure, Renko and Kagi charts, fills that fade, a connected scatter, a range frame, an icicle chart, an arc diagram, a stem-and-leaf plot, a waterfall with targets and the waterfall the fidelity suite compares with matplotlib, a word cloud, a chord diagram, a ternary plot, a Piper diagram, linked selection, a streaming on-balance volume under candles, a rolling transfer entropy, and one SVG that steps through the frames of an animation (`wave_steps.svg`, which has no PNG beside it), plus the package icon at the repository root and the documentation site's 1200x630 link preview card. It is also the generator for the Sankey / Treemap / 3D / MathText / Geo gallery.

```
dotnet run --project MatPlotLibNet.Samples.Console
```

Output goes to the `images/` directory at the repository root (set `MPL_SAMPLES_OUT` to a folder and it writes there instead: its `images/` folder, and the package icon beside it, which is how a test draws every picture without touching the repository's). Re-run it whenever a rendering change would alter committed sample output, and run it twice: two runs write the same bytes, so a file that differs between them is a defect to find, not a new picture. Run the program from the build folder or from a copy of it elsewhere: the working directory plays no part (the output folder is found from the executable's location, and no font is looked up relative to it). Nor does the machine's set of fonts: every sample draws its text in the default family `sans-serif` or in DejaVu Sans by name, and both are the DejaVu Sans that ships inside `MatPlotLibNet.Skia`. Commit only the files that changed. The program also draws the pictures the wiki shows that no sample draws (`WikiPictures.cs`: the gallery tiles, the control room and the picture of each Examples block); the wiki keeps a copy of every picture, and the wiki suite fails while a copy is older than the one drawn here.

## Blazor

A Blazor Server app with static and real-time charts.

```
dotnet run --project MatPlotLibNet.Samples.Blazor
```

- `/` — a static bar chart and a scatter plot using the `MatPlotLibNet.Blazor` control
- `/live` — a real-time chart that updates every 3 seconds via SignalR

## Control room

This sample stands on its own because it is not an example of a control. It is a reference implementation of a complete screen. It has its own domain (a hierarchy of bus, process and lane; alarm conditioning; a staleness clock) and a simulated federation that keeps running whether or not a browser is connected.

```
dotnet run --project MatPlotLibNet.Samples.ControlRoom
```

The sample runs a simulated 15-bus federation on `Plt.OpsDashboard()`. The KPI tiles carry no colour until something needs attention. Each tile is handed an `OpsCondition` — how bad the reading is, and whether it can be believed — and works out its own colour and pattern from it; the simulator decides what counts as bad, the library only draws the verdict. A tile is hatched when its source has gone silent, and hatched differently when an operator has muted it. Two rolling panels show throughput and latency percentiles over a pinned time window. The window is 1, 5 or 15 minutes, or 1 hour. The refresh setting throttles the charts only; the tiles never slow down.

**Navigation descends the hierarchy.** The screen goes from fleet to bus to process to lanes. Nothing is replaced on the way down: the level you leave becomes a rail on the left, still coloured. A sibling is one click away, and you always keep sight of what stands next to the item you are reading.

There are two click gestures, and the screen needs both. Clicking a **block** is a drill-down: it goes one level down the hierarchy. Clicking the **max** or the **min** in the strip is a drill-through: it leaves the aggregate and opens the member that produced that value (the *exemplar*). The drill-through is what makes an aggregate worth clicking. At the bottom level neither click opens anything, because there is nothing below.

A block has one size at every level and at every count. It occupies a fixed track, never a fraction of the row. Two buses are two blocks with an empty row beside them; the empty space is itself information, because it shows that there are only two. Lanes are rows rather than cards, because they are the bottom level and they answer a different question. A bus and a process show how hard they are working. A lane shows whether it is keeping up, so it carries backlog, latency and errors instead.

The whole navigation state is in the URL (`?bus=`, `?process=`). It survives every redraw. Every block is an anchor, so the descent is reachable from the keyboard. The URL can be pasted to a colleague during an incident.

**Alarms have a lifecycle.** The Alarms tile opens a panel that lists the same alarms the tile counts. A condition raises an alarm. The operator's one action is **ack**. An acked alarm is marked as seen but not removed, and the card still counts it as `firing · N acked`. Only the clearing of the condition resolves the alarm. Acking must never make the dashboard look calmer on its own.

## WPF

A native WPF window with `MplChartControl` (Windows). It uses `MatPlotLibNet.Wpf`. The **Replay timeline…** button opens a second window: three stacked state timelines on one time axis, a clock standing in for a video, a click on an event that seeks to it, drag to pan, scroll to zoom, and buttons that set the visible range from code. Its walkthrough is the cookbook page [State timeline in WPF](https://xkqg.github.io/MatPlotLibNet/cookbook/wpf-timeline.html).

```
dotnet run --project MatPlotLibNet.Samples.Wpf
```

Four chart-type buttons (Line / Bar / Scatter / 3D Surface) swap the bound `Figure` at runtime. The **Interactive** checkbox toggles `IsInteractive`, so you can compare passive behaviour with pan/zoom/3D-rotate behaviour on the same figure.

## Avalonia

An Avalonia native control (Windows / macOS / Linux). It uses `MatPlotLibNet.Avalonia`.

```
dotnet run --project MatPlotLibNet.Samples.Avalonia
```

The sample demonstrates the `FigureControl` XAML element, theme switching, and runtime figure mutation.

## Uno

Uno Platform on its Skia renderer, hosted in a WPF window (`Uno.WinUI.Skia.Wpf`). It uses `MatPlotLibNet.Uno`.

```
dotnet run --project MatPlotLibNet.Samples.Uno
```

The sample uses a Skia head rather than a WinUI head. `MatPlotLibNet.Uno` draws on Uno's Skia backend, and `SKCanvasElement` exists only there. A WinUI head cannot load the library at all: its `Uno.UI` reference has no WinUI facade, and the build stops with *"Type universe cannot resolve assembly: Uno.UI, Version=255.255.255.255"*. The App and the page are Uno XAML, declared as `UnoApplicationDefinition` / `UnoPage` items. Uno's generator reads those items directly. WPF's own markup compiler in the same project never sees them, in a real build or in a design-time build.

## ASP.NET Core

A server-side figure registry and a SignalR hub. Charts render on the server and stream SVG updates to connected clients (Blazor / Angular / React / Vue).

```
dotnet run --project MatPlotLibNet.Samples.AspNetCore
```

- Figure registry pattern — register a figure once, mutate it, and clients receive live updates
- `WithServerInteraction(chartId, configure)` wires pan/zoom/reset/legend-toggle through the hub

## Web API

An ASP.NET Core minimal API with REST endpoints and a SignalR hub. It is aimed at non-.NET frontends.

```
dotnet run --project MatPlotLibNet.Samples.WebApi
```

- `GET /api/chart/sales` — chart as JSON
- `GET /api/chart/sales.svg` — chart as SVG
- `GET /api/chart/sales.table` — the same chart as an HTML data table, for a reader who cannot use the SVG
- `GET /api/chart/international.svg` — a chart with an Arabic title and a Hebrew legend entry, rendered without the Skia package. The SVG carries `<text>` with `direction="rtl"`, and the browser shapes the text.
- `/charts-hub` — SignalR hub (subscribe to `sensor-1` for live updates)

## GraphQL

A HotChocolate GraphQL server with queries and subscriptions.

```
dotnet run --project MatPlotLibNet.Samples.GraphQL
```

- `/graphql` — BananaCakePop playground
- Query: `{ chartSvg(chartId: "demo") }`
- Query: `{ chartDataTable(chartId: "demo") }` — the same chart as an HTML data table
- Subscription: `subscription { onChartSvgUpdated(chartId: "live-sensor") }`

## Packages without dedicated sample projects

These NuGet packages have no sample project of their own; what each one adds is shown by the line below and the page it names:

| Package | How to try it today |
|---|---|
| `MatPlotLibNet.Maui` | Add `<mpl:FigureView Figure="{Binding Figure}" />` in a MAUI page |
| `MatPlotLibNet.DataFrame` | `df.Line(x, y)`, `df.Scatter(x, y)` and `df.Hist(column)` extensions on `Microsoft.Data.Analysis.DataFrame` — covered in the DataFrame cookbook page |
| `MatPlotLibNet.Skia` | `SkiaTransform` renders to `SKBitmap`; see unit tests in [`Tst/MatPlotLibNet.Skia/`](https://github.com/xkqg/MatPlotLibNet/tree/main/Tst/MatPlotLibNet.Skia) |
| `MatPlotLibNet.Geo` | `ax.WithProjection(GeoProjection.Robinson)` (any of 13), then the layers `Land`, `Ocean`, `Coastlines`, `Borders`, `Choropleth`, `Bubbles`, `Flows`, `Cartogram`, `ContiguousCartogram` and `Dorling`; the console sample draws the maps, and the [geographic cookbook page](../docs/cookbook/geographic.md) shows each |
| `MatPlotLibNet.Notebooks` | Polyglot Notebooks: `#r "nuget: MatPlotLibNet.Notebooks"`, then any `.ToSvg()` renders inline |
| `MatPlotLibNet.Interactive` | .NET Interactive kernel extension; same inline rendering as Notebooks |
| `MatPlotLibNet.Mcp` | Point an MCP host at it (`dnx MatPlotLibNet.Mcp`) and ask the model for a chart; see the [MCP cookbook page](../docs/cookbook/mcp.md) |

The patterns above and the cookbook pages are the reference for these packages.

## Note

All samples use `<ProjectReference>` to build from source. No NuGet packages are required, and changes to `Src/` propagate immediately.
