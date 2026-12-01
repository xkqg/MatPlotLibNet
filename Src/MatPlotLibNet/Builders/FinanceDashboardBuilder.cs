// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Indicators;
using MatPlotLibNet.Rendering.TickFormatters;

namespace MatPlotLibNet;

/// <summary>Composes a finance dashboard: the candles of the bars, their volume beneath them, and a panel of its own for each
/// indicator added with <see cref="AddPane"/>, all on one bar axis, so a pan or a zoom of the price panel moves every other panel
/// with it. <see cref="Overlay"/> draws an indicator over the candles; <see cref="WithDates"/> names the bars by their dates.
/// <para>The builder keeps what the caller asks for and lays out nothing itself: <see cref="Build"/> makes the dashboard's one
/// layout, the one <see cref="FigureTemplates.FinancialDashboard"/> builds too, and hands back its <see cref="FigureBuilder"/>, so the
/// caller sizes, themes and saves it as any other figure.</para>
/// <para>Where an indicator goes is the caller's choice, made by the verb: an indicator does not know whether it belongs over
/// the prices or in a panel of its own (<see cref="IIndicator"/>), and both verbs place it the way
/// <see cref="AxesBuilderIndicatorVerbs.AddIndicator"/> does, at the centre of each bar.</para></summary>
/// <example>
/// <code>
/// var bars = OhlcvBars.Ohlc(open, high, low, close).WithVolume(volume);
///
/// Plt.FinanceDashboard(bars)
///     .WithTitle("ACME")
///     .WithDates(dates)
///     .Overlay(new BollingerBands(close, 20))
///     .AddPane(new Rsi(close, 14), ax => ax.SetYLabel("RSI").SetYLim(0, 100))
///     .Build()
///     .Save("dashboard.svg");
/// </code>
/// </example>
public sealed class FinanceDashboardBuilder
{
    private readonly OhlcvBars _bars;

    // An overlay is kept as the indicator the caller made, a pane as the step that draws it on its panel; Build hands copies of
    // both to the layout, so a figure builder handed out keeps what it was handed.
    private readonly List<IIndicator> _overlays = [];
    private readonly List<Action<AxesBuilder>> _panes = [];
    private string? _title;
    private string[]? _barNames;
    private Action<AxesBuilder>? _configureVolume;

    /// <summary>Begins the dashboard of <paramref name="bars"/> (<see cref="Plt.FinanceDashboard"/>).</summary>
    /// <param name="bars">The bars, with their opens and their volumes.</param>
    /// <exception cref="ArgumentException"><paramref name="bars"/> carries no opens or no volumes, or its arrays differ in
    /// length.</exception>
    internal FinanceDashboardBuilder(OhlcvBars bars)
    {
        const string WithoutOpensOrVolumes =
            "A finance dashboard draws a candle and a volume bar for every bar, so it needs the opens and the volumes of the bars: make them with OhlcvBars.Ohlc(open, high, low, close).WithVolume(volume).";
        bars.Open.ThrowIfEmpty(WithoutOpensOrVolumes, nameof(bars));
        bars.Volume.ThrowIfEmpty(WithoutOpensOrVolumes, nameof(bars));
        bars.Open!.Length.ThrowIfNotPairedWith(bars.Close.Length, nameof(bars.Close), nameof(bars.Open), nameof(bars));
        bars.Volume!.Length.ThrowIfNotPairedWith(bars.Close.Length, nameof(bars.Close), nameof(bars.Volume), nameof(bars));
        _bars = bars;
    }

    /// <summary>Sets the figure title.</summary>
    /// <param name="title">The title.</param>
    /// <returns>This builder for chaining.</returns>
    public FinanceDashboardBuilder WithTitle(string title)
    {
        _title = title;
        return this;
    }

    /// <summary>Names each bar on the bar axis of every panel by its date, written in <paramref name="format"/>. The bars still
    /// stand side by side, one slot each: a day without trading leaves no gap.</summary>
    /// <param name="dates">The date of each bar, one for each bar.</param>
    /// <param name="format">The .NET date-and-time format each date is written in, in the invariant culture; the date alone
    /// (<c>yyyy-MM-dd</c>) when none is given. Give a time (<c>HH:mm</c>) for bars of an hour or less.</param>
    /// <returns>This builder for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dates"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="dates"/> does not hold one date for each bar.</exception>
    public FinanceDashboardBuilder WithDates(DateTime[] dates, string format = DateTimeTickFormatter.DefaultFormat)
    {
        ArgumentNullException.ThrowIfNull(dates);
        dates.ThrowIfNotPairedWith(_bars.Close, nameof(OhlcvBars.Close));
        _barNames = [.. dates.Select(date => date.InvariantText(format))];
        return this;
    }

    /// <summary>Draws <paramref name="indicator"/> over the candles, at the centre of each bar: a moving average, a band, a
    /// trailing stop. Call it once for each overlay.</summary>
    /// <param name="indicator">The indicator, made and styled by the caller.</param>
    /// <returns>This builder for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="indicator"/> is <see langword="null"/>.</exception>
    public FinanceDashboardBuilder Overlay(IIndicator indicator)
    {
        ArgumentNullException.ThrowIfNull(indicator);
        _overlays.Add(indicator);
        return this;
    }

    /// <summary>Adds a panel beneath the volume (and beneath the panes added before it) that draws <paramref name="indicator"/> at
    /// the centre of each bar: an oscillator, a momentum, a volume indicator. Its X axis is the price panel's.</summary>
    /// <param name="indicator">The indicator, made and styled by the caller.</param>
    /// <param name="configure">Runs on the panel after the indicator is placed, so what it sets (a label, a range, a level line) is
    /// what the panel draws; <see langword="null"/> leaves the panel as the indicator draws it.</param>
    /// <returns>This builder for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="indicator"/> is <see langword="null"/>.</exception>
    public FinanceDashboardBuilder AddPane(IIndicator indicator, Action<AxesBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(indicator);
        _panes.Add(ax =>
        {
            ax.AddIndicator(indicator);
            configure?.Invoke(ax);
        });
        return this;
    }

    /// <summary>Further configures the volume panel after its bars are placed: its tick format, its label, its colours.</summary>
    /// <param name="configure">The configuration to apply; a second call replaces the first.</param>
    /// <returns>This builder for chaining.</returns>
    public FinanceDashboardBuilder ConfigureVolume(Action<AxesBuilder> configure)
    {
        _configureVolume = configure;
        return this;
    }

    /// <summary>Composes the dashboard.</summary>
    /// <returns>A <see cref="FigureBuilder"/> the caller can size, theme and render.</returns>
    public FigureBuilder Build()
    {
        IIndicator[] overlays = [.. _overlays];
        return new FinancialDashboardFigure(_bars)
        {
            Title = _title,
            BarNames = _barNames,
            ConfigurePrice = ax =>
            {
                foreach (var overlay in overlays) ax.AddIndicator(overlay);
            },
            ConfigureVolume = _configureVolume,
            Panes = [.. _panes],
        }.Build();
    }
}
