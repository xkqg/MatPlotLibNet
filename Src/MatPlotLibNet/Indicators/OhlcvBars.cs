// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Indicators;

/// <summary>The candle data a <see cref="CandleIndicator{TResult}"/> is built from: High, Low and Close always
/// present, Open and Volume present only when the indicator reads them. The named-values type every indicator
/// constructor that used to take 3-5 parallel <c>double[]</c> arrays now takes instead — the same reasoning as
/// <see cref="Models.Series.BarGroup"/>: several arrays that must travel together and stay the same
/// length are one value, not several positional ones.</summary>
/// <param name="High">High price per bar.</param>
/// <param name="Low">Low price per bar.</param>
/// <param name="Close">Close price per bar. Equal to <see cref="High"/> when an indicator that reads only High and
/// Low (<see cref="Hl"/>) or High, Low and Volume (<see cref="Hlv"/>) needs no Close of its own — matching what
/// those indicators' own constructors already did before this type existed.</param>
/// <param name="Open">Open price per bar, or empty when the indicator does not read it.</param>
/// <param name="Volume">Volume per bar, or empty when the indicator does not read it.</param>
public readonly record struct OhlcvBars(double[] High, double[] Low, double[] Close, double[] Open, double[] Volume)
{
    /// <summary>Bars for an indicator that reads High, Low and Close.</summary>
    public static OhlcvBars Hlc(double[] high, [Diagnostics.PairsWith(Partner = nameof(high))] double[] low, [Diagnostics.PairsWith(Partner = nameof(high))] double[] close)
    {
        low.ThrowIfNotPairedWith(high);
        close.ThrowIfNotPairedWith(high);
        return new(high, low, close, [], []);
    }

    /// <summary>Bars for an indicator that reads only High and Low.</summary>
    public static OhlcvBars Hl(double[] high, [Diagnostics.PairsWith(Partner = nameof(high))] double[] low)
    {
        low.ThrowIfNotPairedWith(high);
        return new(high, low, high, [], []);
    }

    /// <summary>Bars for an indicator that reads High, Low and Volume.</summary>
    public static OhlcvBars Hlv(double[] high, [Diagnostics.PairsWith(Partner = nameof(high))] double[] low, [Diagnostics.PairsWith(Partner = nameof(high))] double[] volume)
    {
        low.ThrowIfNotPairedWith(high);
        volume.ThrowIfNotPairedWith(high);
        return new(high, low, high, [], volume);
    }

    /// <summary>Bars for an indicator that reads only Close and Volume.</summary>
    public static OhlcvBars Cv(double[] close, [Diagnostics.PairsWith(Partner = nameof(close))] double[] volume)
    {
        volume.ThrowIfNotPairedWith(close);
        return new(close, close, close, [], volume);
    }

    /// <summary>Bars for an indicator that reads Open, High, Low and Close.</summary>
    public static OhlcvBars Ohlc(double[] open, [Diagnostics.PairsWith(Partner = nameof(open))] double[] high, [Diagnostics.PairsWith(Partner = nameof(open))] double[] low, [Diagnostics.PairsWith(Partner = nameof(open))] double[] close)
    {
        high.ThrowIfNotPairedWith(open);
        low.ThrowIfNotPairedWith(open);
        close.ThrowIfNotPairedWith(open);
        return new(high, low, close, open, []);
    }

    /// <summary>Bars for an indicator that reads High, Low, Close and Volume.</summary>
    public static OhlcvBars Hlcv(double[] high, [Diagnostics.PairsWith(Partner = nameof(high))] double[] low, [Diagnostics.PairsWith(Partner = nameof(high))] double[] close, [Diagnostics.PairsWith(Partner = nameof(high))] double[] volume)
    {
        low.ThrowIfNotPairedWith(high);
        close.ThrowIfNotPairedWith(high);
        volume.ThrowIfNotPairedWith(high);
        return new(high, low, close, [], volume);
    }

    /// <summary>These bars with <paramref name="volume"/> as their volumes, every other array as it is: the five arrays a finance
    /// dashboard (<see cref="Plt.FinanceDashboard"/>) draws, made from the four prices of <see cref="Ohlc"/> and the volumes, one
    /// call each; a data frame gives the same value from its columns.</summary>
    /// <param name="volume">Volume per bar, one for each bar.</param>
    /// <returns>The bars with their volumes.</returns>
    /// <exception cref="ArgumentException"><paramref name="volume"/> does not hold one value for each bar.</exception>
    /// <example>
    /// <code>
    /// var bars = OhlcvBars.Ohlc(open, high, low, close).WithVolume(volume);
    /// </code>
    /// </example>
    public OhlcvBars WithVolume(double[] volume)
    {
        volume.ThrowIfNotPairedWith(High);
        return this with { Volume = volume };
    }
}
