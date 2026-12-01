using MatPlotLibNet.AspNetCore;
using MplBlazorLive;
using MplBlazorLive.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMatPlotLibNetSignalR();
builder.Services.AddSingleton<LiveChart>();
builder.Services.AddHostedService<LiveFeed>();

var app = builder.Build();

// The chart is registered once, when the application starts, so every window that opens the page sees the same chart.
// From here on the registry sends every point the feed appends to every viewer.
app.Services.GetRequiredService<FigureRegistry>().RegisterStreaming(LiveChart.Id, app.Services.GetRequiredService<LiveChart>().Stream);

app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// The page connects to the chart hub. Without this line it is refused, and the diagnostic MPL0027 says so.
app.MapChartHub();

app.Run();
