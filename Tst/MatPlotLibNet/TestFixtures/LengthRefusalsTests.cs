// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Tests;

/// <summary>The sentences a verb refuses arrays of another length in, written once for the tests: the counts the verb names, what holds
/// the array and the parameter at fault, each as the library words them, and the two arrays of a verb that pair value by value.</summary>
public sealed class LengthRefusalsTests
{
    [Fact]
    public void ARefusal_NamesBothCounts()
    {
        Assert.Equal("Array lengths must match. Got 3 and 2.", 3.RefusalAgainst(2));
    }

    [Fact]
    public void ARefusal_NamesTheParameter_AsTheExceptionMessageDoes()
    {
        Assert.Equal("Array lengths must match. Got 3 and 4. (Parameter 'values')", 3.RefusalAgainst(4, "values"));
    }

    [Fact]
    public void ARefusal_NamesWhatHoldsTheArray_AfterBothCounts()
    {
        Assert.Equal("Array lengths must match. Got 2 and 6 in group 'Before'.", 2.RefusalAgainst(6, of: "group 'Before'"));
        Assert.Equal("Array lengths must match. Got 2 and 6 in group 'Before'. (Parameter 'from')", 2.RefusalAgainst(6, "from", "group 'Before'"));
    }

    [Fact]
    public void AGridRefusal_NamesTheValuesAndTheAxes()
    {
        Assert.Equal("Array lengths must match. The values have 2 rows and 3 columns; the axes give 2 y and 4 x values.", LengthRefusals.Grid(2, 3, 2, 4));
    }

    [Fact]
    public void EveryRefusal_BeginsWithTheOpening()
    {
        Assert.StartsWith(LengthRefusals.Opening, 1.RefusalAgainst(2), StringComparison.Ordinal);
        Assert.StartsWith(LengthRefusals.Opening, LengthRefusals.Grid(1, 1, 2, 2), StringComparison.Ordinal);
        Assert.Equal("Array lengths must match.", LengthRefusals.Opening);
    }

    [Fact]
    public void TwoArraysThatPair_AreRefusedByTheirNamesAndCounts_NamingTheSecond()
    {
        Assert.Equal("x has 3 values and y has 1; there must be one value of y for each value of x. (Parameter 'y')", LengthRefusals.Unpaired("x", 3, "y", 1));
        Assert.Equal("categories has 3 values and group 'b' has 2; there must be one value of group 'b' for each value of categories. (Parameter 'groups')",
            LengthRefusals.Unpaired("categories", 3, "group 'b'", 2, "groups"));
    }

    [Fact]
    public void TheLibrarysOwnRefusal_IsTheOneTheFixtureWrites()
    {
        var error = Assert.Throws<ArgumentException>(() => new[] { 6, 2 }.ThrowIfNotAllEqual("from", "group"));
        double[] x = new double[3], y = new double[2];
        var pair = Assert.Throws<ArgumentException>(() => y.ThrowIfNotPairedWith(x));

        Assert.Equal(2.RefusalAgainst(6, "from", "group 1"), error.Message);
        Assert.Equal(LengthRefusals.Unpaired("x", 3, "y", 2), pair.Message);
    }
}
