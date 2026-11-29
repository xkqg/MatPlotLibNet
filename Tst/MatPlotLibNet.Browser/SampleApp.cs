// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace MatPlotLibNet.Browser.Tests;

/// <summary>A sample web app of the repository, started as it runs for a reader (its own process, its own Kestrel, its content root the
/// sample's folder), so a page is served by the host the library ships and not by a stand-in. The app is built with the suite (a project
/// reference that compiles it without referencing its assembly) and stopped when the test is done.</summary>
internal sealed class SampleApp : IAsyncDisposable
{
    private readonly Process _process;

    private SampleApp(Process process, string url)
    {
        _process = process;
        Url = url;
    }

    /// <summary>Where the app listens.</summary>
    public string Url { get; }

    /// <summary>Starts the sample in <c>Samples/<paramref name="name"/></c> on a free port and waits until it answers.</summary>
    /// <param name="name">The sample's folder and project name, such as <c>MatPlotLibNet.Samples.Blazor</c>.</param>
    public static async Task<SampleApp> StartAsync(string name)
    {
        string folder = Path.Join(MatPlotLibNet.Tests.Packaging.RepositoryRoot.Folder, "Samples", name);
        string configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ? "Release" : "Debug";
        string dll = Path.Join(folder, "bin", configuration, "net10.0", name + ".dll");
        string url = $"http://127.0.0.1:{FreePort()}";

        var start = new ProcessStartInfo("dotnet", [dll, "--urls", url])
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // Development serves the framework's static web assets (blazor.web.js) from the build output, as a developer runs the sample.
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        var process = Process.Start(start) ?? throw new InvalidOperationException($"{dll} did not start.");
        process.OutputDataReceived += static (_, _) => { };
        process.ErrorDataReceived += static (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var app = new SampleApp(process, url);
        using var http = new HttpClient();
        for (int attempt = 0; attempt < 120; attempt++)
        {
            if (process.HasExited) throw new InvalidOperationException($"{name} stopped with exit code {process.ExitCode} before it answered.");
            try
            {
                using var answer = await http.GetAsync(url);
                return app;
            }
            catch (HttpRequestException)
            {
                await Task.Delay(250);
            }
        }

        await app.DisposeAsync();
        throw new TimeoutException($"{name} did not answer on {url} within 30 s.");
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync();
        }

        _process.Dispose();
    }
}
