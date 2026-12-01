// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Interaction;

/// <summary>Where the chart hub is when a program names no path: <c>MapChartHub()</c> maps it there, the Blazor live chart and the
/// Interactive page connect to it there, so a page never looks for the hub where the server did not put it. The npm bindings spell the
/// same path, held to this one by a test.</summary>
internal static class ChartHubRoute
{
    /// <summary>The path of the hub, from the root of the site.</summary>
    internal const string Default = "/charts-hub";
}
