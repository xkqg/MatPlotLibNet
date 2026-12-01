// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import * as signalR from '@microsoft/signalr';
import { SvgPartsDocument, type SvgParts } from './svg-parts-document';

/** A handler of a chart update: the chart's id and its SVG, or its JSON. */
type UpdateHandler = (chartId: string, payload: string) => void;

/**
 * The reason a connect to a server that answers but maps no chart hub is refused: the id and the words of `HubNotMapped` in the
 * library's catalogue of reasons, which `ScriptClientsContractTests` holds this to; `{0}` is the hub's address.
 */
const HUB_NOT_MAPPED = { id: 'MPL0027', format: 'No chart hub is mapped at {0}: the server answered, but not as a hub. Map it on the server with app.MapChartHub(), or connect to the path it is mapped at.' };

/**
 * The failure of a start, as the client throws it. A server that maps no hub at the address answers SignalR's negotiation with 404,
 * which SignalR throws in words that name neither the address nor the call: that one case is refused with the reason, the SignalR
 * error kept as its cause. Every other failure (no server, a refused handshake) is thrown as SignalR raises it.
 */
function startFailure(error: unknown, hubUrl: string): unknown {
  const negotiation = error as { errorType?: unknown; message?: unknown };
  if (negotiation?.errorType !== 'FailedToNegotiateWithServerError' || !String(negotiation.message).includes("Status code '404'")) return error;
  const refusal = new Error(HUB_NOT_MAPPED.format.replace('{0}', hubUrl), { cause: error });
  refusal.name = HUB_NOT_MAPPED.id;
  return refusal;
}

/**
 * TypeScript implementation of the IChartSubscriptionClient pattern.
 * Mirrors the C# ChartSubscriptionClient in MatPlotLibNet.Blazor, rule for rule.
 * Connects to a MatPlotLibNet ChartHub via SignalR for real-time chart updates.
 *
 * It subscribes as a viewer that patches: the server sends a chart's whole document once and afterwards only the parts that
 * changed, which are put in place in the last whole document; the handler is always given the whole SVG, as the figure's
 * `ToSvg` writes it. Against a server from before parts existed it subscribes the old way.
 *
 * Several components may share one client: connecting again to the hub it is connected to keeps its one connection; a chart is
 * joined on the server when its first watcher subscribes and left when its last one unsubscribes; every watched chart is joined
 * again on a new connection (another hub, or one that came back after a network blip); and each component registers handlers of
 * its own, which it takes away again.
 */
export class ChartSubscriptionClient {
  private connection: signalR.HubConnection | null = null;
  private hubUrl: string | null = null;
  private connecting: Promise<void> | null = null;
  private disposed = false;
  private readonly svgHandlers = new Set<UpdateHandler>();
  private readonly chartHandlers = new Set<UpdateHandler>();
  private svgSetter: (() => void) | null = null;
  private chartSetter: (() => void) | null = null;
  private readonly watchers = new Map<string, number>();
  private readonly documents = new Map<string, SvgPartsDocument>();

  /** The SignalR connection, which a chart's script reaches the server through, or `null` while not connected. */
  get hub(): signalR.HubConnection | null {
    return this.connection;
  }

  /** Whether the client is currently connected to the hub. */
  get isConnected(): boolean {
    return this.connection?.state === signalR.HubConnectionState.Connected;
  }

  /**
   * Connects to the SignalR hub at the specified URL. Connected, or connecting, to that hub already, the client keeps that
   * connection and this waits for it; to another hub, the connection there is stopped and a new one opened, on which every
   * watched chart is joined again. A connect that failed is tried again by the next call.
   */
  connect(hubUrl: string): Promise<void> {
    if (this.connecting && this.hubUrl === hubUrl) return this.connecting;

    const previous = this.connecting ?? Promise.resolve();
    this.hubUrl = hubUrl;
    this.disposed = false;
    const attempt = this.connectAfter(previous, hubUrl);
    this.connecting = attempt;
    attempt.catch(() => {
      if (this.connecting === attempt) this.connecting = null;
    });
    return attempt;
  }

  private async connectAfter(previous: Promise<void>, hubUrl: string): Promise<void> {
    await previous.catch(() => undefined);
    await this.stopCurrent();

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(hubUrl)
      .withAutomaticReconnect()
      .build();
    this.connection = connection;

    connection.on('UpdateChartSvg', (chartId: string, svg: string) => {
      if (SvgPartsDocument.isWrapped(svg)) {
        const document = new SvgPartsDocument(svg);
        this.documents.set(chartId, document);
        this.deliver(this.svgHandlers, chartId, document.plain);
        return;
      }
      this.documents.delete(chartId);
      this.deliver(this.svgHandlers, chartId, svg);
    });

    // Only the parts that changed: put in place in the last whole document, which is handed on whole. A part for a chart
    // held no document of, or one that cannot be placed, is left: the server sends the whole document again when needed.
    connection.on('UpdateChartParts', (chartId: string, parts: SvgParts) => {
      const document = this.documents.get(chartId);
      if (document && document.apply(parts)) this.deliver(this.svgHandlers, chartId, document.plain);
    });

    connection.on('UpdateChart', (chartId: string, json: string) => this.deliver(this.chartHandlers, chartId, json));

    // A reconnect is a new connection to the server, with none of the groups the old one joined.
    connection.onreconnected(() => this.rejoin(connection));

    await connection.start().catch((error: unknown) => {
      throw startFailure(error, hubUrl);
    });
    if (this.disposed || this.connection !== connection) {
      // Disposed, or connected elsewhere, while this was starting: the connection is let go of, not kept.
      await connection.stop().catch(() => undefined);
      return;
    }
    await this.rejoin(connection);
  }

  /** The one way a connection joins the charts this client watches: on a new connection and on one that came back. */
  private async rejoin(connection: signalR.HubConnection): Promise<void> {
    for (const chartId of [...this.watchers.keys()]) {
      try {
        await this.subscribeOn(connection, chartId);
      } catch {
        // A chart that cannot be joined (a connection that dropped meanwhile) is joined by the next rejoin; the others still are.
      }
    }
  }

  /** One more watcher of the chart: joined on the server when it is the first, at once when connected, else when it connects. */
  async subscribe(chartId: string): Promise<void> {
    const count = this.watchers.get(chartId) ?? 0;
    this.watchers.set(chartId, count + 1);
    if (count === 0 && this.connection && this.isConnected) await this.subscribeOn(this.connection, chartId);
  }

  /**
   * Subscribes as a viewer that patches; a server that has no such method is subscribed to the old way. Only a refusal by a
   * connected server is taken as that: a connection that is down is no answer.
   */
  private async subscribeOn(connection: signalR.HubConnection, chartId: string): Promise<void> {
    try {
      await connection.invoke('SubscribeToParts', chartId);
    } catch (error) {
      if (connection.state !== signalR.HubConnectionState.Connected) throw error;
      await connection.invoke('Subscribe', chartId);
    }
  }

  /**
   * One watcher of the chart less: left on the server when it was the last, so a component that goes leaves the others that
   * show the chart through this client watching it. Nothing is sent while the client is not connected: a connection still
   * starting has joined nothing yet.
   */
  async unsubscribe(chartId: string): Promise<void> {
    const count = this.watchers.get(chartId) ?? 0;
    if (count === 0) return;
    if (count > 1) {
      this.watchers.set(chartId, count - 1);
      return;
    }
    this.watchers.delete(chartId);
    this.documents.delete(chartId);
    if (this.connection && this.isConnected) await this.connection.invoke('Unsubscribe', chartId);
  }

  /** Registers a callback invoked when an SVG update is received; returns the function that removes it again. */
  subscribeSvgUpdates(handler: UpdateHandler): () => void {
    return this.add(this.svgHandlers, handler);
  }

  /** Registers a callback invoked when a JSON chart update is received; returns the function that removes it again. */
  subscribeChartUpdates(handler: UpdateHandler): () => void {
    return this.add(this.chartHandlers, handler);
  }

  /** Registers THE callback for SVG updates: a later call replaces it. */
  onSvgUpdated(handler: (chartId: string, svg: string) => void): void {
    this.svgSetter?.();
    this.svgSetter = this.subscribeSvgUpdates(handler);
  }

  /** Registers THE callback for JSON chart updates: a later call replaces it. */
  onChartUpdated(handler: (chartId: string, json: string) => void): void {
    this.chartSetter?.();
    this.chartSetter = this.subscribeChartUpdates(handler);
  }

  /** Disconnects and cleans up the SignalR connection; a connect still under way is let go of when it ends. */
  async dispose(): Promise<void> {
    this.disposed = true;
    this.connecting = null;
    this.hubUrl = null;
    await this.stopCurrent();
  }

  private add(handlers: Set<UpdateHandler>, handler: UpdateHandler): () => void {
    handlers.add(handler);
    return () => {
      handlers.delete(handler);
    };
  }

  private deliver(handlers: Set<UpdateHandler>, chartId: string, payload: string): void {
    for (const handler of [...handlers]) handler(chartId, payload);
  }

  private async stopCurrent(): Promise<void> {
    const connection = this.connection;
    this.connection = null;
    this.documents.clear();
    if (connection) await connection.stop().catch(() => undefined);
  }
}
