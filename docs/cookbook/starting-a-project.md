---
title: "Start a C# chart project with dotnet new"
description: "Install the MatPlotLibNet project templates and start a console program, a WPF window, a Blazor page or a live Blazor chart that builds as it is."
---

# Starting a project

> **Install:** `dotnet new install MatPlotLibNet.Templates`

A template writes a small project that already draws a chart, with the packages it needs and the one line that connects them. Install the
templates once; every project after that is one command:

```bash
dotnet new install MatPlotLibNet.Templates
dotnet new mpl-console -n MyChart
```

The name after `-n` is the name of the project and of its folder. A name with hyphens in it, such as `my-chart`, works too.

| You want | Run | What you get |
|---|---|---|
| A picture as PNG, PDF or GIF | `dotnet new mpl-console` | A console program that saves `chart.svg` and `chart.png` |
| A chart in a WPF window | `dotnet new mpl-wpf` | A window with an interactive chart in it (Windows only) |
| A chart on a Blazor page | `dotnet new mpl-blazor` | A page with a chart on it, drawn as SVG on the server |
| A live chart that every viewer sees | `dotnet new mpl-blazor-live` | A page whose chart moves as data arrives, in every window that has the page open |

Each project restores and builds as it is. Run it from its folder with `dotnet run`.

## A console program: `mpl-console`

The program draws one chart and saves it twice. The file name says the format:

```csharp
using MatPlotLibNet;

double[] x = [0, 1, 2, 3, 4, 5, 6];
double[] y = [0, 1, 4, 9, 16, 25, 36];

var chart = Plt.Create().WithTitle("Squares").Plot(x, y);

chart.Save("chart.svg");
chart.Save("chart.png");
```

SVG needs only the `MatPlotLibNet` package. The project also references `MatPlotLibNet.Skia`, which writes PNG, PDF and GIF, and the
code never names it: `Save` finds the package by itself. Remove the reference and `Save("chart.png")` says which package to add.

## A WPF window: `mpl-wpf`

The window holds one `MplChartControl` and gives it a figure when it opens. Pan with a drag, zoom with the wheel, and press the Home key
to go back to where the chart started. The project targets Windows 10 version 2004 or later, which the WPF package requires.

## A Blazor page: `mpl-blazor`

The page draws the chart on the server as an SVG, so it needs no script and no connection. It is the page to start from when the chart
does not change while the page is open.

## A live Blazor chart: `mpl-blazor-live`

The project registers one chart when the application starts, appends a point to it every tenth of a second, and shows it with
`MplLiveChart`. Every window that opens the page sees the same chart move. The line the page depends on is `app.MapChartHub()`: it maps
the hub the chart connects to, and a page that connects to a server without it is refused with `MPL0027`, which names the address it
tried and that call. Replace the body of the feed with a read of your own data.

## What the templates do not do

A template is a starting point and nothing it writes is hidden: every file is yours to change. The templates name the packages at the
release they were made for, so install the templates of the release whose packages you want. See [Diagnostics](diagnostics.md) for
what a chart says when it cannot draw what it was given.
