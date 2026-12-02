// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Streaming;

namespace MatPlotLibNet.WinForms.Tests;

/// <summary>What the streaming control says of itself is where its figure comes from: it follows the figure it is bound to, lets go of
/// the one it is taken off of, and when its window goes lets go of the last one too (the figure outlives the control and would
/// otherwise keep asking a dead one to draw), and follows it again when a window comes back. How the limits follow the data and stay
/// where the reader zoomed them is the core's <c>StreamingFigureFollowerTests</c>; here only the control's own life.</summary>
public class MplStreamingChartControlTests
{
    private static StreamingFigure NewStreamingFigure() =>
        new(Plt.Create().Plot([1.0, 2.0], [3.0, 4.0]).Build());

    /// <summary>How many handlers the figure is holding — the only way to see a leak from outside.</summary>
    private static int Listeners(StreamingFigure figure) =>
        ((typeof(StreamingFigure).GetField(nameof(StreamingFigure.RenderRequested), BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(figure) as Delegate)?.GetInvocationList().Length) ?? 0;

    [Fact]
    public void TheBoundFigureIsFollowed_TheOneReplacedIsLetGo_LosingTheWindowLetsGoOfTheLast_AndGettingOneFollowsItAgain() => new Action(() =>
    {
        using var first = NewStreamingFigure();
        using var second = NewStreamingFigure();
        using var control = new MplStreamingChartControl { StreamingFigure = first };
        Assert.Same(first, control.StreamingFigure);
        Assert.Equal(1, Listeners(first));

        control.StreamingFigure = second;
        Assert.Equal(0, Listeners(first));
        Assert.Equal(1, Listeners(second));
        Assert.Same(second.Figure, control.Shown);

        control.GivenAWindow();
        control.LosesItsWindow();
        Assert.Equal(0, Listeners(second));

        // Back on the screen (a tab switched away and back): followed again, once, where it stayed frozen on its last picture.
        control.GivenAWindow();
        Assert.Equal(1, Listeners(second));
    }).OnStaThread();

    [Fact]
    public void ADisposedControl_LetsGoOfTheFigureItFollowed() => new Action(() =>
    {
        using var stream = NewStreamingFigure();
        var control = new MplStreamingChartControl { StreamingFigure = stream };
        Assert.Equal(1, Listeners(stream));

        control.Dispose();

        Assert.Equal(0, Listeners(stream));
    }).OnStaThread();
}
