using MatPlotLibNet;
using MatPlotLibNet.Models.Series.Streaming;
using MatPlotLibNet.Models.Streaming;

namespace MplBlazorLive;

/// <summary>The chart every viewer sees: a line that keeps the last 300 points.</summary>
public sealed class LiveChart
{
    /// <summary>The name the chart is registered and viewed under.</summary>
    public const string Id = "live";

    private readonly StreamingLineSeries _line;

    public LiveChart()
    {
        StreamingLineSeries? line = null;
        Stream = Plt.Create()
            .WithTitle("Live")
            .AddSubPlot(1, 1, 1, ax => line = ax.StreamingPlot(300, series => series.Label = "signal"))
            .BuildStreaming(TimeSpan.FromMilliseconds(250));
        _line = line!;
    }

    /// <summary>The figure to register. It draws itself again, at most four times a second, whenever a point is appended.</summary>
    public StreamingFigure Stream { get; }

    /// <summary>Adds the next point to the end of the line.</summary>
    public void Append(double time, double value) => _line.AppendPoint(time, value);
}
