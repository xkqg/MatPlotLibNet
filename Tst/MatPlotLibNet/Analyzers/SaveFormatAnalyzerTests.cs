// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using MatPlotLibNet.Analyzers;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Tests.Packaging;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MatPlotLibNet.Tests.Analyzers;

/// <summary>The rule of the core package's analyzer that says, where a program is compiled, the refusal of a save whose path ends in
/// an extension of the table of formats (<see cref="SaveFormats"/>) that the program cannot write: <c>.png</c> or <c>.pdf</c> while it
/// does not reference <c>MatPlotLibNet.Skia</c> (<c>MPL0021</c>), <c>.gif</c> always (<c>MPL0022</c>). A save is a call whose path the
/// library marks as the one its format is read from (<see cref="FormatFromExtensionAttribute"/>: <c>Figure.Save</c>,
/// <c>FigureBuilder.Save</c>, <c>MosaicFigureBuilder.Save</c>), and its extension is judged where the call writes the end of the path:
/// a constant, the last text of an interpolation, the right side of a <c>+</c>, the last argument of <c>Path.Combine</c>. An extension
/// the table does not hold is not judged: only a transform registered while the program runs writes one, and the compiler cannot see
/// every place that registers it.</summary>
public sealed class SaveFormatAnalyzerTests
{
    /// <summary>What the rule says of <paramref name="statements"/>, against the library and <paramref name="also"/>.</summary>
    private static ImmutableArray<Diagnostic> Said(string statements, LanguageVersion language, params MetadataReference[] also) =>
        AnalyzedProgram.Said(new SaveFormatAnalyzer(), statements, language, [.. AnalyzedProgram.Library, .. also]);

    /// <summary>An assembly of the name <paramref name="name"/>, which is all the rule reads of a writer's package.</summary>
    private static MetadataReference AssemblyNamed(string name) =>
        SourceCompilation.Create(name, [], AnalyzedProgram.Library).ToMetadataReference();

    private static readonly LanguageVersion[] Languages = [LanguageVersion.Preview, LanguageVersion.CSharp12];

    /// <summary>Every row of the table, read where the save's own test reads it: a save under the row's extension is said exactly when
    /// the save refuses it in a program without the row's writer (in its reason's id and words), and is not said once the program
    /// references an assembly of the writer's name.</summary>
    [Theory]
    [MemberData(nameof(SaveWithoutAnExporterTests.Formats), MemberType = typeof(SaveWithoutAnExporterTests))]
    public void ASaveUnderAnExtensionOfTheTable_IsSaidAsTheSaveRefusesIt_WhileItsWriterIsNotReferenced(string extension)
    {
        var format = SaveFormats.Of(extension);
        string statements = $"Plt.Create().Plot([1.0], [1.0]).Save(\"chart{extension}\");";
        var writer = format.Writer is { } name && name != SaveFormats.Core ? AssemblyNamed(name) : null;

        foreach (var language in Languages)
        {
            var said = Said(statements, language);
            if (format.Refusal is { } reason)
            {
                var one = Assert.Single(said);
                Assert.Equal(reason.Id, one.Id);
                Assert.Equal(DiagnosticSeverity.Warning, one.Severity);
                Assert.Equal(string.Format(CultureInfo.InvariantCulture, reason.Format, extension, SaveFormats.Written()), one.GetMessage(CultureInfo.InvariantCulture));
                Assert.Equal($"\"chart{extension}\"", AnalyzedProgram.At(one));
            }
            else
            {
                Assert.Empty(said);
            }

            if (writer is not null) Assert.Empty(Said(statements, language, writer));
        }
    }

    /// <summary>A save, the path the rule is said at, and the id it says.</summary>
    public static TheoryData<string, string, string> Flagged => new()
    {
        // Each save the library marks: a figure's (with and without options), a builder's, a mosaic's.
        { "Plt.Create().Build().Save(\"out/chart.PNG\");", "\"out/chart.PNG\"", ChartReasons.SaveNeedsSkia.Id },
        { "Plt.Create().Build().Save(\"chart.pdf\", new SaveOptions { Dpi = 300 });", "\"chart.pdf\"", ChartReasons.SaveNeedsSkia.Id },
        { "Plt.Mosaic(\"AB\").Save(\"chart.gif\");", "\"chart.gif\"", ChartReasons.SaveGifNeedsAnimation.Id },
        // The end of the path written in the call: a constant, the last text of an interpolation, a join, a Path.Combine.
        { "const string name = \"chart.png\"; Plt.Create().Save(name);", "name", ChartReasons.SaveNeedsSkia.Id },
        { "string dir = \"out\"; Plt.Create().Save($\"{dir}/chart.png\");", "$\"{dir}/chart.png\"", ChartReasons.SaveNeedsSkia.Id },
        { "string dir = \"out\"; Plt.Create().Save(dir + \"/chart.pdf\");", "dir + \"/chart.pdf\"", ChartReasons.SaveNeedsSkia.Id },
        { "string dir = \"out\"; Plt.Create().Save(Path.Combine(dir, \"chart.gif\"));", "Path.Combine(dir, \"chart.gif\")", ChartReasons.SaveGifNeedsAnimation.Id },
    };

    [Theory]
    [MemberData(nameof(Flagged))]
    public void ASaveWhosePathEndsInAnExtensionTheProgramCannotWrite_IsSaidAtThePath(string statements, string at, string id)
    {
        foreach (var language in Languages)
        {
            var said = Assert.Single(Said(statements, language));

            Assert.Equal(id, said.Id);
            Assert.Equal(at, AnalyzedProgram.At(said));
        }
    }

    public static TheoryData<string> NotFlagged => new()
    {
        // A format the core writes, and a path without an extension (written as SVG).
        "Plt.Create().Save(\"chart.svg\");",
        "Plt.Create().Build().Save(\"chart.JSON\");",
        "Plt.Create().Save(\"out.d/chart\");",
        // An extension the table does not hold: written by a transform registered at run time, or refused then (MPL0026).
        "Plt.Create().Save(\"chart.jpg\");",
        "FigureExtensions.RegisterTransform(\".webp\", new MatPlotLibNet.Transforms.SvgTransform()); Plt.Create().Save(\"chart.webp\");",
        // A path whose end the call does not write: a variable, an interpolation or a join that ends in a value, a Path.Combine whose
        // last part is a value, a text that is no path.
        "string path = \"chart.png\"; Plt.Create().Save(path);",
        "string ext = \"png\"; Plt.Create().Save($\"chart.{ext}\");",
        "string ext = \".png\"; Plt.Create().Save(\"chart\" + ext);",
        "string name = \"chart.png\"; Plt.Create().Save(Path.Combine(\"out\", name));",
        "Plt.Create().Save(\"chart\\0.png\");",
        "Plt.Create().Save(string.Concat(\"chart\", \".png\"));",
        "Plt.Create().Save(null!);",
        // A path no save reads its format from: a save in one format, a file of the framework.
        "Plt.Create().Build().SaveSvg(\"chart.png\");",
        "File.WriteAllText(\"chart.png\", \"\");",
        "Many(__arglist(\"chart.png\"));",
    };

    [Theory]
    [MemberData(nameof(NotFlagged))]
    public void ASaveTheProgramCanWrite_OrWhoseExtensionIsNotWrittenInTheCall_IsNotSaid(string statements)
    {
        foreach (var language in Languages) Assert.Empty(Said(statements, language));
    }

    [Fact]
    public void AProgramThatDoesNotReferenceTheLibrary_IsNotSaidAnything()
    {
        Assert.Empty(AnalyzedProgram.Said(new SaveFormatAnalyzer(), "File.WriteAllText(\"chart.png\", \"\");", LanguageVersion.Preview,
            SourceCompilation.Framework));
    }

    /// <summary>The rules are the reasons the rows of the table refuse with, one each, in the catalogue's words, linked to the page of
    /// diagnostics; the reason of an extension the table does not hold is not among them.</summary>
    [Fact]
    public void TheRules_AreTheReasonsOfTheTablesRows_WithTheDiagnosticsPageAsTheirHelp()
    {
        var reasons = SaveFormats.All.Where(format => format.Refusal is not null).Select(format => format.Refusal!.Value)
            .GroupBy(reason => reason.Id).Select(group => group.First()).ToList();
        var rules = new SaveFormatAnalyzer().SupportedDiagnostics;

        Assert.Equal(reasons.Select(reason => reason.Id).Order(StringComparer.Ordinal), rules.Select(rule => rule.Id).Order(StringComparer.Ordinal));
        Assert.All(reasons, reason =>
        {
            var rule = rules.Single(rule => rule.Id == reason.Id);
            Assert.Equal(reason.Format, rule.MessageFormat.ToString(CultureInfo.InvariantCulture));
            Assert.Equal(DiagnosticSeverity.Warning, rule.DefaultSeverity);
            Assert.True(rule.IsEnabledByDefault);
            Assert.Equal(ChartReasons.Page, rule.HelpLinkUri);
        });
        Assert.DoesNotContain(rules, rule => rule.Id == ChartReasons.SaveFormatUnknown.Id);
    }
}
