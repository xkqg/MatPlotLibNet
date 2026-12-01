// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using MatPlotLibNet.Models.Series;
using MatPlotLibNet.Tests;
using MatPlotLibNet.Tests.Models;

namespace MatPlotLibNet.Wiki.Tests;

/// <summary>The wiki states how many series types the library ships on its front page, in the chart-type reference, in the
/// cheatsheet and in the package map, and how many packages a release publishes on the front page and in the interactive-controls
/// page. The core suite pins those numbers in the assembly and the project files and holds the repository's documents to them;
/// this holds the wiki's pages to them, so a series or a package added in the repository cannot leave the wiki a count behind.</summary>
public sealed partial class PublishedCountsTests
{
    /// <summary>A count of NuGet packages ("15 NuGet packages", "15 NuGet + 4 npm"), in digits or in words, which no test can hold to a number.</summary>
    [GeneratedRegex(@"(?<![\w.])(?:(?<n>\d+)|(?:eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty)) NuGet\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NuGetCount();

    /// <summary>A count of npm packages ("4 npm packages", "15 NuGet + 4 npm"), in digits or in words.</summary>
    [GeneratedRegex(@"(?<![\w.])(?:(?<n>\d+)|(?:one|two|three|four|five|six|seven|eight|nine|ten)) npm\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NpmCount();

    private static int NpmPackages()
    {
        using var workspace = JsonDocument.Parse(File.ReadAllText(Path.Join(RepositoryRoot.Folder, "Src", "package.json")));
        return workspace.RootElement.GetProperty("workspaces").GetArrayLength();
    }

    [Fact]
    public void EveryWikiPage_StatesTheNumberOfPackagesAReleasePublishes_InDigits()
    {
        // The count is the packages a release publishes (the frozen notebook package is no part of it) and the npm packages of the workspace.
        int nuget = ReleaseFiles.LivePackages().Length;
        int npm = NpmPackages();

        string[] wrong =
        [
            .. Wiki.BesideTheRepository.Pages().SelectMany(page =>
            {
                string text = Wiki.BesideTheRepository.Text(page.Name);
                return NuGetCount().Matches(text).Where(m => !m.Groups["n"].Success || int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) != nuget)
                        .Select(m => $"{page.Name}: \"{m.Value}\" (a release publishes {nuget} NuGet packages)")
                    .Concat(NpmCount().Matches(text).Where(m => !m.Groups["n"].Success || int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) != npm)
                        .Select(m => $"{page.Name}: \"{m.Value}\" (the workspace holds {npm} npm packages)"));
            }),
        ];

        Assert.True(wrong.Length == 0, "These wiki pages count the packages another way:" + Environment.NewLine + string.Join(Environment.NewLine, wrong));
    }

    [Fact]
    public void TheWikiFrontPage_CountsTheNuGetAndTheNpmPackages_SoThePhraseTheTestReadsIsThere()
    {
        // A page that no longer says either count would pass the test above on nothing.
        string home = Wiki.BesideTheRepository.Text("Home.md");

        Assert.Matches(NuGetCount(), home);
        Assert.Matches(NpmCount(), home);
    }

    private static int SeriesShipped() => typeof(ChartSeries).Assembly.ConcretePublicSubtypesOf(typeof(ChartSeries)).Length;

    [Fact]
    public void EveryWikiPage_StatesTheNumberOfSeriesTheAssemblyShips()
    {
        int shipped = SeriesShipped();

        var stale = Wiki.BesideTheRepository.Pages()
            .SelectMany(page => SeriesCountPhrases.In(Wiki.BesideTheRepository.Text(page.Name))
                .Where(p => p.Count != shipped)
                .Select(p => $"{page.Name}: \"{p.Phrase}\""))
            .ToArray();

        Assert.True(stale.Length == 0,
            $"the assembly ships {shipped} series types; these wiki pages say otherwise:\n" + string.Join("\n", stale));
    }

    [Fact]
    public void TheWikiFrontPage_StatesTheSeriesCountInDigits()
    {
        // A count in words cannot be read by the test above, and the front page is where most readers meet it.
        Assert.Contains(SeriesCountPhrases.In(Wiki.BesideTheRepository.Text("Home.md")), p => p.Count == SeriesShipped());
    }
}
