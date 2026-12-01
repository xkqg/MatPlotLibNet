// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using NSubstitute;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Transforms;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MatPlotLibNet.AspNetCore.Tests;

/// <summary>A viewer that patches gets only what changed. A connection that subscribed with <c>SubscribeToParts</c> is sent the
/// whole document once, with every drawn part in a named group, and afterwards only the parts that changed; a connection that
/// subscribed the old way keeps getting the plain document, as before; and when nothing changed nobody is sent anything.
/// <para>Each viewer is sent in its own turn: a viewer whose sends do not end holds up nobody else, and is sent the newest picture,
/// not every one it missed, once its send ends.</para></summary>
public sealed class ChartPublisherPartsTests
{
    private const string Chart = "wall";

    private static Figure TwoPanels() => Plt.Create()
        .AddSubPlot(2, 1, 1, ax => ax.Plot([1.0, 2, 3], [1.0, 3, 2]))
        .AddSubPlot(2, 1, 2, ax => ax.Plot([1.0, 2, 3], [2.0, 1, 3]))
        .Build();

    /// <summary>A send that has not ended, as a viewer whose network has stopped leaves it.</summary>
    private static TaskCompletionSource Stalled() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The names of the hub methods a connection was sent, in the order they were sent.</summary>
    private static string[] SentTo(IChartHubClient client) => [.. client.ReceivedCalls().Select(call => call.GetMethodInfo().Name)];

    /// <summary>Measured on a real server: a viewer whose network stopped held every publish of the chart, so a fast viewer got 7
    /// of 200 frames until the server dropped the slow one. Here the fast viewer gets every frame while the slow one, still a viewer,
    /// gets none, and the slow one is sent the newest frame once its network moves again.</summary>
    [Fact]
    public async Task AViewerWhoseNetworkStopped_DoesNotHoldUpTheOthers()
    {
        const int Frames = 40;
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddMatPlotLibNetSignalR();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        app.MapChartHub();
        await app.StartAsync(ct);
        var address = new Uri(app.Urls.First());
        await using var network = new StalledNetwork(address.Port);
        var publisher = app.Services.GetRequiredService<IChartPublisher>();
        var subscriptions = app.Services.GetRequiredService<ChartSubscriptions>();
        var aFrames = new ConcurrentDictionary<int, bool>();
        var bFrames = new ConcurrentDictionary<int, bool>();
        await using var a = await PatchingViewerAsync($"{address.GetLeftPart(UriPartial.Authority)}/charts-hub", aFrames, ct);
        await using var b = await PatchingViewerAsync(network.HubUrl, bFrames, ct);
        var x = Enumerable.Range(0, 2000).Select(i => (double)i).ToArray();
        var figure = Plt.Create().AddSubPlot(1, 1, 1, ax => ax.Plot(x, [.. x.Select(v => v * 7 % 13)]).WithTitle("frame 0")).Build();
        await publisher.PublishSvgAsync(Chart, figure, ct);
        await Eventually.HoldsAsync(() => aFrames.ContainsKey(0) && bFrames.ContainsKey(0));

        network.Hold();
        var published = new List<Task>();
        for (int frame = 1; frame <= Frames; frame++)
        {
            figure.SubPlots[0].Title = $"frame {frame}";
            published.Add(publisher.PublishSvgAsync(Chart, figure, ct));
        }

        await Eventually.HoldsAsync(() => aFrames.ContainsKey(Frames));
        Assert.Equal(2, subscriptions.Count(Chart));
        Assert.Equal([0], bFrames.Keys);

        network.Release();
        await Task.WhenAll(published).WaitAsync(TimeSpan.FromSeconds(30), ct);
        await Eventually.HoldsAsync(() => bFrames.ContainsKey(Frames), TimeSpan.FromSeconds(30));
    }

    private static async Task<HubConnection> PatchingViewerAsync(string hubUrl, ConcurrentDictionary<int, bool> frames, CancellationToken ct)
    {
        var connection = new HubConnectionBuilder().WithUrl(hubUrl, HttpTransportType.WebSockets).Build();
        void Took(string text)
        {
            foreach (Match match in Regex.Matches(text, @"frame (\d+)<"))
                frames[int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)] = true;
        }

        connection.On<string, string>("UpdateChartSvg", (_, svg) => Took(svg));
        connection.On<string, ChartSvgParts>("UpdateChartParts", (_, parts) => Took(string.Concat(parts.Axes.Select(axes => axes.Markup))));
        await connection.StartAsync(ct);
        await connection.InvokeAsync(nameof(ChartHub.SubscribeToParts), Chart, ct);
        return connection;
    }

    /// <summary>While one viewer's send has not ended, every publish returns and the other viewer is sent each picture; the viewer
    /// behind is then sent the picture whose send was under way and after it only the newest one, never the one in between.</summary>
    [Fact]
    public async Task AViewerWhoseSendHasNotEnded_HoldsUpNobody_AndIsSentOnlyTheNewestPictureAfterIt()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "fast");
        hub.Subscriptions.SubscribeToParts(Chart, "slow");
        var stalled = Stalled();
        hub.Proxy("slow").UpdateChartParts(Chart, Arg.Any<ChartSvgParts>()).Returns(stalled.Task, Task.CompletedTask);
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        var published = new List<Task>();
        foreach (string title in new[] { "one", "two", "three" })
        {
            figure.SubPlots[0].Title = title;
            published.Add(publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken));
        }

        await Eventually.HoldsAsync(() => published.All(publish => publish.IsCompleted));
        await hub.Proxy("fast").Received(3).UpdateChartParts(Chart, Arg.Any<ChartSvgParts>());
        stalled.SetResult();
        await Eventually.HoldsAsync(() => SentTo(hub.Proxy("slow")).Length == 3);
        string[] slowParts = [.. hub.Proxy("slow").ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IChartHubClient.UpdateChartParts))
            .Select(call => string.Concat(((ChartSvgParts)call.GetArguments()[1]!).Axes.Select(axes => axes.Markup)))];
        Assert.Equal(2, slowParts.Length);
        Assert.Contains(">one<", slowParts[0]);
        Assert.Contains(">three<", slowParts[1]);
    }

    /// <summary>A send that threw leaves the viewer holding something nobody knows: the next send to it is the whole document,
    /// never the parts changed since a picture it may not hold. The publish itself does not fail for it.</summary>
    [Fact]
    public async Task ASendThatThrew_IsFollowedByTheWholeDocument_SoTheViewerHoldsNoStalePart()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "broken");
        hub.Proxy("broken").UpdateChartParts(Chart, Arg.Any<ChartSvgParts>())
            .Returns(Task.FromException(new InvalidOperationException("the connection broke")), Task.CompletedTask);
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        figure.SubPlots[0].Title = "lost";
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        figure.SubPlots[0].Title = "after";
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("broken").Received(1).UpdateChartParts(Chart, Arg.Any<ChartSvgParts>());
        await hub.Proxy("broken").Received(1).UpdateChartSvg(Chart, Arg.Is<string>(svg => svg.Contains("data-mpl-part") && svg.Contains(">after<")));
        Assert.Equal(1, hub.Subscriptions.ViewerOf(Chart, "broken")!.Value.Slot.FaultedSendCount);
    }

    /// <summary>Who moved the view is told after the picture of that move, to a viewer behind as to any other.</summary>
    [Fact]
    public async Task WhoMovedTheView_NeverReachesAViewerBeforeThePictureOfTheMove()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "behind");
        var stalled = Stalled();
        hub.Proxy("behind").UpdateChartSvg(Chart, Arg.Any<string>()).Returns(stalled.Task);
        var publisher = hub.Publisher();
        var figure = TwoPanels();

        var first = publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        figure.SubPlots[0].Title = "moved";
        var moved = publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        var told = publisher.PublishViewChangeAsync(Chart, "mover", "Viewer 2", TestContext.Current.CancellationToken);
        await Eventually.HoldsAsync(() => first.IsCompleted && moved.IsCompleted && told.IsCompleted);
        Assert.Equal([nameof(IChartHubClient.UpdateChartSvg)], SentTo(hub.Proxy("behind")));

        stalled.SetResult();
        await Eventually.HoldsAsync(() => SentTo(hub.Proxy("behind")).Length == 3);
        Assert.Equal([nameof(IChartHubClient.UpdateChartSvg), nameof(IChartHubClient.UpdateChartParts), nameof(IChartHubClient.ViewChanged)],
            SentTo(hub.Proxy("behind")));
        await hub.Proxy("behind").Received(1).ViewChanged(Chart, "mover", "Viewer 2");
    }

    /// <summary>A pointer moves often: the relay of a cursor returns at once, and a viewer behind is sent the newest position of each
    /// pointer, the pointers in the order they first moved.</summary>
    [Fact]
    public async Task ACursorRelay_ReturnsAtOnce_AndAViewerBehindIsSentTheNewestPositionOfEachPointer()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe(Chart, "behind");
        hub.Subscriptions.Subscribe(Chart, "p1");
        hub.Subscriptions.Subscribe(Chart, "p2");
        var stalled = Stalled();
        hub.Proxy("behind").ReceiveCursor(Chart, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>(), Arg.Any<double>())
            .Returns(stalled.Task, Task.CompletedTask);

        Task[] relays =
        [
            hub.Hub("p1").OnCursor(new CursorEventPayload(Chart, 0, 1, 1)),
            hub.Hub("p1").OnCursor(new CursorEventPayload(Chart, 0, 2, 2)),
            hub.Hub("p2").OnCursor(new CursorEventPayload(Chart, 0, 5, 5)),
            hub.Hub("p1").OnCursor(new CursorEventPayload(Chart, 0, 3, 3)),
        ];
        Assert.All(relays, relay => Assert.True(relay.IsCompleted));

        stalled.SetResult();
        await Eventually.HoldsAsync(() => SentTo(hub.Proxy("behind")).Length == 3);
        double[] xs = [.. hub.Proxy("behind").ReceivedCalls().Select(call => (double)call.GetArguments()[4]!)];
        Assert.Equal([1.0, 3.0, 5.0], xs);
    }

    /// <summary>Every viewer that leaves is told to a viewer behind, however many left while it waited: a pointer that stayed on
    /// screen for a viewer who is gone would never go away.</summary>
    [Fact]
    public async Task AViewerWhoLeft_IsToldToAViewerBehind_NeverDropped()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe(Chart, "behind");
        foreach (string viewer in new[] { "pointer", "x", "y" }) hub.Subscriptions.Subscribe(Chart, viewer);
        var stalled = Stalled();
        hub.Proxy("behind").ReceiveCursor(Chart, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<double>(), Arg.Any<double>())
            .Returns(stalled.Task);
        await hub.Hub("pointer").OnCursor(new CursorEventPayload(Chart, 0, 1, 1));

        await hub.Hub("x").Unsubscribe(Chart);
        await hub.Hub("y").Unsubscribe(Chart);

        stalled.SetResult();
        await Eventually.HoldsAsync(() => SentTo(hub.Proxy("behind")).Length == 3);
        await hub.Proxy("behind").Received(1).ViewerLeft(Chart, "x");
        await hub.Proxy("behind").Received(1).ViewerLeft(Chart, "y");
    }

    /// <summary>A decorator that sends the picture elsewhere (the GraphQL subscriptions) is handed the plain SVG of the draw at once,
    /// while a viewer's send is still under way; a viewer that does not patch is sent that same SVG.</summary>
    [Fact]
    public async Task TheHandOn_ReturnsThePublishedSvg_WhileAViewersSendHasNotEnded()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "behind");
        hub.Subscriptions.Subscribe(Chart, "plain");
        hub.Proxy("behind").UpdateChartSvg(Chart, Arg.Any<string>()).Returns(Stalled().Task);
        IChartPublisher publisher = hub.Publisher();
        var figure = TwoPanels();

        var handOn = publisher.PublishSvgAndHandOnAsync(Chart, figure, TestContext.Current.CancellationToken);

        await Eventually.HoldsAsync(() => handOn.IsCompleted);
        Assert.Equal(figure.ToSvg(), await handOn);
        await hub.Proxy("plain").Received(1).UpdateChartSvg(Chart, figure.ToSvg());
    }

    [Fact]
    public async Task APublishHandsOnThePlainSvgItDrew_WhetherItWasSent_OrNothingChanged()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        IChartPublisher publisher = hub.Publisher();
        var figure = TwoPanels();

        string? first = await publisher.PublishSvgAndHandOnAsync(Chart, figure, TestContext.Current.CancellationToken);
        string? unchanged = await publisher.PublishSvgAndHandOnAsync(Chart, figure, TestContext.Current.CancellationToken);

        Assert.Equal(figure.ToSvg(), first);
        Assert.Equal(first, unchanged);
    }

    [Fact]
    public async Task WithoutTheSubscriptions_APublishHandsOnThePlainSvgItSentTheGroup()
    {
        var hub = new ChartHubDouble(Chart);
        IChartPublisher publisher = new ChartPublisher(hub.Context, new MatPlotLibNet.Serialization.ChartSerializer(), new SvgTransform());
        var figure = TwoPanels();

        string? handedOn = await publisher.PublishSvgAndHandOnAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Group.Received(1).UpdateChartSvg(Chart, handedOn!);
        Assert.Equal(figure.ToSvg(), handedOn);
    }

    /// <summary>A viewer that does not patch is sent the plain document in its own turn; a chart nobody is recorded as viewing still
    /// sends it to the chart's group, for whoever joined the group some other way.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ThePlainDocument_GoesToEachViewerThatDoesNotPatch_OrToTheGroupOfAChartNobodyViews(bool viewed)
    {
        var hub = new ChartHubDouble(Chart);
        if (viewed) hub.Subscriptions.Subscribe(Chart, "old");
        var figure = TwoPanels();

        await hub.Publisher().PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("old").Received(viewed ? 1 : 0).UpdateChartSvg(Chart, figure.ToSvg());
        await hub.Group.Received(viewed ? 0 : 1).UpdateChartSvg(Chart, figure.ToSvg());
    }

    [Fact]
    public async Task APatchingViewer_GetsTheWholeWrappedDocumentFirst_AndTheOthersThePlainOne()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe(Chart, "old");
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        var figure = TwoPanels();

        await hub.Publisher().PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("old").Received(1).UpdateChartSvg(Chart, figure.ToSvg());
        await hub.Proxy("new").Received(1).UpdateChartSvg(Chart, Arg.Is<string>(svg =>
            svg.Contains("<g data-mpl-part=\"axes-1\">") && svg.Contains("<g data-mpl-part=\"background\">")));
        await hub.Group.DidNotReceive().UpdateChartSvg(Arg.Any<string>(), Arg.Any<string>());
    }

    /// <summary>A change to one axes is that axes alone, for a viewer that holds the picture. One that left and came back while
    /// another stayed (so the chart's picture is still kept) dropped its picture when it left, so it is sent the whole document again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AChangeToOneAxes_SendsThatAxesAlone(bool leftAndCameBack)
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        hub.Subscriptions.SubscribeToParts(Chart, "bystander");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        if (leftAndCameBack)
        {
            hub.Subscriptions.Unsubscribe(Chart, "new");
            hub.Subscriptions.SubscribeToParts(Chart, "new");
        }

        // A colour moves nothing in the layout, so only the lower axes is drawn differently (a title would take room and move both).
        ((MatPlotLibNet.Models.Series.LineSeries)figure.SubPlots[1].Series[0]).Color = MatPlotLibNet.Styling.Colors.Red;
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        var expected = new SvgTransform().RenderDocument(figure).WrappedAxes(1);
        await hub.Proxy("new").Received(leftAndCameBack ? 0 : 1).UpdateChartParts(Chart, Arg.Is<ChartSvgParts>(parts =>
            parts.RootTag == null && parts.Background == null && parts.Overlay == null
            && parts.Axes.Count == 1 && parts.Axes[0].Index == 1 && parts.Axes[0].Markup == expected));
        await hub.Proxy("new").Received(leftAndCameBack ? 2 : 1).UpdateChartSvg(Arg.Any<string>(), Arg.Any<string>());
        await hub.Proxy("bystander").Received(1).UpdateChartParts(Chart, Arg.Any<ChartSvgParts>());
    }

    /// <summary>The same figure published again, and the same code built into a new figure for every publish (the pattern the docs
    /// show), with the salt a page leaves free: the picture of a chart is the same picture, so its ids are made of the chart it is
    /// published under and not of the figure that drew it. Each figure salting its ids with its own salt sent the whole document again
    /// on every publish of a figure built anew.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NothingChanged_SendsNothingToAnyone(bool builtAgain)
    {
        using var unpinned = Plt.Style.Context(new MatPlotLibNet.Styling.StyleSheet("unpinned",
            new Dictionary<string, object> { [MatPlotLibNet.Styling.RcParamKeys.SvgHashSalt] = string.Empty }));
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe(Chart, "old");
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await publisher.PublishSvgAsync(Chart, builtAgain ? TwoPanels() : figure, TestContext.Current.CancellationToken);
        await publisher.PublishSvgAsync(Chart, builtAgain ? TwoPanels() : figure, TestContext.Current.CancellationToken);

        await hub.Proxy("old").Received(1).UpdateChartSvg(Arg.Any<string>(), Arg.Any<string>());
        await hub.Proxy("new").Received(1).UpdateChartSvg(Arg.Any<string>(), Arg.Any<string>());
        await hub.Proxy("new").DidNotReceive().UpdateChartParts(Arg.Any<string>(), Arg.Any<ChartSvgParts>());
    }

    [Fact]
    public async Task ANewBackgroundOrOverlay_IsSentAsThatPartAlone()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        figure.AddText("a note on the figure", 0.5, 0.95);
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        figure.BackgroundColor = MatPlotLibNet.Styling.Colors.Black;
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        var document = new SvgTransform().RenderDocument(figure);
        await hub.Proxy("new").Received(1).UpdateChartParts(Chart, Arg.Is<ChartSvgParts>(parts =>
            parts.Overlay != null && parts.Overlay.Contains("a note on the figure") && parts.Background == null));
        await hub.Proxy("new").Received(1).UpdateChartParts(Chart, Arg.Is<ChartSvgParts>(parts =>
            parts.Background == document.WrappedBackground()));
    }

    [Fact]
    public async Task ASubplotAdded_SendsTheWholeWrappedDocumentAgain()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        figure.AddSubPlot().AddSeries(new MatPlotLibNet.Models.Series.LineSeries([1.0, 2], [2.0, 1]));
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("new").Received(2).UpdateChartSvg(Chart, Arg.Is<string>(svg => svg.Contains("data-mpl-part")));
        await hub.Proxy("new").DidNotReceive().UpdateChartParts(Arg.Any<string>(), Arg.Any<ChartSvgParts>());
    }

    [Fact]
    public async Task AZoomThatOnlyMovesTheRootsView_SendsTheNewRootTag()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        figure.ServerInteraction = true;
        figure.ChartId = Chart;
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        new MatPlotLibNet.Interaction.ZoomEvent(Chart, 0, 1.5, 2.5, 1.5, 2.5).ApplyTo(figure);
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        var document = new SvgTransform().RenderDocument(figure);
        await hub.Proxy("new").Received(1).UpdateChartParts(Chart, Arg.Is<ChartSvgParts>(parts =>
            parts.RootTag == document.RootTag && parts.Axes.Any(a => a.Index == 0)));
    }

    [Fact]
    public async Task AViewerWhoJoinsLater_GetsTheWholeDocument_WhileTheOthersGetThePatch()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "first");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        hub.Subscriptions.SubscribeToParts(Chart, "later");
        figure.SubPlots[0].Title = "changed";
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("later").Received(1).UpdateChartSvg(Chart, Arg.Is<string>(svg => svg.Contains("data-mpl-part") && svg.Contains("changed")));
        await hub.Proxy("later").DidNotReceive().UpdateChartParts(Arg.Any<string>(), Arg.Any<ChartSvgParts>());
        await hub.Proxy("first").Received(1).UpdateChartParts(Chart, Arg.Any<ChartSvgParts>());
    }

    [Fact]
    public async Task AViewerWhoJoinsWhileNothingChanges_StillGetsThePicture()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.Subscribe(Chart, "old");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        hub.Subscriptions.Subscribe(Chart, "old later");
        hub.Subscriptions.SubscribeToParts(Chart, "new later");
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("old later").Received(1).UpdateChartSvg(Chart, figure.ToSvg());
        await hub.Proxy("new later").Received(1).UpdateChartSvg(Chart, Arg.Is<string>(svg => svg.Contains("data-mpl-part")));
        await hub.Proxy("old").Received(1).UpdateChartSvg(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task AViewerWhoLeft_IsSentNothingMore()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "gone");
        var publisher = hub.Publisher();
        var figure = TwoPanels();
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        hub.Subscriptions.Unsubscribe(Chart, "gone");
        figure.SubPlots[0].Title = "changed";
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Proxy("gone").DidNotReceive().UpdateChartParts(Arg.Any<string>(), Arg.Any<ChartSvgParts>());
        await hub.Proxy("gone").Received(1).UpdateChartSvg(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ARendererThatIsNotTheLibrarys_SendsThePlainDocumentToTheGroup_EveryTime()
    {
        var hub = new ChartHubDouble(Chart);
        hub.Subscriptions.SubscribeToParts(Chart, "new");
        var renderer = Substitute.For<ISvgRenderer>();
        renderer.Render(Arg.Any<Figure>()).Returns("<svg/>");
        var publisher = new ChartPublisher(hub.Context, new MatPlotLibNet.Serialization.ChartSerializer(), renderer, hub.Subscriptions);
        var figure = TwoPanels();

        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Group.Received(2).UpdateChartSvg(Chart, "<svg/>");
    }

    [Fact]
    public async Task APublisherMadeWithoutTheSubscriptions_SendsThePlainDocumentToTheGroup_EveryTime()
    {
        var hub = new ChartHubDouble(Chart);
        var publisher = new ChartPublisher(hub.Context, new MatPlotLibNet.Serialization.ChartSerializer(), new SvgTransform());
        var figure = TwoPanels();

        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);
        await publisher.PublishSvgAsync(Chart, figure, TestContext.Current.CancellationToken);

        await hub.Group.Received(2).UpdateChartSvg(Chart, figure.ToSvg());
    }

    [Fact]
    public void ThePartsSubscriptions_AreKeptAndDroppedWithTheConnection()
    {
        var subscriptions = new ChartSubscriptions();
        subscriptions.SubscribeToParts(Chart, "a");
        subscriptions.Subscribe(Chart, "b");
        subscriptions.SubscribeToParts("other", "a");

        Assert.Equal(["a"], subscriptions.PartsConnectionsOf(Chart));
        Assert.Equal(["a", "b"], subscriptions.ConnectionsOf(Chart).Order(StringComparer.Ordinal));

        subscriptions.Disconnected("a");

        Assert.Empty(subscriptions.PartsConnectionsOf(Chart));
        Assert.Empty(subscriptions.PartsConnectionsOf("other"));
        Assert.Equal(["b"], subscriptions.ConnectionsOf(Chart));
        Assert.Empty(subscriptions.ConnectionsOf("none"));
        Assert.Empty(subscriptions.PartsConnectionsOf("none"));
    }

    [Fact]
    public async Task AClientThatImplementsTheHubInterfaceItself_IsNotBrokenByThePartsMethod()
    {
        // A default interface member: a class written against the interface before it existed still compiles and does nothing.
        IChartHubClient bare = new BareHubClient();

        await bare.UpdateChartParts(Chart, new ChartSvgParts(null, null, null, []));
    }
}
