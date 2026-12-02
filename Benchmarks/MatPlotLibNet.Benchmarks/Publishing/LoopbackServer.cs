// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.


using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MatPlotLibNet.AspNetCore;
using MatPlotLibNet.Models;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Transforms;
using Microsoft.AspNetCore.SignalR;

namespace MatPlotLibNet.Benchmarks.Publishing;

/// <summary>The server: the library's SignalR services on Kestrel at a free port of the loopback.</summary>
internal sealed class LoopbackServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private LoopbackServer(WebApplication app, string hubUrl)
    {
        _app = app;
        HubUrl = hubUrl;
    }

    public string HubUrl { get; }

    public int Port => new Uri(HubUrl).Port;

    public IChartPublisher Publisher => _app.Services.GetRequiredService<IChartPublisher>();

    public FigureRegistry Registry => _app.Services.GetRequiredService<FigureRegistry>();

    public ChartSubscriptions Subscriptions => _app.Services.GetRequiredService<ChartSubscriptions>();

    public IHubContext<ChartHub, IChartHubClient> Hub => _app.Services.GetRequiredService<IHubContext<ChartHub, IChartHubClient>>();

    public long Draws => ((CountingSvg)_app.Services.GetRequiredService<ISvgRenderer>()).Draws;

    public static async Task<LoopbackServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddMatPlotLibNetSignalR();
        builder.Services.AddSingleton<ISvgRenderer>(new CountingSvg());
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapChartHub();
        await app.StartAsync();
        string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new LoopbackServer(app, $"{address}/charts-hub");
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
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
