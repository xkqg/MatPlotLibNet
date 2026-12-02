# MatPlotLibNet.WinForms

A Windows Forms control that draws a MatPlotLibNet figure natively through SkiaSharp, with no WebView. Drop `MplChartControl` on a form,
hand it a `Figure`, and set `IsInteractive` to pan, zoom, turn a 3-D chart and brush-select in the units of the data.

```bash
dotnet add package MatPlotLibNet.WinForms
```

```csharp
var chart = new MplChartControl { IsInteractive = true };
chart.Figure = Plt.Create().Plot([1.0, 2, 3], [1.0, 4, 9]).Build();
```

Add the control to a form's `Controls` like any other control, and set its `Dock` to fill the form.

`MplStreamingChartControl` follows a `StreamingFigure` and draws it again as data arrives. `WithServerInteraction(send)` sends the
gestures to a server instead of applying them here. `WinFormsAnimationTimer` ticks on the UI thread.

It is Windows only (`net10.0-windows10.0.19041.0`), like the WPF package. See the [package map](https://github.com/xkqg/MatPlotLibNet/wiki/Package-Map).
