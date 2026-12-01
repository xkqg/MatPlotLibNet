// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Models.Series;
using MatPlotLibNet.Styling.ColorMaps;

namespace MatPlotLibNet.Tests.Builders;

/// <summary>The verbs that change the series added last: its point budget and its normaliser (its colour map, by name or by map,
/// is <c>ColormappableTests</c>'), and what each says when the axes holds no series it can change. The reason is heard on the
/// process-wide event, so the class is one of the <c>ChartDiagnosticsGlobalState</c> collection.</summary>
[Collection("ChartDiagnosticsGlobalState")]
public class AxesBuilderLastSeriesVerbsTests
{
    private static readonly double[] X = [1.0, 2, 3], Y = [2.0, 4, 3];

    /// <summary>A verb of the series added last: its name, the call, the kind of series it changes, a series of that kind and one of
    /// another kind.</summary>
    private readonly record struct LastSeriesVerb(string Name, Func<AxesBuilder, AxesBuilder> Call, string Kind,
        Func<AxesBuilder, AxesBuilder> Taker, Func<AxesBuilder, AxesBuilder> Other, string OtherKind);

    private static readonly LastSeriesVerb[] Verbs =
    [
        new("WithBarLabels", ax => ax.WithBarLabels(), nameof(BarSeries), ax => ax.Bar(["a", "b", "c"], Y), ax => ax.Plot(X, Y), nameof(LineSeries)),
        new("WithDownsampling", ax => ax.WithDownsampling(2), nameof(XYSeries), ax => ax.Plot(X, Y), ax => ax.Bar(["a", "b", "c"], Y), nameof(BarSeries)),
        new("WithColorMap", ax => ax.WithColorMap(ColorMaps.Plasma), nameof(IColormappable), ax => ax.Heatmap(new double[,] { { 1, 2 }, { 3, 4 } }), ax => ax.Plot(X, Y), nameof(LineSeries)),
        new("WithNormalizer", ax => ax.WithNormalizer(new LogNormalizer()), nameof(INormalizable), ax => ax.Heatmap(new double[,] { { 1, 2 }, { 3, 4 } }), ax => ax.Plot(X, Y), nameof(LineSeries)),
    ];

    public static TheoryData<string> VerbNames { get; } = new(Verbs.Select(v => v.Name));

    [Fact]
    public void WithDownsampling_GivesTheSeriesOfTheAxesThePointBudget()
    {
        var axes = Plt.Create().AddSubPlot(1, 1, 1, ax => ax.Plot([1.0, 2, 3, 4, 5], [1.0, 2, 3, 4, 5]).WithDownsampling(maxPoints: 100))
            .Build().SubPlots[0];

        Assert.Equal(100, Assert.IsAssignableFrom<XYSeries>(Assert.Single(axes.Series)).MaxDisplayPoints);
    }

    [Fact]
    public void WithNormalizer_SetsTheNormalizerOfTheLastHeatmap()
    {
        var norm = new LogNormalizer();

        var heatmap = (HeatmapSeries)Plt.Create()
            .AddSubPlot(1, 1, 1, ax => ax.Heatmap(new double[,] { { 1, 2 }, { 3, 4 } }).WithNormalizer(norm))
            .Build().SubPlots[0].Series[0];

        Assert.Same(norm, heatmap.Normalizer);
    }

    /// <summary>A verb of the series added last that finds none it can change (the series added last is of another kind, or there is
    /// none) changes nothing, as before, and says so by name (MPL0024): the verb, the kind it changes and the kind added last. Over a
    /// series it changes it says nothing.</summary>
    [Theory]
    [MemberData(nameof(VerbNames))]
    public void AVerbOfTheSeriesAddedLast_ThatFindsNoneItCanChange_ChangesNothing_AndSaysSo(string name)
    {
        var verb = Verbs.Single(v => v.Name == name);
        var broken = new List<string>();

        foreach (var (given, lastKind) in new[] { (verb.Other, verb.OtherKind), ((Func<AxesBuilder, AxesBuilder>)(ax => ax), "none") })
        {
            var called = DiagnosticsCapture.Of(() => Plt.Create().AddSubPlot(1, 1, 1, ax => verb.Call(given(ax))).Build().ToJson());
            string untouched = Plt.Create().AddSubPlot(1, 1, 1, ax => given(ax)).Build().ToJson();
            string expected = ChartReasons.LastSeriesNotChanged.Diagnostic(verb.Name, verb.Kind, lastKind).Message;

            if (called.Result != untouched) broken.Add($"after a {lastKind} it changed the figure");
            var said = called.Diagnostics.Where(d => d.Id == ChartReasons.LastSeriesNotChanged.Id).Select(d => d.Message).ToList();
            if (said.Count != 1 || said[0] != expected) broken.Add($"after a {lastKind} it says [{string.Join(" | ", said)}], not once \"{expected}\"");
        }

        var changed = DiagnosticsCapture.During(() => Plt.Create().AddSubPlot(1, 1, 1, ax => verb.Call(verb.Taker(ax))).Build());
        if (changed.Any(d => d.Id == ChartReasons.LastSeriesNotChanged.Id)) broken.Add($"after a {verb.Kind} it says it changed nothing");

        Assert.True(broken.Count == 0, $"{name}: {string.Join("; ", broken)}");
    }
}
