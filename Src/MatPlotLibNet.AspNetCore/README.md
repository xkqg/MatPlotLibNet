# MatPlotLibNet.AspNetCore

A chart that every viewer sees, and that changes for all of them at once. This package gives an ASP.NET Core app an address for a
chart (as SVG or as JSON) and a SignalR hub that pushes a new picture to every browser that has the chart open. The
[MatPlotLibNet](https://github.com/xkqg/MatPlotLibNet) charting library draws it. Since **v1.2.0** it also accepts interaction events in the other direction. Wheel-zoom, drag-pan, reset and legend-toggle travel from the browser through `ChartHub` to a server-authoritative `Figure`. The server mutates that figure and re-publishes it automatically.

## Installation

```
dotnet add package MatPlotLibNet.AspNetCore
```

## Quick Start — static endpoints + one-way push

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMatPlotLibNetSignalR();

var app = builder.Build();

app.MapChartEndpoint("/chart", ctx => BuildChart());        // GET /chart -> JSON
app.MapChartSvgEndpoint("/chart/svg", ctx => BuildChart()); // GET /chart/svg -> SVG
app.MapChartHub();         // SignalR hub at /charts-hub

app.Run();
```

A client of the library (the Blazor component, the npm client) that connects to a server without `app.MapChartHub()` is refused with
`MPL0027`, which names the address it tried and that call.

Publish a one-way update to every subscribed client:

```csharp
app.MapPost("/update", async (IChartPublisher publisher) =>
{
    var figure = Plt.Create()
        .WithTitle("Live Data")
        .Plot(x, y)
        .Build();

    await publisher.PublishSvgAsync("dashboard-1", figure);
});
```

## Bidirectional SignalR (v1.2.0)

The server can receive zoom, pan, reset and legend-toggle events from a connected browser. It mutates the authoritative `Figure` and pushes the updated SVG back through the existing publish pipeline. One-way push leaves that loop open. With the loop closed, axis limits stay in sync with the viewer, LTTB downsampling can react to the current zoom level, and toggled series survive a reload because the server holds the model.

```csharp
using MatPlotLibNet.AspNetCore;
using MatPlotLibNet.Interaction;

// 1. Build a figure that opts into server-authoritative interaction.
var figure = Plt.Create()
    .WithTitle("Bidirectional demo")
    .Plot(xs, ys)
    .WithServerInteraction("live-1", i => i.All())   // Zoom + Pan + Reset + LegendToggle
    .Build();

figure.SubPlots[0].XAxis.Min = xs[0];
figure.SubPlots[0].XAxis.Max = xs[^1];
figure.SubPlots[0].YAxis.Min = yMin;
figure.SubPlots[0].YAxis.Max = yMax;

// 2. Register the figure with the per-chart channel-based pub/sub pipeline.
var registry = app.Services.GetRequiredService<FigureRegistry>();
registry.Register("live-1", figure);

// 3. Serve the initial SVG.
app.MapGet("/api/chart/live.svg", (ISvgRenderer svg) =>
    Results.Content(svg.Render(figure), "image/svg+xml"));

app.MapChartHub();
```

### How the round-trip works

1. The browser loads the initial SVG. Because `ServerInteraction = true`, the SVG embeds the server-interaction script. That script is a single IIFE, and it wires listeners for `wheel`, `pointerdown`, `keydown` and `click`.
2. The script finds the `HubConnection` the chart's host element carries (an `MplLiveChart` gives its chart the connection its client holds), else the one on `window.__mpl_signalr_connection`, which the host page sets. It then invokes `OnZoom`, `OnPan`, `OnReset` or `OnLegendToggle`. The payload carries the new axis limits, or the index of the toggled series.
3. `ChartHub` calls `FigureRegistry.Publish`, which writes the event to the per-chart `Channel<FigureInteractionEvent>`, and then returns. The hub method never blocks on rendering.
4. One background reader task per chart (`ChartSession`) drains the channel in order. It applies each event with `FigureInteractionEvent.ApplyTo(figure)` and calls `IChartPublisher.PublishSvgAsync` once per drained batch. Bursts therefore coalesce: 50 wheel events over one frame produce exactly one re-render. One event costs the chart only itself: an event that names a subplot the figure does not have (the figure changed after the page drew, or the index was crafted) is dropped and changes nothing, and one that throws, such as an application event that fails in its `ApplyTo` or a registered handler that fails, is counted and skipped. The reader goes on with the next event and keeps answering; only cancelling the session or closing the channel ends it.
5. `PublishSvgAsync` sends the new SVG to every subscriber of the chart's SignalR group. Several viewers of the same chart stay in sync through that existing group mechanism, and the hub stamps every event with the connection it came in on and the name the chart gave it ("Viewer 2"); `EnableViewerCursors()` shows each viewer's pointer to the others.

**The hub authorizes nothing.** Any connection can join a chart by its id and send it gestures; the name a chart gives a viewer
is a label, not a right. Protect a chart that only some users may see or change as any ASP.NET Core endpoint is protected: map
the hub in a route group that requires authorization (`app.MapGroup("/secure").RequireAuthorization().MapChartHub()`, which serves
the hub and its mount module under `/secure/charts-hub`), or set an authorization fallback policy.

### Event hierarchy (`MatPlotLibNet.Interaction` in the core package)

The events are stacked records, and each one applies itself. The hierarchy follows SOLID-OCP: to add a new interaction, add a new subclass.

```
FigureInteractionEvent           (abstract root — ChartId, AxesIndex, abstract ApplyTo)
├── AxisRangeEvent               (abstract tier-2 — sealed ApplyTo overwrites X/Y limits)
│   ├── ZoomEvent                (wheel — new absolute limits)
│   └── ResetEvent               (Home key — original limits captured at render time)
├── PanEvent                     (drag — delta translation of current limits)
└── LegendToggleEvent            (click on data-series-index — flips ChartSeries.Visible)
```

The tree shows the first events; the others (`BrushSelectEvent`, `HoverEvent`, `DataCursorEvent`, `RectangleZoomEvent`, `RowSelectionEvent` and the rest) follow the same shape. `ChartSessionOptions.Handle(IChartEventHandler)` takes one handler that receives every one of them once, with a `ChartEventContext` that names the viewer.

### `FigureBuilder.WithServerInteraction`

```csharp
figure.WithServerInteraction("chart-id", i => i
    .EnableZoom()
    .EnablePan()
    .EnableReset()
    .EnableLegendToggle());

// or:
figure.WithServerInteraction("chart-id", i => i.All());
```

Opting in sets `Figure.ChartId` and `Figure.ServerInteraction = true`. It also turns on the matching existing `EnableZoomPan` / `EnableLegendToggle` flags. `SvgTransform` then emits the server-interaction script instead of the local zoom-and-pan and legend-toggle scripts. An SVG carries one of the two scripts, never both.

### Frontend hookup

Any environment that can create a `@microsoft/signalr` `HubConnection` will work. The interaction script travels inside the SVG,
and a browser never runs a `<script>` that arrives through `innerHTML`, so mount every SVG, the first one and each update, with
`mountSvg`: it puts the markup in place, runs its scripts, hands them the connection you pass and holds a redraw back while the viewer
is in the middle of a drag. `MapChartHub` serves it next to the hub, as `/charts-hub/mount-svg.js`; the npm packages ship the same
module as `@matplotlibnet/client`.

```html
<script src="https://cdnjs.cloudflare.com/ajax/libs/microsoft-signalr/8.0.0/signalr.min.js"></script>
<script type="module">
    import { mountSvg } from '/charts-hub/mount-svg.js';

    const host = document.getElementById('chart-host');
    const conn = new signalR.HubConnectionBuilder()
        .withUrl('/charts-hub')
        .withAutomaticReconnect()
        .build();
    conn.on('UpdateChartSvg', (id, svg) => {
        if (id === 'live-1') mountSvg(host, svg, conn);
    });
    await conn.start();
    await conn.invoke('Subscribe', 'live-1');
    mountSvg(host, await (await fetch('/api/chart/live.svg')).text(), conn);
</script>
```

The script runs again on every mount and wires the new SVG; the hover tooltip and its handler on the connection are kept once per chart.

A page subscribed with `Subscribe`, as above, is sent the whole SVG each time the chart changed, and nothing while it does not.
To be sent only the parts that changed, subscribe with `SubscribeToParts` instead: the server sends the whole document once,
every drawn part in a `<g data-mpl-part="…">` group, and then `UpdateChartParts(chartId, parts)` with only what changed —
`parts.rootTag` (the root's new attributes), `parts.background`, `parts.overlay` and `parts.axes[i].markup`, each the whole
element to put in place of the part of the same `data-mpl-part` name. The Blazor client, the React, Vue and Angular packages
and the Interactive popup do this for you.

Each viewer is sent in its own turn, and a publish returns once its picture is handed to every viewer: a viewer whose network stops
holds up neither the other viewers nor the next publish, and when it reads again it is sent the newest picture, not every one it
missed, with who moved the view after that picture and never before it. On a real server, with one of two viewers' network stopped
and a frame every 20 ms, the other viewer receives 200 of 200 frames, half of them within 0.5 ms.

For Blazor, see `MplLiveChart` in `MatPlotLibNet.Blazor` and the [`Samples/MatPlotLibNet.Samples.Blazor/Components/Pages/Interactive.razor`](https://github.com/xkqg/MatPlotLibNet/blob/main/Samples/MatPlotLibNet.Samples.Blazor/Components/Pages/Interactive.razor) example.

## API reference

| Type | Description |
|------|-------------|
| `SignalRExtensions.AddMatPlotLibNetSignalR()` | Registers SignalR + renderer + `IChartPublisher` + `FigureRegistry` + `IChartSubscriptions` |
| `SignalRExtensions.MapChartHub()` | Maps the `ChartHub` SignalR endpoint |
| `MatPlotLibNetEndpoints.MapChartEndpoint(pattern, figureFactory)` | Maps a JSON chart endpoint |
| `MatPlotLibNetEndpoints.MapChartSvgEndpoint(pattern, figureFactory)` | Maps an SVG chart endpoint |
| `IChartPublisher` | Service for broadcasting chart updates (`PublishAsync`, `PublishSvgAsync`) |
| `IChartSubscriptions` | The hub's record of subscriptions per chart: `HasSubscribers(chartId)` / `Count(chartId)`. Ask it before rendering a frame that no client has subscribed to, because a SignalR group does not report how many members it has |
| `ChartHub` | SignalR hub: `Subscribe` / `Unsubscribe` / `OnZoom` / `OnPan` / `OnReset` / `OnLegendToggle` |
| `FigureRegistry` | Per-chart registry with channel-based pub/sub: `Register` / `UnregisterAsync` / `Publish` |
| `FigureBuilder.WithServerInteraction` | Fluent opt-in to bidirectional interaction |
| `ServerInteractionBuilder` | Small fluent selector: `EnableZoom`/`EnablePan`/`EnableReset`/`EnableLegendToggle`/`All` |

## Samples

- **[`Samples/MatPlotLibNet.Samples.AspNetCore`](https://github.com/xkqg/MatPlotLibNet/tree/main/Samples/MatPlotLibNet.Samples.AspNetCore)** — minimal ASP.NET Core app with a static HTML page that demonstrates the full bidirectional loop without any frontend framework. Run it with `dotnet run`, open the browser, and wheel-zoom the chart.
- **[`Samples/MatPlotLibNet.Samples.Blazor/Components/Pages/Interactive.razor`](https://github.com/xkqg/MatPlotLibNet/blob/main/Samples/MatPlotLibNet.Samples.Blazor/Components/Pages/Interactive.razor)** — Blazor equivalent at route `/interactive`.
- **[`Samples/MatPlotLibNet.Samples.ControlRoom/Components/Pages/ControlRoom.razor`](https://github.com/xkqg/MatPlotLibNet/blob/main/Samples/MatPlotLibNet.Samples.ControlRoom/Components/Pages/ControlRoom.razor)** — the control room sample: a tile row, a drill-down from fleet to bus to process to lanes, two panels that render only while a tab shows them (`IChartSubscriptions`), and latency percentiles on a log scale.

## License

[MIT](https://github.com/xkqg/MatPlotLibNet/blob/main/LICENSE) — Copyright (c) 2026 H.P. Gansevoort
