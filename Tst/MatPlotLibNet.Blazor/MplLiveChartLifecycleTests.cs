// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json;
using Bunit;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Models;
using MatPlotLibNet.Tests;

namespace MatPlotLibNet.Blazor.Tests;

/// <summary>Phase J.1 of the v1.7.2 follow-on plan — behavioural coverage for
/// <see cref="MplLiveChart"/> SignalR subscription lifecycle. Pre-J.1 only
/// static render tests of <see cref="MplChart"/> existed; the live-chart
/// subscription / dispose path had zero coverage.
///
/// <para>Uses <see cref="RecordingSubscriptionClient"/> injected via the
/// <c>Client</c> parameter so tests can drive the callback path and observe
/// re-render without a running SignalR server.</para></summary>
[Collection("ChartDiagnosticsGlobalState")]
public class MplLiveChartLifecycleTests : BunitContext
{
    /// <summary>A rooted <c>HubUrl</c> reaches the client RESOLVED against the base URI, not verbatim.
    /// This assertion used to pin <c>"/hub"</c> — pinning a defect: SignalR feeds the value to
    /// <c>new Uri(...)</c>, which throws <see cref="UriFormatException"/> on Windows for a rooted path
    /// (and yields a bogus <c>file://</c> URI on Unix), so a live chart on the component's own default
    /// <c>"/charts-hub"</c> never connected — the initial figure rendered and nothing ever updated.</summary>
    [Fact]
    public void OnAfterRender_CallsConnectAndSubscribe()
    {
        var fake = new RecordingSubscriptionClient();
        var cut = Render<MplLiveChart>(parameters => parameters
            .Add(p => p.ChartId, "chart-1")
            .Add(p => p.HubUrl, "/hub")
            .Add(p => p.Client, fake));

        Assert.Equal("http://localhost/hub", fake.HubUrl);
        Assert.Equal("chart-1", fake.Subscribed[^1]);
    }

    [Fact]
    public void ReceiveSvg_ForMatchingChartId_UpdatesDom()
    {
        var fake = new RecordingSubscriptionClient();
        var cut = Render<MplLiveChart>(parameters => parameters
            .Add(p => p.ChartId, "chart-1")
            .Add(p => p.Client, fake));

        // Simulate server push.
        var svg = "<svg data-test=\"updated\"><text>hello</text></svg>";
        fake.FireSvg("chart-1", svg);
        cut.Render();  // flush

        Assert.Contains("data-test=\"updated\"", cut.Markup);
    }

    [Fact]
    public void ReceiveSvg_ForDifferentChartId_IsIgnored()
    {
        var fake = new RecordingSubscriptionClient();
        var cut = Render<MplLiveChart>(parameters => parameters
            .Add(p => p.ChartId, "chart-1")
            .Add(p => p.Client, fake));

        fake.FireSvg("chart-2", "<svg data-unrelated=\"true\" />");
        cut.Render();

        Assert.DoesNotContain("data-unrelated", cut.Markup);
    }

    /// <summary>BUG B4 repro (council-main-a5fe781-20260704.stap3.md, blocking #4) —
    /// the component must NOT dispose a Client that was injected (unowned) via the
    /// Client parameter; ownership belongs to the DI container/host app. Pre-fix,
    /// DisposeAsync unconditionally disposed whatever client was in use, injected
    /// or not — this test replaces the old (buggy-behavior-pinning) DisposeAsync_
    /// DisposesClient test, which asserted the opposite (Disposed == true) for an
    /// injected client.</summary>
    [Fact]
    public async Task MplLiveChart_InjectedClient_NotDisposedOnTeardown()
    {
        var fake = new RecordingSubscriptionClient();
        var cut = Render<MplLiveChart>(parameters => parameters
            .Add(p => p.ChartId, "chart-1")
            .Add(p => p.Client, fake));

        await ((IAsyncDisposable)cut.Instance).DisposeAsync();
        Assert.False(fake.Disposed);
        // It leaves its chart, so the server stops sending a chart nobody shows; the client counts who watches what.
        Assert.Equal(["chart-1"], fake.Unsubscribed);
    }

    /// <summary>Each way the hub fails, the reason the component says it by, and whether the page side is attached after it: a
    /// connect that failed leaves no connection to send gestures through, so nothing is attached (attaching anyway said a second
    /// diagnostic, a mount module the missing hub does not serve); a chart the hub refuses leaves the connection up.</summary>
    public static TheoryData<string, string, bool> HubFailures { get; } = new()
    {
        { "connect", ChartReasons.LiveChartCannotConnect.Id, false },
        { "hub not mapped", ChartReasons.LiveChartCannotConnect.Id, false },
        { "subscribe", ChartReasons.LiveChartCannotSubscribe.Id, true },
    };

    /// <summary>A hub that cannot be reached, that the server does not map, or that refuses the chart costs the chart its updates,
    /// not the page: the connect used to throw out of the render, which ends a Blazor Server circuit with every component on it. Each
    /// is said once, with the words of what failed (for a hub not mapped, the call that maps it).</summary>
    [Theory]
    [MemberData(nameof(HubFailures))]
    public void AHubThatCannotBeReachedOrRefusesTheChart_IsSaidOnce_AndDoesNotThrowOutOfTheRender(string failing, string said, bool attached)
    {
        using var diagnostics = new DiagnosticsCapture();
        var module = JSInterop.SetupModule("./_content/MatPlotLibNet.Blazor/mplLiveChart.js");
        module.SetupVoid("attach", _ => true).SetVoidResult();
        module.SetupVoid("mount", _ => true).SetVoidResult();
        var failure = failing == "hub not mapped"
            ? ChartReasons.HubNotMapped.RefusalAs(text => new HttpRequestException(text, null, HttpStatusCode.NotFound), "http://localhost/charts-hub")
            : new HttpRequestException("no hub here");
        var fake = failing == "subscribe" ? new SendingClient { SubscribeFails = failure } : new SendingClient { ConnectFails = failure };

        var cut = Render<MplLiveChart>(parameters => parameters.Add(p => p.ChartId, "chart-1").Add(p => p.Client, fake));

        cut.WaitForAssertion(() =>
        {
            Assert.Single(diagnostics.Seen);
            Assert.Equal(attached ? 1 : 0, module.Invocations["attach"].Count);
        });
        var diagnostic = Assert.Single(diagnostics.Seen);
        Assert.Equal(said, diagnostic.Id);
        Assert.Contains(failure.Message, diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(fake.Subscribed);
    }

    /// <summary>A page that cannot be attached to (prerendering, a circuit that is gone, a module the host did not serve) costs the
    /// chart its gestures, not the page: the failure is said once, by the reason that names it, nothing is thrown out of the render,
    /// no message source is followed, and the picture is left to the markup as no mount module is there to put it in place.</summary>
    [Fact]
    public void APageThatCannotBeAttachedTo_IsSaidOnce_AndTheChartKeepsItsMarkup()
    {
        using var diagnostics = new DiagnosticsCapture();
        var module = JSInterop.SetupModule("./_content/MatPlotLibNet.Blazor/mplLiveChart.js");
        var failure = new InvalidOperationException("no page to attach to");
        module.SetupVoid("attach", _ => true).SetException(failure);
        module.SetupVoid("mount", _ => true).SetVoidResult();
        var fake = new SendingClient();

        var cut = Render<MplLiveChart>(parameters => parameters.Add(p => p.ChartId, "chart-1").Add(p => p.Client, fake));

        cut.WaitForAssertion(() => Assert.Single(diagnostics.Seen));
        var diagnostic = Assert.Single(diagnostics.Seen);
        Assert.Equal(ChartReasons.LiveChartCannotAttach.Id, diagnostic.Id);
        Assert.Contains(failure.Message, diagnostic.Message, StringComparison.Ordinal);
        Assert.Same(failure, diagnostic.Exception);
        Assert.Empty(module.Invocations["mount"]);
    }

    /// <summary>A client that also sends gestures, as the Blazor client does, so the component would attach the page side.</summary>
    private sealed class SendingClient : RecordingSubscriptionClient, IChartGestureSender
    {
        public Task SendGestureAsync(string method, JsonElement payload, CancellationToken ct = default) => Task.CompletedTask;
    }

    /// <summary>A component given another chart id (a list keyed by place, a route parameter) follows it: it watched the first
    /// chart for good and dropped every update of the new one.</summary>
    [Fact]
    public void AChartIdThatChanges_IsWatchedInsteadOfTheOldOne()
    {
        var fake = new RecordingSubscriptionClient();
        var cut = Render<MplLiveChart>(parameters => parameters.Add(p => p.ChartId, "chart-1").Add(p => p.Client, fake));

        cut.Render(parameters => parameters.Add(p => p.ChartId, "chart-2"));

        Assert.Equal(["chart-1", "chart-2"], fake.Subscribed);
        Assert.Equal(["chart-1"], fake.Unsubscribed);
    }

    /// <summary>The initial figure is drawn before the hub pushes anything.</summary>
    [Fact]
    public void InitialFigure_IsShownBeforeAnyPush()
    {
        var figure = Plt.Create().WithTitle("first view").Plot([1.0, 2.0], [3.0, 4.0]).Build();

        var cut = Render<MplLiveChart>(parameters => parameters
            .Add(p => p.ChartId, "chart-1")
            .Add(p => p.InitialFigure, figure)
            .Add(p => p.Client, new RecordingSubscriptionClient()));

        Assert.Contains(">first view<", cut.Markup);
    }
}
