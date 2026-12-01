// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Streaming;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;

namespace MatPlotLibNet.AspNetCore.Tests;

/// <summary>What <see cref="ChartPublisher"/> keeps of the pictures sent is kept per viewer, and the viewers of a chart are let go
/// of what they hold when the publisher is told the chart ended: its next publish sends each of them the whole picture.</summary>
public sealed class ChartPublisherForgetTests
{
    private const string Chart = "c";

    private static Figure NewFigure() => Plt.Create().Plot([1.0, 2.0, 3.0], [4.0, 5.0, 6.0]).Build();

    /// <summary>The same figure published again sends nothing; once the chart is forgotten, it sends the whole picture again.</summary>
    [Fact]
    public async Task AfterForget_EveryViewerIsSentTheWholePictureAgain()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "viewer");
        var publisher = hub.Publisher();
        var figure = NewFigure();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        await hub.Proxy("viewer").Received(1).UpdateChartSvg(Chart, Arg.Any<string>());

        await ((IChartPublisher)publisher).ForgetAsync(Chart);
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("viewer").Received(2).UpdateChartSvg(Chart, Arg.Is<string>(svg => svg.Contains("data-mpl-part")));
    }

    /// <summary>A publisher made without the subscriptions keeps nothing, so forgetting a chart does nothing.</summary>
    [Fact]
    public async Task Forget_OnAPublisherMadeWithoutTheSubscriptions_DoesNothing()
    {
        var hub = new ChartHubDouble(Chart);
        IChartPublisher publisher = new ChartPublisher(hub.Context, new MatPlotLibNet.Serialization.ChartSerializer(), new MatPlotLibNet.Transforms.SvgTransform());

        await publisher.ForgetAsync(Chart);

        Assert.Empty(hub.Clients.ReceivedCalls());
    }

    /// <summary>Two sends to one viewer never overlap, a forget while a send is under way included, and of the pictures published
    /// meanwhile the viewer is sent only the newest.</summary>
    [Fact]
    public async Task SendsToOneViewer_NeverOverlap_AndOfThePicturesPublishedMeanwhileOnlyTheNewestIsSent()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe(Chart, "viewer");
        var publisher = hub.Publisher();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int sending = 0, most = 0, calls = 0;
        hub.Proxy("viewer").UpdateChartSvg(Chart, Arg.Any<string>()).Returns(async _ =>
        {
            int now = Interlocked.Increment(ref sending);
            if (now > most) most = now;
            if (Interlocked.Increment(ref calls) == 1) await release.Task;
            Interlocked.Decrement(ref sending);
        });

        var first = publisher.PublishSvgAsync(Chart, NewFigure(), TestContext.Current.CancellationToken);
        var forget = ((IChartPublisher)publisher).ForgetAsync(Chart);
        var second = publisher.PublishSvgAsync(Chart, Plt.Create().Plot([1.0, 2.0], [9.0, 9.0]).Build(), TestContext.Current.CancellationToken);
        var newest = Plt.Create().Plot([1.0, 2.0], [8.0, 7.0]).Build();
        var third = publisher.PublishSvgAsync(Chart, newest, TestContext.Current.CancellationToken);
        await Task.WhenAll(first, forget, second, third).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        release.TrySetResult();
        await Eventually.HoldsAsync(() => Volatile.Read(ref calls) == 2 && Volatile.Read(ref sending) == 0);

        Assert.Equal(1, most);
        await hub.Proxy("viewer").Received(1).UpdateChartSvg(Chart, newest.ToSvg());
    }
}
