# MatPlotLibNet.Blazor

A chart on a Blazor page. You put one component on the page and hand it a figure; the server draws the chart as SVG, so the page
needs no JavaScript. The same components can also keep a chart live for every viewer, and since **v1.2.0** the interaction runs in
both directions: zoom, pan, reset and legend-toggle events travel from the browser back to the .NET server, which updates the
authoritative `Figure` and streams the new SVG back.

## Start a page with a chart

The quickest way is the project template, which makes a Blazor app with a chart on its home page:

```bash
dotnet new install MatPlotLibNet.Templates
dotnet new mpl-blazor -n MyChart
cd MyChart
dotnet run
```

To add a chart to a Blazor app you have, three steps.

**1. Add the packages.** `MatPlotLibNet` draws the figure and this package shows it:

```bash
dotnet add package MatPlotLibNet
dotnet add package MatPlotLibNet.Blazor
```

**2. Say where the components are.** Add these lines to the app's `_Imports.razor`, so every page can write `MplChart`:

```razor
@using MatPlotLibNet
@using MatPlotLibNet.Blazor
@using MatPlotLibNet.Models
```

**3. Put the chart on a page.** Make the figure once and give it to the component:

```razor
@page "/"

<h1>My chart</h1>

<MplChart Figure="@_figure" CssClass="my-chart" />

@code {
    // The squares of 0 to 6, drawn as SVG on the server.
    private readonly Figure _figure = Plt.Create()
        .WithTitle("Squares")
        .Plot([0.0, 1, 2, 3, 4, 5, 6], [0.0, 1, 4, 9, 16, 25, 36])
        .Build();
}
```

Run it and the page shows the squares of 0 to 6 as a line:

![A line chart titled Squares, climbing from 0 at the left to 36 at the right](https://raw.githubusercontent.com/xkqg/MatPlotLibNet/main/images/starter_squares.png)

A chart that has to follow data as it arrives, or that every viewer
sees alike, is the next step: see the live chart below.

## Components

### MplChart — static chart

```razor
@using MatPlotLibNet
@using MatPlotLibNet.Blazor

<MplChart Figure="@_figure" CssClass="my-chart" />

@code {
    private Figure _figure = Plt.Create()
        .WithTitle("Sales")
        .Bar(["Q1", "Q2", "Q3"], [100, 200, 150])
        .Build();
}
```

### MplLiveChart — one-way server push via SignalR

```razor
<MplLiveChart ChartId="dashboard-1"
              HubUrl="/charts-hub"
              CssClass="live-chart" />
```

The component connects to a `ChartHub` endpoint, which the server maps with `app.MapChartHub()` at the path the component's `HubUrl` names (`/charts-hub` when neither names one); a server that answers there without the hub is said as the diagnostic `MPL0016` with the words of `MPL0027`, which name the address and that call. It updates automatically when the server calls `IChartPublisher.PublishSvgAsync` for this chart id. When the figure has `.WithServerInteraction(...)` the component also sends the viewer's gestures: it hands the script inside the SVG the connection its client holds, so the page needs no JavaScript and sets no `window.__mpl_signalr_connection`, and a redraw that arrives in the middle of a drag is mounted when the chart is idle.

### Bidirectional interaction (v1.2.0)

Add `.WithServerInteraction(...)` on the figure builder to send browser interaction to the server. The dispatcher script embedded in the SVG invokes the hub's `OnZoom`, `OnPan`, `OnReset` and `OnLegendToggle` methods. The server then updates the registered figure and publishes the new SVG through the same fan-out path that `MplLiveChart` already listens on.

For client-side-only interaction (no server round-trip), use `.WithBrowserInteraction()` instead. It switches on pan and zoom, **legend toggle (click) and legend drag (press-and-hold to reposition; v1.7.2)**, treemap drilldown, sankey hover, 3D rotation, rich tooltips, highlight and brush selection, all automatically. The library detects which scripts are relevant per chart and emits only those.

The chart is made once and registered where the application starts, not in the page: a page that registered it under one id
would take the chart from the window that opened the page before, and closing either window would end it for the other.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMatPlotLibNetSignalR();

double[] xs = [0.0, 1.0, 2.0, 3.0], ys = [0.0, 1.0, 0.5, 0.8];
var figure = Plt.Create()
    .WithTitle("Damped sine — server-authoritative")
    .Plot(xs, ys)
    .WithServerInteraction("blazor-interactive", i => i.All())
    .Build();
builder.Services.AddSingleton(figure);

var app = builder.Build();
app.Services.GetRequiredService<FigureRegistry>().Register("blazor-interactive", figure);
app.MapChartHub();
```

```razor
@page "/interactive"
@inject Figure Chart

<MplLiveChart ChartId="blazor-interactive" InitialFigure="Chart" />
```

`InitialFigure` draws the chart before the connection is made; the hub sends the whole picture at the first change after that.

`MplLiveChart` mounts the picture so its script runs, hands the script the connection its client holds and holds a redraw back during
a gesture, so the page writes no JavaScript; two of them on one page each wire their own chart. `FigureRegistry.Register` installs a
background reader task for each chart, so the hub method returns in microseconds and the rendering happens asynchronously, off the
request thread.

A runnable version ships in [`Samples/MatPlotLibNet.Samples.Blazor/Components/Pages/Interactive.razor`](https://github.com/xkqg/MatPlotLibNet/blob/main/Samples/MatPlotLibNet.Samples.Blazor/Components/Pages/Interactive.razor), on route `/interactive`; it is one `MplLiveChart`.

`ChartSubscriptionClient` (and with it `MplLiveChart`) subscribes with `SubscribeToParts`: the server sends a chart's whole
document once and afterwards only the parts that changed, which the client puts in place in the last whole document before it
hands your component the SVG, so a component always gets the whole picture, as `ToSvg` writes it. A page of your own, as above,
can keep `Subscribe`: it is sent the whole SVG each time the chart changed, and nothing while it does not.

### Extension method

```razor
@((MarkupString)figure.ToMarkupString())
```

`ToMarkupString()` converts a `Figure` to an SVG `MarkupString` for direct rendering.

## Dependencies

- `MatPlotLibNet` (core)
- `MatPlotLibNet.AspNetCore` (for the bidirectional path; it needs `FigureRegistry` and `ChartHub`)
- `Microsoft.AspNetCore.SignalR.Client`

## License

[MIT](https://github.com/xkqg/MatPlotLibNet/blob/main/LICENSE) — Copyright (c) 2026 H.P. Gansevoort
