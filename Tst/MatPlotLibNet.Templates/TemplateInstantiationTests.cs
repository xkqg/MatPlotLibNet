// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Templates.Tests;

/// <summary>What a reader gets from <c>dotnet new</c>: each template makes a project that restores from the packages of this build, builds
/// with every warning an error and, where it is a program that finishes, runs and leaves its pictures behind.</summary>
public sealed class TemplateInstantiationTests(TemplateWorkshop workshop) : IClassFixture<TemplateWorkshop>
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static TheoryData<string> Templates => [.. TemplateRow.All.Select(row => row.ShortName)];

    [Theory]
    [MemberData(nameof(Templates))]
    public async Task ATemplate_MakesAProjectThatBuildsAndRuns(string shortName)
    {
        var row = TemplateRow.Named(shortName);
        workshop.Reached(row.CanRunHere);
        Assert.SkipUnless(row.CanRunHere, $"{shortName} targets Windows and is not run on this box, by design: the windows-heads job of ci.yml runs it.");

        string folder = await workshop.MakeAsync(row);

        var built = await workshop.BuildAsync(folder);
        Assert.True(built.ExitCode == 0, $"{shortName} does not build:" + Environment.NewLine + built.Tail());

        if (row.WritesWhenRun.Count == 0)
        {
            return;
        }

        var run = await workshop.RunAsync(folder);
        Assert.True(run.ExitCode == 0, $"{shortName} does not run:" + Environment.NewLine + run.Tail());
        foreach (string written in row.WritesWhenRun)
        {
            string path = Path.Combine(folder, written);
            Assert.True(File.Exists(path), $"{shortName} wrote no {written}:" + Environment.NewLine + run.Tail());
            Assert.True(new FileInfo(path).Length > 0, $"{shortName} wrote an empty {written}.");
        }

        byte[] png = File.ReadAllBytes(Path.Combine(folder, "chart.png"));
        Assert.Equal(PngSignature, png[..PngSignature.Length]);
    }
}
