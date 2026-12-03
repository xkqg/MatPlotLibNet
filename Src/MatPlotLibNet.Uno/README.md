# MatPlotLibNet.Uno

A chart in an Uno Platform app (WinUI 3). You put one element in the page and hand it a figure; with `IsInteractive="True"` the
reader can zoom with the wheel, pan with a drag and go back to where the chart started with the Home key. It draws natively with
SkiaSharp on Windows, Android, iOS and macCatalyst: no JavaScript, no browser, no SignalR.

## Start a page with a chart

To add a chart to an Uno project you have, three steps.

**1. Add the packages.** `MatPlotLibNet` draws the figure, `MatPlotLibNet.Skia` is what the element paints with, and this package
shows it:

```bash
dotnet add package MatPlotLibNet
dotnet add package MatPlotLibNet.Skia
dotnet add package MatPlotLibNet.Uno
```

**2. Put the element in the page.** Name it, so the code behind can reach it:

```xml
<Page
    x:Class="MyChart.MainPage"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:mpl="using:MatPlotLibNet.Uno">
    <mpl:MplChartElement x:Name="Chart" IsInteractive="True" />
</Page>
```

**3. Give it a figure.** In the page's constructor, after the call that loads the XAML, build the figure and set it on the element:

```cs
double[] x = [0, 1, 2, 3, 4, 5, 6];
double[] y = [0, 1, 4, 9, 16, 25, 36];
Chart.Figure = Plt.Create().WithTitle("Squares").Plot(x, y).Build();
```

Run it and the page shows the squares of 0 to 6 as a line:

![A line chart titled Squares, climbing from 0 at the left to 36 at the right](https://raw.githubusercontent.com/xkqg/MatPlotLibNet/main/images/starter_squares.png)

Give the element another figure at any time and it draws that one. To
bind the figure from a view model instead, write `Figure="{x:Bind MyFigure, Mode=OneWay}"` in the XAML and set `MyFigure` there.

## Interactive mode

Set `IsInteractive="True"` and the element handles pan, zoom, reset, and brush-select locally:

```xml
<local:MplChartElement
    Figure="{x:Bind MyFigure, Mode=OneWay}"
    IsInteractive="True" />
```

| Gesture | Action |
|---|---|
| Left-drag | Pan |
| Scroll wheel | Zoom (cursor-centered) |
| Double-click | Reset to original limits |
| Home / Escape | Reset to original limits |
| Shift + left-drag | Brush select (fires `BrushSelectEvent` to your custom sink) |

To change which gestures the element has, or to put your own controller in, set `ControllerFactory` (for example, start from `InteractionController.DefaultModifiers(context)` and remove the legend toggle).

## Server mode

`WithServerInteraction` makes a chart element or a streaming chart element interactive and sends each gesture through the
delegate you give it (typically `hubConnection.SendAsync`) instead of applying it to the figure; whoever receives it applies it:

```csharp
element.WithServerInteraction((method, payload) => hubConnection.SendAsync(method, payload));
```

## Animation

Set `AnimationSource` on a `MplChartElement` to an `IAnimationSource` (an `AnimationBuilder`'s animation, say) and the element
shows each frame it raises, on the UI thread.

## Requirements

- .NET 10
- Uno.WinUI 5.2+
- Supported platforms: Windows 10 19041+, Android 21+, iOS 15+, macCatalyst 15+
