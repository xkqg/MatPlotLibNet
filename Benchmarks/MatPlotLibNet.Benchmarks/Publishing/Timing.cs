// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.


using System.Diagnostics;

namespace MatPlotLibNet.Benchmarks.Publishing;

/// <summary>Waiting and ranking for the publishing runs: the one place that says how long a run waits for a condition, for a task,
/// and which sample a percentile names.</summary>
internal static class Timing
{
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>How often a run publishes a frame: a stream's beat.</summary>
    internal static readonly TimeSpan Cadence = TimeSpan.FromMilliseconds(20);

    internal static double Percentile(double[] sorted, double p) =>
        sorted.Length == 0 ? 0 : sorted[Math.Min(sorted.Length - 1, (int)Math.Ceiling(p * sorted.Length) - 1)];

    internal static async Task<bool> Ends(Task task, TimeSpan within)
    {
        try
        {
            await task.WaitAsync(within);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    internal static async Task<bool> Until(Func<bool> condition, TimeSpan? within = null)
    {
        var deadline = Stopwatch.GetTimestamp() + (long)((within ?? Patience).TotalSeconds * Stopwatch.Frequency);
        while (!condition())
        {
            if (Stopwatch.GetTimestamp() > deadline) return false;
            await Task.Delay(5);
        }

        return true;
    }
}
