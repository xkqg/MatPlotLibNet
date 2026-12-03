# MatPlotLibNet.Web

One package for a web app that shows charts. It holds no code of its own; it brings the three packages a Blazor or ASP.NET Core app
needs, at one version, so you add one line instead of three and the versions cannot drift apart:

- `MatPlotLibNet`, the charting core;
- `MatPlotLibNet.AspNetCore`, the SignalR hub and the REST endpoints;
- `MatPlotLibNet.Blazor`, `<MplChart>` and `<MplLiveChart>`.

## Start a web app with a chart

**1. Add the package.**

```bash
dotnet add package MatPlotLibNet.Web
```

**2. Register the server side and map the hub.** This is what lets a chart reach every viewer that has it open. In `Program.cs`:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMatPlotLibNetSignalR();

var app = builder.Build();

app.MapChartHub();

app.Run();
```

**3. Put a chart on a page.** In a Blazor app, add `@using MatPlotLibNet`, `@using MatPlotLibNet.Blazor` and
`@using MatPlotLibNet.Models` to `_Imports.razor`, then:

```razor
@page "/"

<MplChart Figure="@_figure" CssClass="my-chart" />

@code {
    private readonly Figure _figure = Plt.Create()
        .WithTitle("Squares")
        .Plot([0.0, 1, 2, 3, 4, 5, 6], [0.0, 1, 4, 9, 16, 25, 36])
        .Build();
}
```

Run it and the page shows the squares of 0 to 6 as a line:

![A line chart titled Squares, climbing from 0 at the left to 36 at the right](https://raw.githubusercontent.com/xkqg/MatPlotLibNet/main/images/starter_squares.png)

To change that chart for every viewer while the page is open, use
`<MplLiveChart>` and publish a new picture; the [AspNetCore page](https://github.com/xkqg/MatPlotLibNet/blob/main/Src/MatPlotLibNet.AspNetCore/README.md)
and the [Blazor page](https://github.com/xkqg/MatPlotLibNet/blob/main/Src/MatPlotLibNet.Blazor/README.md) show how.

## What is not in it

PNG, PDF and GIF are not in it. `MatPlotLibNet.Skia` writes them, and once it is loaded the library's text is drawn as outlines, so a
project that wants those formats adds `MatPlotLibNet.Skia` itself. A React, Vue or Angular front end takes the npm package of its
framework, which this package does not carry.

See the [package map](https://github.com/xkqg/MatPlotLibNet/wiki/Package-Map) for what each of the packages does.
