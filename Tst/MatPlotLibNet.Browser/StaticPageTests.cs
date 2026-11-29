// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Models;
using MatPlotLibNet.Styling;
using Microsoft.Playwright;

namespace MatPlotLibNet.Browser.Tests;

/// <summary>Two charts written into one HTML page as inline SVG, the way a server or a static site puts them there, in a real browser.
/// Each chart must resolve its own clip paths, hatches and title, and each chart's script must wire itself to its own chart.</summary>
public sealed class StaticPageTests(BrowserFixture fixture)
{
    private static Figure Revenue() => Plt.Create().WithTitle("Revenue").WithZoomPan().WithLegendToggle()
        .AddSubPlot(1, 1, 1, ax => ax.Bar(["A", "B"], [1.0, 2.0], s => { s.Hatch = HatchPattern.ForwardDiagonal; s.Label = "revenue"; }).WithLegend())
        .Build();

    private static Figure Costs() => Plt.Create().WithTitle("Costs").WithZoomPan().WithLegendToggle()
        .AddSubPlot(1, 1, 1, ax => ax.Bar(["A", "B"], [3.0, 1.0], s => { s.Hatch = HatchPattern.Cross; s.Label = "costs"; }).WithLegend())
        .Build();

    /// <summary>A page holding the SVG of each figure in a box of its own, side by side.</summary>
    private static string PageOf(params Figure[] figures) =>
        "<!doctype html><html><body style=\"margin:0;display:flex\">"
        + string.Concat(figures.Select((f, i) => $"<div id=\"box{i}\" style=\"width:800px\">{f.ToSvg()}</div>"))
        + "</body></html>";

    private async Task<IPage> OpenAsync(List<string> errors, params Figure[] figures)
    {
        var page = await fixture.NewPageAsync(errors);
        await page.SetContentAsync(PageOf(figures));
        return page;
    }

    /// <summary>The page suite runs as a page in production does, every figure with a salt of its own: a salt pinned for the suite (as
    /// the other suites pin it to compare bytes) would hide every id two figures could share.</summary>
    [Fact]
    public void TheSuite_RunsWithTheSaltUnpinned() =>
        Assert.Equal(string.Empty, RcParams.Default.Get(RcParamKeys.SvgHashSalt, string.Empty));

    /// <summary>Two figures on one page, as each draws itself and as the pictures of two charts (each with its chart id, whose ids
    /// are made of that id so a chart built anew for every publish writes the ids it wrote before).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TwoChartsOnOnePage_DefineEveryIdOnce_AndEachResolvesItsReferencesInsideItself(bool withChartIds)
    {
        var errors = new List<string>();
        var (revenue, costs) = (Revenue(), Costs());
        if (withChartIds) (revenue.ChartId, costs.ChartId) = ("revenue", "costs");
        var page = await OpenAsync(errors, revenue, costs);

        var found = await page.EvaluateAsync<int[]>("""
            () => {
              const ids = [...document.querySelectorAll('[id]')].map(e => e.id);
              const twice = ids.filter((id, i) => ids.indexOf(id) !== i).length;
              const refs = [...document.querySelectorAll('[clip-path], [fill^="url("], [aria-labelledby]')];
              const elsewhere = refs.filter(e => {
                const r = e.getAttribute('aria-labelledby') || (e.getAttribute('clip-path') || e.getAttribute('fill')).match(/url\(#([^)]+)\)/)[1];
                const target = document.getElementById(r);
                return !target || target.closest('svg') !== e.closest('svg');
              }).length;
              return [twice, elsewhere, refs.length];
            }
            """);

        Assert.Equal(0, found[0]);
        Assert.Equal(0, found[1]);
        Assert.True(found[2] > 4, $"the page holds {found[2]} references, too few to say anything");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task AWheelOverTheSecondChart_ZoomsTheSecondChartAndLeavesTheFirstAlone()
    {
        var errors = new List<string>();
        var page = await OpenAsync(errors, Revenue(), Costs());
        string[] before = await ViewBoxesAsync(page);

        await page.Mouse.MoveAsync(1200, 300);
        await page.Mouse.WheelAsync(0, -120);
        string[] after = await ViewBoxesAsync(page);

        Assert.Equal(before[0], after[0]);
        Assert.NotEqual(before[1], after[1]);
        Assert.Empty(errors);
    }

    private static Task<string[]> ViewBoxesAsync(IPage page) =>
        page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('body > div > svg')].map(s => s.getAttribute('viewBox'))");
}
