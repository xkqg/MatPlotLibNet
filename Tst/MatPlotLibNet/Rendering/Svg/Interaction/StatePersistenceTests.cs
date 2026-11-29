// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Tests.Rendering.Svg.Interaction;

/// <summary>The zoom script once carried a branch that kept the zoom in the URL hash, keyed by an id of the svg and switched on by
/// <c>data-mpl-persist</c>. The library writes neither, so the branch could never run, and it is gone: a figure carries none of it.</summary>
public class StatePersistenceTests
{
    /// <summary>What each fact about the markup of this class held, as one row: how it is drawn, the tokens it must carry and the ones it must not.</summary>
    public static TheoryData<DrawnToken> Tokens { get; } = new()
    {
        new DrawnToken("ZoomPanScript_CarriesNoBranchThatCouldNeverRun", () => Plt.Create().WithZoomPan().Plot([1.0, 2.0], [3.0, 4.0]).ToSvg()) { Absent = ["data-mpl-persist", "persistVB", "restoreVB"] },
    };

    [Theory]
    [MemberData(nameof(Tokens))]
    public void TheMarkup_CarriesWhatItsRowNames(DrawnToken row) => row.AssertHolds();
}
