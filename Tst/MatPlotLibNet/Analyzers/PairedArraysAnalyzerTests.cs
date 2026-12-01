// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using MatPlotLibNet.Analyzers;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Tests.Packaging;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MatPlotLibNet.Tests.Analyzers;

/// <summary>The rule of the core package's analyzer that says, where a program is compiled, the refusal of two arrays that pair value
/// by value (<c>MPL0028</c>): a call whose parameter is marked as pairing with another, where both arrays are written with a length
/// in the call (a collection expression without a spread, an array with its elements, an array of a constant size) and the lengths
/// differ. A program is compiled here against the core assembly as it was built, the way a project that references the package
/// reads it, in the language of today and in C# 12, the oldest that writes a collection expression.</summary>
public sealed class PairedArraysAnalyzerTests
{
    /// <summary>What the rule says of <paramref name="statements"/> (<see cref="AnalyzedProgram.Said"/>).</summary>
    private static ImmutableArray<Diagnostic> Said(string statements, LanguageVersion language, IEnumerable<MetadataReference>? references = null) =>
        AnalyzedProgram.Said(new PairedArraysAnalyzer(), statements, language, references);

    /// <summary>A call, the argument the rule is said at, and the two arrays it names: the one it pairs with and its length, then its
    /// own name and length.</summary>
    public static TheoryData<string, string, string, int, string, int> Flagged => new()
    {
        { "Plt.Create().Plot([1.0, 2, 3], [1.0, 2]);", "[1.0, 2]", "x", 3, "y", 2 },
        { "Plt.Create().AddSubPlot(1, 1, 1, ax => ax.Scatter(new double[] { 1, 2 }, new double[3]));", "new double[3]", "x", 2, "y", 3 },
        { "const int n = 4; new Axes().Plot(new double[n], new[] { 1.0, 2.0 });", "new[] { 1.0, 2.0 }", "x", 4, "y", 2 },
        { "Plt.Create().AddSubPlot(1, 1, 1, ax => ax.Plot(y: [1.0], x: [1.0, 2.0]));", "[1.0]", "x", 2, "y", 1 },
        { "QuickPlot.Line([], [1.0]);", "[1.0]", "x", 0, "y", 1 },
        { "Plt.Create().AddSubPlot(1, 1, 1, ax => ax.ConnectedScatter([1.0, 2, 3], [1.0, 2], configure: null));", "[1.0, 2]", "x", 3, "y", 2 },
        // Other names, a vector, a span, a constructor, a static factory, a partner after its pair.
        { "Plt.Create().AddSubPlot(1, 1, 1, ax => ax.Bar([\"a\", \"b\"], [1.0]));", "[1.0]", "categories", 2, "values", 1 },
        { "new Axes().Barbs(new double[2], new double[2], new double[2], new double[1]);", "new double[1]", "x", 2, "direction", 1 },
        { "new MatPlotLibNet.Models.Series.Streaming.StreamingLineSeries().AppendPoints([1.0, 2], [1.0]);", "[1.0]", "x", 2, "y", 1 },
        { "_ = new MatPlotLibNet.Models.Series.BarSeries(new double[3], new double[2]);", "new double[2]", "x", 3, "values", 2 },
        { "_ = MatPlotLibNet.Indicators.OhlcvBars.Ohlc([1.0, 2], [1.0, 2], [1.0], [1.0, 2]);", "[1.0]", "open", 2, "low", 1 },
    };

    [Theory]
    [MemberData(nameof(Flagged))]
    public void ACallWhoseTwoWrittenLengthsDiffer_IsSaidAtTheArrayThatPairs_InTheWordsOfTheCatalogue(string statements, string at, string partner, int partnerLength, string name, int length)
    {
        foreach (var language in new[] { LanguageVersion.Preview, LanguageVersion.CSharp12 })
        {
            var said = Assert.Single(Said(statements, language));

            Assert.Equal(ChartReasons.ArraysDoNotPair.Id, said.Id);
            Assert.Equal(DiagnosticSeverity.Warning, said.Severity);
            Assert.Equal(string.Format(CultureInfo.InvariantCulture, ChartReasons.ArraysDoNotPair.Format, partner, partnerLength, name, length),
                said.GetMessage(CultureInfo.InvariantCulture));
            Assert.Equal(at, AnalyzedProgram.At(said));
        }
    }

    public static TheoryData<string> NotFlagged => new()
    {
        // The lengths agree.
        "Plt.Create().Plot([1.0, 2, 3], new double[] { 4, 5, 6 });",
        // A length the call does not write: a variable, a size that is no constant, a spread, an array a method makes.
        "double[] x = [1.0, 2, 3]; Plt.Create().Plot(x, [1.0, 2]);",
        "int n = 3; Plt.Create().Plot(new double[n], [1.0, 2]);",
        "double[] some = [1.0]; Plt.Create().Plot([1.0, 2], [.. some, 3]);",
        "Plt.Create().Plot([1.0, 2], Array.Empty<double>());",
        // Arrays the library does not pair: a method of the program, a call without parameters, a verb whose x is converted first.
        "Mine([1.0, 2, 3], [1.0]);",
        "Many(__arglist(1.0, 2.0));",
        "Plt.Create().AddSubPlot(1, 1, 1, ax => ax.Plot(new DateTime[3], [1.0, 2]));",
    };

    [Theory]
    [MemberData(nameof(NotFlagged))]
    public void ACallWhoseLengthsAgree_OrAreNotBothWritten_IsNotSaid(string statements)
    {
        Assert.Empty(Said(statements, LanguageVersion.Preview));
        Assert.Empty(Said(statements, LanguageVersion.CSharp12));
    }

    [Fact]
    public void AProgramThatDoesNotReferenceTheLibrary_IsNotSaidAnything()
    {
        Assert.Empty(Said("Mine([1.0, 2, 3], [1.0]);", LanguageVersion.Preview, SourceCompilation.Framework));
    }

    [Fact]
    public void TheRule_IsTheCataloguesReason_WithTheDiagnosticsPageAsItsHelp()
    {
        var rule = Assert.Single(new PairedArraysAnalyzer().SupportedDiagnostics);

        Assert.Equal(ChartReasons.ArraysDoNotPair.Id, rule.Id);
        Assert.Equal(ChartReasons.ArraysDoNotPair.Format, rule.MessageFormat.ToString(CultureInfo.InvariantCulture));
        Assert.Equal(DiagnosticSeverity.Warning, rule.DefaultSeverity);
        Assert.True(rule.IsEnabledByDefault);
        Assert.Equal(ChartReasons.Page, rule.HelpLinkUri);
    }

    [Fact]
    public void TheHelpPage_IsTheDiagnosticsPageOfTheDocumentationSite()
    {
        // The address is the page the docs site builds from docs/cookbook/diagnostics.md, under the address the site is published at.
        using var site = JsonDocument.Parse(ReleaseFiles.Read("docs", "docfx.json"));
        string baseUrl = site.RootElement.GetProperty("build").GetProperty("sitemap").GetProperty("baseUrl").GetString()!;

        Assert.Equal(ChartReasons.Page, baseUrl + "cookbook/diagnostics.html");
        Assert.True(File.Exists(Path.Combine(ReleaseFiles.Root, "docs", "cookbook", "diagnostics.md")));
    }
}
