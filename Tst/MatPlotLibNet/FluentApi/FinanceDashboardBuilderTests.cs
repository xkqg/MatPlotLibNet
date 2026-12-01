// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Linq;
using MatPlotLibNet.Indicators;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Series;
using MatPlotLibNet.Rendering;

namespace MatPlotLibNet.Tests.FluentApi;

/// <summary>Verifies <see cref="FinanceDashboardBuilder"/>: the candles, the volume beneath them and a panel of its own for each
/// indicator added, on one bar axis that a pan of the price panel moves for every panel.</summary>
public class FinanceDashboardBuilderTests
{
    private const int Count = 40;

    // Prices that wander without a transcendental function, so a picture drawn of them is the same on every platform.
    private static readonly double[] Close = [.. Enumerable.Range(0, Count).Select(i => 100 + (i % 7) - (0.5 * (i % 3)) + (0.25 * i))];
    private static readonly double[] Open = [.. Close.Select((c, i) => c - 1 + (i % 2))];
    private static readonly double[] High = [.. Close.Select((c, i) => Math.Max(c, Open[i]) + 1.5)];
    private static readonly double[] Low = [.. Close.Select((c, i) => Math.Min(c, Open[i]) - 1.5)];
    private static readonly double[] Volume = [.. Enumerable.Range(0, Count).Select(i => 1000.0 + (37 * (i % 11)))];
    private static readonly DateTime[] Dates = [.. Enumerable.Range(0, Count).Select(i => new DateTime(2026, 1, 5).AddDays(i))];

    private static OhlcvBars Bars => OhlcvBars.Ohlc(Open, High, Low, Close).WithVolume(Volume);

    /// <summary>The price panel holds the candles, the panel beneath it the volume, and every pane a row of its own below them, in
    /// the order the panes were added.</summary>
    [Fact]
    public void EachPane_GetsARowOfItsOwn_BeneathThePriceAndTheVolume()
    {
        var figure = Plt.FinanceDashboard(Bars)
            .AddPane(new Rsi(Close, 14))
            .AddPane(new Macd(Close, 5, 10, 4))
            .Build()
            .Build();

        Assert.Equal(4, figure.SubPlots.Count);
        Assert.IsType<CandlestickSeries>(Assert.Single(figure.SubPlots[0].Series));
        Assert.IsType<BarSeries>(Assert.Single(figure.SubPlots[1].Series));
        Assert.IsType<LineSeries>(Assert.Single(figure.SubPlots[2].Series));
        Assert.True(figure.SubPlots[3].Series.Count > 1, "the MACD pane holds the MACD, its signal and its histogram");
        Assert.Equal(4, figure.GridSpec!.HeightRatios!.Length);
    }

    /// <summary>With no pane the dashboard is the candles and the volume, two rows.</summary>
    [Fact]
    public void WithoutAPane_TheDashboardIsThePriceAndTheVolume()
    {
        var figure = Plt.FinanceDashboard(Bars).Build().Build();

        Assert.Equal(2, figure.SubPlots.Count);
        Assert.Equal(["Price", "Volume"], figure.SubPlots.Select(ax => ax.YAxis.Label));
    }

    /// <summary>An overlay is drawn over the candles, at the centre of each bar's slot as every indicator on a candlestick is.</summary>
    [Fact]
    public void AnOverlay_IsDrawnOverTheCandles_AtTheCentreOfEachBar()
    {
        var figure = Plt.FinanceDashboard(Bars).Overlay(new Sma(Close, 5)).Build().Build();

        var line = Assert.Single(figure.SubPlots[0].Series.OfType<LineSeries>());
        Assert.Equal(4 + CategorySlot.CentreOffset, line.XData[0]);
    }

    /// <summary>A pane's indicator stands at the centres of the same bar slots as the overlay, and the pane's configure runs after it,
    /// so what it sets is what the pane draws.</summary>
    [Fact]
    public void APane_PlacesItsIndicatorOnTheBarSlots_ThenRunsItsConfigure()
    {
        var figure = Plt.FinanceDashboard(Bars)
            .AddPane(new Sma(Close, 5), ax => ax.SetYLabel("SMA").SetYLim(90, 120))
            .Build()
            .Build();

        var pane = figure.SubPlots[2];
        Assert.Equal(4 + CategorySlot.CentreOffset, Assert.IsType<LineSeries>(Assert.Single(pane.Series)).XData[0]);
        Assert.Equal("SMA", pane.YAxis.Label);
        Assert.Equal(120, pane.YAxis.Max);
    }

    /// <summary>The volume's configure runs on the volume panel after its bars are placed.</summary>
    [Fact]
    public void ConfigureVolume_RunsOnTheVolumePanel_AfterItsBars()
    {
        int barsSeen = -1;
        var figure = Plt.FinanceDashboard(Bars)
            .ConfigureVolume(ax => { barsSeen = ax.Axes.Series.Count; ax.SetYLabel("Shares"); })
            .Build()
            .Build();

        Assert.Equal(1, barsSeen);
        Assert.Equal("Shares", figure.SubPlots[1].YAxis.Label);
    }

    /// <summary>The title is the figure's.</summary>
    [Fact]
    public void TheTitle_IsTheFiguresTitle()
    {
        Assert.Equal("ACME", Plt.FinanceDashboard(Bars).WithTitle("ACME").Build().Build().Title);
    }

    /// <summary>Every panel shares the price panel's X axis and pins no range of its own: one link, not three copies of a limit.</summary>
    [Fact]
    public void EveryPanel_SharesThePricePanelsAxis_AndPinsNoRangeOfItsOwn()
    {
        var figure = Plt.FinanceDashboard(Bars).AddPane(new Rsi(Close, 14)).AddPane(new Sma(Close, 5)).Build().Build();

        var price = figure.SubPlots[0];
        Assert.All(figure.SubPlots.Skip(1), ax => Assert.Same(price, ax.ShareXWith));
        Assert.All(figure.SubPlots, ax => Assert.Null(ax.XAxis.Min));
    }

    /// <summary>A pan of the price panel moves the volume and every indicator pane by the same stretch of bars.</summary>
    [Fact]
    public void APanOfThePricePanel_MovesTheVolumeAndEveryPane()
    {
        var figure = Plt.FinanceDashboard(Bars).AddPane(new Rsi(Close, 14)).AddPane(new Sma(Close, 5)).Build().Build();
        var controller = InteractionController.CreateLocal(figure, ChartLayout.Create(figure,
            [new Rect(0, 0, 100, 20), new Rect(0, 25, 100, 20), new Rect(0, 50, 100, 20), new Rect(0, 75, 100, 20)]));

        controller.HandlePointerPressed(new PointerInputArgs(40, 10, PointerButton.Left, ModifierKeys.None));
        controller.HandlePointerMoved(new PointerInputArgs(30, 10, PointerButton.Left, ModifierKeys.None));
        controller.HandlePointerReleased(new PointerInputArgs(30, 10, PointerButton.Left, ModifierKeys.None));

        var price = figure.SubPlots[0].XAxis;
        Assert.True(price.Min > 0, "the pan moved the price panel to the right");
        Assert.All(figure.SubPlots, ax =>
        {
            Assert.Equal(price.Min, ax.XAxis.Min);
            Assert.Equal(price.Max, ax.XAxis.Max);
        });
    }

    /// <summary>With dates, the ticks of every panel read the date of the bar they stand under, in the format given (the date
    /// alone when none is).</summary>
    [Theory]
    [InlineData(null, "2026-01-07")]
    [InlineData("dd MMM", "07 Jan")]
    public void WithDates_EveryPanelReadsTheDateOfTheBarATickStandsUnder(string? format, string third)
    {
        var dashboard = Plt.FinanceDashboard(Bars).AddPane(new Rsi(Close, 14));
        var figure = (format is null ? dashboard.WithDates(Dates) : dashboard.WithDates(Dates, format)).Build().Build();

        Assert.All(figure.SubPlots, ax => Assert.Equal(third, ax.XAxis.TickFormatter!.Format(2 + CategorySlot.CentreOffset)));
    }

    /// <summary>Without dates, a tick reads the number of its bar.</summary>
    [Fact]
    public void WithoutDates_ATickReadsTheNumberOfItsBar()
    {
        var figure = Plt.FinanceDashboard(Bars).Build().Build();

        Assert.All(figure.SubPlots, ax => Assert.Equal("2", ax.XAxis.TickFormatter!.Format(2 + CategorySlot.CentreOffset)));
    }

    /// <summary>A date is named for each bar, so dates that are not one for each bar are refused at the call.</summary>
    [Fact]
    public void WithDates_RefusesDatesThatAreNotOneForEachBar()
    {
        var refused = Assert.Throws<ArgumentException>(() => Plt.FinanceDashboard(Bars).WithDates(Dates[..^1]));

        Assert.Equal("dates", refused.ParamName);
    }

    /// <summary>The dashboard draws a candle and a volume bar for every bar, so bars made without their opens or their volumes are
    /// refused when the dashboard is begun, naming how to make them.</summary>
    [Theory]
    [InlineData("opens")]
    [InlineData("volumes")]
    public void BarsWithoutTheirOpensOrVolumes_AreRefused(string missing)
    {
        var bars = missing == "opens" ? OhlcvBars.Hlcv(High, Low, Close, Volume) : OhlcvBars.Ohlc(Open, High, Low, Close);

        var refused = Assert.Throws<ArgumentException>(() => Plt.FinanceDashboard(bars));

        Assert.Equal("bars", refused.ParamName);
        Assert.Contains("OhlcvBars.Ohlc(open, high, low, close).WithVolume(volume)", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>Bars made by hand whose opens or volumes are not one for each bar are refused when the dashboard is begun, in the
    /// words every refusal of two lengths has, not later when the figure is built.</summary>
    [Theory]
    [InlineData("opens")]
    [InlineData("volumes")]
    public void BarsWhoseArraysDifferInLength_AreRefused(string shorter)
    {
        var bars = shorter == "opens"
            ? new OhlcvBars(High, Low, Close, Open[..^1], Volume)
            : new OhlcvBars(High, Low, Close, Open, Volume[..^1]);

        Assert.Equal(LengthRefusals.Unpaired("Close", Count, shorter == "opens" ? "Open" : "Volume", Count - 1, "bars"),
            Assert.Throws<ArgumentException>(() => Plt.FinanceDashboard(bars)).Message);
    }

    /// <summary>The dashboard read back from its JSON draws the same picture: its link, its dates and its panes travel with it.</summary>
    [Fact]
    public void TheDashboard_ReadBackFromItsJson_DrawsTheSamePicture()
    {
        var figure = Plt.FinanceDashboard(Bars)
            .WithDates(Dates)
            .Overlay(new Sma(Close, 5))
            .AddPane(new Rsi(Close, 14), ax => ax.SetYLabel("RSI"))
            .Build()
            .Build();

        Assert.Equal(figure.ToSvg(), figure.RoundTripped().ToSvg());
    }

    /// <summary>The builder and the template are one layout: the same chart asked of either draws the same picture.</summary>
    [Fact]
    public void TheBuilder_DrawsWhatTheTemplateDrawsForTheSameChart()
    {
        string template = FigureTemplates.FinancialDashboard(Open, High, Low, Close, Volume,
                title: "ACME",
                configurePricePanel: ax => ax.Sma(5),
                configureOscillatorPanel: ax => ax.Rsi(Close, 14))
            .ToSvg();

        string builder = Plt.FinanceDashboard(Bars)
            .WithTitle("ACME")
            .Overlay(new Sma(Close, 5))
            .AddPane(new Rsi(Close, 14), ax => ax.SetYLabel("Oscillator"))
            .Build()
            .ToSvg();

        Assert.Equal(template, builder);
    }

    /// <summary>What is asked of the builder after a build reaches only the figures built after it: a figure builder handed out
    /// keeps the panes it was handed.</summary>
    [Fact]
    public void APaneAddedAfterABuild_DoesNotReachTheFigureBuiltBefore()
    {
        var dashboard = Plt.FinanceDashboard(Bars).AddPane(new Rsi(Close, 14));
        var first = dashboard.Build();

        dashboard.AddPane(new Sma(Close, 5)).Overlay(new Sma(Close, 3));

        var figure = first.Build();
        Assert.Equal(3, figure.SubPlots.Count);
        Assert.Single(figure.SubPlots[0].Series);
        Assert.Equal(4, dashboard.Build().Build().SubPlots.Count);
    }
}
