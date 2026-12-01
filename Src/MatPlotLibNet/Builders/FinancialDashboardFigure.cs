// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Indicators;
using MatPlotLibNet.Models;
using MatPlotLibNet.Models.Series;
using MatPlotLibNet.Rendering.TickFormatters;
using MatPlotLibNet.Rendering.TickLocators;

namespace MatPlotLibNet;

/// <summary>The layout of a finance dashboard, the one <see cref="FigureTemplates.FinancialDashboard"/> and
/// <see cref="FinanceDashboardBuilder"/> both build: the price (60 %), the volume (15 %) and a row for each pane (25 % each) on one
/// bar axis, each tick at the centre of a bar. The volume and every pane share the price panel's X axis, so they show the stretch
/// of bars it shows and a pan or a zoom of any of them moves them all.</summary>
/// <param name="bars">The bars: the opens, highs, lows and closes the candles are drawn of and the volumes, one of each for every
/// bar.</param>
internal sealed class FinancialDashboardFigure(OhlcvBars bars) : FacetedFigure
{
    /// <summary>The key of the price panel, whose X axis the volume and every pane share.</summary>
    internal const string PriceKey = "price";

    private const double PriceRatio = 0.60;
    private const double VolumeRatio = 0.15;
    private const double PaneRatio = 0.25;

    /// <summary>The name of each bar on the bar axis (its date), one for each bar; <see langword="null"/> names each bar by its
    /// number.</summary>
    internal string[]? BarNames { get; init; }

    /// <summary>Runs on the price axes after its candles are placed.</summary>
    internal Action<AxesBuilder>? ConfigurePrice { get; init; }

    /// <summary>Runs on the volume axes after its bars are placed.</summary>
    internal Action<AxesBuilder>? ConfigureVolume { get; init; }

    /// <summary>What each pane draws, one step for each row beneath the volume, in order. A step runs on an axes that already
    /// shares the price panel's axis and places its indicators at the centres of the bars.</summary>
    internal IReadOnlyList<Action<AxesBuilder>> Panes { get; init; } = [];

    /// <summary>The pane of the template: an oscillator panel, named so, holding what <paramref name="configure"/> draws on it.</summary>
    /// <param name="configure">What the caller draws on the panel; <see langword="null"/> leaves it empty.</param>
    /// <returns>The pane's step.</returns>
    internal static Action<AxesBuilder> Oscillator(Action<AxesBuilder>? configure) => ax =>
    {
        ax.SetYLabel("Oscillator");
        configure?.Invoke(ax);
    };

    /// <inheritdoc/>
    protected override void BuildCore(FigureBuilder fb)
    {
        int n = bars.Close.Length;
        string[] names = BarNames ?? [.. Enumerable.Range(0, n).Select(i => i.InvariantText())];

        fb.WithGridSpec(2 + Panes.Count, 1, heightRatios: [PriceRatio, VolumeRatio, .. Panes.Select(_ => PaneRatio)])
          .TightLayout();   // gives each panel its own tick + label gutters

        // Tick labels centered inside each bar slot: ticks at k*step+0.5, each reading the name of its bar. The step is chosen to
        // yield ~10 visible ticks regardless of n. Every panel reads the same ticks, so a date stands under the same bar on each.
        double tickStep = Math.Max(1, Math.Round((double)n / 10));
        var barLocator = new MultipleLocator(tickStep, CategorySlot.CentreOffset);
        ITickFormatter barFormatter = BarNames is null ? new BarCenterFormatter() : new CategoryFormatter(BarNames);
        void OnBarAxis(AxesBuilder ax) => ax.SetXMargin(0).SetXTickLocator(barLocator).SetXTickFormatter(barFormatter);

        fb.AddSubPlot(new GridPosition(0, 1, 0, 1), ax =>
        {
            ax.Candlestick(bars.Open, bars.High, bars.Low, bars.Close, names);
            ax.SetYLabel("Price");
            OnBarAxis(ax);
            ConfigurePrice?.Invoke(ax);
        }, key: PriceKey);

        fb.AddSubPlot(new GridPosition(1, 2, 0, 1), ax =>
        {
            ax.Bar(names, bars.Volume);
            ax.SetYLabel("Volume");
            ax.ShareX(PriceKey);
            OnBarAxis(ax);
            ConfigureVolume?.Invoke(ax);
        });

        for (int i = 0; i < Panes.Count; i++)
        {
            var pane = Panes[i];
            fb.AddSubPlot(new GridPosition(2 + i, 3 + i, 0, 1), ax =>
            {
                ax.ShareX(PriceKey);
                OnBarAxis(ax);
                ax.UseBarSlotX();  // the pane's indicators (RSI, etc.) stand at the bar centres
                pane(ax);
            });
        }
    }
}
