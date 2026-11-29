// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace MatPlotLibNet.Blazor.Tests;

/// <summary>A live chart that a viewer can zoom and pan. The script inside the SVG runs in the page, the connection to the
/// server is held by the .NET client, and between them sits a small module: the component hands it a bridge, the script
/// sends its gestures through the module's proxy, the bridge forwards them to the client, and the messages about the other
/// viewers come back the same way. A redrawn picture is not mounted while the viewer is in the middle of a drag.</summary>
public class MplLiveChartGestureTests : BunitContext
{
    private const string Module = "./_content/MatPlotLibNet.Blazor/mplLiveChart.js";

    /// <summary>A client that also sends gestures and hands on messages: what the Blazor client is.</summary>
    private sealed class LiveClient : RecordingSubscriptionClient, IChartSubscriptionClient, IChartGestureSender, IChartMessageSource
    {
        private readonly List<Func<string, string, Task>> _svg = [];
        private readonly List<Func<string, JsonElement, Task>> _messages = [];

        public List<(string Method, string Payload)> Sent { get; } = [];
        public int SvgSubscribers => _svg.Count;
        public int MessageSubscribers => _messages.Count;

        public IDisposable SubscribeSvgUpdates(Func<string, string, Task> handler)
        {
            _svg.Add(handler);
            return new Token(() => _svg.Remove(handler));
        }

        public IDisposable SubscribeMessages(Func<string, JsonElement, Task> handler)
        {
            _messages.Add(handler);
            return new Token(() => _messages.Remove(handler));
        }

        public Task SendGestureAsync(string method, JsonElement payload, CancellationToken ct = default)
        {
            Sent.Add((method, payload.GetRawText()));
            return Task.CompletedTask;
        }

        public Task PushSvgAsync(string id, string svg) => Task.WhenAll(_svg.ToArray().Select(h => h(id, svg)));
        public Task PushMessageAsync(string method, string argsJson)
        {
            using var doc = JsonDocument.Parse(argsJson);
            var args = doc.RootElement.Clone();
            return Task.WhenAll(_messages.ToArray().Select(h => h(method, args)));
        }

        private sealed class Token(Action remove) : IDisposable { public void Dispose() => remove(); }
    }

    private BunitJSModuleInterop Module_() => JSInterop.SetupModule(Module);

    private (IRenderedComponent<MplLiveChart> Cut, LiveClient Client, LiveChartBridge Bridge, BunitJSModuleInterop Js)
        Mount(string chartId = "chart-1")
    {
        var client = new LiveClient();
        var js = Module_();
        js.SetupVoid("attach", _ => true).SetVoidResult();
        js.SetupVoid("mount", _ => true).SetVoidResult();
        js.SetupVoid("deliver", _ => true).SetVoidResult();

        var cut = Render<MplLiveChart>(p => p.Add(c => c.ChartId, chartId).Add(c => c.Client, client));

        // The component attaches to the page after its first render, in a continuation.
        cut.WaitForAssertion(() => Assert.Equal(1, client.MessageSubscribers));
        var attach = js.Invocations["attach"].Single();
        var bridge = ((DotNetObjectReference<LiveChartBridge>)attach.Arguments[1]!).Value;
        return (cut, client, bridge, js);
    }

    [Fact]
    public void TheHostElement_IsMarkedAsTheChartsLiveHost_AndTheModuleIsAttachedToIt()
    {
        var (cut, _, _, js) = Mount("chart-7");

        Assert.Contains("data-mpl-live=\"chart-7\"", cut.Markup);
        Assert.Single(js.Invocations["attach"]);
    }

    /// <summary>The chart is made interactive only once it is connected and watched: a gesture the reader makes on it reaches the
    /// server and is answered. The page side was attached first, and a wheel in that gap went nowhere (the release job's browser
    /// test lost its first wheel on a slow runner).</summary>
    [Fact]
    public void ThePageSide_IsAttached_OnlyOnceTheChartIsConnectedAndWatched()
    {
        var client = new LiveClient();
        var js = Module_();
        bool watchedWhenAttached = false;
        js.SetupVoid("attach", _ =>
        {
            watchedWhenAttached = client.IsConnected && client.Subscribed.Contains("chart-1");
            return true;
        }).SetVoidResult();
        js.SetupVoid("mount", _ => true).SetVoidResult();

        var cut = Render<MplLiveChart>(p => p.Add(c => c.ChartId, "chart-1").Add(c => c.Client, client));

        cut.WaitForAssertion(() => Assert.Single(js.Invocations["attach"]));
        Assert.True(watchedWhenAttached, "the page side was attached before the chart was connected and watched");
    }

    [Fact]
    public async Task AGestureTheScriptSends_IsForwardedToTheClient()
    {
        var (_, client, bridge, _) = Mount();
        using var doc = JsonDocument.Parse("{\"chartId\":\"chart-1\",\"axesIndex\":0,\"xMin\":1,\"xMax\":2,\"yMin\":3,\"yMax\":4}");

        await bridge.Send("OnZoom", doc.RootElement.Clone());

        var (method, payload) = Assert.Single(client.Sent);
        Assert.Equal("OnZoom", method);
        Assert.Contains("\"xMax\":2", payload);
    }

    [Fact]
    public async Task AMessageAboutAnotherViewer_IsPassedOnToThePageWithItsArguments()
    {
        var (_, client, _, js) = Mount();

        await client.PushMessageAsync("ReceiveCursor", "[\"chart-1\",\"v2\",\"Viewer 2\",0,1.5,2.5]");

        var call = Assert.Single(js.Invocations["deliver"]);
        Assert.Equal("ReceiveCursor", call.Arguments[1]);
    }

    /// <summary>With the page side attached, every picture goes to the page's mount module, the one owner of what a mount does
    /// (run the picture's scripts, hold a redraw back while the viewer is in the middle of a drag): first the picture shown, so its
    /// script runs with the connection there, then every redraw.</summary>
    [Fact]
    public async Task EveryPicture_IsMountedByThePagesMountModule()
    {
        var (cut, client, _, js) = Mount();

        await client.PushSvgAsync("chart-1", "<svg data-test=\"now\"/>");

        var mounts = js.Invocations["mount"];
        Assert.Equal(2, mounts.Count);
        Assert.Equal("<svg data-test=\"now\"/>", mounts[^1].Arguments[1]);
        Assert.DoesNotContain("data-test=\"now\"", cut.Markup);   // Blazor leaves the picture to the page
    }

    [Fact]
    public async Task WhenTheComponentGoesAway_ItLeavesNothingBehindOnTheSharedClient()
    {
        var (cut, client, _, _) = Mount();
        Assert.Equal(1, client.SvgSubscribers);
        Assert.Equal(1, client.MessageSubscribers);

        await cut.Instance.DisposeAsync();

        Assert.Equal(0, client.SvgSubscribers);
        Assert.Equal(0, client.MessageSubscribers);
        Assert.False(client.Disposed);   // the client is the host application's: only a client the component made is disposed
    }

    [Fact]
    public async Task AClosedCircuit_DoesNotMakeTheDisposeThrow()
    {
        var (cut, _, _, js) = Mount();
        js.Mode = JSRuntimeMode.Loose;

        var thrown = await Record.ExceptionAsync(async () => await cut.Instance.DisposeAsync());

        Assert.Null(thrown);
    }

    /// <summary>The three ways the interop says a page is gone: the circuit closed, the call was cancelled, or the runtime is no longer
    /// there to call.</summary>
    public static TheoryData<string> GoneWays => ["disconnected", "cancelled", "no runtime"];

    private static Exception Gone(string way) => way switch
    {
        "disconnected" => new JSDisconnectedException("the circuit closed"),
        "cancelled" => new TaskCanceledException(),
        _ => new InvalidOperationException("no runtime"),
    };

    [Theory]
    [MemberData(nameof(GoneWays))]
    public async Task APictureForAPageThatIsGone_IsMountedAnyway(string way)
    {
        var (cut, client, _, js) = Mount();
        js.SetupVoid("mount", _ => true).SetException(Gone(way));

        await client.PushSvgAsync("chart-1", "<svg data-test=\"late\"/>");
        cut.Render();

        Assert.Contains("data-test=\"late\"", cut.Markup);
    }

    /// <summary>A mount the page takes its time over (its module is still loading) is waited for: the picture is the page's once it
    /// completes, and Blazor does not render it in the page's place meanwhile.</summary>
    [Fact]
    public async Task AMountThePageTakesItsTimeOver_IsWaitedFor_AndLeftToThePage()
    {
        var (cut, client, _, js) = Mount();
        var slow = js.SetupVoid("mount", _ => true);

        var handing = client.PushSvgAsync("chart-1", "<svg data-test=\"slow\"/>");
        Assert.False(handing.IsCompleted);
        slow.SetVoidResult();
        await handing;
        cut.Render();

        Assert.DoesNotContain("data-test=\"slow\"", cut.Markup);
    }

    /// <summary>A mount the page fails at for another reason (its script threw) is no page that is gone: the failure reaches the
    /// client that handed the picture over, and Blazor does not render the picture in the page's place.</summary>
    [Fact]
    public async Task AMountThePageFailsAt_ReachesTheClient_AndIsNotTakenForAPageThatIsGone()
    {
        var (cut, client, _, js) = Mount();
        js.SetupVoid("mount", _ => true).SetException(new JSException("the page's script threw"));

        var thrown = await Record.ExceptionAsync(() => client.PushSvgAsync("chart-1", "<svg data-test=\"failed\"/>"));
        cut.Render();

        Assert.IsType<JSException>(thrown);
        Assert.DoesNotContain("data-test=\"failed\"", cut.Markup);
    }

    [Theory]
    [MemberData(nameof(GoneWays))]
    public async Task AMessageForAPageThatIsGone_IsDropped(string way)
    {
        var (_, client, _, js) = Mount();
        js.SetupVoid("deliver", _ => true).SetException(Gone(way));

        var thrown = await Record.ExceptionAsync(() => client.PushMessageAsync("ViewerLeft", "[\"chart-1\",\"v2\"]"));

        Assert.Null(thrown);
    }

    [Theory]
    [InlineData("disconnected")]
    [InlineData("cancelled")]
    public async Task ACircuitThatClosesBeforeTheModuleIsDisposed_DoesNotMakeTheDisposeThrow(string way)
    {
        Services.AddSingleton<IJSRuntime>(new GoneAtTeardownRuntime(Gone(way)));
        var client = new LiveClient();
        var cut = Render<MplLiveChart>(p => p.Add(c => c.ChartId, "chart-1").Add(c => c.Client, client));
        cut.WaitForAssertion(() => Assert.Equal(1, client.MessageSubscribers));

        var thrown = await Record.ExceptionAsync(async () => await cut.Instance.DisposeAsync());

        Assert.Null(thrown);
    }

    [Fact]
    public async Task AModuleThatLetsGoLater_IsWaitedFor()
    {
        Services.AddSingleton<IJSRuntime>(new GoneAtTeardownRuntime(null));
        var client = new LiveClient();
        var cut = Render<MplLiveChart>(p => p.Add(c => c.ChartId, "chart-1").Add(c => c.Client, client));
        cut.WaitForAssertion(() => Assert.Equal(1, client.MessageSubscribers));

        await cut.Instance.DisposeAsync();

        Assert.Equal(0, client.MessageSubscribers);
    }

    [Fact]
    public async Task AComponentThatWasNeverShown_HasNothingToTakeAway()
    {
        var thrown = await Record.ExceptionAsync(async () => await new MplLiveChart().DisposeAsync());

        Assert.Null(thrown);
    }

    /// <summary>A page whose module imports and attaches, and whose circuit is gone by the time the component lets the module go.</summary>
    /// <summary>A runtime whose module, at teardown, fails as <paramref name="gone"/> says, or takes a while to let go when that is null.</summary>
    private sealed class GoneAtTeardownRuntime(Exception? gone) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            new((TValue)(object)new GoneAtTeardownModule(gone));

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);
    }

    private sealed class GoneAtTeardownModule(Exception? gone) : IJSObjectReference
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;

        public ValueTask DisposeAsync() => gone is null ? new ValueTask(Task.Delay(20)) : throw gone;
    }
}
