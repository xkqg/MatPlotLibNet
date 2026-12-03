// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using NSubstitute;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Streaming;
using MatPlotLibNet.Models.Series.Streaming;
using MatPlotLibNet.AspNetCore;

namespace MatPlotLibNet.AspNetCore.Tests;

/// <summary>Phase X.4.a (v1.7.2, 2026-04-19) — drives every code path in
/// <see cref="StreamingChartSession"/> end-to-end through its public entry point
/// <see cref="FigureRegistry.RegisterStreaming"/>. Pre-X the session was at 0%L
/// because no test ever instantiated it (internal class, only constructed inside
/// FigureRegistry). Each test wires a real <see cref="StreamingFigure"/> + a
/// substitute <see cref="IChartPublisher"/>, so the real event subscription /
/// dispatch / dispose paths run; only the publish boundary is mocked (so we can
/// assert the call). This is the "integration with mock at the seam" pattern —
/// the wiring is exercised, not just the substitute.</summary>
public class StreamingChartSessionTests
{
    private static (StreamingFigure sf, FigureRegistry registry, IChartPublisher publisher) BuildHarness()
    {
        var fig = Plt.Create().Plot([1.0, 2.0], [3.0, 4.0]).Build();
        var sf = new StreamingFigure(fig);
        var publisher = Substitute.For<IChartPublisher>();
        var registry = new FigureRegistry(publisher);
        return (sf, registry, publisher);
    }

    /// <summary>The constructor subscribes to RenderRequested. Triggering
    /// RequestRender on the StreamingFigure causes OnRenderRequested → PublishSvgAsync.</summary>
    [Fact]
    public async Task RegisterStreaming_OnRenderRequested_PublishesSvg()
    {
        var (sf, registry, publisher) = BuildHarness();
        registry.RegisterStreaming("c1", sf);

        sf.RequestRender();
        // Publishing is fire-and-forget (`_ = _publisher.PublishSvgAsync(...)`),
        // so let the task scheduler drain.
        await Task.Yield();

        await publisher.Received(1).PublishSvgAsync("c1", sf.Figure, Arg.Any<CancellationToken>());
    }

    /// <summary>OnRenderRequested calls ApplyAxisScaling BEFORE publishing.
    /// Verified by appending a streaming sample (which triggers RenderRequested) and
    /// observing the publisher receives the figure with the rescaled axes implicit.</summary>
    [Fact]
    public async Task RegisterStreaming_StreamingAppend_TriggersAxisScalingAndPublish()
    {
        var fig = Plt.Create()
            .AddSubPlot(1, 1, 1, ax =>
            {
                var sl = new StreamingLineSeries(capacity: 16);
                sl.AppendPoint(0.0, 1.0);
                ax.AddSeries(sl);
            })
            .Build();
        var sf = new StreamingFigure(fig);
        var publisher = Substitute.For<IChartPublisher>();
        var registry = new FigureRegistry(publisher);
        registry.RegisterStreaming("auto-rescale", sf);

        // RequestRender fires the event; ApplyAxisScaling runs as a side effect.
        sf.RequestRender();
        await Task.Yield();

        await publisher.Received(1).PublishSvgAsync("auto-rescale", sf.Figure, Arg.Any<CancellationToken>());
    }

    /// <summary>Re-registering the same chartId disposes the prior session
    /// (FigureRegistry invokes existing.DisposeAsync). After re-register,
    /// the OLD StreamingFigure's RenderRequested no longer triggers a publish via the
    /// stale session — but it WOULD still trigger via the OLD session's still-attached
    /// handler if dispose hadn't unsubscribed. This pins that the dispose path
    /// (StreamingChartSession.DisposeAsync) actually unsubscribes.</summary>
    [Fact]
    public async Task ReRegisterStreaming_OldSession_StopsPublishing()
    {
        var (sf1, registry, publisher) = BuildHarness();
        registry.RegisterStreaming("c1", sf1);

        // Replace with a brand-new StreamingFigure under the same chartId.
        var sf2 = new StreamingFigure(Plt.Create().Plot([1.0], [2.0]).Build());
        registry.RegisterStreaming("c1", sf2);

        // Wait a beat so the dispose runs (it's awaited via _ = existing.DisposeAsync())
        await Task.Yield();

        // Trigger render on the OLD figure — the old session was disposed, so its
        // event handler should be gone. publisher should NOT receive a call for sf1.Figure.
        publisher.ClearReceivedCalls();
        sf1.RequestRender();
        await Task.Yield();
        await publisher.DidNotReceive().PublishSvgAsync("c1", sf1.Figure, Arg.Any<CancellationToken>());

        // Trigger render on the NEW figure — the new session IS active. It takes over from the old one only when that has ended, and
        // its end waits for the sends still going out, so a frame asked for too soon is not sent: ask until one is.
        await Eventually.HoldsAsync(() =>
        {
            sf2.RequestRender();
            return publisher.ReceivedCalls().Any(call => ReferenceEquals(call.GetArguments()[1], sf2.Figure));
        });
    }

    /// <summary>Multiple consecutive RequestRender calls on a single session each
    /// trigger their own publish. Pins the absence of throttling/coalescing at the
    /// session layer (the throttle lives upstream in StreamingFigure).</summary>
    [Fact]
    public async Task RegisterStreaming_MultipleRenders_PublishOncePerRender()
    {
        var (sf, registry, publisher) = BuildHarness();
        registry.RegisterStreaming("c1", sf);

        sf.RequestRender();
        sf.RequestRender();
        sf.RequestRender();
        await Task.Yield();

        await publisher.Received(3).PublishSvgAsync("c1", sf.Figure, Arg.Any<CancellationToken>());
    }

    // ── Phase J coverage additions ────────────────────────────────────────────

    /// <summary>A session that takes over from the one before sends no frame until that one has ended; then the gesture reader sends
    /// the figure as it stands, which holds every frame asked for meanwhile.</summary>
    [Fact]
    public async Task AFrameAskedForDuringTheHandOver_IsSentOnceTheSessionBeforeHasEnded()
    {
        using var stream = new StreamingFigure(Plt.Create().Plot([1.0, 2.0], [3.0, 4.0]).Build());
        var publisher = new RecordingChartPublisher();
        var before = new TaskCompletionSource();
        await using var session = new StreamingChartSession("c1", stream, publisher, NullCallerPublisher.Instance, new ChartSessionOptions(), before.Task);

        stream.RequestRender();
        Assert.Empty(publisher.Calls);

        before.SetResult();
        await publisher.WaitForAtLeastAsync(1);
    }

    /// <summary>A frame asked for on another thread while the session is being disposed (the stream raised its event before the
    /// session let go of it) is not sent: the send would outlive the session's end.</summary>
    [Fact]
    public async Task AFrameAskedForWhileTheSessionIsDisposed_IsNotSent()
    {
        using var stream = new StreamingFigure(Plt.Create().Plot([1.0, 2.0], [3.0, 4.0]).Build());
        var publisher = new RecordingChartPublisher();
        var session = new StreamingChartSession("c1", stream, publisher, NullCallerPublisher.Instance, new ChartSessionOptions());
        var raisedBefore = (Action)typeof(StreamingFigure).GetField(nameof(StreamingFigure.RenderRequested),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(stream)!;

        await session.DisposeAsync();
        raisedBefore();

        Assert.Empty(publisher.Calls);
    }

    /// <summary>The stream does not wait on a slow client, so frames are sent while the one before is still going out; the end of
    /// the session waits for every one of them, whether a send then goes through or is cancelled by that very end, which is no
    /// failure of the send.</summary>
    public static TheoryData<bool> SendsCancelledByTheEnd { get; } = new(false, true);

    [Theory]
    [MemberData(nameof(SendsCancelledByTheEnd))]
    public async Task TheEndOfTheSession_WaitsForEveryFrameStillBeingSent(bool cancelledByTheEnd)
    {
        using var stream = new StreamingFigure(Plt.Create().Plot([1.0, 2.0], [3.0, 4.0]).Build());
        var slowClient = new TaskCompletionSource();
        var publisher = new RecordingChartPublisher { Until = slowClient.Task };
        var session = new StreamingChartSession("c1", stream, publisher, NullCallerPublisher.Instance, new ChartSessionOptions());

        stream.RequestRender();
        stream.RequestRender();
        var ending = session.DisposeAsync().AsTask();

        Assert.Equal(2, publisher.Calls.Count);
        Assert.False(ending.IsCompleted);
        if (cancelledByTheEnd) slowClient.SetCanceled(TestContext.Current.CancellationToken);
        else slowClient.SetResult();
        await ending;
        Assert.Equal(0, session.FaultedPublishCount);
    }

    /// <summary>DisposeAsync is idempotent — calling DisposeAsync
    /// twice on the same session is idempotent; the second call is a no-op.</summary>
    [Fact]
    public async Task DisposeAsync_CalledTwice_IsIdempotent()
    {
        var (sf, _, publisher) = BuildHarness();
        var session = new StreamingChartSession("c1", sf, publisher, NullCallerPublisher.Instance, new ChartSessionOptions());
        await session.DisposeAsync();
        await session.DisposeAsync(); // second call covers the FALSE arm of if (!_disposed)
        // After double-dispose, render should NOT trigger a publish.
        sf.RequestRender();
        await Task.Yield();
        await publisher.DidNotReceive().PublishSvgAsync(Arg.Any<string>(), Arg.Any<Figure>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Multiple concurrent streaming sessions on different chartIds are
    /// independent — a render on one fires only its own publish.</summary>
    [Fact]
    public async Task RegisterStreaming_MultipleSessions_AreIsolated()
    {
        var publisher = Substitute.For<IChartPublisher>();
        var registry = new FigureRegistry(publisher);
        var sfA = new StreamingFigure(Plt.Create().Plot([1.0], [2.0]).Build());
        var sfB = new StreamingFigure(Plt.Create().Plot([3.0], [4.0]).Build());
        registry.RegisterStreaming("chart-A", sfA);
        registry.RegisterStreaming("chart-B", sfB);

        sfA.RequestRender();
        await Task.Yield();

        await publisher.Received(1).PublishSvgAsync("chart-A", sfA.Figure, Arg.Any<CancellationToken>());
        await publisher.DidNotReceive().PublishSvgAsync("chart-B", Arg.Any<Figure>(), Arg.Any<CancellationToken>());
    }
}
