// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Xml.Linq;
using MatPlotLibNet.Tests.Packaging;

namespace MatPlotLibNet.Templates.Tests;

/// <summary>One template of the package, as the suite makes a project from it: the name <c>dotnet new</c> knows it by and what the
/// program it writes is expected to leave behind when it runs. A template with nothing to run is only built.</summary>
/// <param name="ShortName">The name after <c>dotnet new</c>, which is also the name of its folder under <c>content</c>.</param>
/// <param name="WritesWhenRun">The files the program writes into its folder when it is run, empty for a template that is only built.</param>
internal sealed record TemplateRow(string ShortName, IReadOnlyList<string> WritesWhenRun)
{
    /// <summary>The templates the package ships, each with what its program leaves behind.</summary>
    internal static readonly IReadOnlyList<TemplateRow> All =
    [
        new("mpl-console", ["chart.svg", "chart.png"]),
        new("mpl-wpf", []),
        new("mpl-blazor", []),
        new("mpl-blazor-live", []),
    ];

    /// <summary>The row of a template, by its short name.</summary>
    internal static TemplateRow Named(string shortName) => All.Single(row => row.ShortName == shortName);

    /// <summary>The names of the templates the content folder holds, which are the folders' names.</summary>
    internal static string[] ShortNamesOnDisk() =>
        [.. RepositoryTree.TemplateFiles().Select(RepositoryTree.TemplateOf).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>True while the project the template writes targets Windows, which only a Windows box can build and run.</summary>
    internal bool NeedsWindows =>
        RepositoryTree.TemplateFiles()
            .Where(file => RepositoryTree.TemplateOf(file) == ShortName && file.Path.EndsWith(".csproj", StringComparison.Ordinal))
            .Any(project => XDocument.Load(Path.Combine(RepositoryRoot.Folder, project.Path)).Descendants("TargetFramework").Any(framework => framework.Value.Contains("-windows", StringComparison.Ordinal)));

    /// <summary>True when this box can make and build the project.</summary>
    internal bool CanRunHere => !NeedsWindows || OperatingSystem.IsWindows();
}
