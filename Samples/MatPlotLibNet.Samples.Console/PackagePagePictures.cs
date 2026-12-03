// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Builders;
using MatPlotLibNet.Geo;
using MatPlotLibNet.Geo.Projections;

namespace MatPlotLibNet.Samples.Console;

/// <summary>
/// The pictures the README of a package shows under its example: each is drawn from the code the page shows, so a reader sees what
/// that code makes. The sample program writes each to the repository's <c>images</c> folder.
/// </summary>
internal static class PackagePagePictures
{
    /// <summary>Draws every picture and hands each to <paramref name="save"/>, with the name its files carry.</summary>
    /// <param name="save">What to do with a picture, given its name (without extension) and the figure builder.</param>
    public static void SaveAll(Action<string, FigureBuilder> save)
    {
        foreach (var (name, picture) in All())
        {
            save(name, picture);
        }
    }

    private static IEnumerable<(string Name, FigureBuilder Picture)> All()
    {
        // The WPF, Windows Forms, Avalonia, MAUI, Uno, Blazor and Web pages all end their example with this chart.
        double[] x = [0, 1, 2, 3, 4, 5, 6];
        double[] y = [0, 1, 4, 9, 16, 25, 36];
        yield return ("starter_squares", Plt.Create().WithTitle("Squares").Plot(x, y));

        // The Skia page saves this chart as chart.png.
        double[] chartX = [1, 2, 3, 4, 5];
        double[] chartY = [2, 4, 3, 5, 1];
        yield return ("starter_mychart", Plt.Create().WithTitle("My Chart").Plot(chartX, chartY));

        // The quick start of the Geo page.
        yield return ("starter_map", Plt.Create()
            .AddSubPlot(1, 1, 1, ax => ax
                .WithProjection(GeoProjection.Robinson)
                .Coastlines()
                .Borders()));
    }
}
