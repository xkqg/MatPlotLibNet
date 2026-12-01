// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Diagnostics;

namespace MatPlotLibNet.Tests.Extensions;

/// <summary>The checks of arrays whose lengths must agree, each worded one way everywhere. Two arrays that pair value by value are
/// refused by their names and counts (<c>x has 3 values and y has 2; there must be one value of y for each value of x.</c>, the
/// reason <c>MPL0028</c> in the help link, the second array's parameter named); an array held to a count, or rows held to the first,
/// in the sentence of two lengths. Three verbs (<c>ConnectedScatter</c>, <c>Horizon</c>, <c>Triplot</c>) each wrote the pair
/// sentence by hand before the check had an owner, and the other verbs of two arrays refused in the sentence of two lengths.</summary>
public sealed class ArrayLengthExtensionsTests
{
    [Fact]
    public void ArraysThatPair_Pass()
    {
        double[] x = new double[3];
        string[] y = new string[3];

        Assert.Null(Record.Exception(() => y.ThrowIfNotPairedWith(x)));
        Assert.Null(Record.Exception(() => 3.ThrowIfNotPairedWith(3, "categories", "group 'b'", "groups")));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 3)]
    public void ArraysThatDoNotPair_AreRefusedByTheirNamesAndCounts_NamingTheSecond(int xs, int ys)
    {
        double[] x = new double[xs], y = new double[ys];

        var error = Assert.Throws<ArgumentException>(() => y.ThrowIfNotPairedWith(x));

        Assert.Equal(LengthRefusals.Unpaired("x", xs, "y", ys), error.Message);
        Assert.Equal("y", error.ParamName);
        Assert.Equal(ChartReasons.ArraysDoNotPair.Id, error.HelpLink);
    }

    [Fact]
    public void ALengthThatDoesNotPair_IsRefusedByTheNamesGiven_NamingTheParameterGiven()
    {
        var error = Assert.Throws<ArgumentException>(() => 2.ThrowIfNotPairedWith(3, "categories", "group 'b'", "groups"));

        Assert.Equal(LengthRefusals.Unpaired("categories", 3, "group 'b'", 2, "groups"), error.Message);
        Assert.Equal("groups", error.ParamName);
        Assert.Equal(ChartReasons.ArraysDoNotPair.Id, error.HelpLink);
    }

    [Fact]
    public void ArraysOfAnyKind_AreNamedAsTheCallerWroteThem()
    {
        string[] labels = ["a", "b"];

        var error = Assert.Throws<ArgumentException>(() => ThrowIfNotPaired(labels, [1.0]));

        Assert.Equal(LengthRefusals.Unpaired("labels", 2, "positions", 1), error.Message);

        static void ThrowIfNotPaired(string[] labels, ReadOnlySpan<double> positions) => positions.ThrowIfNotPairedWith(labels);
    }

    // ── every row as long as the first ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void LengthsThatAreAllTheFirsts_Pass()
    {
        Assert.Null(Record.Exception(() => new[] { 3, 3, 3 }.ThrowIfNotAllEqual("rows")));
        Assert.Null(Record.Exception(() => Array.Empty<int>().ThrowIfNotAllEqual("rows")));
    }

    [Fact]
    public void ALengthThatIsNotTheFirsts_IsRefusedInTheOwnersWords()
    {
        var error = Assert.Throws<ArgumentException>(() => new[] { 3, 3, 4 }.ThrowIfNotAllEqual("rows"));

        Assert.Equal("Array lengths must match. Got 4 and 3 in row 2. (Parameter 'rows')", error.Message);
    }

    [Fact]
    public void LengthsHeldToAGivenLength_AreRefusedFromTheFirstRowOn()
    {
        Assert.Null(Record.Exception(() => new[] { 2, 2 }.ThrowIfNotAllEqual("rows", expected: 2)));

        var error = Assert.Throws<ArgumentException>(() => new[] { 3, 2 }.ThrowIfNotAllEqual("assetCloses", "asset", 2));

        Assert.Equal("Array lengths must match. Got 3 and 2 in asset 0. (Parameter 'assetCloses')", error.Message);
    }

    /// <summary>The sites that refused arrays of another length in words of their own before the owner took them over (R49), reached
    /// through the public surface: each now refuses in the owner's sentence.</summary>
    public static TheoryData<string, Action> FormerSites => new()
    {
        { "ChartDataTable", () => _ = new MatPlotLibNet.Models.ChartDataTable(null, [new("a")], [[]]) },
        { "PairGridSeries", () => _ = new MatPlotLibNet.Models.Series.PairGridSeries([[1.0, 2.0], [1.0]]) },
        { "RelativeRotationSeries assets", () => _ = new MatPlotLibNet.Models.Series.RelativeRotationSeries([[1.0, 2.0]], [1.0], ["a"]) },
        { "Plt.Mosaic", () => Plt.Mosaic("AB\nCDE").Build() },
    };

    [Theory]
    [MemberData(nameof(FormerSites))]
    public void AFormerSite_RefusesInTheOwnersSentence(string site, Action make)
    {
        var error = Assert.Throws<ArgumentException>(make);

        Assert.True(error.Message.StartsWith("Array lengths must match. Got ", StringComparison.Ordinal), $"{site}: {error.Message}");
    }

    /// <summary>The former sites of two arrays that pair, which refused in the sentence of two lengths, reached through the public
    /// surface: each now names its two arrays.</summary>
    public static TheoryData<Action, string> FormerPairSites => new()
    {
        { () => _ = new MatPlotLibNet.Models.Series.BarSeries([1.0, 2.0], [1.0]), LengthRefusals.Unpaired("x", 2, "values", 1) },
        { () => new MatPlotLibNet.Models.Series.Streaming.StreamingLineSeries().AppendPoints([1.0, 2.0], [1.0]), LengthRefusals.Unpaired("x", 2, "y", 1) },
        { () => _ = new MatPlotLibNet.Models.Series.RelativeRotationSeries([[1.0]], [1.0], ["a", "b"]), LengthRefusals.Unpaired("assetCloses", 1, "assetLabels", 2) },
        { () => _ = new MatPlotLibNet.Rendering.TickFormatters.CategoryFormatter(["a", "b"], [1.0]), LengthRefusals.Unpaired("labels", 2, "positions", 1) },
    };

    [Theory]
    [MemberData(nameof(FormerPairSites))]
    public void AFormerSiteOfTwoArraysThatPair_NamesThem(Action make, string refusal)
    {
        var error = Assert.Throws<ArgumentException>(make);

        Assert.Equal(refusal, error.Message);
        Assert.Equal(ChartReasons.ArraysDoNotPair.Id, error.HelpLink);
    }

    // ── a function's result, one value per sample ──────────────────────────────────────────────────────────────

    [Fact]
    public void AResultOfOneValuePerSample_IsHandedBack()
    {
        double[] result = [1, 2, 3];

        Assert.Same(result, result.ThrowIfNotGivenFor(3, "The window function"));
    }

    [Theory]
    [InlineData(2, "The window function gave 2 values for 3 samples; there must be one value per sample.")]
    [InlineData(-1, "The window function gave no values for 3 samples; there must be one value per sample.")]
    public void AResultOfAnotherLength_IsRefusedAsTheFunctionsFault(int given, string message)
    {
        double[]? result = given < 0 ? null : new double[given];

        var error = Assert.Throws<InvalidOperationException>(() => result.ThrowIfNotGivenFor(3, "The window function"));

        Assert.Equal(message, error.Message);
    }

    /// <summary>A value the function gave that is not finite is the function's fault as well (R52: the window and the detrend held
    /// this by hand, each in its own words): refused naming the sample and the value.</summary>
    [Theory]
    [InlineData(double.NaN, "The window function gave NaN for sample 1; every value is a finite number.")]
    [InlineData(double.PositiveInfinity, "The window function gave Infinity for sample 1; every value is a finite number.")]
    public void AResultThatIsNotFinite_IsRefusedAsTheFunctionsFault(double value, string message)
    {
        double[] result = [1, value, 3];

        var error = Assert.Throws<InvalidOperationException>(() => result.ThrowIfNotGivenFor(3, "The window function"));

        Assert.Equal(message, error.Message);
    }

    // ── the verbs of an x and a y refuse in exactly those words, by every route (three held the sentence by hand before) ──

    [Theory]
    [InlineData("Plot")]
    [InlineData("Scatter")]
    [InlineData("PlotXSecondary")]
    [InlineData("ScatterXSecondary")]
    [InlineData("ConnectedScatter")]
    [InlineData("Horizon")]
    [InlineData("Triplot")]
    [InlineData("Step")]
    [InlineData("Stem")]
    [InlineData("SignalXY")]
    [InlineData("Hexbin")]
    [InlineData("Histogram2D")]
    public void AVerb_RefusesAMismatchInTheOneWording(string verb)
    {
        double[] x = [1.0, 2.0, 3.0], y = [1.0, 2.0];

        var error = Assert.Throws<ArgumentException>(() =>
            Plt.Create().AddSubPlot(1, 1, 1, ax => _ = verb switch
            {
                "Plot" => ax.Plot(x, y),
                "Scatter" => ax.Scatter(x, y),
                "PlotXSecondary" => ax.WithSecondaryXAxis(top => top.PlotXSecondary(x, y)),
                "ScatterXSecondary" => ax.WithSecondaryXAxis(top => top.ScatterXSecondary(x, y)),
                "ConnectedScatter" => ax.ConnectedScatter(x, y),
                "Horizon" => ax.Horizon(x, y),
                "Triplot" => ax.Triplot(x, y),
                "Step" => ax.Step(x, y),
                "Stem" => ax.Stem(x, y),
                "SignalXY" => ax.SignalXY(x, y),
                "Hexbin" => ax.Hexbin(x, y),
                _ => ax.Histogram2D(x, y),
            }).Build());

        Assert.Equal(LengthRefusals.Unpaired("x", 3, "y", 2), error.Message);
        Assert.Equal(ChartReasons.ArraysDoNotPair.Id, error.HelpLink);
    }

    private const string Sentence = "No groups were given; a chart draws one thing for each group.";

    public static TheoryData<IReadOnlyCollection<double>> Empty => new() { Array.Empty<double>(), new List<double>(), new HashSet<double>() };

    [Theory]
    [MemberData(nameof(Empty))]
    public void Nothing_IsRefusedWithTheSentenceOfTheVerb_AndTheNameTheCallerPassed(IReadOnlyCollection<double> groups)
    {
        var refused = Assert.Throws<ArgumentException>(() => groups.ThrowIfEmpty(Sentence));

        Assert.Equal(Sentence + " (Parameter 'groups')", refused.Message);
        Assert.Equal("groups", refused.ParamName);
    }

    [Fact]
    public void One_IsAccepted_AndANameGiven_IsTheOneTheRefusalNames_ForACollectionThatIsNotTheArgumentItself()
    {
        double[] filtered = [1.0];

        filtered.ThrowIfEmpty(Sentence);

        Assert.Equal("sample", Assert.Throws<ArgumentException>(() => Array.Empty<double>().ThrowIfEmpty(Sentence, "sample")).ParamName);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    public void AMatrixWithNoRowOrNoColumn_IsRefusedByItsShape_AndTheNameTheCallerPassed(int rows, int columns)
    {
        var matrix = new double[rows, columns];

        var refused = Assert.Throws<ArgumentException>(() => matrix.ThrowIfNoCell("a spy plot"));

        Assert.Equal($"The matrix has {rows} rows and {columns} columns; a spy plot needs at least one cell. (Parameter 'matrix')", refused.Message);
        Assert.Equal("matrix", refused.ParamName);
    }

    [Fact]
    public void AMatrixWithACell_IsAccepted() => new double[1, 1].ThrowIfNoCell("a matrix shown");
}
