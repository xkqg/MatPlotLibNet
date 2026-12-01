// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Rendering.Svg;

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>The clients the repository ships in JavaScript and TypeScript (the client package the React, Vue and Angular
/// packages share, the Blazor package's page script) speak the chart hub and the SVG a chart carries by the names the C# side
/// owns, but cannot read a C# constant. This holds every name they spell to its owner: the hub methods to
/// <see cref="HubMethodNames"/>, the part marker to <see cref="SvgPartMarker"/>, the busy attribute to
/// <see cref="SvgAttributes.Busy"/>, the words of a hub that is not mapped to <see cref="ChartReasons.HubNotMapped"/>, the hub's
/// default path to <see cref="ChartHubRoute.Default"/>. It also holds the client to one owner: the framework packages take it from
/// <c>@matplotlibnet/client</c> and keep no copy of their own.</summary>
public partial class ScriptClientsContractTests
{
    private const string Client = "matplotlibnet-client";

    private static readonly string[] Bindings = ["matplotlibnet-react", "matplotlibnet-vue", "matplotlibnet-angular"];

    public static TheoryData<string> BindingNames { get; } = new(Bindings);

    private static string Read(params string[] path) => File.ReadAllText(Folder(path));

    private static string Folder(params string[] path) => Path.Join([RepositoryRoot.Folder, "Src", .. path]);

    [GeneratedRegex(@"\.(?:on|invoke)\('(?<name>[A-Za-z]+)'")]
    private static partial Regex HubCall();

    [GeneratedRegex(@"const PART_START = '(?<marker>[^']+)'")]
    private static partial Regex PartStart();

    [GeneratedRegex(@"data-mpl-[a-z-]*busy")]
    private static partial Regex BusyName();

    /// <summary>What only the client defines: its hub client, its SVG mount and its parts document.</summary>
    [GeneratedRegex(@"\bclass\s+(?:ChartSubscriptionClient|SvgPartsDocument)\b|\bfunction\s+mountSvg\b")]
    private static partial Regex ClientDefinition();

    private static HashSet<string> HubNames() =>
    [
        .. typeof(HubMethodNames).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!),
    ];

    private static JsonElement Manifest(string package) => JsonDocument.Parse(Read(package, "package.json")).RootElement;

    [Fact]
    public void TheClient_CallsAndHearsTheHubByItsNames()
    {
        var names = HubCall().Matches(Read(Client, "src", "lib", "chart-subscription.client.ts")).Select(m => m.Groups["name"].Value).ToList();

        Assert.NotEmpty(names);
        Assert.All(names, name => Assert.Contains(name, HubNames()));
    }

    [GeneratedRegex(@"const HUB_NOT_MAPPED = \{ id: '(?<id>[^']+)', format: '(?<format>[^']+)' \}")]
    private static partial Regex HubNotMappedReason();

    /// <summary>A quoted path that ends in <c>hub</c>: the default a binding connects to.</summary>
    [GeneratedRegex(@"'(?<route>/[A-Za-z-]*hub)'")]
    private static partial Regex HubRoute();

    /// <summary>The client refuses a connect to a server that maps no chart hub with the words and the id the .NET client refuses it
    /// with, so a reader of either finds the same row on the page of diagnostics.</summary>
    [Fact]
    public void TheClient_RefusesAHubNotMapped_WithTheWordsOfTheReason()
    {
        var reason = HubNotMappedReason().Match(Read(Client, "src", "lib", "chart-subscription.client.ts"));

        Assert.True(reason.Success, "the client holds no HUB_NOT_MAPPED reason");
        Assert.Equal(ChartReasons.HubNotMapped.Id, reason.Groups["id"].Value);
        Assert.Equal(ChartReasons.HubNotMapped.Format, reason.Groups["format"].Value);
    }

    /// <summary>A binding connects to the path <c>MapChartHub</c> maps the hub at when a program names none.</summary>
    [Theory]
    [MemberData(nameof(BindingNames))]
    public void ABinding_ConnectsByDefaultToThePathTheHubIsMappedAt(string binding)
    {
        var routes = RepositoryTree.Files($"Src/{binding}/src/lib", "*.ts")
            .SelectMany(file => HubRoute().Matches(file.Text)).Select(m => m.Groups["route"].Value).ToList();

        Assert.NotEmpty(routes);
        Assert.All(routes, route => Assert.Equal(ChartHubRoute.Default, route));
    }

    [Fact]
    public void TheClientsPartsDocument_FindsAPartByItsMarker() =>
        Assert.Equal(SvgPartMarker.Opening, PartStart().Match(Read(Client, "src", "lib", "svg-parts-document.ts")).Groups["marker"].Value);

    [Fact]
    public void TheClientsMount_WaitsOnTheBusyAttribute()
    {
        var names = BusyName().Matches(Read(Client, "src", "lib", "mount-svg.js"));

        Assert.NotEmpty(names);
        Assert.All(names, m => Assert.Equal(SvgAttributes.Busy, m.Value));
    }

    /// <summary>Where a package of the repository keeps its own script, and the files there: the framework bindings' sources and the
    /// Blazor package's page script, which loads the mount module from the chart hub.</summary>
    public static TheoryData<string, string> ScriptFolders { get; } = new()
    {
        { "matplotlibnet-react/src", "*.ts*" },
        { "matplotlibnet-vue/src", "*.ts*" },
        { "matplotlibnet-angular/src", "*.ts*" },
        { "MatPlotLibNet.Blazor/wwwroot", "*.js" },
    };

    [Theory]
    [MemberData(nameof(ScriptFolders))]
    public void APackagesScript_KeepsNoCopyOfTheClient(string folder, string files)
    {
        var copies = RepositoryTree.Files($"Src/{folder}", files)
            .Where(file => ClientDefinition().IsMatch(file.Text))
            .Select(file => file.Path)
            .ToList();

        Assert.Empty(copies);
    }

    [Theory]
    [MemberData(nameof(BindingNames))]
    public void ABinding_DependsOnTheClientAtTheClientsOwnVersion(string binding)
    {
        var version = Manifest(Client).GetProperty("version").GetString();

        Assert.Equal("@matplotlibnet/client", Manifest(Client).GetProperty("name").GetString());
        Assert.Equal($"^{version}", Manifest(binding).GetProperty("dependencies").GetProperty("@matplotlibnet/client").GetString());
    }
}
