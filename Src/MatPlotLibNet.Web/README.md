# MatPlotLibNet.Web

One package for a web app that shows charts. It holds no code of its own; it brings the three packages a Blazor or ASP.NET Core app
needs, at one version:

- `MatPlotLibNet`, the charting core;
- `MatPlotLibNet.AspNetCore`, the SignalR hub and the REST endpoints;
- `MatPlotLibNet.Blazor`, `<MplChart>` and `<MplLiveChart>`.

```bash
dotnet add package MatPlotLibNet.Web
```

Register the server side once and map the hub, and the Blazor components connect to it:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMatPlotLibNetSignalR();

var app = builder.Build();

app.MapChartHub();

app.Run();
```

PNG, PDF and GIF are not in it. `MatPlotLibNet.Skia` writes them, and once it is loaded the library's text is drawn as outlines, so a
project that wants those formats adds `MatPlotLibNet.Skia` itself. A React, Vue or Angular front end takes the npm package of its
framework, which this package does not carry.

See the [package map](https://github.com/xkqg/MatPlotLibNet/wiki/Package-Map) for what each of the packages does.
