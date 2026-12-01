// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Tests.Packaging.OwnedRules;

/// <summary>The rules of what the library says: a diagnostic is made from a reason of the catalogue, so each one carries an id, and a
/// reason of a chart that cannot draw its data is said at its one site.</summary>
internal static class DiagnosticRules
{
    /// <summary>The rules of the area, in the order the scan reads them.</summary>
    internal static OwnedRule[] All { get; } =
    [
        new("a diagnostic is made from a reason of the catalogue (ChartReasons, through ChartReasonExtensions.Diagnostic), so it carries the reason's id: no file makes a ChartDiagnostic by new ChartDiagnostic( or by a target-typed new( of a member typed ChartDiagnostic or of an argument of ChartDiagnostics.Emit",
            @"\bnew\s+(?:\w+\.)*ChartDiagnostic\s*\(|\bChartDiagnostic\??\s+\w+\s*(?:\([^()]*(?:\([^()]*\)[^()]*)*\))?\s*(?:=>|=)\s*new\s*\(|\bChartDiagnostics\.Emit\(\s*new\s*\(",
            ["Src/MatPlotLibNet/Diagnostics/ChartReasonExtensions.cs"]) { Under = "Src/", AcrossLines = true, Finds = [
            "    private static Diagnostics.ChartDiagnostic UnplacedLinkDiagnostic(string axis, Range1D shown) => new(nameof(CartesianAxesRenderer),",
            "            ChartDiagnostics.Emit(new ChartDiagnostic(nameof(ChartHub),",
            "                Diagnostics.ChartDiagnostics.Emit(new Diagnostics.ChartDiagnostic(nameof(SignalREventSink),",
            "        ChartDiagnostics.Emit(new(nameof(ChartSerializer), message, null));",
            "        ChartDiagnostic diagnostic =\n            new(nameof(ChartSerializer), message, null);"], Ignores = [
            "            return new LinkedTicks(placement, [], source, ChartReasons.LinkCannotPlaceRange.Diagnostic(name, shown.Lo, shown.Hi));",
            "            ChartDiagnostics.Emit(ChartReasons.LinkCannotPlaceRange.Diagnostic(name, shown.Lo, shown.Hi) with { Exception = ex });",
            "public readonly record struct ChartDiagnostic(string Source, string Message, Exception? Exception)",
            "    public static void Emit(ChartDiagnostic diagnostic)",
            "        Diagnostics.ChartDiagnostic? Diagnostic);",
            "    internal ChartDiagnostic? Diagnostic { get; init; }",
            "        if (_placed.Diagnostic is { } diagnostic) Diagnostics.ChartDiagnostics.Emit(diagnostic);"] },
        new("a verb that changes the series added last asks for it with its own name (LastSeriesOf<T>(verb), LastSeriesIs<T>(verb)), so one that finds none says so (MPL0024) in the one place that says it: no verb looks the series up without its name and changes nothing in silence; the prices an indicator shortcut reads are refused, not skipped",
            @"\.LastSeries(?:Of|Is)<[^>]+>\(\)\s+is\s+\{",
            ["Src/MatPlotLibNet/Indicators/AxesBuilderIndicatorVerbs.cs"]) { Under = "Src/", Finds = [
            "            if (axes.Axes.LastSeriesOf<BarSeries>() is { } bar)",
            "            if (axes.Axes.LastSeriesIs<Models.Series.IColormappable>() is { } c) c.ColorMap = colorMap;"], Ignores = [
            "            if (axes.Axes.LastSeriesOf<BarSeries>(nameof(WithBarLabels)) is { } bar)",
            "        internal T? LastSeriesOf<T>(string verb) where T : class => axes.LastSeriesOf<T>() ?? axes.NotChangedBy<T>(verb);"] },
        new("an indicator given fewer bars than it needs for a value on every line is said by the one placement every indicator passes (Axes.Place, from Indicator.Shortfall), once a placement (MPL0023): no indicator says it in its own Apply",
            @"\bChartReasons\.IndicatorTooFewBars\b",
            ["Src/MatPlotLibNet/Indicators/AxesBuilderIndicatorVerbs.cs"]) { Under = "Src/", Finds = [
            "            ChartDiagnostics.Emit(ChartReasons.IndicatorTooFewBars.Diagnostic(nameof(Sma), BarsIn, FirstValueIndex + 1));"], Ignores = [
            "    internal static readonly ChartReason IndicatorTooFewBars = new(\"MPL0023\", \"Indicator\","] },
        new("a series that holds data but places none of it (ChartSeries.PlacesNoValueOf, from the extent the draw holds: the 2-D range, the 3-D cube, none on a polar or ternary axes) is said once a draw, for every axes, by AxesRenderer.SayWhatPlacesNoValue after the axes is drawn (MPL0025): no series, no range and no other renderer says it",
            @"\bChartReasons\.SeriesPlacesNoValue\b",
            ["Src/MatPlotLibNet/Rendering/AxesRenderer.cs"]) { Under = "Src/", Finds = [
            "            ChartDiagnostics.Emit(ChartReasons.SeriesPlacesNoValue.Diagnostic(series.GetType().Name));",
            "            ChartDiagnostics.Emit(ChartReasons.SeriesPlacesNoValue.Diagnostic(nameof(LineSeries)));"], Ignores = [
            "    internal static readonly ChartReason SeriesPlacesNoValue = new(\"MPL0025\", \"AxesRenderer\","] },
    ];
}
