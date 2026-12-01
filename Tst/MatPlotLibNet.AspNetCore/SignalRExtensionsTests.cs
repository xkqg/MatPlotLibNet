// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Interaction;
using Microsoft.AspNetCore.Routing;

namespace MatPlotLibNet.AspNetCore.Tests;

/// <summary>The registration of the chart hub's services and its endpoints.</summary>
public class SignalRExtensionsTests
{
    /// <summary>A program that names no path maps the hub where the Blazor component and the Interactive page look for it: the
    /// default is baked into the program that calls <c>MapChartHub()</c>, so it is read from the compiled parameter, not from a call.</summary>
    [Fact]
    public void MapChartHub_MapsTheHubByDefaultAtTheOnePathTheClientsConnectTo()
    {
        var pattern = typeof(SignalRExtensions).GetMethods()
            .Single(m => m.Name == nameof(SignalRExtensions.MapChartHub) && m.GetParameters()[0].ParameterType == typeof(IEndpointRouteBuilder))
            .GetParameters().Single(p => p.Name == "pattern");

        Assert.Equal(ChartHubRoute.Default, pattern.DefaultValue);
    }
}
