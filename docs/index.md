---
description: "MatPlotLibNet is a charting library for C# and .NET, inspired by matplotlib. Draw 91 chart types and save them as SVG, PNG, PDF or an animated GIF."
---

<script type="application/ld+json">
{"@context": "https://schema.org","@type": "SoftwareApplication","name": "MatPlotLibNet","alternateName": "matplotlib for .NET","applicationCategory": "DeveloperApplication","operatingSystem": "Windows, Linux, macOS","description": "A charting library for C# and .NET, inspired by matplotlib. Draws 91 chart types and saves them as SVG, PNG, PDF or an animated GIF from server code, with no JavaScript framework, WebView or hosted service.","url": "https://xkqg.github.io/MatPlotLibNet/","codeRepository": "https://github.com/xkqg/MatPlotLibNet","downloadUrl": "https://www.nuget.org/packages/MatPlotLibNet","programmingLanguage": "C#","license": "https://opensource.org/licenses/MIT","author": {"@type": "Person","name": "H.P. Gansevoort"},"offers": {"@type": "Offer","price": "0","priceCurrency": "EUR"}}
</script>


# MatPlotLibNet — matplotlib for .NET

**A charting library for C# and .NET 10.** It draws 91 chart types and saves them as SVG, PNG, PDF or an animated GIF, straight from your server code. It comes with 148 colormaps, 13 map projections, 30 themes, streaming, an MCP server for AI agents, and native controls for Blazor, WPF, MAUI, Avalonia and Uno. It comes as 17 NuGet packages, and it needs no JavaScript framework, no WebView and no hosted service.

Beyond the 91 chart types, 38 chart verbs draw whole charts from your data in one call, such as a Pareto chart, a ridgeline, a calendar heatmap, a control chart, a Kaplan-Meier curve, a staircase or the power spectrum of a signal. A verb adds no chart type of its own: it is built from series the library already has, so the figure still goes through JSON, the MCP server and the native controls. Shapes go onto an axes in data coordinates as matplotlib's patches do ([a rectangle, a circle, an arrow and four more](https://xkqg.github.io/MatPlotLibNet/cookbook/patches.html)), and a top, bottom or side axis can show the primary's values in another unit, as `secondary_xaxis` and `secondary_yaxis` do ([linked axes](https://xkqg.github.io/MatPlotLibNet/cookbook/linked-axes.html)).

## Quick start

```csharp
using MatPlotLibNet;
using MatPlotLibNet.Styling;

double[] x = [1, 2, 3, 4, 5];
double[] y = [2, 4, 3, 5, 1];

Plt.Create()
    .WithTitle("My First Chart")
    .WithTheme(Theme.Dark)
    .AddSubPlot(1, 1, 1, ax => ax
        .Plot(x, y, s => { s.Color = Colors.Blue; s.Label = "Data"; })
        .WithLegend())
    .Save("chart.svg");
```

## Explore

| Section | Description |
|---|---|
| [From matplotlib to C#](https://xkqg.github.io/MatPlotLibNet/cookbook/matplotlib-to-csharp.html) | Know `plt.plot` and `plt.subplots`? This is the same table in C#, call by call. |
| [Playground](https://xkqg.github.io/MatPlotLibNet/playground/) | Try charts live in the browser. Pick an example, change it and see the SVG update. |
| [Cookbook](https://xkqg.github.io/MatPlotLibNet/cookbook/) | Code examples with rendered images. Copy the code, paste it, and you get the chart. |
| [API Reference](https://xkqg.github.io/MatPlotLibNet/api/) | Full API documentation generated from XML doc comments |
| [Wiki](https://github.com/xkqg/MatPlotLibNet/wiki) | Guides, tutorials, and architecture documentation |
| [NuGet](https://www.nuget.org/packages/MatPlotLibNet) | Install via `dotnet add package MatPlotLibNet` |

## Packages

| Package | Purpose |
|---|---|
| [`MatPlotLibNet`](https://www.nuget.org/packages/MatPlotLibNet) | Core: models, fluent API, SVG rendering |
| [`MatPlotLibNet.Skia`](https://www.nuget.org/packages/MatPlotLibNet.Skia) | PNG, PDF, GIF export via SkiaSharp |
| [`MatPlotLibNet.Blazor`](https://www.nuget.org/packages/MatPlotLibNet.Blazor) | Razor components with SignalR |
| [`MatPlotLibNet.Web`](https://www.nuget.org/packages/MatPlotLibNet.Web) | A web app in one package: the core, the ASP.NET Core services and the Blazor components |
| [`MatPlotLibNet.AspNetCore`](https://www.nuget.org/packages/MatPlotLibNet.AspNetCore) | REST, a SignalR hub and `IChartPublisher` |
| [`MatPlotLibNet.Interactive`](https://www.nuget.org/packages/MatPlotLibNet.Interactive) | Browser popup — no server needed |
| [`MatPlotLibNet.GraphQL`](https://www.nuget.org/packages/MatPlotLibNet.GraphQL) | HotChocolate queries and subscriptions |
| [`MatPlotLibNet.Maui`](https://www.nuget.org/packages/MatPlotLibNet.Maui) | Native MAUI control |
| [`MatPlotLibNet.Avalonia`](https://www.nuget.org/packages/MatPlotLibNet.Avalonia) | Native Avalonia 12 control |
| [`MatPlotLibNet.Uno`](https://www.nuget.org/packages/MatPlotLibNet.Uno) | Native Uno Platform control |
| [`MatPlotLibNet.DataFrame`](https://www.nuget.org/packages/MatPlotLibNet.DataFrame) | DataFrame indicators and regression |
| [`MatPlotLibNet.Wpf`](https://www.nuget.org/packages/MatPlotLibNet.Wpf) | Native WPF chart control via SkiaSharp |
| [`MatPlotLibNet.WinForms`](https://www.nuget.org/packages/MatPlotLibNet.WinForms) | Native Windows Forms chart control via SkiaSharp |
| [`MatPlotLibNet.Geo`](https://www.nuget.org/packages/MatPlotLibNet.Geo) | 13 map projections, GeoJSON, Natural Earth 110m data |
| [`MatPlotLibNet.Mcp`](https://www.nuget.org/packages/MatPlotLibNet.Mcp) | MCP server that provides charts for an AI agent |
| [`MatPlotLibNet.Verso`](https://www.nuget.org/packages/MatPlotLibNet.Verso) | Charts inside a Verso notebook cell, drawn as SVG |
| [`MatPlotLibNet.Templates`](https://www.nuget.org/packages/MatPlotLibNet.Templates) | Project templates for `dotnet new`: `mpl-console`, `mpl-wpf`, `mpl-blazor` and `mpl-blazor-live`, each a new project that draws a chart |
| [`MatPlotLibNet.Notebooks`](https://www.nuget.org/packages/MatPlotLibNet.Notebooks) | Inline SVG in Polyglot or Jupyter notebooks. Microsoft has ended the runtime underneath it, so existing notebooks keep working and new work belongs in `MatPlotLibNet.Verso` |
