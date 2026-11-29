// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Blazor.Tests.Infrastructure;
using MatPlotLibNet.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace MatPlotLibNet.Blazor.Tests;

/// <summary>Phase X.11.c (v1.7.2, 2026-04-19) — exercises the
/// <see cref="ChartSubscriptionClient"/> ConnectAsync + Subscribe + UpdateChartSvg
/// receive flow against a real ASP.NET Core SignalR hub provided by the
/// <see cref="StreamingHostFixture"/>. The ConnectAsync body needs a live hub, which no other test reaches.
/// This class:
///   - Exercises ConnectAsync's full body (HubConnectionBuilder configuration,
///     On&lt;...&gt; handler registration, StartAsync)
///   - Exercises SubscribeAsync with a connected hub
///   - Exercises the OnSvgUpdated callback closure by publishing a
///     frame from the hub side and asserting the callback fires
///   - Exercises UnsubscribeAsync with a connected hub
///   - Exercises DisposeAsync with a connected hub, including the
///     try/catch around DisposeAsync.</summary>
public class ChartSubscriptionClientHubTests : IClassFixture<StreamingHostFixture>
{
    private readonly StreamingHostFixture _fixture;

    public ChartSubscriptionClientHubTests(StreamingHostFixture fixture) => _fixture = fixture;

    /// <summary>ConnectAsync against a real hub → IsConnected returns true.
    /// Disposing closes the connection cleanly.</summary>
    [Fact]
    public async Task ConnectAsync_AgainstRealHub_IsConnected()
    {
        await using var client = new ChartSubscriptionClient();
        await client.ConnectAsync(_fixture.HubUrl, TestContext.Current.CancellationToken);
        Assert.True(client.IsConnected);
    }

    /// <summary>Full subscribe → publish → callback flow. The OnSvgUpdated closure
    /// only fires when a published "UpdateChartSvg" message arrives;
    /// this exercises the closure body for the chartId+svg arguments.</summary>
    [Fact]
    public async Task Subscribe_ThenPublishSvg_InvokesOnSvgUpdatedCallback()
    {
        await using var client = new ChartSubscriptionClient();
        var tcs = new TaskCompletionSource<(string id, string svg)>();
        client.OnSvgUpdated((id, svg) => { tcs.TrySetResult((id, svg)); return Task.CompletedTask; });
        await client.ConnectAsync(_fixture.HubUrl, TestContext.Current.CancellationToken);
        await client.SubscribeAsync("chart-x11c", TestContext.Current.CancellationToken);

        var fig = Plt.Create().WithTitle("Live X.11.c").Plot([1.0], [2.0]).Build();
        await _fixture.Publisher.PublishSvgAsync("chart-x11c", fig, TestContext.Current.CancellationToken);

        var received = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("chart-x11c", received.id);
        Assert.Contains("Live X.11.c", received.svg);
    }

    /// <summary>Subscribe + Unsubscribe round-trip — both calls take their hub-connected
    /// arms run. After Unsubscribe, subsequent publishes do NOT invoke the callback.</summary>
    /// <summary>A chart is left when the last of its watchers leaves: two components showing one chart through one client, one
    /// of which goes, leave the other one watching. The server keeps a connection in a chart, not a count, so the first leave
    /// silenced both.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Unsubscribe_StopsCallbackFromFiring_OnceTheLastWatcherLeaves(int watchers)
    {
        await using var client = new ChartSubscriptionClient();
        var fired = false;
        string chart = "chart-x11c-unsub-" + watchers;
        client.OnSvgUpdated((id, svg) => { fired = true; return Task.CompletedTask; });
        await client.ConnectAsync(_fixture.HubUrl, TestContext.Current.CancellationToken);
        for (int i = 0; i < watchers; i++) await client.SubscribeAsync(chart, TestContext.Current.CancellationToken);
        await client.UnsubscribeAsync(chart, TestContext.Current.CancellationToken);

        var fig = Plt.Create().Plot([1.0], [2.0]).Build();
        await _fixture.Publisher.PublishSvgAsync(chart, fig, TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(watchers > 1, fired);
    }

    /// <summary>DisposeAsync after a real connect takes its connected path, with the
    /// inner try/catch. Forward-regression guard for the cleanup contract.</summary>
    [Fact]
    public async Task DisposeAsync_AfterConnect_ClosesConnectionCleanly()
    {
        var client = new ChartSubscriptionClient();
        await client.ConnectAsync(_fixture.HubUrl, TestContext.Current.CancellationToken);
        Assert.True(client.IsConnected);
        await client.DisposeAsync();
    }

    /// <summary>BUG B1(a) repro (council-main-a5fe781-20260704.stap3.md, blocking #1) —
    /// a second ConnectAsync call must dispose the prior HubConnection before building
    /// a new one. Pre-fix, the prior hub was silently overwritten and orphaned — kept
    /// alive forever by WithAutomaticReconnect (zombie reconnect loop). Uses the
    /// internal hub-factory seam (drives the real ConnectAsync flow against the real
    /// hub fixture; only the returned HubConnection references are captured for
    /// post-hoc inspection, production logic is untouched).</summary>
    /// <summary>Connected again to the hub it is connected to (a second component sharing the client), the client keeps its one
    /// connection, and the charts it watches keep their updates; connected to another hub, it lets the first connection go and
    /// joins its charts again on the new one. Connecting again always built a new connection, which had joined no chart.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConnectAsync_CalledTwice_KeepsOneConnectionPerHub_AndTheChartsItWatches(bool sameHub)
    {
        var ct = TestContext.Current.CancellationToken;
        var connector = new RecordingHubConnector();
        var builtHubs = connector.Built;
        await using var client = new ChartSubscriptionClient(connector);
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.OnSvgUpdated((id, svg) => { received.TrySetResult(id); return Task.CompletedTask; });
        string chart = "chart-connect-twice-" + sameHub;

        await client.ConnectAsync(_fixture.HubUrl, ct);
        await client.SubscribeAsync(chart, ct);
        await client.ConnectAsync(sameHub ? _fixture.HubUrl : _fixture.HubUrl + "?second", ct);
        await _fixture.Publisher.PublishSvgAsync(chart, Plt.Create().Plot([1.0], [2.0]).Build(), ct);

        Assert.Equal(chart, await received.Task.WaitAsync(TimeSpan.FromSeconds(5), ct));
        Assert.Equal(sameHub ? 1 : 2, builtHubs.Count);
        Assert.Equal(HubConnectionState.Connected, builtHubs[^1].State);
        if (!sameHub) Assert.Equal(HubConnectionState.Disconnected, builtHubs[0].State);
    }

    /// <summary>BUG B1(b) repro — the IDisposable tokens returned by hub.On(...) must be
    /// disposed (unregistered) rather than discarded. Pre-fix, ConnectAsync's two
    /// `_hub.On&lt;string,string&gt;(...)` return values were never captured, so a
    /// handler could never be unregistered short of disposing the whole hub. Uses the
    /// internal handler-registration seam to wrap (not replace) the real token so the
    /// real ConnectAsync/DisposeAsync flow still runs unchanged.</summary>
    [Fact]
    public async Task DisposeAsync_DisposesSubscriptionTokens()
    {
        var connector = new RecordingHubConnector();
        var client = new ChartSubscriptionClient(connector);

        await client.ConnectAsync(_fixture.HubUrl, TestContext.Current.CancellationToken);
        await client.DisposeAsync();

        Assert.Equal(2, connector.TokensDisposed);
    }
}
