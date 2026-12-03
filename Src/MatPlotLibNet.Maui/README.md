# MatPlotLibNet.Maui

A chart in a .NET MAUI app. You put one view in the page and hand it a figure; it draws natively through
`Microsoft.Maui.Graphics`, with no WebView, on Android, iOS, Mac Catalyst and Windows.

## Start a page with a chart

To add a chart to a MAUI project you have, three steps.

**1. Add the packages.** `MatPlotLibNet` draws the figure and this package shows it:

```bash
dotnet add package MatPlotLibNet
dotnet add package MatPlotLibNet.Maui
```

**2. Put the view in the page.** Name it, so the code behind can reach it:

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:mpl="clr-namespace:MatPlotLibNet.Maui;assembly=MatPlotLibNet.Maui"
             x:Class="MyChart.MainPage">
    <mpl:MplChartView x:Name="Chart" IsInteractive="True" />
</ContentPage>
```

**3. Give it a figure.** In the page's constructor, after the call that loads the XAML, build the figure and set it on the view:

```cs
double[] x = [0, 1, 2, 3, 4, 5, 6];
double[] y = [0, 1, 4, 9, 16, 25, 36];
Chart.Figure = Plt.Create().WithTitle("Squares").Plot(x, y).Build();
```

Run it and the page shows the squares of 0 to 6 as a line:

![A line chart titled Squares, climbing from 0 at the left to 36 at the right](https://raw.githubusercontent.com/xkqg/MatPlotLibNet/main/images/starter_squares.png)

Give the view another figure at any time and it draws that one. To bind the
figure from a view model instead, write `Figure="{Binding ChartFigure}"` in the XAML and set `ChartFigure` there.

`MplChartView` extends `GraphicsView` and re-renders automatically when the `Figure` property changes. Set `IsInteractive`
and a finger works the chart: a drag does what `DragAction` says (a pan unless told otherwise), a pinch zooms, a tap picks
the point under it and a double tap goes Home. `ControllerFactory` changes which gestures the view has, or puts your own
controller in (start from `InteractionController.DefaultModifiers(context)` and remove or replace one). `WithServerInteraction` sends the gestures through a delegate (typically
`hubConnection.SendAsync`) instead of applying them to the figure, and `AnimationSource` shows the frames of an
`IAnimationSource`. `MplStreamingChartView` draws a `StreamingFigure` and redraws it when data arrives.

## Supported platforms

- Android 21+
- iOS 15+
- Mac Catalyst 15+
- Windows 10.0.19041+

## Dependencies

- `MatPlotLibNet` (core)
- `Microsoft.Maui.Controls`

## License

[MIT](https://github.com/xkqg/MatPlotLibNet/blob/main/LICENSE) -- Copyright (c) 2026 H.P. Gansevoort
