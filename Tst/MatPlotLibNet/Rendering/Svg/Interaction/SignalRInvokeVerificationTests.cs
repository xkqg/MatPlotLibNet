// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Tests.Rendering.Svg.Interaction;

/// <summary>Phase G.8 of the v1.7.2 follow-on plan — Jint-backed invoke-mock for
/// the SignalR interaction script. Pre-G.8 the script had only static-emission
/// tests; the client dispatch path (which hub method fires with which payload on
/// which user event) was never end-to-end asserted.
///
/// <para>Uses <see cref="InteractionScriptHarness.WireSignalRMock"/> to install
/// a <c>window.__mpl_signalr_connection</c> stub that records every
/// <c>invoke(method, payload)</c> call. Stacked Theory over the six hub methods
/// ensures every user event shape is pinned against its expected dispatch.</para></summary>
public class SignalRInvokeVerificationTests
{
    private static InteractionScriptHarness BuildServer(Action<MatPlotLibNet.Builders.ServerInteractionBuilder> configure) =>
        InteractionScriptHarness.FromBuilder(b => b
            .WithSize(600, 500)
            .WithServerInteraction("chart-1", configure)
            .Plot([1.0, 2.0, 3.0], [4.0, 5.0, 6.0]));

    /// <summary>A wheel zooms from the view the plot shows: also after a viewer that patches was sent the plot again (a zoom the
    /// server applied), whose view the script read when it was mounted and kept.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Wheel_InvokesOnZoom_WithChartIdAndAxisLimits(bool afterAPatch)
    {
        using var h = BuildServer(s => s.EnableZoom());
        var mock = h.WireSignalRMock();
        if (afterAPatch)
            h.PatchAxes(0, b => b.WithSize(600, 500).WithServerInteraction("chart-1", s => s.EnableZoom())
                .AddSubPlot(1, 1, 1, ax => ax.Plot([1.0, 2.0, 3.0], [4.0, 5.0, 6.0]).SetXLim(100, 110)));

        h.Simulate("svg", "wheel", e => { e.deltaY = -100; e.clientX = 100; e.clientY = 80; });

        Assert.Single(mock.Calls);
        Assert.Equal("OnZoom", mock.Calls[0].Method);
        var payload = mock.Calls[0].Payload as IDictionary<string, object?>;
        Assert.NotNull(payload);
        Assert.Equal("chart-1", payload!["chartId"]);
        Assert.Contains("xMin", payload.Keys);
        Assert.Contains("xMax", payload.Keys);
        Assert.Contains("yMin", payload.Keys);
        Assert.Contains("yMax", payload.Keys);
        double xMin = Convert.ToDouble(payload["xMin"], System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(xMin, afterAPatch ? 100 : 0, afterAPatch ? 110 : 3);
    }

    [Fact]
    public void PointerDrag_InvokesOnPan_WithDxDyDataDelta()
    {
        using var h = BuildServer(s => s.EnablePan());
        var mock = h.WireSignalRMock();

        h.Simulate("svg", "pointerdown", e => { e.clientX = 100; e.clientY = 100; e.button = 0; });
        h.Simulate("svg", "pointermove", e => { e.clientX = 150; e.clientY = 130; e.button = 0; });
        h.Simulate("svg", "pointerup",   e => { e.clientX = 150; e.clientY = 130; e.button = 0; });

        // pointermove triggers OnPan (only the move fires invoke, not down/up).
        var panCalls = mock.Calls.Where(c => c.Method == "OnPan").ToList();
        Assert.Single(panCalls);
        var payload = panCalls[0].Payload as IDictionary<string, object?>;
        Assert.NotNull(payload);
        Assert.Equal("chart-1", payload!["chartId"]);
        Assert.Contains("dxData", payload.Keys);
        Assert.Contains("dyData", payload.Keys);
    }

    [Fact]
    public void HomeKey_InvokesOnReset_WithResetLimits()
    {
        using var h = BuildServer(s => s.EnableReset());
        var mock = h.WireSignalRMock();

        h.Simulate("svg", "keydown", e => { e.key = "Home"; });

        var resetCalls = mock.Calls.Where(c => c.Method == "OnReset").ToList();
        Assert.Single(resetCalls);
        var payload = resetCalls[0].Payload as IDictionary<string, object?>;
        Assert.NotNull(payload);
        Assert.Equal("chart-1", payload!["chartId"]);
    }

    /// <summary>A legend click names the plot the legend belongs to: with two plots it named the plot nearest to the pointer.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void LegendClick_InvokesOnLegendToggle_WithSeriesIndex_OfThePlotOfTheLegend(int plots)
    {
        using var h = InteractionScriptHarness.FromBuilder(b =>
        {
            b.WithSize(800, 500).WithServerInteraction("chart-1", s => s.EnableLegendToggle());
            for (int i = 1; i <= plots; i++)
                b.AddSubPlot(1, plots, i, ax => ax.Plot([1.0, 2.0], [3.0, 4.0], s => s.Label = "A")
                    .Plot([1.0, 2.0], [5.0, 6.0], s => s.Label = "B").WithLegend());
        });
        var mock = h.WireSignalRMock();

        // The SignalR legend handler is attached to the SVG root and walks up
        // from e.target looking for data-legend-index. Our harness doesn't
        // bubble events, so we fire directly on the SVG with target spoofed
        // to the legend badge — which is what the browser's bubble propagation
        // delivers in production.
        var svg = h.Chart();
        var legend = h.Document.QuerySelectorAllRaw("[data-legend-index='0']")[plots - 1];
        svg.Fire(new DomEvent("click") { target = legend });

        var legendCalls = mock.Calls.Where(c => c.Method == "OnLegendToggle").ToList();
        Assert.Single(legendCalls);
        var payload = legendCalls[0].Payload as IDictionary<string, object?>;
        Assert.NotNull(payload);
        Assert.Equal("chart-1", payload!["chartId"]);
        Assert.Contains("seriesIndex", payload.Keys);
        Assert.Equal(plots - 1, Convert.ToInt32(payload["axesIndex"], System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void NoMock_Wired_Invokes_AreSwallowed_WithoutThrow()
    {
        // Regression guard: the script's `if (c && typeof c.invoke === 'function')`
        // check means absent/invalid connections should NOT throw.
        using var h = BuildServer(s => s.EnableZoom());
        // Deliberately do NOT call WireSignalRMock.

        var ex = Record.Exception(() =>
            h.Simulate("svg", "wheel", e => { e.deltaY = -100; e.clientX = 100; e.clientY = 80; }));
        Assert.Null(ex);
    }
}
