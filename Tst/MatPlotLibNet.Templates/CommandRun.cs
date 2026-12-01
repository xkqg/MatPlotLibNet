// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using MatPlotLibNet.Tests.Packaging;

namespace MatPlotLibNet.Templates.Tests;

/// <summary>What a command said and how it ended.</summary>
/// <param name="ExitCode">The exit code of the process.</param>
/// <param name="Output">Everything the process wrote, error stream included.</param>
internal readonly record struct CommandResult(int ExitCode, string Output)
{
    /// <summary>The last lines of the output, which is where a failed build says why.</summary>
    internal string Tail(int lines = 40) => string.Join(Environment.NewLine, SourceFile.LinesOf(Output).TakeLast(lines));
}

/// <summary>Runs <c>dotnet</c> with a set of environment variables and a limit of time, so a command that waits for nobody is killed
/// instead of holding the suite.</summary>
internal sealed class DotnetCommand(string workingDirectory, IReadOnlyDictionary<string, string> environment, TimeSpan limit)
{
    /// <summary>Runs <c>dotnet</c> with <paramref name="arguments"/> and returns once it has ended.</summary>
    internal async Task<CommandResult> RunAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        var output = new StringBuilder();
        using var process = new Process { StartInfo = start };
        void Collect(object _, DataReceivedEventArgs line)
        {
            lock (output)
            {
                output.AppendLine(line.Data);
            }
        }

        process.OutputDataReceived += Collect;
        process.ErrorDataReceived += Collect;
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeout = new CancellationTokenSource(limit);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"dotnet {string.Join(' ', arguments)} ran past {limit} and was stopped. Last output:{Environment.NewLine}{new CommandResult(-1, output.ToString()).Tail()}");
        }

        process.WaitForExit();
        lock (output)
        {
            return new CommandResult(process.ExitCode, output.ToString());
        }
    }
}
