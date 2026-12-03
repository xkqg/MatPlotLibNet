# @matplotlibnet/vue

A chart in a Vue 3 app. The chart is drawn by a .NET server and the component shows it as SVG, so the browser needs no charting code of
its own. Real-time updates over SignalR are optional.

## Start a page with a chart

The component asks a server for the picture, so there are two sides: a .NET server that draws the chart, and the Vue page that shows
it.

**1. The server.** Add the [MatPlotLibNet.AspNetCore](https://github.com/xkqg/MatPlotLibNet/blob/main/Src/MatPlotLibNet.AspNetCore/README.md)
package to an ASP.NET Core app and give the chart an address (`BuildChart` is your method that returns the figure):

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMatPlotLibNetSignalR();

var app = builder.Build();

app.MapChartSvgEndpoint("/api/chart.svg", ctx => BuildChart());

app.Run();
```

**2. The Vue app.** Add the package:

```
npm install @matplotlibnet/vue @microsoft/signalr
```

**3. The page.** Put the component where the chart goes and point it at that address:

```vue
<MplChart chartUrl="/api/chart.svg" cssClass="my-chart" />
```

Open the page and the chart is there. The sections below show the components one by one.

## Installation

```
npm install @matplotlibnet/vue @microsoft/signalr
```

## Components

### MplChart -- static chart

Fetches SVG from a MatPlotLibNet.AspNetCore endpoint and renders it inline.

```vue
<MplChart chartUrl="/api/chart.svg" cssClass="my-chart" />
```

### MplLiveChart -- real-time updates via SignalR

Connects to a ChartHub and updates automatically when the server pushes new data.

```vue
<MplLiveChart chartId="sensor-1" hubUrl="/charts-hub" cssClass="live" />
```

## Composables

### useMplChart

```typescript
import { useMplChart } from '@matplotlibnet/vue';

const { svgContent, loading, error } = useMplChart('/api/chart.svg');
// or with a reactive ref:
const url = ref('/api/chart.svg');
const { svgContent } = useMplChart(url);
```

### useMplLiveChart

```typescript
import { useMplLiveChart } from '@matplotlibnet/vue';

const { svgContent, isConnected } = useMplLiveChart('sensor-1', '/charts-hub');
```

### ChartSubscriptionClient -- low-level SignalR client

```typescript
import { ChartSubscriptionClient } from '@matplotlibnet/vue';

const client = new ChartSubscriptionClient();
client.onSvgUpdated((chartId, svg) => { ... });
await client.connect('/charts-hub');
await client.subscribe('sensor-1');
```

## Server Setup

Requires a MatPlotLibNet.AspNetCore backend:

```csharp
builder.Services.AddMatPlotLibNetSignalR();
app.MapChartHub();
app.MapChartSvgEndpoint("/api/chart.svg", ctx => BuildChart());
```

## License

[MIT](https://github.com/xkqg/MatPlotLibNet/blob/main/LICENSE) -- Copyright (c) 2026 H.P. Gansevoort
