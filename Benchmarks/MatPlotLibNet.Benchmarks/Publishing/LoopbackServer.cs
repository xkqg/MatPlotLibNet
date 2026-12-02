// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.AspNetCore;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Transforms;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MatPlotLibNet.Benchmarks.Publishing;

/// <summary>The server: the library's SignalR services on Kestrel at a free port of the loopback.</summary>
internal sealed class LoopbackServer(WebApplication app, string hubUrl) : IAsyncDisposable
{
    public string HubUrl => hubUrl;

    public int Port => new Uri(hubUrl).Port;

    public IChartPublisher Publisher => app.Services.GetRequiredService<IChartPublisher>();

    public FigureRegistry Registry => app.Services.GetRequiredService<FigureRegistry>();

    public ChartSubscriptions Subscriptions => app.Services.GetRequiredService<ChartSubscriptions>();

    public IHubContext<ChartHub, IChartHubClient> Hub => app.Services.GetRequiredService<IHubContext<ChartHub, IChartHubClient>>();

    public long Draws => ((CountingSvg)app.Services.GetRequiredService<ISvgRenderer>()).Draws;

    public static async Task<LoopbackServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddMatPlotLibNetSignalR();
        builder.Services.AddSingleton<ISvgRenderer>(new CountingSvg());
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var built = builder.Build();
        built.MapChartHub();
        await built.StartAsync();
        string address = built.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new LoopbackServer(built, $"{address}/charts-hub");
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }
}

/// <summary>The library's SVG writer, counting what it draws in parts: one draw per publish is what the publisher owes, however
/// its viewers read.</summary>
internal sealed class CountingSvg : ISvgDocumentRenderer
{
    private readonly SvgTransform _svg = new();
    private long _draws;

    public long Draws => Interlocked.Read(ref _draws);

    public string Render(Figure figure) => _svg.Render(figure);

    SvgFigureDocument ISvgDocumentRenderer.RenderDocument(Figure figure, string? chartId)
    {
        Interlocked.Increment(ref _draws);
        return _svg.RenderDocument(figure, chartId);
    }
}
