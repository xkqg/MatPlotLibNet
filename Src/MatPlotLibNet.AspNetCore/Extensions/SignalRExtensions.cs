// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Rendering;
using MatPlotLibNet.Rendering.Svg;
using MatPlotLibNet.Serialization;
using MatPlotLibNet.Transforms;

namespace MatPlotLibNet.AspNetCore;

/// <summary>Extension methods for registering MatPlotLibNet SignalR services and hub endpoints.</summary>
public static class SignalRExtensions
{
    /// <summary>The file name the mount module is served under, next to the hub.</summary>
    private const string MountModule = "mount-svg.js";

    extension(IServiceCollection services)
    {
        /// <summary>Registers SignalR services, chart rendering services, and the <see cref="IChartPublisher"/> singleton for real-time chart updates.</summary>
        /// <returns>The service collection for chaining.</returns>
        public IServiceCollection AddMatPlotLibNetSignalR()
        {
            services.AddSignalR();
            services.AddSingleton<IChartSerializer, ChartSerializer>();
            services.AddSingleton<IChartRenderer, ChartRenderer>();
            services.AddSingleton<ISvgRenderer, SvgTransform>();
            // The publisher everything publishes through (the registry, a background loop). A package that also sends charts
            // elsewhere (GraphQL) puts its own in front of this one, whichever of the two is added first.
            services.AddSingleton<ChartPublisher>();
            services.TryAddSingleton<IChartPublisher>(sp => sp.GetRequiredService<ChartPublisher>());
            // A tooltip goes through the turn of sends of the viewer that hovered, which the subscription ledger keeps.
            services.AddSingleton<ICallerPublisher>(sp => new CallerPublisher(
                sp.GetRequiredService<IHubContext<ChartHub, IChartHubClient>>(), sp.GetRequiredService<ChartSubscriptions>()));
            services.AddSingleton<FigureRegistry>();
            // The subscription ledger: ONE instance, seen by the hub (writes) and by any publisher-side lane that
            // asks "is anyone looking?" before it renders (reads, through the interface).
            services.AddSingleton<ChartSubscriptions>();
            services.AddSingleton<IChartSubscriptions>(sp => sp.GetRequiredService<ChartSubscriptions>());
            return services;
        }
    }

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>Maps the <see cref="ChartHub"/> SignalR hub to the specified route pattern, and beside it, at
        /// <c>{pattern}/mount-svg.js</c>, the module a page mounts a pushed chart with so that its scripts run
        /// (<c>import { mountSvg } from '/charts-hub/mount-svg.js'</c>): the same file the npm client ships.</summary>
        /// <param name="pattern">The URL pattern for the hub endpoint (defaults to "/charts-hub").</param>
        /// <returns>The endpoint route builder for chaining.</returns>
        public IEndpointRouteBuilder MapChartHub(string pattern = ChartHubRoute.Default)
        {
            endpoints.MapHub<ChartHub>(pattern);
            endpoints.MapGet(pattern.TrimEnd('/') + "/" + MountModule, () =>
                Results.Stream(typeof(ChartHub).Assembly.GetManifestResourceStream("MatPlotLibNet.AspNetCore." + MountModule)!, "text/javascript"));
            return endpoints;
        }
    }
}
