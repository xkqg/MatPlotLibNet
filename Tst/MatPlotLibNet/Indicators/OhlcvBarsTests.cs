// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Indicators;

namespace MatPlotLibNet.Tests.Indicators;

/// <summary>Each factory of <see cref="OhlcvBars"/>, and <see cref="OhlcvBars.WithVolume"/> that adds the volumes to bars made
/// without them, refuses arrays that do not pair up, whichever of the arrays it reads is the short one, so no indicator and no
/// dashboard is made over bars of two lengths.</summary>
public sealed class OhlcvBarsTests
{
    private static readonly double[] Three = [1, 2, 3];

    private static readonly double[] Two = [1, 2];

    private static readonly Dictionary<string, Func<OhlcvBars>> ShortArray = new()
    {
        ["Hlc, low"] = () => OhlcvBars.Hlc(Three, Two, Three),
        ["Hlc, close"] = () => OhlcvBars.Hlc(Three, Three, Two),
        ["Hl, low"] = () => OhlcvBars.Hl(Three, Two),
        ["Hlv, low"] = () => OhlcvBars.Hlv(Three, Two, Three),
        ["Hlv, volume"] = () => OhlcvBars.Hlv(Three, Three, Two),
        ["Cv, volume"] = () => OhlcvBars.Cv(Three, Two),
        ["Ohlc, high"] = () => OhlcvBars.Ohlc(Three, Two, Three, Three),
        ["Ohlc, low"] = () => OhlcvBars.Ohlc(Three, Three, Two, Three),
        ["Ohlc, close"] = () => OhlcvBars.Ohlc(Three, Three, Three, Two),
        ["Hlcv, low"] = () => OhlcvBars.Hlcv(Three, Two, Three, Three),
        ["Hlcv, close"] = () => OhlcvBars.Hlcv(Three, Three, Two, Three),
        ["Hlcv, volume"] = () => OhlcvBars.Hlcv(Three, Three, Three, Two),
        ["WithVolume, volume"] = () => OhlcvBars.Ohlc(Three, Three, Three, Three).WithVolume(Two),
    };

    public static TheoryData<string> Calls() => new(ShortArray.Keys);

    [Theory]
    [MemberData(nameof(Calls))]
    public void AFactory_RefusesAnArrayShorterThanTheOthers_NamingItAndTheArrayItPairsWith(string call)
    {
        // A factory pairs every array with its first (WithVolume with the bars' highs); the key names the call and the short array.
        string factory = call[..call.IndexOf(',')], shorter = call[(call.IndexOf(',') + 2)..];
        string partner = factory switch { "Cv" => "close", "Ohlc" => "open", "WithVolume" => "High", _ => "high" };

        Assert.Equal(LengthRefusals.Unpaired(partner, 3, shorter, 2), Assert.Throws<ArgumentException>(() => ShortArray[call]()).Message);
    }

    /// <summary>The volumes are added to the bars as they are, and every other array stays the one it was.</summary>
    [Fact]
    public void WithVolume_AddsTheVolumes_AndKeepsThePrices()
    {
        double[] open = [1, 2, 3], high = [4, 5, 6], low = [0, 1, 2], close = [2, 3, 4], volume = [10, 20, 30];
        var bars = OhlcvBars.Ohlc(open, high, low, close);

        var withVolume = bars.WithVolume(volume);

        Assert.Same(volume, withVolume.Volume);
        Assert.Equal(bars with { Volume = volume }, withVolume);
    }
}
