# MatPlotLibNet.Avalonia

A chart in an Avalonia 12 window. You put one control in the window and hand it a figure; with `IsInteractive="True"` the reader
can zoom with the wheel, pan with a drag and go back to where the chart started with the Home key. It draws natively with
SkiaSharp: no JavaScript, no browser, no SignalR.

## Start a window with a chart

To add a chart to an Avalonia project you have, three steps.

**1. Add the packages.** `MatPlotLibNet` draws the figure, `MatPlotLibNet.Skia` is what the control paints with, and this package
shows it:

```bash
dotnet add package MatPlotLibNet
dotnet add package MatPlotLibNet.Skia
dotnet add package MatPlotLibNet.Avalonia
```

**2. Put the control in the window.** Name it, so the code behind can reach it:

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:mpl="clr-namespace:MatPlotLibNet.Avalonia;assembly=MatPlotLibNet.Avalonia"
        x:Class="MyChart.MainWindow"
        Title="My chart" Width="720" Height="480">
    <mpl:MplChartControl x:Name="Chart" IsInteractive="True" />
</Window>
```

**3. Give it a figure.** In the window's constructor, after the call that loads the XAML, build the figure and set it on the control:

```cs
double[] x = [0, 1, 2, 3, 4, 5, 6];
double[] y = [0, 1, 4, 9, 16, 25, 36];
Chart.Figure = Plt.Create().WithTitle("Squares").Plot(x, y).Build();
```

Run it and the window shows the squares of 0 to 6 as a line:

![A line chart titled Squares, climbing from 0 at the left to 36 at the right](https://raw.githubusercontent.com/xkqg/MatPlotLibNet/main/images/starter_squares.png)

Give the control another figure at any time and it draws that one. To
bind the figure from a view model instead, write `Figure="{Binding MyFigure}"` in the XAML and set `MyFigure` there.

## Interactive mode

Set `IsInteractive="True"` and the control handles pan, zoom, reset, and brush-select locally:

```xml
<local:MplChartControl
    Figure="{Binding MyFigure}"
    IsInteractive="True" />
```

| Gesture | Action |
|---|---|
| Left-drag | Pan |
| Scroll wheel | Zoom (cursor-centered) |
| Double-click | Reset to original limits |
| Home / Escape | Reset to original limits |
| Shift + left-drag | Brush select (fires `BrushSelectEvent` to your custom sink) |

To change which gestures the control has, or to put your own controller in, set `ControllerFactory` (for example, start from `InteractionController.DefaultModifiers(context)` and remove the legend toggle).

## Server mode

`WithServerInteraction` makes a control (`MplChartControl` or `MplStreamingChartControl`) interactive and sends each gesture
through the delegate you give it, instead of applying it to the figure; whoever receives it applies it:

```csharp
chart.WithServerInteraction((method, payload) => hubConnection.SendAsync(method, payload));
```

## Custom event sink

To take the gestures yourself, construct the `InteractionController` with your own sink:

```csharp
var ctrl = InteractionController.Create(figure, layout, evt =>
{
    hubConnection.SendAsync("ApplyEvent", evt);
});
```

## Requirements

- .NET 10
- Avalonia 12 with Skia backend (the default on all platforms)
