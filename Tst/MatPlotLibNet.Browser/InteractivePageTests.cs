// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Interactive;
using MatPlotLibNet.Models;
using Microsoft.Playwright;

namespace MatPlotLibNet.Browser.Tests;

/// <summary>The page the Interactive package shows a figure on, served by its own server and updated over its hub. A pushed figure
/// is mounted so that its scripts run: the page put it in with <c>innerHTML</c>, which runs no script, so after the first push the
/// chart no longer zoomed, panned or toggled its legend.</summary>
public sealed class InteractivePageTests(BrowserFixture fixture)
{
    private static Figure Chart(string title) => Plt.Create().WithSize(600, 400).WithTitle(title).WithZoomPan().WithLegendToggle()
        .AddSubPlot(1, 1, 1, ax => ax.Plot([1.0, 2.0, 3.0], [1.0, 3.0, 2.0], s => s.Label = "sales").WithLegend())
        .Build();

    [Fact]
    public async Task AfterAPush_TheChartStillZooms_AndItsLegendStillToggles()
    {
        var server = ChartServer.Instance;
        await server.EnsureStartedAsync(TestContext.Current.CancellationToken);
        string chartId = server.RegisterFigure(Chart("before"));
        try
        {
            var errors = new List<string>();
            var page = await fixture.NewPageAsync(errors);
            await page.GotoAsync(server.GetFigureUrl(chartId));

            // The page subscribes once its connection is up; push until the pushed figure is on the page.
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!await page.EvaluateAsync<bool>("() => [...document.querySelectorAll('svg title')].some(t => t.textContent === 'after')"))
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("the pushed figure never reached the page");
                await server.UpdateFigureAsync(chartId, Chart("after"), TestContext.Current.CancellationToken);
                await page.WaitForTimeoutAsync(200);
            }

            var svg = page.Locator("#chart-container > svg");
            string? before = await svg.GetAttributeAsync("viewBox");
            var box = await svg.BoundingBoxAsync() ?? throw new InvalidOperationException("the chart has no box");
            await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
            await page.Mouse.WheelAsync(0, -120);
            await page.Locator("[data-legend-index='0']").First.DispatchEventAsync("click");

            Assert.NotEqual(before, await svg.GetAttributeAsync("viewBox"));
            Assert.Equal("none", await page.EvaluateAsync<string>("() => document.querySelector('[data-series-index=\"0\"]').style.display"));
            Assert.Empty(errors);
        }
        finally
        {
            server.ReleaseFigure(chartId);
        }
    }
}
