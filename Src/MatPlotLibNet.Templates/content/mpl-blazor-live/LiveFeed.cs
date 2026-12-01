namespace MplBlazorLive;

/// <summary>Stands in for your data: a sine wave, one point every 100 milliseconds. Replace the body of the loop with a read of your own source.</summary>
public sealed class LiveFeed(LiveChart chart) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        double time = 0;
        while (await tick.WaitForNextTickAsync(stoppingToken))
        {
            chart.Append(time, Math.Sin(time));
            time += 0.1;
        }
    }
}
