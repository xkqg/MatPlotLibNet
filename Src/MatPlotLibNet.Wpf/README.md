# MatPlotLibNet.Wpf

A chart in a WPF window. You put one control in the window, hand it a figure, and the reader can zoom with the wheel, pan with a
drag and go back to where the chart started with the Home key. It draws natively with SkiaSharp: no browser, no WebView.

## Start a window with a chart

The quickest way is the project template, which makes a window that builds and shows a chart as it is:

```bash
dotnet new install MatPlotLibNet.Templates
dotnet new mpl-wpf -n MyChart
cd MyChart
dotnet run
```

To add a chart to a project you have, three steps.

**1. Add the packages.** `MatPlotLibNet` draws the figure, this package shows it:

```bash
dotnet add package MatPlotLibNet
dotnet add package MatPlotLibNet.Wpf
```

The project must target Windows 10 version 2004 or later, because `SkiaSharp.Views.WPF` has no WPF view for an older one. A bare
`net10.0-windows` is version 7.0 and fails to restore with NU1202, so name the version in the project file:

```xml
<TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
```

**2. Put the control in the window.** `IsInteractive="True"` is what lets the reader zoom and pan:

```xml
<Window x:Class="MyChart.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:mpl="clr-namespace:MatPlotLibNet.Wpf;assembly=MatPlotLibNet.Wpf"
        Title="My chart" Height="480" Width="720">
    <mpl:MplChartControl x:Name="Chart" IsInteractive="True" />
</Window>
```

**3. Give it a figure.** In the window's constructor, after the line that loads the XAML, build the figure and set it on the control:

```cs
double[] x = [0, 1, 2, 3, 4, 5, 6];
double[] y = [0, 1, 4, 9, 16, 25, 36];
Chart.Figure = Plt.Create().WithTitle("Squares").Plot(x, y).Build();
```

Run it and the window shows the squares of 0 to 6 as a line:

![A line chart titled Squares, climbing from 0 at the left to 36 at the right](https://raw.githubusercontent.com/xkqg/MatPlotLibNet/main/images/starter_squares.png)

Give the control another figure at any time and it draws that one; the
pan and zoom follow the new figure. To bind the figure from a view model instead, write `Figure="{Binding MyFigure}"` in the XAML.

## A chart that keeps changing

For data that arrives while the window is open, bind a `StreamingFigure` to `MplStreamingChartControl` instead. It listens to the
figure and redraws itself when new points come, so the figure stays the same object for the life of the chart:

```xml
<mpl:MplStreamingChartControl StreamingFigure="{Binding LiveChart}" />
```

## A chart whose gestures a server decides

`WithServerInteraction` makes a chart control or a streaming chart control interactive and sends each gesture through the
delegate you give it (typically `hubConnection.SendAsync`) instead of applying it to the figure; whoever receives it applies it:

```csharp
chart.WithServerInteraction((method, payload) => hubConnection.SendAsync(method, payload));
```

## What the reader can do

Set `IsInteractive="True"` and the control handles all 15 interaction modifiers: pan (drag), zoom (scroll), 3D rotation
(right-drag), rectangle zoom (Ctrl+drag), brush select (Shift+drag), span select (Alt+drag), legend toggle (click; a series with
several legend entries, such as the named layers of a stack plot, toggles whole), reset (double-click, Home or Escape), data cursor
(click on a point to pin it), the trendline, level and Fibonacci drawing tools, removing a selected drawing (Delete), crosshair
(passive) and hover tooltip. Pointer positions are converted with the range and scale the chart is drawn with, on log and symlog
axes too.

To change which gestures the control has, or to put your own controller in, set `ControllerFactory` (for example, start from
`InteractionController.DefaultModifiers(context)` and remove the legend toggle).

Clicking a data point raises `DataPointClicked` (on `MplChartControl` and `MplStreamingChartControl` alike) with the point's
position in the arrays you plotted; on a `StateTimelineSeries` it is the segment's position in the list you passed, and hovering a
segment shows the event and the stretch it covers. A timeline pans and zooms along time only, and stacked timelines that share one
time axis (`ShareX`) move together. The complete window, with a click that seeks and a marker that follows playback, is
[State timeline in WPF](https://xkqg.github.io/MatPlotLibNet/cookbook/wpf-timeline.html). To move a line while the chart is on
screen, such as a playback marker, change its `ReferenceLine.Value` and call `InvalidateVisual()` on the control.

## Where next

- [Line charts](https://xkqg.github.io/MatPlotLibNet/cookbook/line-charts.html): every way to draw a line, with the pictures.
- [Package map](https://github.com/xkqg/MatPlotLibNet/wiki/Package-Map): what each of the packages does.
- The same control for [Windows Forms](https://github.com/xkqg/MatPlotLibNet/blob/main/Src/MatPlotLibNet.WinForms/README.md),
  [Avalonia](https://github.com/xkqg/MatPlotLibNet/blob/main/Src/MatPlotLibNet.Avalonia/README.md) and
  [Uno](https://github.com/xkqg/MatPlotLibNet/blob/main/Src/MatPlotLibNet.Uno/README.md).
