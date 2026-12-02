// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.


using MatPlotLibNet.Models;
using MatPlotLibNet.Styling;

namespace MatPlotLibNet.Benchmarks.Publishing;

/// <summary>The figure the publishing runs publish and the style they read it back under: a line whose title carries the frame
/// number, so a viewer can tell which frame reached it. The one place that says how that figure is made.</summary>
internal static class FrameFigure
{
    /// <summary>A line of <paramref name="points"/> points, titled <c>frame 0</c>.</summary>
    internal static Figure Line(int points)
    {
        var x = new double[points];
        var y = new double[points];
        for (int i = 0; i < points; i++)
        {
            x[i] = i;
            y[i] = i * 7 % 13;
        }

        return Plt.Create().AddSubPlot(1, 1, 1, ax => ax.Plot(x, y).WithTitle("frame 0")).Build();
    }

    /// <summary>The style under which text is written as text, so the frame number can be read from the title even when an exporter
    /// that outlines glyphs is loaded in the process. Dispose it to restore the style.</summary>
    internal static IDisposable AsText(string name) =>
        Plt.Style.Context(new StyleSheet(name, new Dictionary<string, object> { [RcParamKeys.SvgFontType] = "none" }));
}
