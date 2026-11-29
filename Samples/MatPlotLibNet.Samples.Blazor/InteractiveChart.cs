// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Models;
using MatPlotLibNet.Styling;

namespace MatPlotLibNet.Samples.Blazor;

/// <summary>The one chart of the interactive page, made once for the application and registered with the hub when it starts: every
/// window that opens the page views it, which is how one viewer sees the pointer of another. A page that registered the chart itself
/// would take it from the window that opened the page before, and closing either window would end it for the other.</summary>
public sealed class InteractiveChart
{
    /// <summary>The id the chart is registered and viewed under.</summary>
    public const string Id = "blazor-interactive";

    /// <summary>The figure every viewer of the page zooms, pans and points at.</summary>
    public Figure Figure { get; } = Build();

    private static Figure Build()
    {
        var xs = Enumerable.Range(0, 150).Select(i => i * 0.05).ToArray();
        var ys = xs.Select(x => Math.Sin(x) * Math.Exp(-0.1 * x)).ToArray();

        var figure = Plt.Create()
            .WithTitle("Damped sine — server-authoritative zoom/pan")
            .WithSize(900, 450)
            .WithTheme(Theme.MatplotlibV2)
            .Plot(xs, ys, line => { line.Color = Css4Colors.Crimson; line.Label = "sin(x)·e^(-0.1x)"; })
            .WithServerInteraction(Id, i => i.All().EnableViewerCursors())
            .Build();

        figure.SubPlots[0].XAxis.Min = xs[0];
        figure.SubPlots[0].XAxis.Max = xs[^1];
        figure.SubPlots[0].YAxis.Min = -1.0;
        figure.SubPlots[0].YAxis.Max = 1.0;
        return figure;
    }
}
