// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>The one list of what a reader wants to make, which the README and the wiki's home page both show as a table: the table is
/// written here once and the documents are held to it, so no document keeps a copy of a row.</summary>
internal static class StartingTasks
{
    internal static readonly IReadOnlyList<StartingTask> All =
    [
        StartingTask.NuGet("A picture as SVG", "MatPlotLibNet", "Plt.Create().Plot(x, y).Save(\"chart.svg\")", guide: "docs/cookbook/line-charts.md"),
        StartingTask.NuGet("A picture as PNG, PDF or GIF", "MatPlotLibNet.Skia", "Plt.Create().Plot(x, y).Save(\"chart.png\")", template: "mpl-console"),
        StartingTask.NuGet("A chart in a WPF window", "MatPlotLibNet.Wpf", "new MplChartControl { Figure = Plt.Create().Plot(x, y).Build() }", template: "mpl-wpf"),
        StartingTask.NuGet("A chart in a Windows Forms window", "MatPlotLibNet.WinForms", "new MplChartControl { IsInteractive = true }", FirstLineLanguage.Other),
        StartingTask.NuGet("A chart in an Avalonia window", "MatPlotLibNet.Avalonia", "<mpl:MplChartControl x:Name=\"Chart\" IsInteractive=\"True\" />", FirstLineLanguage.Other),
        StartingTask.NuGet("A chart in a .NET MAUI app", "MatPlotLibNet.Maui", "<mpl:MplChartView x:Name=\"Chart\" IsInteractive=\"True\" />", FirstLineLanguage.Other),
        StartingTask.NuGet("A chart in an Uno Platform app", "MatPlotLibNet.Uno", "<mpl:MplChartElement x:Name=\"Chart\" IsInteractive=\"True\" />", FirstLineLanguage.Other),
        StartingTask.NuGet("A chart on a Blazor page", "MatPlotLibNet.Blazor", "<MplChart Figure=\"@_figure\" CssClass=\"my-chart\" />", FirstLineLanguage.Other, "mpl-blazor"),
        StartingTask.NuGet("A live chart that every viewer sees", "MatPlotLibNet.AspNetCore", "app.MapChartHub()", template: "mpl-blazor-live"),
        StartingTask.NuGet("A web app in one package", "MatPlotLibNet.Web", "builder.Services.AddMatPlotLibNetSignalR();", FirstLineLanguage.Other),
        StartingTask.Npm("A chart in a React app", "@matplotlibnet/react", "<MplChart chartUrl=\"/api/chart.svg\" cssClass=\"my-chart\" />"),
        StartingTask.Npm("A chart in a Vue app", "@matplotlibnet/vue", "<MplChart chartUrl=\"/api/chart.svg\" cssClass=\"my-chart\" />"),
        StartingTask.Npm("A chart in an Angular app", "@matplotlibnet/angular", "<mpl-chart [chartUrl]=\"'/api/chart.svg'\" [cssClass]=\"'my-chart'\"></mpl-chart>"),
        new("A chart in a Verso notebook cell", "MatPlotLibNet.Verso", "Verso's Extensions panel", "#r \"nuget: MatPlotLibNet\"", FirstLineLanguage.Other),
        StartingTask.NuGet("A chart in your browser, from a console program", "MatPlotLibNet.Interactive", "await figure.ShowAsync()"),
        StartingTask.NuGet("Indicators over the columns of a data frame", "MatPlotLibNet.DataFrame", "new Atr(df.Hlc(\"high\", \"low\", \"close\")).Compute()"),
        StartingTask.NuGet("A map", "MatPlotLibNet.Geo", "ax.Coastlines(GeoProjection.Robinson)"),
        StartingTask.NuGet("A control room of tiles and timelines", "MatPlotLibNet", "Plt.OpsDashboard()", guide: "docs/cookbook/dashboard.md"),
        new("An AI assistant that draws charts", "MatPlotLibNet.Mcp", "nothing to install, a host runs the tool", "dnx MatPlotLibNet.Mcp", FirstLineLanguage.Other),
    ];

    internal const string Header = "| I want to… | Install | First line |";

    /// <summary>The table as markdown, header and separator included, one line each.</summary>
    internal static IReadOnlyList<string> Table() =>
        [Header, "|---|---|---|", .. All.Select(Row)];

    /// <summary>The package of the project templates, which every <c>dotnet new</c> name of the tasks belongs to.</summary>
    internal const string TemplatePackage = "MatPlotLibNet.Templates";

    /// <summary>The line under the table that says how to start from a template: the install command once, then each template with the task it starts.</summary>
    internal static string TemplateLine() =>
        $"A new project starts from a template: `dotnet new install {TemplatePackage}`, then "
        + string.Join(", ", All.Where(task => task.Template is not null).Select(task => $"`dotnet new {task.Template}` ({LowerFirst(task.Goal)})")) + ".";

    private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];

    /// <summary>One task as the row of that table.</summary>
    internal static string Row(StartingTask task) =>
        $"| [{task.Goal}]({task.GuideUrl}) | {task.Install} | `{task.FirstLine}` |";
}
