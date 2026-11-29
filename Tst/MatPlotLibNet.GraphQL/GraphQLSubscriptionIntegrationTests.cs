// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using HotChocolate.Execution;
using HotChocolate.Subscriptions;
using MatPlotLibNet.AspNetCore;
using MatPlotLibNet.GraphQL;
using Microsoft.Extensions.DependencyInjection;

namespace MatPlotLibNet.GraphQL.Tests;

/// <summary>Phase J.3 of the v1.7.2 follow-on plan — end-to-end topic-bus
/// integration for GraphQL subscriptions. Pre-J.3 only static unit tests
/// existed (does the subscribe method return the payload when called directly?);
/// the HotChocolate subscription pipeline that wires
/// <see cref="ChartEventSender.SendSvgAsync"/> → topic → subscriber was
/// never exercised.
///
/// <para>Uses HotChocolate's in-memory subscription provider so the test
/// runs without an external message bus (Redis, NATS, etc.). Subscribes,
/// sends, asserts the subscriber receives the expected payload.</para></summary>
public class GraphQLSubscriptionIntegrationTests
{
    /// <summary>The services as an application composes them: GraphQL alone, or beside SignalR added before or after it.</summary>
    private static IServiceProvider BuildProvider(string signalR = "none")
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (signalR == "before") services.AddMatPlotLibNetSignalR();
        services.AddMatPlotLibNetGraphQL(_ => Plt.Create().Build());
        if (signalR == "after") services.AddMatPlotLibNetSignalR();
        return services.BuildServiceProvider();
    }

    /// <summary>What the application publishes (<see cref="IChartPublisher"/>, as the registry and a
    /// background loop publish) reaches a GraphQL subscriber of that chart, however the services were composed. Nothing published
    /// it: the publisher the container gave was the SignalR one, which GraphQL alone could not even build.</summary>
    [Theory]
    [InlineData(true, "none")]
    [InlineData(false, "none")]
    [InlineData(false, "before")]
    [InlineData(true, "after")]
    public async Task WhatIsPublished_ReachesASubscriberOfTheChart(bool svg, string signalR)
    {
        var sp = BuildProvider(signalR);
        var receiver = sp.GetRequiredService<ITopicEventReceiver>();
        var publisher = sp.GetRequiredService<IChartPublisher>();
        var figure = Plt.Create().Plot([1.0, 2.0], [3.0, 4.0]).Build();

        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        bounded.CancelAfter(TimeSpan.FromSeconds(5));
        var ct = bounded.Token;
        var msg = await receiver.FirstEventAsync((svg ? "ChartSvg:" : "ChartJson:") + "chart-1",
            async () => await (svg ? publisher.PublishSvgAsync("chart-1", figure, ct) : publisher.PublishAsync("chart-1", figure, ct)), ct);

        Assert.Equal("chart-1", msg.ChartId);
        Assert.Equal(svg ? figure.ToSvg() : new MatPlotLibNet.Serialization.ChartSerializer().ToJson(figure), msg.Payload);
    }

    [Fact]
    public async Task Subscription_OtherChartId_DoesNotReceive()
    {
        var sp = BuildProvider();
        var receiver = sp.GetRequiredService<ITopicEventReceiver>();
        var sender   = sp.GetRequiredService<IChartEventSender>();

        var ct = TestContext.Current.CancellationToken;
        await using var stream = await receiver.SubscribeAsync<ChartEventMessage>("ChartSvg:chart-A", ct);

        _ = Task.Run(async () =>
        {
            await Task.Delay(50, ct);
            // Send to a DIFFERENT chart's topic.
            await sender.SendSvgAsync("chart-B", "<svg data-leak=\"true\"/>", ct);
        }, ct);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        try
        {
            await foreach (var msg in stream.ReadEventsAsync().WithCancellation(cts.Token))
            {
                // If we receive ANY message, it's a cross-topic leak — the topic scope
                // in ChartEventSender isolates chart IDs.
                Assert.Fail($"Cross-chart leak: received {msg.ChartId}:{msg.Payload}");
            }
        }
        catch (OperationCanceledException) { /* expected — no events arrived */ }
    }
}
