# MatPlotLibNet.Templates

Project templates for [MatPlotLibNet](https://github.com/xkqg/MatPlotLibNet), installed with `dotnet new install MatPlotLibNet.Templates`.
Each one writes a small project that restores, builds and draws a chart as it is.

```
dotnet new install MatPlotLibNet.Templates
dotnet new mpl-console -n MyChart
```

| Template | What it writes |
|---|---|
| `dotnet new mpl-console` | A console program that saves `chart.svg` and `chart.png`. The project references `MatPlotLibNet.Skia`, which writes the PNG, and the code never names it |
| `dotnet new mpl-wpf` | A WPF window with an interactive `MplChartControl` (Windows only) |
| `dotnet new mpl-blazor` | A Blazor page with an `MplChart` on it, drawn as SVG on the server |
| `dotnet new mpl-blazor-live` | A Blazor page with a live chart: the project registers one chart, maps the hub with `app.MapChartHub()` and appends a point every tenth of a second, so every window that has the page open sees the chart move |

The console project also names the two native libraries the PNG needs on Linux (the packages bring none there); the system packages `libfontconfig1` and `libfreetype6` have to be installed beside them.
The projects name the MatPlotLibNet packages at the release of the templates, so install the templates of the release whose packages you want.
The cookbook page [Starting a project](https://xkqg.github.io/MatPlotLibNet/cookbook/starting-a-project.html) has the rest.
