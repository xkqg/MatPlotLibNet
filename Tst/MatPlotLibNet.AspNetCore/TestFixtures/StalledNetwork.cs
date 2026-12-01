// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace MatPlotLibNet.Tests;

/// <summary>A TCP relay on the loopback between a viewer and the server. Told to hold, it stops reading what the server sends, so
/// the server meets a viewer whose network has stopped: its socket's buffers fill and its writes wait. Its sockets ask for small
/// buffers, so what sits in the operating system's buffers stays small beside what the server holds. The server suite's test of a
/// stalled viewer and the benchmark run that measures one share this relay.</summary>
internal sealed class StalledNetwork : IAsyncDisposable
{
    private const int Buffer = 4096;
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly int _serverPort;
    private readonly CancellationTokenSource _ending = new();
    private readonly List<Socket> _sockets = [];
    private volatile TaskCompletionSource _flowing = Open();

    /// <summary>Starts relaying to the server listening on <paramref name="serverPort"/> of the loopback.</summary>
    /// <param name="serverPort">The port of the server.</param>
    public StalledNetwork(int serverPort)
    {
        _serverPort = serverPort;
        _listener.Start();
        _ = AcceptAsync();
    }

    /// <summary>The chart hub's address through the relay.</summary>
    public string HubUrl => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture)}/charts-hub";

    /// <summary>Stops reading what the server sends.</summary>
    public void Hold() => _flowing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Reads what the server sends again.</summary>
    public void Release() => _flowing.TrySetResult();

    private static TaskCompletionSource Open()
    {
        var open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        open.SetResult();
        return open;
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!_ending.IsCancellationRequested)
            {
                var viewer = await _listener.AcceptSocketAsync(_ending.Token);
                viewer.SendBufferSize = Buffer;
                var server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ReceiveBufferSize = Buffer };
                await server.ConnectAsync(IPAddress.Loopback, _serverPort, _ending.Token);
                lock (_sockets) _sockets.AddRange([viewer, server]);
                _ = PumpAsync(viewer, server, held: false);
                _ = PumpAsync(server, viewer, held: true);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
    }

    private async Task PumpAsync(Socket from, Socket to, bool held)
    {
        var buffer = new byte[Buffer];
        try
        {
            while (true)
            {
                if (held) await _flowing.Task.WaitAsync(_ending.Token);
                int read = await from.ReceiveAsync(buffer, SocketFlags.None, _ending.Token);
                if (read == 0) break;
                await to.SendAsync(buffer.AsMemory(0, read), SocketFlags.None, _ending.Token);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
        finally
        {
            try { to.Shutdown(SocketShutdown.Send); } catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { }
        }
    }

    /// <summary>Lets the relay flow, stops it and closes every socket it opened.</summary>
    public ValueTask DisposeAsync()
    {
        Release();
        _ending.Cancel();
        _listener.Stop();
        lock (_sockets) foreach (var socket in _sockets) socket.Dispose();
        _ending.Dispose();
        return ValueTask.CompletedTask;
    }
}
