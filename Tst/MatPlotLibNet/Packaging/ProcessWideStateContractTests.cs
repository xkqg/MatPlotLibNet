// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using MatPlotLibNet.Geo;
using MatPlotLibNet.Geo.Data;
using MatPlotLibNet.Geo.GeoJson;
using MatPlotLibNet.Geo.Projections;
using MatPlotLibNet.Geo.Series;
using MatPlotLibNet.Styling;

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>State that every piece of code in the process can reach and write is allowed in this library in one shape only:
/// a slot or a registry the library documents as process-wide, each separated from every other and tested under its own
/// collection. The source scan finds each public static place a caller can write to (a settable static property, a static
/// event, a <c>Register…</c> or <c>Use…</c> method) and holds that the section "Process-wide state" of ARCHITECTURE.md names
/// the class that owns it, so a new global is a documented decision and never an accident. CONTRIBUTING.md's class-design
/// rules are held to say the same shapes.</summary>
[Collection("ChartServicesGlobalState")] // the rows below edit values every figure reads, and put them back
public class ProcessWideStateContractTests
{
    private static readonly string Root = RepositoryRoot.Folder;

    /// <summary>A public static event, a public static property whose setter is public, or a public static method that
    /// registers or switches something process-wide, over several lines when the declaration does.</summary>
    private static readonly Regex[] Writable =
    [
        new(@"public static event\b", RegexOptions.CultureInvariant),
        new(@"public static [^;{}()=]+?\s+\w+\s*\{[^{}]*(?<!private\s)(?<!internal\s)(?<!protected\s)\bset\b", RegexOptions.CultureInvariant),
        new(@"public static [\w<>\[\]?,]+ (?:Register|Unregister|Use)\w*\(", RegexOptions.CultureInvariant),
    ];

    /// <summary>The class a declaration belongs to: the nearest class declared above it in its file.</summary>
    private static readonly Regex ClassDeclaration = new(@"\bclass\s+(\w+)", RegexOptions.CultureInvariant);

    /// <summary>Process-wide places the scan cannot see because nothing writes them from outside: a cache that fills itself on
    /// first use. The section still has to name them.</summary>
    private static readonly string[] SelfFilling = ["NaturalEarth110m"];

    /// <summary>A public static field, get-only property or parameterless method that holds or hands out a mutable collection (an
    /// array, a list, a dictionary, a set): what a caller edits through it is every figure's, unless what it hands out is a copy. A
    /// method whose body is <c>HandedOut()</c> of what it holds is no such place: that is the one hand-out of the Geo package, a list
    /// of the caller's own whose features are the caller's own too, so neither the next caller nor a figure sees an edit of it.</summary>
    private static readonly Regex SharedCollection = new(
        @"public static (?:readonly )?(?:[\w.]+\[\]|(?:List|Dictionary|HashSet|Queue|Stack)<[^;{}()=]+>)\s+(?<name>\w+)\s*(?:=|;|\{\s*get|\(\s*\)(?!\s*=>\s*[\w.]+\.HandedOut\(\)))",
        RegexOptions.CultureInvariant);

    /// <summary>Every public static collection of the library, by class and member, with what keeps an edit of it from a figure.</summary>
    private static readonly Dictionary<string, string> SharedCollections = new();

    /// <summary>The public static collections <paramref name="code"/> declares, as class and member.</summary>
    private static IEnumerable<string> SharedCollectionsOf(string code) =>
        SharedCollection.Matches(code).Select(m => $"{ClassDeclaration.Matches(code[..m.Index]).Last().Groups[1].Value}.{m.Groups["name"].Value}");

    /// <summary>The classes of <paramref name="code"/> that declare a place anyone can write.</summary>
    private static IEnumerable<string> OwnersOfWritablePlaces(string code)
    {
        foreach (var pattern in Writable)
        {
            foreach (Match match in pattern.Matches(code))
            {
                var owner = ClassDeclaration.Matches(code[..match.Index]).LastOrDefault();
                if (owner is not null)
                {
                    yield return owner.Groups[1].Value;
                }
            }
        }
    }

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([Root, .. path]));

    [Fact]
    public void EveryClassThatOwnsAProcessWidePlace_IsNamedInTheArchitectureSection()
    {
        var section = SourceFile.SectionOf(Read("Src", "MatPlotLibNet", "ARCHITECTURE.md"), "Process-wide state");
        var owners = RepositoryTree.SourceFiles()
            .SelectMany(file => OwnersOfWritablePlaces(file.Code))
            .Concat(SelfFilling)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        var unnamed = owners.Where(owner => !Regex.IsMatch(section, $@"\b{Regex.Escape(owner)}\b")).ToArray();

        Assert.True(owners.Length >= 12, $"The scan found only {owners.Length} owners; it has stopped seeing the places it exists for.");
        Assert.True(unnamed.Length == 0,
            $"ARCHITECTURE.md's section \"Process-wide state\" does not name: {string.Join(", ", unnamed)}.");
    }

    /// <summary>A value the library shares with every figure, edited by a caller through what the public surface hands out: the edit
    /// reaches the caller's own copy and changes nothing the library computes. Each row: the edit, how it is put back, and what the
    /// library computes from the value.</summary>
    private static readonly Color FirstCycleColour = Theme.Default.CycleColors[0];

    private static readonly Dictionary<string, (Action Edit, Action Undo, Func<string> Computed)> SharedValues = new()
    {
        ["the cycle of a shipped theme"] = (
            () => Theme.Default.CycleColors[0] = Colors.Red,
            () => Theme.Default.CycleColors[0] = FirstCycleColour,
            () => string.Join(' ', Theme.Default.CycleColors)),
        ["the cycle of a copy of a shipped theme"] = (
            () => new Theme("copy", Theme.Default).CycleColors[0] = Colors.Red,
            () => Theme.Default.CycleColors[0] = FirstCycleColour,
            () => Plt.Create().WithTheme(Theme.Default).Plot([1.0, 2.0], [1.0, 2.0]).Build().ToSvg()),
        ["a country of the built-in set"] = (
            () => CountryOf(NaturalEarth110m.Countries(), "FRA").Properties["ADM0_A3"] = "XXX",
            PutFranceBack,
            FranceByItsCode),
        ["a country of a map's series"] = (
            () => CountryOf(LandOfTheWorld().Features, "FRA").Properties["ADM0_A3"] = "XXX",
            PutFranceBack,
            FranceByItsCode),
    };

    /// <summary>The country of <paramref name="code"/> among <paramref name="countries"/>.</summary>
    private static GeoFeature CountryOf(List<GeoFeature> countries, string code) => countries.First(c => c.Properties["ADM0_A3"] == code);

    /// <summary>The map of the land of the world, as the verb makes it.</summary>
    private static GeoPolygonSeries LandOfTheWorld() =>
        (GeoPolygonSeries)Plt.Create().AddSubPlot(1, 1, 1, ax => ax.WithProjection(GeoProjection.PlateCarree).Land(Colors.Green))
            .Build().SubPlots[0].Series.Single();

    /// <summary>What the library computes from the code of a country: a map coloured by the value of France.</summary>
    private static string FranceByItsCode() =>
        Plt.Create().AddSubPlot(1, 1, 1, ax => ax.WithProjection(GeoProjection.PlateCarree)
            .Choropleth(new Dictionary<string, double> { ["FRA"] = 1.0, ["DEU"] = 2.0 })).Build().ToSvg();

    /// <summary>Gives France its code back wherever an edit reached the set the package holds.</summary>
    private static void PutFranceBack()
    {
        foreach (var country in NaturalEarth110m.Countries().Where(c => c.Properties["ADM0_A3"] == "XXX"))
            country.Properties["ADM0_A3"] = "FRA";
    }

    public static TheoryData<string> SharedValueNames { get; } = new(SharedValues.Keys);

    [Theory]
    [MemberData(nameof(SharedValueNames))]
    public void ASharedValueEditedByACaller_ChangesNothingTheLibraryComputes(string value)
    {
        var (edit, undo, computed) = SharedValues[value];
        string before = computed();
        try
        {
            edit();
            Assert.Equal(before, computed());
        }
        finally
        {
            undo();
        }
    }

    /// <summary>A public static collection is a decision: it is named, with what keeps a caller's edit of it from the figures, and
    /// one that leaves (or a new one) changes the list.</summary>
    [Fact]
    public void EveryPublicStaticCollection_IsNamedWithWhatKeepsAnEditFromAFigure()
    {
        var found = RepositoryTree.SourceFiles().SelectMany(file => SharedCollectionsOf(file.Code)).Order(StringComparer.Ordinal);

        Assert.Equal(SharedCollections.Keys.Order(StringComparer.Ordinal), found);
    }

    [Fact]
    public void TheScan_FindsAPlaceWhereOneIsWritten()
    {
        const string slot = "public static class Slot\n{\n    public static IThing Current\n    {\n        get => _c;\n        set => _c = value;\n    }\n}";
        const string readOnly = "public static class Fixed\n{\n    public static IThing Current { get; } = new();\n    public static int Count { get; private set; }\n}";
        const string register = "public static class Table\n{\n    public static RegisteredFont Register(string path) => null;\n}";
        const string raised = "public static class Bus\n{\n    public static event Action? Emitted;\n}";

        Assert.Equal(new[] { "Slot" }, OwnersOfWritablePlaces(slot));
        Assert.Empty(OwnersOfWritablePlaces(readOnly));
        Assert.Equal(new[] { "Table" }, OwnersOfWritablePlaces(register));
        Assert.Equal(new[] { "Bus" }, OwnersOfWritablePlaces(raised));
        const string collections = "public static class Sets\n{\n    public static readonly double[] Levels = [];\n    public static List<int> Handed() => [];\n"
            + "    public static IReadOnlyList<int> Fixed { get; } = [];\n    public static int[] Made(int n) => new int[n];\n"
            + "    public static List<int> Owned() => HeldSet.HandedOut();\n}";
        Assert.Equal(new[] { "Sets.Levels", "Sets.Handed" }, SharedCollectionsOf(collections));
    }

    [Fact]
    public void ClassDesign_NamesEveryStaticThatIsAdmittedAndTheOneThatIsBanned()
    {
        var section = SourceFile.SectionOf(Read("CONTRIBUTING.md"), "Class design");

        foreach (var mustName in new[]
        {
            "extension(T value)", "factory", "domain noun", "process-wide", "global class", "`Helper`", "readonly record struct",
        })
        {
            Assert.True(section.Contains(mustName, StringComparison.Ordinal), $"CONTRIBUTING.md's section \"Class design\" does not name {mustName}.");
        }

        Assert.DoesNotContain("only legitimate exception", section, StringComparison.Ordinal);
    }

    /// <summary>A capture hears every diagnostic the process says, from whichever test says it, so a class that listens runs alone:
    /// in a collection that does not run beside others. A class outside one read the diagnostic of a test running beside it and
    /// failed one run in many once ordinary draws began to say why they drew nothing.</summary>
    [Fact]
    public void EveryTestClassThatListensToTheDiagnostics_RunsAlone()
    {
        // xunit takes a collection's definition from the test's own assembly only: a name defined in another suite makes a collection
        // of its own that runs beside the others. So the definitions a class can lean on are those of its own project's files and of
        // the files its project links.
        string[] unguarded =
        [
            .. RepositoryTree.TestFiles()
                .Where(file => file.Text.Contains("DiagnosticsCapture", StringComparison.Ordinal)
                               && !file.Path.EndsWith("DiagnosticsCapture.cs", StringComparison.Ordinal)
                               && !file.Path.Contains("/Packaging/", StringComparison.Ordinal))
                .Where(file => Regex.Match(file.Text, @"^\[Collection\(""(\w+)""\)\]", RegexOptions.Multiline) is not { Success: true } named
                               || !CollectionsThatRunAloneIn(ProjectFolderOf(file.Path)).Contains(named.Groups[1].Value))
                .Select(file => file.Path),
        ];

        Assert.True(unguarded.Length == 0, "These test classes listen to the diagnostics and run beside other tests: " + string.Join(", ", unguarded));
    }

    /// <summary>The test project folder a file of the tree is in (<c>Tst/MatPlotLibNet.Maui</c>).</summary>
    private static string ProjectFolderOf(string path) => string.Join('/', path.Split('/').Take(2));

    /// <summary>The collections defined to run alone that a test project compiles: in its own files, or in a file its project links.</summary>
    private static HashSet<string> CollectionsThatRunAloneIn(string projectFolder)
    {
        var project = RepositoryTree.Files(projectFolder, "*.csproj").Single();
        var linked = Regex.Matches(project.Text, @"<Compile Include=""\.\.\\([^""]+\.cs)""")
            .Select(match => "Tst/" + match.Groups[1].Value.Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);

        return
        [
            .. RepositoryTree.TestFiles()
                .Where(file => file.Path.StartsWith(projectFolder + "/", StringComparison.Ordinal) || linked.Contains(file.Path))
                .SelectMany(file => Regex.Matches(file.Text, @"\[CollectionDefinition\(""(\w+)"",\s*DisableParallelization\s*=\s*true\)\]"))
                .Select(match => match.Groups[1].Value),
        ];
    }

    [Fact]
    public void TheArchitectureSection_SaysWhatARegistryIsAndWhereTheSlotsAreTested()
    {
        var section = SourceFile.SectionOf(Read("Src", "MatPlotLibNet", "ARCHITECTURE.md"), "Process-wide state");

        foreach (var mustName in new[] { "GlobalState", "NamedTable", "RegisterRenderer", "ChartDiagnostics", "separated" })
        {
            Assert.True(section.Contains(mustName, StringComparison.Ordinal), $"The section \"Process-wide state\" does not name {mustName}.");
        }
    }
}
