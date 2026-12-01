// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.RegularExpressions;
using MatPlotLibNet.Tests.Rendering;
using static MatPlotLibNet.Tests.Packaging.ReleaseFiles;

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>The project templates the template package carries are files no build compiles, so nothing but these facts reads them: the
/// templates are the tasks the documents promise a template for, every package a template references is the version this build packs, and
/// the three promises the templates make to a reader (a PNG without a word about Skia, a live chart with its hub, a window with its
/// control) are written where a reader copies them from. The suite <c>MatPlotLibNet.Templates.Tests</c> makes a project of each and builds it.</summary>
public class TemplateContentContractTests
{
    private static string[] Templates() =>
        [.. RepositoryTree.TemplateFiles().Select(RepositoryTree.TemplateOf).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    private static SourceFile[] FilesOf(string template) =>
        [.. RepositoryTree.TemplateFiles().Where(file => RepositoryTree.TemplateOf(file) == template)];

    private static string TemplateText(string template, string file) =>
        FilesOf(template).Single(candidate => candidate.Path.EndsWith("/" + template + "/" + file, StringComparison.Ordinal)).Text;

    private static System.Xml.Linq.XDocument ProjectOf(string template) =>
        FilesOf(template).Single(file => file.Path.EndsWith(".csproj", StringComparison.Ordinal)).Text.Xml();

    [Fact]
    public void TheTemplates_AreTheTemplatesTheStartingTasksNameAndNoOthers_EachByItsFolder()
    {
        string[] named = [.. StartingTasks.All.Where(task => task.Template is not null).Select(task => task.Template!).Order(StringComparer.Ordinal)];

        Assert.Equal(named, Templates());
        foreach (string template in named)
        {
            using var settings = JsonDocument.Parse(TemplateText(template, ".template.config/template.json"));
            Assert.Equal(template, settings.RootElement.GetProperty("shortName").GetString());
        }
    }

    [Fact]
    public void EveryPackageAReferencesOfATemplate_IsTheVersionOfTheCore()
    {
        // A template writes a project that restores the package it names, so the version a template names is the release it ships in: the
        // literal is read here, and a release that moves the version moves it with them, or this fact says which one was left.
        string core = VersionOf(Read("Src", "MatPlotLibNet", "MatPlotLibNet.csproj").Xml());

        string[] wrong = [.. Templates().SelectMany(template => ProjectOf(template).Descendants("PackageReference")
            .Where(reference => ((string?)reference.Attribute("Include") ?? string.Empty).StartsWith("MatPlotLibNet", StringComparison.Ordinal)
                                && (string?)reference.Attribute("Version") != core)
            .Select(reference => $"{template}: {reference.Attribute("Include")} {reference.Attribute("Version")}"))];

        Assert.True(wrong.Length == 0, $"The core is {core}; these template references name another version: {string.Join(", ", wrong)}");
        Assert.All(Templates(), template => Assert.Contains(ProjectOf(template).Descendants("PackageReference"),
            reference => ((string?)reference.Attribute("Include") ?? string.Empty).StartsWith("MatPlotLibNet", StringComparison.Ordinal)));
    }

    [Fact]
    public void TheConsoleTemplate_SavesAPng_AndNeverNamesASkiaMember()
    {
        // `Save("chart.png")` finds the exporter by itself when the package is referenced, so the program writes no line for it: this is what
        // the template shows a reader, and the suite of the templates runs it to prove the file is a PNG.
        string program = TemplateText("mpl-console", "Program.cs");

        Assert.Contains(ProjectOf("mpl-console").Descendants("PackageReference"), reference => (string?)reference.Attribute("Include") == "MatPlotLibNet.Skia");
        Assert.Contains(".Save(\"chart.png\")", program, StringComparison.Ordinal);
        Assert.Contains(".Save(\"chart.svg\")", program, StringComparison.Ordinal);
        Assert.DoesNotContain("Skia", program, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLiveTemplate_MapsTheChartHub_AndRegistersAChartThatIsPublished()
    {
        string[] sources = [.. FilesOf("mpl-blazor-live").Where(file => file.Path.EndsWith(".cs", StringComparison.Ordinal)).Select(file => file.Text)];
        string[] referenced = [.. ProjectOf("mpl-blazor-live").Descendants("PackageReference").Select(reference => (string?)reference.Attribute("Include") ?? string.Empty)];

        Assert.Contains(sources, source => source.Contains("app.MapChartHub()", StringComparison.Ordinal));
        Assert.Contains(sources, source => source.Contains("RegisterStreaming(", StringComparison.Ordinal));
        Assert.Contains(sources, source => source.Contains("AddMatPlotLibNetSignalR()", StringComparison.Ordinal));
        Assert.Contains("MatPlotLibNet.AspNetCore", referenced);
        Assert.Contains("MatPlotLibNet.Blazor", referenced);
        Assert.Contains(FilesOf("mpl-blazor-live"), file => file.Path.EndsWith(".razor", StringComparison.Ordinal)
            && file.Text.Contains("<MplLiveChart", StringComparison.Ordinal));
    }

    [Fact]
    public void TheWindowAndThePageTemplates_PutTheChartWhereTheTableSaysTheFirstLineGoes()
    {
        Assert.Contains("MplChartControl", TemplateText("mpl-wpf", "MainWindow.xaml"), StringComparison.Ordinal);
        Assert.Contains(ProjectOf("mpl-wpf").Descendants("PackageReference"), reference => (string?)reference.Attribute("Include") == "MatPlotLibNet.Wpf");
        Assert.Contains("<MplChart Figure=\"@_figure\"", TemplateText("mpl-blazor", "Components/Pages/Home.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void ATemplate_CarriesNoDateAndNoPrivatePath()
    {
        // The words of a template are the first the reader of a new project sees: no calendar in them, and none of the private tools or
        // folders of the person who wrote the library.
        string[] found = [.. RepositoryTree.TemplateFiles()
            .Where(file => !file.Path.EndsWith("template.json", StringComparison.Ordinal))
            .SelectMany(file => Regex.Matches(file.Text, @"(?<![/\d])20\d\d(?![/\d])|[A-Z]:\\|\\Ait\b|/Ait\b").Select(m => $"{file.Path}: {m.Value}"))];

        Assert.True(found.Length == 0, "A template carries a date or a private path: " + string.Join(", ", found));
    }

    [Fact]
    public void ThePackageReadme_NamesTheInstallCommandAndEveryTemplate()
    {
        string readme = Read("Src", "MatPlotLibNet.Templates", "README.md");

        Assert.Contains($"dotnet new install {StartingTasks.TemplatePackage}", readme, StringComparison.Ordinal);
        Assert.All(Templates(), template => Assert.Contains($"dotnet new {template}", readme, StringComparison.Ordinal));
    }

    [Fact]
    public void TheReadme_SaysUnderItsTableHowToStartFromATemplate()
    {
        string asked = SourceFile.SectionOf(Read("README.md"), "What do you want to do?");

        Assert.Contains(StartingTasks.TemplateLine(), asked, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCookbook_HasAPageThatStartsAProject_WithTheInstallCommandAndEveryTemplate()
    {
        string page = Read("docs", "cookbook", "starting-a-project.md");

        Assert.Contains($"dotnet new install {StartingTasks.TemplatePackage}", page, StringComparison.Ordinal);
        Assert.All(Templates(), template => Assert.Contains($"dotnet new {template}", page, StringComparison.Ordinal));
    }
}
