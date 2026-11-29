// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Xml.Linq;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Styling;
using MatPlotLibNet.Transforms;

namespace MatPlotLibNet.Tests.Rendering;

/// <summary>An id in an SVG names one element of the page the SVG ends up on, and a page holds many charts. Every part of a figure
/// (the background, each subplot, the overlay) writes its ids under a prefix of its own, and every id is a hash of the figure's
/// salt and of what it defines, as matplotlib makes its ids: two figures never share one, a figure drawn again writes the ids it
/// wrote before, and <c>rcParams["svg.hashsalt"]</c> makes the same figure write the same bytes on every run.</summary>
public class SvgIdUniquenessTests
{
    private static Figure TwoHatchedPlots() => Plt.Create().WithSize(800, 380)
        .AddSubPlot(1, 2, 1, ax => ax.Plot([1.0, 2, 3], [1.0, 3, 2]).Bar(["A", "B"], [1.0, 2.0], s => s.Hatch = HatchPattern.ForwardDiagonal).SetYLim(0, 5))
        .AddSubPlot(1, 2, 2, ax => ax.Plot([1.0, 2, 3], [3.0, 1, 2]).Bar(["A", "B"], [3.0, 4.0], s => s.Hatch = HatchPattern.Cross).SetYLim(0, 5))
        .Build();

    private static Figure OneHatchedPlot() => Plt.Create().WithSize(400, 380)
        .AddSubPlot(1, 1, 1, ax => ax.Plot([1.0, 2, 3], [1.0, 3, 2]).Bar(["A", "B"], [1.0, 2.0], s => s.Hatch = HatchPattern.ForwardDiagonal).SetYLim(0, 5))
        .Build();

    private static void AssertEveryIdOnce_AndEveryReferenceResolves(string svg)
    {
        var ids = svg.Ids();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        var unresolved = svg.UrlReferences().Where(reference => !ids.Contains(reference)).ToArray();
        Assert.True(unresolved.Length == 0, $"References with no definition: {string.Join(", ", unresolved)}.");
    }

    [Fact]
    public void ATwoPlotFigure_DefinesEveryIdOnce()
    {
        string svg = TwoHatchedPlots().ToSvg();

        AssertEveryIdOnce_AndEveryReferenceResolves(svg);
        Assert.Contains(svg.Ids(), id => id.StartsWith("s1-clip-", StringComparison.Ordinal));
        Assert.Contains(svg.Ids(), id => id.StartsWith("s1-hatch-", StringComparison.Ordinal));
    }

    [Fact]
    public void TheClippedGroupOfEachPlot_ResolvesToTheClipDefinedForThatPlot()
    {
        string svg = TwoHatchedPlots().ToSvg();

        // A reference resolves to the definition that stands nearest before it: the plot defines its clip, then clips its group.
        foreach (string reference in svg.UrlReferences().Where(id => id.Contains("clip-", StringComparison.Ordinal)))
        {
            int use = svg.IndexOf($"url(#{reference})", StringComparison.Ordinal);
            int definition = svg.LastIndexOf($"id=\"{reference}\"", use, StringComparison.Ordinal);
            Assert.True(definition >= 0, $"{reference} is used before it is defined.");
            Assert.Equal(1, svg.Ids().Count(id => id == reference));
        }
    }

    [Fact]
    public void EveryPlot_WritesItsIdsUnderAPrefixOfItsOwn_TheFirstToo()
    {
        var ids = TwoHatchedPlots().ToSvg().Ids();

        Assert.Contains(ids, id => id.StartsWith("s0-clip-", StringComparison.Ordinal));
        Assert.Contains(ids, id => id.StartsWith("s0-hatch-", StringComparison.Ordinal));
        Assert.Contains(ids, id => id.StartsWith("s1-clip-", StringComparison.Ordinal));
        Assert.Contains(ids, id => id.StartsWith("title-", StringComparison.Ordinal));
    }

    [Fact]
    public void AFigureDrawnAgain_WritesTheIdsItWroteBefore()
    {
        // A live viewer is sent only the parts that changed, which a fresh id on every draw would turn into every part.
        var figure = TwoHatchedPlots();

        Assert.Equal(figure.ToSvg(), figure.ToSvg());
    }

    [Fact]
    public void UnderAFixedSalt_TheSameFigureWritesTheSameBytes_AndTwoDifferentOnesStillShareNoId()
    {
        // matplotlib's svg.hashsalt: reproducible output, and ids that still differ wherever the figures differ.
        using var salt = Salted("pinned");
        string once = TwoHatchedPlots().ToSvg();
        string again = TwoHatchedPlots().ToSvg();
        string other = OneHatchedPlot().ToSvg();

        Assert.Equal(once, again);
        // An id the two share names the same definition in both (here the title of two untitled figures), so it resolves alike.
        foreach (string shared in once.Ids().Intersect(other.Ids(), StringComparer.Ordinal))
            Assert.Equal(DefinitionOf(once, shared), DefinitionOf(other, shared));
    }

    /// <summary>A scope in which every figure made takes <paramref name="salt"/>; an empty one leaves each figure its own.</summary>
    private static StyleContext Salted(string salt) =>
        Plt.Style.Context(new StyleSheet("salt", new Dictionary<string, object> { [RcParamKeys.SvgHashSalt] = salt }));

    /// <summary>The element of <paramref name="svg"/> that defines <paramref name="id"/>, as written.</summary>
    private static string DefinitionOf(string svg, string id) =>
        svg.Xml().Root!.DescendantsAndSelf().First(e => (string?)e.Attribute("id") == id).ToString(System.Xml.Linq.SaveOptions.DisableFormatting);

    [Fact]
    public void TheRoot_IsLabelledByTheTitleOfItsOwnFigure()
    {
        string svg = Plt.Create().WithTitle("Revenue").WithDescription("by quarter").Plot([1.0, 2], [3.0, 4]).Build().ToSvg();
        var root = svg.Xml().Root!;

        string labelledBy = root.Attribute("aria-labelledby")!.Value;
        string describedBy = root.Attribute("aria-describedby")!.Value;

        Assert.Equal(labelledBy, svg.Each("title").First().Attribute("id")!.Value);
        Assert.Equal(describedBy, svg.Each("desc").First().Attribute("id")!.Value);
    }

    [Fact]
    public void APrefixInTheSaveOptions_PrefixesEveryIdAndEveryReferenceToOne()
    {
        string svg = TwoHatchedPlots().ToSvg().WithSaveOptions(new SaveOptions { SvgIdPrefix = "fig1-" });

        AssertEveryIdOnce_AndEveryReferenceResolves(svg);
        Assert.All(svg.Ids(), id => Assert.StartsWith("fig1-", id, StringComparison.Ordinal));
        Assert.StartsWith("fig1-title-", svg.Xml().Root!.Attribute("aria-labelledby")!.Value, StringComparison.Ordinal);
        Assert.NotNull(svg.Xml());
    }

    [Fact]
    public void TwoFiguresWithTheirOwnPrefix_ShareAPageWithoutSharingAnId()
    {
        string first = TwoHatchedPlots().ToSvg().WithSaveOptions(new SaveOptions { SvgIdPrefix = "a-" });
        string second = TwoHatchedPlots().ToSvg().WithSaveOptions(new SaveOptions { SvgIdPrefix = "b-" });

        AssertEveryIdOnce_AndEveryReferenceResolves(first + second);
    }

    /// <summary>Two different figures on one HTML page (two <c>MplChart</c> components, two inline SVGs) with nothing set by the
    /// caller: each figure's clipped group, hatch and title label must resolve to its own definition. Every figure numbered its ids
    /// from zero, so the second figure clipped its plot with the first figure's rectangle.</summary>
    [Fact]
    public void TwoDifferentFiguresOnOnePage_ShareNoId_WithNothingSetByTheCaller()
    {
        using var unpinned = Salted(string.Empty);
        string first = TwoHatchedPlots().ToSvg();
        string second = OneHatchedPlot().ToSvg();

        var shared = first.Ids().Intersect(second.Ids(), StringComparer.Ordinal).ToArray();

        Assert.True(shared.Length == 0, $"Ids both figures define, so a page holding both resolves the second figure's references to the first: {string.Join(", ", shared)}.");
    }

    /// <summary>The picture of a chart is the chart's: published under a chart id (or drawn from a figure that carries one), its ids
    /// are made of that id, so a figure built anew for every publish writes the ids the one before wrote, whatever either was drawn as
    /// before; two charts still share none.</summary>
    [Fact]
    public void APictureOfAChart_WritesTheIdsOfItsChartId_WhicheverFigureDrewIt()
    {
        using var unpinned = Salted(string.Empty);
        var drawnBefore = TwoHatchedPlots();
        _ = drawnBefore.ToSvg();
        _ = drawnBefore.ToSvg();   // drawn twice under its own salt: its plots are kept as drawn
        var carriesTheId = TwoHatchedPlots();
        carriesTheId.ChartId = "wall";

        string published = new SvgTransform().RenderDocument(drawnBefore, "wall").ToSvg();

        Assert.Equal(new SvgTransform().RenderDocument(TwoHatchedPlots(), "wall").ToSvg(), published);
        Assert.Equal(carriesTheId.ToSvg(), published);
        Assert.Empty(published.Ids().Intersect(new SvgTransform().RenderDocument(TwoHatchedPlots(), "door").ToSvg().Ids(), StringComparer.Ordinal));
        Assert.Empty(published.Ids().Intersect(drawnBefore.ToSvg().Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void AFixedSalt_StillDecidesTheIds_OfAPicturePublishedUnderAChartId()
    {
        using var salt = Salted("pinned");
        var figure = TwoHatchedPlots();

        Assert.Equal(figure.ToSvg(), new SvgTransform().RenderDocument(figure, "wall").ToSvg());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NoPrefix_LeavesTheDocumentAsItWas(string? prefix)
    {
        string svg = TwoHatchedPlots().ToSvg();

        Assert.Equal(svg, svg.WithSaveOptions(new SaveOptions { SvgIdPrefix = prefix }));
    }

    [Fact]
    public void APrefixThatIsNotAnXmlName_IsRefusedByName()
    {
        string svg = OneHatchedPlot().ToSvg();

        var ex = Assert.Throws<ArgumentException>(() => svg.WithSaveOptions(new SaveOptions { SvgIdPrefix = "1 bad" }));

        Assert.Contains(nameof(SaveOptions.SvgIdPrefix), ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePrefixAndTheOtherSettings_ComposeInOneRun()
    {
        string svg = OneHatchedPlot().ToSvg().WithSaveOptions(new SaveOptions { SvgIdPrefix = "p-", SvgDecimalPrecision = 1 });

        Assert.All(svg.Ids(), id => Assert.StartsWith("p-", id, StringComparison.Ordinal));
    }
}
