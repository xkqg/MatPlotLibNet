// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Xml.Linq;
using MatPlotLibNet.Tests.Packaging;

namespace MatPlotLibNet.Templates.Tests;

/// <summary>A scratch folder where the template package is installed into a hive of its own and a project is restored from the packages
/// this build made: a folder of packages as the only source of every <c>MatPlotLibNet</c> package, a folder of downloaded packages that
/// is thrown away with the rest (so a package of the same version from an earlier build is never taken from a cache), and the hive, so the
/// templates of the box that runs the suite are neither read nor changed. It also counts the rows of the theory it served, because a theory
/// whose rows are all set aside reads green.</summary>
public sealed class TemplateWorkshop : IAsyncLifetime
{
    private readonly string _work = Path.Combine(Path.GetTempPath(), "mpl-templates-" + Guid.NewGuid().ToString("N")[..12]);
    private int _started;
    private int _ran;

    private string Feed => Path.Combine(_work, "feed");

    private string Hive => Path.Combine(_work, "hive");

    private string Packages => Path.Combine(_work, "packages");

    private string Instances => Path.Combine(_work, "instances");

    /// <summary>The version every package of this build carries.</summary>
    internal static string Version { get; } = XDocument.Load(Path.Combine(RepositoryRoot.Folder, "Src", "MatPlotLibNet", "MatPlotLibNet.csproj"))
        .Descendants("Version").First().Value.Trim();

    /// <summary>The configuration this suite was built in, which is where the packages it needs were packed.</summary>
    private static string Configuration { get; } =
        Path.GetFileName(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)))!;

    private DotnetCommand In(string folder) => new(folder, new Dictionary<string, string>
    {
        ["NUGET_PACKAGES"] = Packages,
        ["DOTNET_NOLOGO"] = "1",
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
        ["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1",
        ["MSBUILDDISABLENODEREUSE"] = "1",
    }, TimeSpan.FromMinutes(15));

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(Feed);
        Directory.CreateDirectory(Hive);
        Directory.CreateDirectory(Packages);
        Directory.CreateDirectory(Instances);

        // The packages of this build, found where each project packed them: one folder of them is the only source of a MatPlotLibNet package.
        string[] packed = [.. RepositoryTree.Files("Src", "*.csproj")
            .Select(project => Path.Combine(RepositoryRoot.Folder, Path.GetDirectoryName(project.Path)!, "bin", Configuration,
                $"{Path.GetFileNameWithoutExtension(project.Path)}.{Version}.nupkg"))
            .Where(File.Exists)];
        foreach (string package in packed)
        {
            File.Copy(package, Path.Combine(Feed, Path.GetFileName(package)), overwrite: true);
        }

        // Every MatPlotLibNet package comes from the folder of this build and nothing else; the rest of what a project needs comes from nuget.org.
        File.WriteAllText(Path.Combine(_work, "nuget.config"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <clear />
                <add key="this-build" value="{Feed}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="this-build"><package pattern="MatPlotLibNet*" /></packageSource>
                <packageSource key="nuget.org"><package pattern="*" /></packageSource>
              </packageSourceMapping>
            </configuration>
            """);

        string templates = Path.Combine(Feed, $"MatPlotLibNet.Templates.{Version}.nupkg");
        Assert.True(File.Exists(templates), $"The package of the templates is not among the packages this build packed: {templates}");

        var install = await In(_work).RunAsync("new", "install", templates, "--debug:custom-hive", Hive);
        Assert.True(install.ExitCode == 0, "dotnet new install failed:" + Environment.NewLine + install.Tail());
    }

    /// <summary>Makes a project from a template into a folder of its own, under a name with hyphens in it, which a namespace cannot hold.</summary>
    internal async Task<string> MakeAsync(TemplateRow row)
    {
        string folder = Path.Combine(Instances, row.ShortName);
        var made = await In(_work).RunAsync("new", row.ShortName, "--name", "my-" + row.ShortName + "-app", "--output", folder, "--debug:custom-hive", Hive);
        Assert.True(made.ExitCode == 0, $"dotnet new {row.ShortName} failed:" + Environment.NewLine + made.Tail());
        return folder;
    }

    /// <summary>Restores and builds the project of <paramref name="folder"/>, every warning an error, and returns what the build said.</summary>
    internal Task<CommandResult> BuildAsync(string folder) => In(folder).RunAsync("build", "--warnaserror", "--disable-build-servers");

    /// <summary>Runs the built program of <paramref name="folder"/> with the folder as its working folder.</summary>
    internal Task<CommandResult> RunAsync(string folder) => In(folder).RunAsync("run", "--no-build");

    /// <summary>Notes that the theory reached a row, and whether this box runs it.</summary>
    internal void Reached(bool runs)
    {
        Interlocked.Increment(ref _started);
        if (runs)
        {
            Interlocked.Increment(ref _ran);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        try
        {
            Directory.Delete(_work, recursive: true);
        }
        catch (IOException)
        {
            // A process of a build can still hold a file for a moment; the folder is in the temporary folder and goes with it.
        }

        // The whole theory reached every row, so the rows this box runs must be the rows it could run: a theory that set every row aside is no green.
        int runnable = TemplateRow.All.Count(row => row.CanRunHere);
        Assert.True(_started != TemplateRow.All.Count || _ran == runnable,
            $"The theory reached all {_started} templates and ran {_ran}; this box can run {runnable}.");
        return ValueTask.CompletedTask;
    }
}
