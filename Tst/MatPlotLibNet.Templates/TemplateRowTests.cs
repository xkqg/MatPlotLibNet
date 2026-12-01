// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Templates.Tests;

/// <summary>The list of templates the suite makes projects from is the list the package ships, and a box that cannot run one says so.</summary>
public sealed class TemplateRowTests
{
    [Fact]
    public void TheRowsOfTheSuite_AreTheTemplatesThePackageHolds()
    {
        // A template added to the package and not to the rows is a template nothing builds.
        Assert.Equal(TemplateRow.All.Select(row => row.ShortName).Order(StringComparer.Ordinal), TemplateRow.ShortNamesOnDisk());
    }

    [Fact]
    public void OnlyTheWpfTemplate_IsNotRunOffWindows_AndTheOthersAreRunEverywhere()
    {
        // The guard that sets a row aside is a fact about the rows: on Linux three are run and the one set aside is named, so a theory
        // that quietly ran none would be seen here and by the count the workshop keeps.
        string[] setAside = [.. TemplateRow.All.Where(row => !row.CanRunHere).Select(row => row.ShortName)];

        Assert.Equal(OperatingSystem.IsWindows() ? [] : new[] { "mpl-wpf" }, setAside);
        Assert.Equal(OperatingSystem.IsWindows() ? 4 : 3, TemplateRow.All.Count(row => row.CanRunHere));
    }
}
