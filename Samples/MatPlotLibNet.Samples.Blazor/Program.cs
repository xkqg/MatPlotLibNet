// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.AspNetCore;
using MatPlotLibNet.Samples.Blazor;
using MatPlotLibNet.Samples.Blazor.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMatPlotLibNetSignalR();
builder.Services.AddSingleton<InteractiveChart>();

var app = builder.Build();

// The interactive page's chart is registered once, for every window that opens the page.
app.Services.GetRequiredService<FigureRegistry>().Register(InteractiveChart.Id, app.Services.GetRequiredService<InteractiveChart>().Figure);

app.UseStaticFiles();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapChartHub();
app.Run();
