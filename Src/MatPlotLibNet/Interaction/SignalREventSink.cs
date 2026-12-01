// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Diagnostics;

namespace MatPlotLibNet.Interaction;

/// <summary>Creates a platform-neutral event sink <c>Action&lt;FigureInteractionEvent&gt;</c>
/// that dispatches each interaction event type to the hub method that carries it (<c>HubMethodNames</c>, the one place
/// the names are written; an event that is not sent over a wire is dropped) on a generic async send
/// delegate — typically backed by a SignalR <c>HubCallerClients.SendAsync</c>. Lives in the
/// core library so both Avalonia and Uno controls can use it without taking a SignalR
/// dependency.</summary>
public static class SignalREventSink
{
    /// <summary>Creates an event sink that routes each <see cref="FigureInteractionEvent"/>
    /// subtype to the corresponding <paramref name="sendAsync"/> method name.</summary>
    /// <param name="sendAsync">A delegate that sends the event object to a named endpoint
    /// (e.g. <c>(method, payload) => hubConnection.SendAsync(method, payload)</c>).</param>
    /// <remarks>A gesture of a figure without a chart id is not sent: no server could place it. It is said as a diagnostic
    /// (<see cref="Diagnostics.ChartDiagnostics"/>, source <c>SignalREventSink</c>) instead, so a control routed to a server before
    /// its figure was given the id it is registered under shows why nothing happens.</remarks>
    public static Action<FigureInteractionEvent> Create(Func<string, object, Task> sendAsync)
    {
        return evt =>
        {
            if (string.IsNullOrEmpty(evt.ChartId))
            {
                ChartDiagnostics.Emit(ChartReasons.GestureWithoutChartId.Diagnostic(evt.GetType().Name));
                return;
            }

            _ = HubMethodNames.For(evt) is { } name ? sendAsync(name, evt) : Task.CompletedTask;
        };
    }
}
