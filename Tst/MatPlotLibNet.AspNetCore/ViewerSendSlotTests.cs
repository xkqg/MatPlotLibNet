// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using NSubstitute;
using MatPlotLibNet.Transforms;

namespace MatPlotLibNet.AspNetCore.Tests;

/// <summary>One viewer's turn of sends: newest-wins for the picture whatever order two publishes reach it in, and the messages
/// waiting sent in the order they were handed in, a keyed one replacing only the one of its own key.</summary>
public sealed class ViewerSendSlotTests
{
    private static ChartPicture Picture(string title) =>
        new("c", new SvgTransform().RenderDocument(Plt.Create().WithTitle(title).Plot([1.0, 2], [2.0, 1]).Build(), "c"));

    /// <summary>Two publishes at once number their pictures in the order they were drawn: the later picture is the one the viewer
    /// is left with, even when the earlier one reaches the slot after it.</summary>
    [Fact]
    public async Task APictureOlderThanOneTheSlotWasHanded_IsDropped()
    {
        var older = Picture("older");
        var newer = Picture("newer");
        var client = Substitute.For<IChartHubClient>();
        var slot = new ViewerSendSlot();

        slot.SendNewest(newer, patches: false, client);
        slot.SendNewest(older, patches: false, client);

        await client.Received(1).UpdateChartSvg("c", newer.Plain);
        await client.DidNotReceive().UpdateChartSvg("c", older.Plain);
    }

    /// <summary>A forget that lands while a picture is being sent is not undone when that send ends: the next picture of the
    /// chart (handed over to another figure, say) is sent whole, never as the parts changed since the picture sent before.</summary>
    [Fact]
    public async Task AForgetWhileAPictureIsBeingSent_IsNotUndoneWhenTheSendEnds()
    {
        static ChartPicture Line(double[] y) =>
            new("c", new SvgTransform().RenderDocument(Plt.Create().Plot([1.0, 2], y).Build(), "c"));
        var client = Substitute.For<IChartHubClient>();
        var stalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.UpdateChartSvg("c", Arg.Any<string>()).Returns(stalled.Task, Task.CompletedTask);
        var slot = new ViewerSendSlot();
        slot.SendNewest(Line([2.0, 1]), patches: true, client);

        slot.Forget();
        stalled.SetResult();
        slot.SendNewest(Line([1.0, 2]), patches: true, client);

        await Eventually.HoldsAsync(() => client.ReceivedCalls().Count() == 2);
        await client.Received(2).UpdateChartSvg("c", Arg.Any<string>());
        await client.DidNotReceive().UpdateChartParts("c", Arg.Any<ChartSvgParts>());
    }

    /// <summary>A message that is never dropped keeps its place ahead of a keyed message handed in after it, and of two messages of
    /// one key still waiting only the newer is sent.</summary>
    [Fact]
    public async Task WaitingMessages_AreSentInTheOrderTheyWereHandedIn_AKeyedOneReplacingOnlyItsOwnKey()
    {
        var stalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = new ConcurrentQueue<string>();
        Func<Task> Sends(string what) => () =>
        {
            sent.Enqueue(what);
            return Task.CompletedTask;
        };
        var slot = new ViewerSendSlot();

        slot.SendAlways(async () =>
        {
            sent.Enqueue("under way");
            await stalled.Task;
        });
        slot.SendAlways(Sends("left"));
        slot.SendNewest(ViewerMessageKey.CursorOf("p"), Sends("cursor 1"));
        slot.SendNewest(ViewerMessageKey.CursorOf("p"), Sends("cursor 2"));
        slot.SendNewest(ViewerMessageKey.CursorOf("q"), Sends("other cursor"));
        stalled.SetResult();

        await Eventually.HoldsAsync(() => sent.Count == 4);
        Assert.Equal(["under way", "left", "cursor 2", "other cursor"], sent);
    }
}
