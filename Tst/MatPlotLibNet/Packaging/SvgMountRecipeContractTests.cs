// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>A chart carries its scripts inside its SVG, and a browser never runs a <c>&lt;script&gt;</c> that arrives through
/// <c>innerHTML</c> (measured in Edge: on the ASP.NET Core sample page, mounted that way, the script never ran on load or after an
/// update, and no gesture reached the hub). Every page and every document that shows how to put a pushed SVG on a page mounts it
/// with the one module, as <see cref="MountRecipe"/> says; the pages a C# string writes (the Interactive page) are read too. The
/// wiki suite holds the wiki to the same rule.</summary>
public class SvgMountRecipeContractTests
{
    private static readonly string Root = RepositoryRoot.Folder;

    private static readonly string[] Extensions = [".html", ".razor", ".cshtml", ".js", ".md"];

    /// <summary>Every sample page and every document the repository ships a reader (the samples, the root README, the package
    /// READMEs, the cookbook and articles) and every C# file of the library, where a page is written as a string. Build output and
    /// the generated API pages are not authored text.</summary>
    private static IEnumerable<SourceFile> AuthoredFiles() =>
        new[] { "Samples", "docs", "articles" }
            .SelectMany(folder => Extensions.SelectMany(extension => RepositoryTree.Files(folder, "*" + extension)))
            .Concat(RepositoryTree.Files("Src", "README.md"))
            .Concat(RepositoryTree.SourceFiles())
            .Concat(RepositoryTree.Documents().Where(file => file.Path == "README.md"))
            .Where(file => !file.Path.Split('/').Contains("api"));

    private static SourceFile[] Pages() =>
        [.. AuthoredFiles().Where(file => MountRecipe.ReceivesAPushedSvg(file.Text)).OrderBy(file => file.Path, StringComparer.Ordinal)];

    public static TheoryData<string> PagesThatMountAPushedSvg() => new(Pages().Select(file => file.Path));

    [Fact]
    public void TheSamples_ThePackageReadmes_AndTheInteractivePage_AreAmongThePagesFound()
    {
        var found = Pages().Select(file => file.Path).ToArray();

        Assert.Contains("Samples/MatPlotLibNet.Samples.AspNetCore/wwwroot/index.html", found);
        Assert.Contains("Src/MatPlotLibNet.AspNetCore/README.md", found);
        Assert.Contains("Src/MatPlotLibNet.Interactive/ChartServer.cs", found);
    }

    [Theory]
    [MemberData(nameof(PagesThatMountAPushedSvg))]
    public void APushedSvg_IsMountedWithTheOneModule(string relativePath)
    {
        var page = Pages().Single(file => file.Path == relativePath);

        Assert.Empty(MountRecipe.Faults(relativePath, page.Text));
    }

    /// <summary>The Blazor sample shows the way that needs no recipe: the live chart component mounts the picture, runs its
    /// script, holds a redraw back during a gesture and gives the script the connection its client holds, so the page sets no
    /// connection of its own.</summary>
    [Fact]
    public void TheBlazorSample_UsesTheLiveChartComponent_AndSetsNoConnectionOfItsOwn()
    {
        string text = File.ReadAllText(Path.Combine(Root, "Samples", "MatPlotLibNet.Samples.Blazor", "Components", "Pages", "Interactive.razor"));

        Assert.Contains("<MplLiveChart", text);
        Assert.DoesNotContain("__mpl_signalr_connection", text);
        Assert.DoesNotContain("UpdateChartSvg", text);
    }
}
