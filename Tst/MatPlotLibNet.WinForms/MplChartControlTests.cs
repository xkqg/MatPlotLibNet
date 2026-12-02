// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Models;

namespace MatPlotLibNet.WinForms.Tests;

/// <summary>What the chart control says of itself is where its figure comes from: the figure it is handed, or the frames of the
/// animation source it follows. Following itself (let go of the one before, listen to the one now) is the core's
/// <c>AnimationSourceFollowerTests</c>; what is the control's own is that a frame arrives on another thread and is shown on the
/// control's, and that a frame for a control with no window is dropped.</summary>
public class MplChartControlTests
{
    [Fact]
    public void TheFigureAndTheAnimationSource_ReadBackAsGiven_AndTheSourceFollowedIsTheOneSetLast() => new Action(() =>
    {
        var figure = Plt.Create().Plot([1.0, 2.0], [3.0, 4.0]).Build();
        using var control = new MplChartControl { Figure = figure };

        AnimationSourceReadback.Verify(control, figure, static c => c.Figure, static c => c.AnimationSource,
            static (c, source) => c.AnimationSource = source);
    }).OnStaThread();

    [Fact]
    public void AFrameOfTheAnimationSource_IsShownOnTheControlsThread_AndALetGoSourceShowsNone() => new Action(() =>
    {
        using var control = new MplChartControl();
        control.GivenAWindow();
        var source = new FakeAnimationSource();
        control.AnimationSource = source;
        var first = new Figure();

        source.Raise(first);
        Application.DoEvents();
        Assert.Same(first, control.Figure);

        control.AnimationSource = null;
        source.Raise(new Figure());
        Application.DoEvents();
        Assert.Same(first, control.Figure);
    }).OnStaThread();

    [Fact]
    public void AFrameThatArrivesWhileTheControlHasNoWindow_IsDropped_NotThrown() => new Action(() =>
    {
        using var control = new MplChartControl();
        var source = new FakeAnimationSource();
        control.AnimationSource = source;

        source.Raise(new Figure());
        Application.DoEvents();

        Assert.Null(control.Figure);
    }).OnStaThread();
}
