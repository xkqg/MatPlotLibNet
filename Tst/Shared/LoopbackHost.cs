// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;

namespace MatPlotLibNet.Tests;

/// <summary>A web app of the repository that listens on a free port of the loopback, for a test or a benchmark that talks to it over
/// HTTP: the address it is given before it starts, and its stop. A subclass starts its own kind (a sample in a process of its own, the
/// library's SignalR services in this process) and says how that kind is stopped. The file is linked into every project that hosts one
/// (Tst/Shared), so there is one copy of how a free address is found.</summary>
internal abstract class LoopbackHost(string url) : IAsyncDisposable
{
    /// <summary>Where the app listens.</summary>
    public string Url { get; } = url;

    /// <summary>An address on a free port of the loopback, to start an app on.</summary>
    protected static string FreeUrl()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
    }

    /// <summary>Stops the app and releases what it holds.</summary>
    protected abstract ValueTask StopAsync();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => StopAsync();
}
