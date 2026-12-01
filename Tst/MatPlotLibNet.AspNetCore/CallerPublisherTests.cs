// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using NSubstitute;

namespace MatPlotLibNet.AspNetCore.Tests;

/// <summary>A tooltip goes to the viewer that hovered, in that viewer's own turn of sends: the call returns at once, a viewer behind
/// is sent its latest tooltip, and a connection that is no viewer of the chart is sent none.</summary>
public sealed class CallerPublisherTests
{
    private const string Chart = "c";

    [Fact]
    public async Task MadeWithoutTheSubscriptions_ATooltipGoesToTheConnectionItself()
    {
        var hub = new ChartHubDouble(Chart);

        await new CallerPublisher(hub.Context).SendTooltipAsync("hovering", Chart, "<b>tip</b>", TestContext.Current.CancellationToken);

        await hub.Proxy("hovering").Received(1).ReceiveTooltipContent(Chart, "<b>tip</b>");
    }

    [Fact]
    public async Task AConnectionThatIsNoViewerOfTheChart_IsSentNoTooltip()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe("another chart", "hovering");

        await new CallerPublisher(hub.Context, hub.Subscriptions).SendTooltipAsync("hovering", Chart, "<b>tip</b>", TestContext.Current.CancellationToken);

        Assert.Empty(hub.Clients.ReceivedCalls());
    }

    /// <summary>The tooltips asked for while the viewer's send was under way collapse to the latest one, and none of the calls waited
    /// on the viewer.</summary>
    [Fact]
    public async Task AViewerBehind_IsSentItsLatestTooltip_NotEveryOne()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe(Chart, "hovering");
        var stalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.Proxy("hovering").ReceiveTooltipContent(Chart, Arg.Any<string>()).Returns(stalled.Task, Task.CompletedTask);
        var publisher = new CallerPublisher(hub.Context, hub.Subscriptions);

        Task[] sends = [.. new[] { "one", "two", "three" }.Select(tip => publisher.SendTooltipAsync("hovering", Chart, tip, TestContext.Current.CancellationToken))];
        Assert.All(sends, send => Assert.True(send.IsCompleted));
        stalled.SetResult();

        await Eventually.HoldsAsync(() => hub.Proxy("hovering").ReceivedCalls().Count() == 2);
        await hub.Proxy("hovering").Received(1).ReceiveTooltipContent(Chart, "one");
        await hub.Proxy("hovering").Received(1).ReceiveTooltipContent(Chart, "three");
        await hub.Proxy("hovering").DidNotReceive().ReceiveTooltipContent(Chart, "two");
    }
}
