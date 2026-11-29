// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Microsoft.Playwright;

namespace MatPlotLibNet.Browser.Tests;

/// <summary>Two <c>MplChart</c> components on one page of the Blazor sample (interactive server rendering), served by the sample app
/// itself. A page the browser loads runs the scripts of its prerendered markup; a page Blazor renders after a navigation inside the
/// app puts the markup in itself, and only Blazor's own handling of a script decides whether the chart's script runs. Both ways each
/// chart must zoom on its own.</summary>
public sealed class BlazorPageTests(BrowserFixture fixture)
{
    private const string Charts = "div.mpl-chart > svg";

    public static TheoryData<string> Arrivals { get; } = ["loaded", "navigated"];

    [Theory]
    [MemberData(nameof(Arrivals))]
    public async Task TwoCharts_EachZoomsOnItsOwn_HoweverThePageWasReached(string arrival)
    {
        await using var app = await SampleApp.StartAsync("MatPlotLibNet.Samples.Blazor");
        var errors = new List<string>();
        var page = await fixture.NewPageAsync(errors);

        if (arrival == "loaded")
        {
            await page.GotoAsync(app.Url + "/");
        }
        else
        {
            await page.GotoAsync(app.Url + "/live");
            await page.WaitForFunctionAsync("() => window.Blazor !== undefined");
            await page.EvaluateAsync("() => Blazor.navigateTo('/')");
        }

        await page.WaitForFunctionAsync($"() => document.querySelectorAll('{Charts}').length === 2");
        // The circuit has to be up for an interactive page; a chart whose script ran marks itself focusable.
        await page.WaitForTimeoutAsync(1500);
        var charts = page.Locator(Charts);
        string[] before = await ViewBoxesAsync(page);

        // The charts stand under each other, taller than the window together: the wheel goes where the second one is on screen.
        await charts.Nth(1).ScrollIntoViewIfNeededAsync();
        var second = await charts.Nth(1).BoundingBoxAsync() ?? throw new InvalidOperationException("the second chart has no box");
        await page.Mouse.MoveAsync(second.X + second.Width / 2, second.Y + second.Height / 2);
        await page.Mouse.WheelAsync(0, -120);
        string[] after = await ViewBoxesAsync(page);

        Assert.Equal(before[0], after[0]);
        Assert.NotEqual(before[1], after[1]);
        Assert.Empty(errors);
    }

    /// <summary>The live chart of the sample's <c>/interactive</c> page, whose gestures go to the server and come back as redraws,
    /// mounted by the page's one mount module: a wheel is answered by a redrawn chart, and a redraw that arrives while the viewer
    /// is dragging waits until the drag ends, so the gesture is not cut off.</summary>
    [Fact]
    public async Task ALiveChart_IsRedrawnByTheServer_AndARedrawWaitsWhileTheViewerDrags()
    {
        await using var app = await SampleApp.StartAsync("MatPlotLibNet.Samples.Blazor");
        var errors = new List<string>();
        var page = await fixture.NewPageAsync(errors);
        await page.GotoAsync(app.Url + "/interactive");
        // The chart the page's mount module put in place, with the connection its script sends through: before that the page
        // shows the prerendered chart, which the interactive render replaces, and the page side mounts again when it attaches.
        await page.WaitForFunctionAsync("() => document.querySelector('.mpl-live [data-mpl-live] svg[tabindex]') !== null");
        var chart = page.Locator(".mpl-live svg").First;
        var box = await chart.BoundingBoxAsync() ?? throw new InvalidOperationException("the chart has no box");
        float x = box.X + box.Width / 2, y = box.Y + box.Height / 2;

        await page.EvaluateAsync("() => { window.__mplBefore = document.querySelector('.mpl-live svg'); }");
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.WheelAsync(0, -120);
        await page.WaitForFunctionAsync("() => document.querySelector('.mpl-live svg') !== window.__mplBefore");

        await page.EvaluateAsync("() => { window.__mplDragged = document.querySelector('.mpl-live svg'); }");
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        for (int i = 1; i <= 5; i++) { await page.Mouse.MoveAsync(x + 12 * i, y); await page.WaitForTimeoutAsync(80); }
        bool keptDuringTheDrag = await page.EvaluateAsync<bool>("() => document.querySelector('.mpl-live svg') === window.__mplDragged");
        await page.Mouse.UpAsync();
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!await page.EvaluateAsync<bool>("() => document.querySelector('.mpl-live svg') !== window.__mplDragged"))
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail("no redraw after the drag; the page said: " + string.Join(" | ", errors));
            await page.WaitForTimeoutAsync(100);
        }

        Assert.True(keptDuringTheDrag, "a redraw replaced the chart in the middle of the drag");
        Assert.Empty(errors);
    }

    private static Task<string[]> ViewBoxesAsync(IPage page) =>
        page.EvaluateAsync<string[]>($"() => [...document.querySelectorAll('{Charts}')].map(s => s.getAttribute('viewBox'))");
}
