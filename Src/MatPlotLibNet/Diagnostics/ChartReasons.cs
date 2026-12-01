// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Diagnostics;

/// <summary>One reason the library says something: an input it skips and reports as a diagnostic, or a call it refuses. It holds the
/// reason's id (the same in a diagnostic, in the help link of a refusal and on the documentation's page of diagnostics), the part of
/// the library that says it, and its text as a composite format, whose numbered holes the site fills in
/// (<c>ChartReasonExtensions</c>). The site chooses the channel: the same reason can be said or refused.</summary>
/// <remarks>The file holds nothing a <c>netstandard2.0</c> compilation lacks (no record, no <c>init</c>, no interpolation), so the
/// one catalogue can be compiled into a project that targets it as well.</remarks>
internal readonly struct ChartReason
{
    /// <summary>Makes the reason <paramref name="id"/>, said by <paramref name="source"/> in the words of <paramref name="format"/>.</summary>
    /// <param name="id">The id, <c>MPL</c> and four digits, unique in the catalogue.</param>
    /// <param name="source">The name of the part of the library that says it, as <c>ChartDiagnostic.Source</c> carries it.</param>
    /// <param name="format">The text, a composite format whose holes <c>{0}</c>, <c>{1}</c>, ... the site fills in.</param>
    internal ChartReason(string id, string source, string format)
    {
        Id = id;
        Source = source;
        Format = format;
    }

    /// <summary>The id, <c>MPL</c> and four digits, unique in the catalogue.</summary>
    internal string Id { get; }

    /// <summary>The name of the part of the library that says it, as <c>ChartDiagnostic.Source</c> carries it.</summary>
    internal string Source { get; }

    /// <summary>The text, a composite format whose holes the site fills in.</summary>
    internal string Format { get; }
}

/// <summary>The catalogue of what the library says: every reason, by its id. A part of the library that reports or refuses names its
/// reason here and fills in the values (<c>ChartReasonExtensions</c>), so the text and the id are written once, and the
/// documentation's page of diagnostics lists the same entries.</summary>
internal static class ChartReasons
{
    /// <summary>The address of the documentation's page of diagnostics, which lists every reason by its id: the help an analyzer's rule
    /// links to.</summary>
    internal const string Page = "https://xkqg.github.io/MatPlotLibNet/cookbook/diagnostics.html";

    /// <summary>A linked axis (<c>Axis.Link</c>) whose transform cannot place the range the primary shows draws no ticks.
    /// Filled in with the axis ("Y", "top X" or "bottom X") and the two ends of the range.</summary>
    internal static readonly ChartReason LinkCannotPlaceRange = new("MPL0001", "CartesianAxesRenderer",
        "A linked {0} axis draws no ticks: its transform cannot show the primary range {1}..{2} (a reciprocal across 0, a logarithm or a power reaching below 0, or a function that is no number at an end or maps both ends to one value).");

    /// <summary>A primary axis carries a link (<c>Axis.Link</c>), which it does not draw: a primary axis has nothing to link to. Filled
    /// in with the axis ("X" or "Y").</summary>
    internal static readonly ChartReason LinkOnPrimaryAxis = new("MPL0002", "CartesianAxesRenderer",
        "The primary {0} axis carries a link, which it does not draw: a link belongs to an axis that shows the primary's range in other units (the top X axis, a Y axis stacked past the primary, a linked X axis below the plot).");

    /// <summary>A panel of a mosaic builder (<c>Plt.Mosaic</c>) names a letter the pattern does not hold, so it is left out. Filled in
    /// with the panel's letter and the pattern.</summary>
    internal static readonly ChartReason MosaicPanelNotInPattern = new("MPL0003", "MosaicFigureBuilder",
        "Panel '{0}' is not in the mosaic pattern \"{1}\" and was left out.");

    /// <summary>A gesture of a figure without a chart id is not sent: no server could place it. Filled in with the name of the kind of
    /// event.</summary>
    internal static readonly ChartReason GestureWithoutChartId = new("MPL0004", "SignalREventSink",
        "A {0} was not sent: the figure has no chart id, so no server could place it. Give the figure the id it is registered under.");

    /// <summary>A computation of a series or a renderer that threw on data it could not take (X longer than Y) is skipped and the draw
    /// goes on. Said by several parts, each naming itself (<c>ChartReasonExtensions.DiagnosticBy</c>), so the entry has no source of
    /// its own. Filled in with what failed ("Regression fit", "Residual fit" or "Residual range computation") and the exception's message.</summary>
    internal static readonly ChartReason ComputationSkipped = new("MPL0005", "",
        "{0} failed and was skipped: {1}");

    /// <summary>The render a streaming figure's clock asked for threw: that frame is skipped and the clock goes on.</summary>
    internal static readonly ChartReason StreamingRenderThrew = new("MPL0006", "StreamingFigure",
        "A render the streaming clock asked for threw; that frame was skipped and the clock goes on.");

    /// <summary>The bands of a bullet graph are not in ascending order. Filled in with the index and the threshold of the band that
    /// is too low, then the index and the threshold of the band before it.</summary>
    internal static readonly ChartReason BulletBandsNotAscending = new("MPL0007", "BulletGraphSeriesRenderer",
        "Bullet graph bands are not in ascending order (band {0} threshold {1} is below band {2} threshold {3}); the bands overpaint each other and the qualitative ranges read backwards.");

    /// <summary>Words of a word cloud found no room and are not drawn. Filled in with how many did not fit, how many there are, the
    /// words named (the lightest first) and the tail that says how many more there were (empty when all are named).</summary>
    internal static readonly ChartReason WordsDidNotFit = new("MPL0008", "WordCloudSeries",
        "{0} of {1} words did not fit in the plot and were not drawn, even at the smallest size: {2}{3}.");

    /// <summary>A series of a kind this build knows whose data its reader cannot make a series of is skipped while a figure is read.
    /// Filled in with the kind and the reason the reader gives.</summary>
    internal static readonly ChartReason UnreadableSeries = new("MPL0009", "ChartSerializer",
        "The '{0}' series was skipped during deserialization: its data is unreadable: {1}.");

    /// <summary>A series whose kind this build does not know (or that names none) is skipped while a figure is read. Filled in with
    /// the kind.</summary>
    internal static readonly ChartReason UnknownSeriesKind = new("MPL0010", "ChartSerializer",
        "Unknown series discriminator '{0}' was skipped during deserialization.");

    /// <summary>A part of a figure's JSON (an axis link, a colour map, a normaliser, a patch, a tick formatter, a tick locator) of a
    /// kind this build does not know is skipped while a figure is read. Filled in with what it is, with its article ("A tick locator"),
    /// and what follows from the skip ("; the axis keeps its own ticks", or nothing).</summary>
    internal static readonly ChartReason UnknownPartKind = new("MPL0011", "ChartSerializer",
        "{0} of a kind this build does not know was skipped during deserialization{1}.");

    /// <summary>A setting of a figure's JSON names a member its enum does not have. Filled in with the enum's name and the text.</summary>
    internal static readonly ChartReason UnknownEnumMember = new("MPL0012", "ChartSerializer",
        "Unknown {0} '{1}' was ignored during deserialization; the setting keeps the value it has without it.");

    /// <summary>A gesture reaches the chart hub for a chart the registry does not hold: one that ended, a page that names another id,
    /// or a chart that is only published (<c>IChartPublisher</c>) and never registered. Names the call that makes a chart take
    /// gestures. Filled in with the kind of event and the id.</summary>
    internal static readonly ChartReason ChartRoutedNowhere = new("MPL0013", "ChartHub",
        "A {0} for the chart '{1}' went nowhere: no chart is registered under that id, or it is ending. A chart takes gestures once FigureRegistry.Register (or RegisterStreaming) holds it under that id; a chart that is only published takes none.");

    /// <summary>A subscription the Blazor client takes up again after a reconnect fails. Filled in with the chart id and the exception's
    /// message.</summary>
    internal static readonly ChartReason ResubscribeFailed = new("MPL0014", "ChartSubscriptionClient",
        "Subscribing to '{0}' on the connection failed: {1}");

    /// <summary>The hub connection of the Blazor client was already closing when it was disposed. Filled in with the exception's
    /// message.</summary>
    internal static readonly ChartReason HubDisposeRaced = new("MPL0015", "ChartSubscriptionClient",
        "Hub dispose raced during teardown and was suppressed: {0}");

    /// <summary>A live chart component cannot reach its hub. Filled in with the chart id and the exception's message.</summary>
    internal static readonly ChartReason LiveChartCannotConnect = new("MPL0016", "MplLiveChart",
        "The live chart '{0}' could not connect to its hub, so it shows no updates: {1}");

    /// <summary>A live chart component's subscription call fails. Filled in with what it was doing ("watch" or "stop watching"), the
    /// chart id and the exception's message.</summary>
    internal static readonly ChartReason LiveChartCannotSubscribe = new("MPL0017", "MplLiveChart",
        "The live chart could not {0} '{1}': {2}");

    /// <summary>A live chart component cannot attach to the page (prerendering, a circuit that is gone, a module not served). Filled
    /// in with the exception's message.</summary>
    internal static readonly ChartReason LiveChartCannotAttach = new("MPL0018", "MplLiveChart",
        "The live chart could not attach to the page, so it will not send gestures: {0}");

    /// <summary>A registered font file takes the place of a bundled face. Filled in with the family, the weight and the slant.</summary>
    internal static readonly ChartReason FontReplacesBundledFace = new("MPL0019", "SkiaFonts",
        "Font family '{0}' ({1}, {2}) replaces the bundled face of that family.");

    /// <summary>A family a draw asks for is nowhere on the machine. Filled in with the family asked for and the family used instead.</summary>
    internal static readonly ChartReason FontFamilyNotFound = new("MPL0020", "SkiaFonts",
        "Font family '{0}' is not bundled, registered or installed on this machine; '{1}' is used instead. Register the font file with SkiaFonts.Register to use it here.");

    /// <summary>The id of <see cref="SaveNeedsSkia"/>, a constant for the analyzer's rule (RS1017).</summary>
    internal const string SaveNeedsSkiaId = "MPL0021";

    /// <summary>The id of <see cref="SaveGifNeedsAnimation"/>, a constant for the analyzer's rule (RS1017).</summary>
    internal const string SaveGifNeedsAnimationId = "MPL0022";

    /// <summary>A figure is saved under an extension whose exporter lives in <c>MatPlotLibNet.Skia</c>, which the program does not
    /// reference (the save looked for it by its name and found none): refused. A referenced package is loaded by the save itself, and
    /// the core package's analyzer says it where the call writes the extension and the compilation does not reference the package.
    /// Filled in with the extension.</summary>
    internal static readonly ChartReason SaveNeedsSkia = new(SaveNeedsSkiaId, "RefusingTransform",
        "A {0} file needs the exporters of MatPlotLibNet.Skia, which this program does not reference: add the package, and Save loads it the first time it needs it. Core writes SVG and JSON.");

    /// <summary>A figure is saved as <c>.gif</c>: refused, an animation is saved from its builder; said by the core package's analyzer
    /// where the call writes the extension.</summary>
    internal static readonly ChartReason SaveGifNeedsAnimation = new(SaveGifNeedsAnimationId, "RefusingTransform",
        "A .gif file is an animation, not a figure: build it with an AnimationBuilder and call SaveGif(path) from MatPlotLibNet.Skia.");

    /// <summary>An indicator of the library is placed on an axes over fewer bars than it needs before it has a value on every line, so
    /// a line of it (every line, when it has one) is not drawn. Filled in with the indicator's kind, the bars it was given and the fewest
    /// it needs.</summary>
    internal static readonly ChartReason IndicatorTooFewBars = new("MPL0023", "Indicator",
        "{0} was given {1} bars and needs at least {2} before it has a value on every line; a line without one is not drawn.");

    /// <summary>A verb that changes the series added last (its bar labels, its point budget, its colour map, its normaliser) finds no
    /// series it can change, so it changes nothing. Filled in with the verb, the kind of series it changes and the kind of the series
    /// added last ("none" when the axes holds none).</summary>
    internal static readonly ChartReason LastSeriesNotChanged = new("MPL0024", "AxesBuilder",
        "{0} changed nothing: it changes a series of kind {1}, and the axes holds none it can change (last added: {2}).");

    /// <summary>A series holds values but none its axes can place (each is NaN or infinite, or not above 0 on a log axis), so nothing of
    /// it is drawn, on any axes (2-D, 3-D, polar, ternary, or drawn without axes). Said once a draw, after its axes is drawn. Filled in
    /// with the kind of the series.</summary>
    internal static readonly ChartReason SeriesPlacesNoValue = new("MPL0025", "AxesRenderer",
        "A {0} has no value its axes can place (each is NaN or infinite, or not above 0 on a log axis), so nothing of it is drawn.");

    /// <summary>A figure is saved under an extension no format of the table claims (<c>SaveFormats</c>) and no transform is registered
    /// for: refused, where it used to be written as an SVG document that opens as a broken file. The analyzer does not say it: such an
    /// extension is written only by a transform registered while the program runs, and the compiler cannot see every place that
    /// registers one. Filled in with the extension and the formats that are written (<c>SaveFormats.Written</c>).</summary>
    internal static readonly ChartReason SaveFormatUnknown = new("MPL0026", "RefusingTransform",
        "A {0} file is no format Save writes: it writes {1}. Save under one of those extensions, or register a transform for {0} with FigureExtensions.RegisterTransform.");

    /// <summary>A client connects to an address where the server answers but maps no chart hub (it answers the hub's negotiation
    /// with 404): refused at the connect. The TypeScript client of the npm packages says the same words. Filled in with the
    /// address.</summary>
    internal static readonly ChartReason HubNotMapped = new("MPL0027", "ChartSubscriptionClient",
        "No chart hub is mapped at {0}: the server answered, but not as a hub. Map it on the server with app.MapChartHub(), or connect to the path it is mapped at.");

    /// <summary>The id of <see cref="ArraysDoNotPair"/>, a constant for the analyzer's rule: a rule's id is a constant (RS1017), so the
    /// release tracking of the analyzer can read it.</summary>
    internal const string ArraysDoNotPairId = "MPL0028";

    /// <summary>Two arrays a call takes together, which pair value by value (an x and its y, categories and their values, the opens and
    /// the closes of the bars, the values of a group over the categories), have different lengths: refused when the call is made (an
    /// <c>ArgumentException</c> naming the second array's parameter), and said by the core package's analyzer where both lengths are
    /// written in the call. Filled in with the name of the array the other pairs with, its length, the name of the other and its
    /// length.</summary>
    internal static readonly ChartReason ArraysDoNotPair = new(ArraysDoNotPairId, "ArrayLengthExtensions",
        "{0} has {1} values and {2} has {3}; there must be one value of {2} for each value of {0}.");
}
