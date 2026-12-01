// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Streaming;

namespace MatPlotLibNet.AspNetCore.Tests;

/// <summary>When a chart ends, everything held for it ends: its session (a streaming one included), and what the publisher
/// keeps of the pictures it sent. A chart ends when it is unregistered; what is kept for a viewer goes with the viewer.</summary>
public sealed class ChartLifetimeTests
{
    private static Figure NewFigure() => Plt.Create().Plot([1.0, 2.0, 3.0], [4.0, 5.0, 6.0]).Build();

    [Fact]
    public async Task UnregisterAsync_EndsAStreamingChart()
    {
        // The streaming sessions were held in a map of their own that unregistering never looked in, so the stream kept
        // rendering and publishing, and kept taking gestures, after the chart was gone.
        var publisher = new KeepingChartPublisher();
        var registry = new FigureRegistry(publisher);
        using var sf = new StreamingFigure(NewFigure());
        registry.RegisterStreaming("s", sf);

        await registry.UnregisterAsync("s");
        sf.RequestRender();

        Assert.Equal(0, publisher.Svgs);
        Assert.False(registry.Publish("s", new ZoomEvent("s", 0, 0, 1, 0, 1)));
    }

    [Fact]
    public async Task UnregisterAsync_TellsThePublisherTheChartEnded()
    {
        var publisher = new KeepingChartPublisher();
        var registry = new FigureRegistry(publisher);
        registry.Register("c", NewFigure());

        await registry.UnregisterAsync("c");

        Assert.Equal(["c"], publisher.Forgotten);
    }

    [Fact]
    public async Task UnregisterAsync_OfAChartNobodyRegistered_TellsNobody()
    {
        var publisher = new KeepingChartPublisher();
        var registry = new FigureRegistry(publisher);

        await registry.UnregisterAsync("never");

        Assert.Empty(publisher.Forgotten);
    }

    [Fact]
    public void AChartRegisteredAgainAsAStream_IsOneChart()
    {
        // One id is one chart: registering a stream under an id that holds a still chart replaces it, and the other way round.
        var publisher = new KeepingChartPublisher();
        var registry = new FigureRegistry(publisher);
        using var sf = new StreamingFigure(NewFigure());

        registry.Register("c", NewFigure());
        registry.RegisterStreaming("c", sf);
        Assert.True(registry.Publish("c", new ZoomEvent("c", 0, 0, 1, 0, 1)));

        registry.Register("c", NewFigure());
        sf.RequestRender();
        Assert.True(registry.Publish("c", new ZoomEvent("c", 0, 0, 1, 0, 1)));
    }
}
