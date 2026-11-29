// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Rendering;
using MatPlotLibNet.Styling;

namespace MatPlotLibNet.Tests.Styling;

/// <summary><see cref="Plt.Style.Use(StyleSheet)"/> writes the process-wide defaults every build reads, so the tests that
/// call it run on their own and put every default back.</summary>
[Collection("RcParamsGlobalState")]
public class StyleToThemeGlobalTests
{
    [Fact]
    public void AStyleUsedGlobally_DressesEveryFigureBuiltAfterIt()
    {
        using var restore = new RcParamsDefaultsRestorer();

        Plt.Style.Use(StyleSheet.Ggplot);
        var figure = Plt.Create().Plot([1.0, 2.0], [1.0, 2.0]).Build();

        Assert.Equal(Color.FromHex("#E5E5E5"), figure.Theme.AxesBackground);
    }

    /// <summary>A style used on one thread while others build figures (a server that switches its look): every figure wears one
    /// style whole, never part of each. The style was written key by key into a plain dictionary, so a build could lay half of it
    /// over its theme, and a read while it was written could lose an entry or throw.</summary>
    [Fact]
    public async Task AStyleUsedWhileOtherThreadsBuild_DressesEveryFigureInOneStyleWhole()
    {
        using var restore = new RcParamsDefaultsRestorer();
        (Color Figure, Color Axes, Color Text) Look() =>
            Plt.Create().Plot([1.0, 2.0], [1.0, 2.0]).Build().Theme is var t ? (t.Background, t.AxesBackground, t.ForegroundText) : default;
        Plt.Style.Use(StyleSheet.Dark);
        var dark = Look();
        Plt.Style.Use(StyleSheet.Ggplot);
        var ggplot = Look();
        var seen = new System.Collections.Concurrent.ConcurrentBag<(Color, Color, Color)>();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(800));

        var ct = TestContext.Current.CancellationToken;
        var writer = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested) { Plt.Style.Use(StyleSheet.Dark); Plt.Style.Use(StyleSheet.Ggplot); }
        }, ct);
        var readers = Enumerable.Range(0, 3).Select(_ => Task.Run(() =>
        {
            while (!stop.IsCancellationRequested) seen.Add(Look());
        }, ct)).ToArray();
        await Task.WhenAll([writer, .. readers]);

        Assert.NotEmpty(seen);
        Assert.All(seen, look => Assert.True(look == dark || look == ggplot, $"a figure wore part of each style: {look}"));
    }
}
