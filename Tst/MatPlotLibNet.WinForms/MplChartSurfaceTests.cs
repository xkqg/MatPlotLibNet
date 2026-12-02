// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;

namespace MatPlotLibNet.WinForms.Tests;

/// <summary>What the chart control and the streaming control are alike is their <see cref="MplChartSurface"/>'s: either control is
/// wired to a server by the one route, and the input of Windows Forms (the adapter of the surface) reaches the host as the host's own
/// arguments, behind its guard. What the host does with a gesture is held by the core's <c>InteractionHostTests</c>.</summary>
public class MplChartSurfaceTests
{
    /// <summary>A line through (0, 0), (1, 5), (2, 10) on limits 0..2 and 0..10, aimed at as if a 200 by 100 paint had drawn it: the
    /// point (1, 5) sits at pixel (100, 50).</summary>
    private static Figure AimedLine(MplChartSurface control)
    {
        var figure = Plt.Create().Plot([0.0, 1.0, 2.0], [0.0, 5.0, 10.0], s => s.Label = "load").Build();
        var axes = figure.SubPlots[0];
        axes.XAxis.Min = 0; axes.XAxis.Max = 2;
        axes.YAxis.Min = 0; axes.YAxis.Max = 10;
        control.Host.Update(figure, ChartLayout.Create(figure, [new MatPlotLibNet.Rendering.Rect(0, 0, 200, 100)]));
        return figure;
    }

    /// <summary>Raises a protected <c>On...</c> method of the control the way Windows Forms does when the input arrives.</summary>
    private static void Raise(Control control, string method, EventArgs args) =>
        typeof(Control).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(control, [args]);

    [Fact]
    public void WithServerInteraction_MakesEitherControlInteractive_SendsItsGesturesThroughTheDelegate_AndHandsItBack() => new Action(() =>
    {
        var probe = new ServerInteractionProbe();
        using var chart = new MplChartControl();
        using var streaming = new MplStreamingChartControl();
        Assert.Same(chart, chart.WithServerInteraction(probe.Send));
        Assert.Same(streaming, streaming.WithServerInteraction(probe.Send));
        probe.AssertEveryGestureWasSent(new(chart.IsInteractive, chart.Host), new(streaming.IsInteractive, streaming.Host));
    }).OnStaThread();

    [Fact]
    public void AMouseDown_IsGivenToTheHostInThePixelsOfTheControl_AndAControlThatIsNotInteractiveHearsNothing() => new Action(() =>
    {
        var handler = new RecordingChartEventHandler();
        using var control = new MplChartControl { IsInteractive = true, ChartEventHandler = handler };
        control.Figure = AimedLine(control);
        var clicks = new List<PinnedAnnotation>();
        control.DataPointClicked += clicks.Add;

        Raise(control, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 100, 50, 0));

        Assert.NotEmpty(handler.Names);
        Assert.Equal(5.0, Assert.Single(clicks).DataY);   // pixel (100, 50) is the point (1, 5): the control's pixels are the host's

        int heard = handler.Names.Count;
        control.IsInteractive = false;
        Raise(control, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 100, 50, 0));
        Assert.Equal(heard, handler.Names.Count);
    }).OnStaThread();

    [Fact]
    public void TheWheel_ZoomsTheFigure_AndAnArrowKeyIsTheControlsOwnInput() => new Action(() =>
    {
        using var control = new MplChartControl { IsInteractive = true };
        var figure = AimedLine(control);
        control.Figure = figure;
        double? before = figure.SubPlots[0].XAxis.Max;

        Raise(control, "OnMouseWheel", new MouseEventArgs(MouseButtons.None, 0, 100, 50, 120));

        Assert.NotEqual(before, figure.SubPlots[0].XAxis.Max);
        var isInputKey = typeof(Control).GetMethod("IsInputKey", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Assert.True((bool)isInputKey.Invoke(control, [Keys.Left])!);
        Assert.True((bool)isInputKey.Invoke(control, [Keys.Down])!);
    }).OnStaThread();
}
