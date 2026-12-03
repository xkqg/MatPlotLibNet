# @matplotlibnet/angular

A chart in an Angular app. The chart is drawn by a .NET server and the component shows it as SVG, so the browser needs no charting code
of its own. Real-time updates over SignalR are optional.

## Start a page with a chart

The component asks a server for the picture, so there are two sides: a .NET server that draws the chart, and the Angular page that
shows it.

**1. The server.** Add the [MatPlotLibNet.AspNetCore](https://github.com/xkqg/MatPlotLibNet/blob/main/Src/MatPlotLibNet.AspNetCore/README.md)
package to an ASP.NET Core app and give the chart an address (`BuildChart` is your method that returns the figure):

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMatPlotLibNetSignalR();

var app = builder.Build();

app.MapChartSvgEndpoint("/api/chart.svg", ctx => BuildChart());

app.Run();
```

**2. The Angular app.** Add the package:

```
npm install @matplotlibnet/angular @microsoft/signalr
```

**3. The page.** Put the component where the chart goes and point it at that address:

```html
<mpl-chart [chartUrl]="'/api/chart.svg'" [cssClass]="'my-chart'"></mpl-chart>
```

Open the page and the chart is there. The sections below show the components one by one.

## Installation

```
npm install @matplotlibnet/angular @microsoft/signalr
```

## Components

### MplChartComponent -- static chart

MplChartComponent fetches an SVG from a MatPlotLibNet.AspNetCore endpoint and renders it inline.

```html
<mpl-chart [chartUrl]="'/api/chart.svg'" [cssClass]="'my-chart'"></mpl-chart>
```

### MplLiveChartComponent -- real-time updates via SignalR

MplLiveChartComponent connects to a ChartHub and updates automatically when the server pushes new data.

```html
<mpl-live-chart [chartId]="'sensor-1'" [hubUrl]="'/charts-hub'" [cssClass]="'live'"></mpl-live-chart>
```

### ChartService -- HTTP client

```typescript
import { ChartService } from '@matplotlibnet/angular';

constructor(private chartService: ChartService) {}

this.chartService.getSvg('/api/chart.svg').subscribe(svg => { ... });
this.chartService.getJson('/api/chart').subscribe(spec => { ... });
```

### ChartSubscriptionClient -- SignalR client

This is a low-level client that mirrors the C# `IChartSubscriptionClient` interface:

```typescript
const client = new ChartSubscriptionClient();
client.onSvgUpdated((chartId, svg) => { ... });
await client.connect('/charts-hub');
await client.subscribe('sensor-1');
```

## Server Setup

The package needs a MatPlotLibNet.AspNetCore backend:

```csharp
builder.Services.AddMatPlotLibNetSignalR();
app.MapChartHub();
app.MapChartSvgEndpoint("/api/chart.svg", ctx => BuildChart());
```

## License

[MIT](https://github.com/xkqg/MatPlotLibNet/blob/main/LICENSE) -- Copyright (c) 2026 H.P. Gansevoort
