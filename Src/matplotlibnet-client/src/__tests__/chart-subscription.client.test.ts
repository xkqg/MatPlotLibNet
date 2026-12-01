// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import { describe, it, expect, vi, beforeEach } from 'vitest';
import * as signalR from '@microsoft/signalr';
import { ChartSubscriptionClient } from '../lib/chart-subscription.client';

const mockStart = vi.fn().mockResolvedValue(undefined);
const mockStop = vi.fn().mockResolvedValue(undefined);
const mockInvoke = vi.fn().mockResolvedValue(undefined);
const mockOn = vi.fn();
const mockOnReconnected = vi.fn();

vi.mock('@microsoft/signalr', () => {
  return {
    HubConnectionBuilder: vi.fn().mockImplementation(() => ({
      withUrl: vi.fn().mockReturnThis(),
      withAutomaticReconnect: vi.fn().mockReturnThis(),
      build: vi.fn().mockReturnValue({
        start: mockStart,
        stop: mockStop,
        invoke: mockInvoke,
        on: mockOn,
        onreconnected: mockOnReconnected,
        state: 'Connected',
      }),
    })),
    HubConnectionState: { Connected: 'Connected' },
  };
});

describe('ChartSubscriptionClient', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('connects to the hub and starts the connection', async () => {
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');

    expect(mockStart).toHaveBeenCalledOnce();
  });

  it('refuses a server that answers but maps no chart hub with the words and the id of MPL0027', async () => {
    // What @microsoft/signalr throws when the negotiation is answered with 404: its own words name neither the address nor the call.
    const notFound = Object.assign(
      new Error("Failed to complete negotiation with the server: Error: Not Found: Status code '404' Either this is not a SignalR endpoint or there is a proxy blocking the connection."),
      { errorType: 'FailedToNegotiateWithServerError' });
    mockStart.mockRejectedValueOnce(notFound);
    const client = new ChartSubscriptionClient();

    const refused = await client.connect('http://localhost:5000/charts-hub').catch((error: Error) => error);

    expect(refused).toBeInstanceOf(Error);
    expect((refused as Error).name).toBe('MPL0027');
    expect((refused as Error).message).toBe(
      'No chart hub is mapped at http://localhost:5000/charts-hub: the server answered, but not as a hub. Map it on the server with app.MapChartHub(), or connect to the path it is mapped at.');
    expect((refused as Error).cause).toBe(notFound);
  });

  it.each([
    ['a server that is not there', Object.assign(new Error("Failed to complete negotiation with the server: TypeError: Failed to fetch"), { errorType: 'FailedToNegotiateWithServerError' })],
    ['a refused handshake', new Error("Server returned handshake error: Handshake was canceled.")],
  ])('throws %s as SignalR raises it', async (_case, failure) => {
    mockStart.mockRejectedValueOnce(failure);
    const client = new ChartSubscriptionClient();

    await expect(client.connect('/charts-hub')).rejects.toBe(failure);
  });

  it('reports isConnected after connect', async () => {
    const client = new ChartSubscriptionClient();
    expect(client.isConnected).toBe(false);

    await client.connect('/charts-hub');

    expect(client.isConnected).toBe(true);
  });

  it('subscribes as a viewer that patches by invoking SubscribeToParts on the hub', async () => {
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');
    await client.subscribe('sensor-1');

    expect(mockInvoke.mock.calls).toEqual([['SubscribeToParts', 'sensor-1']]);
  });

  it('subscribes the old way against a server that has no SubscribeToParts', async () => {
    mockInvoke.mockRejectedValueOnce(new Error("Method does not exist."));
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');
    await client.subscribe('sensor-1');

    expect(mockInvoke.mock.calls).toEqual([['SubscribeToParts', 'sensor-1'], ['Subscribe', 'sensor-1']]);
  });

  it('puts the parts that changed in place and hands on the whole plain document', async () => {
    const handler = vi.fn();
    const client = new ChartSubscriptionClient();
    client.onSvgUpdated(handler);
    await client.connect('/charts-hub');
    const svgCallback = mockOn.mock.calls.find((c: string[]) => c[0] === 'UpdateChartSvg')![1];
    const partsCallback = mockOn.mock.calls.find((c: string[]) => c[0] === 'UpdateChartParts')![1];
    const part = (name: string, body: string) => `<g data-mpl-part="${name}">\n${body}\n</g>\n`;

    svgCallback('c', '<svg>\n' + part('background', '<rect/>') + part('axes-0', '<g>a</g>') + part('overlay', '') + '</svg>\n');
    partsCallback('c', { axes: [{ index: 0, markup: part('axes-0', '<g>b</g>') }] });
    partsCallback('never seen', { axes: [] });

    expect(handler.mock.calls).toEqual([
      ['c', '<svg>\n<rect/>\n<g>a</g>\n\n</svg>\n'],
      ['c', '<svg>\n<rect/>\n<g>b</g>\n\n</svg>\n'],
    ]);
  });

  it('leaves a chart on the hub when its last watcher unsubscribes, and not before', async () => {
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');
    await client.subscribe('sensor-1');
    await client.subscribe('sensor-1');

    await client.unsubscribe('sensor-1');
    expect(mockInvoke).not.toHaveBeenCalledWith('Unsubscribe', 'sensor-1');
    await client.unsubscribe('sensor-1');
    expect(mockInvoke).toHaveBeenCalledWith('Unsubscribe', 'sensor-1');
    expect(mockInvoke.mock.calls.filter(([method]) => method === 'SubscribeToParts')).toHaveLength(1);
  });

  it('keeps one connection when connected again to its hub, and joins its charts again on another', async () => {
    const builder = vi.mocked(signalR.HubConnectionBuilder);
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');
    await client.subscribe('sensor-1');

    await client.connect('/charts-hub');
    expect(builder).toHaveBeenCalledTimes(1);

    await client.connect('/other-hub');
    expect(builder).toHaveBeenCalledTimes(2);
    expect(mockStop).toHaveBeenCalledOnce();
    expect(mockInvoke.mock.calls.filter(([method, id]) => method === 'SubscribeToParts' && id === 'sensor-1')).toHaveLength(2);
  });

  it('hands every update to every handler registered for it, until the handler is taken away', async () => {
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');
    const first: string[] = [], second: string[] = [];
    client.subscribeChartUpdates((id) => first.push(id));
    const leave = client.subscribeChartUpdates((id) => second.push(id));
    const chartHandler = mockOn.mock.calls.find(([name]) => name === 'UpdateChart')![1];

    chartHandler('c1', '{}');
    leave();
    chartHandler('c1', '{}');

    expect(first).toEqual(['c1', 'c1']);
    expect(second).toEqual(['c1']);
  });

  it('lets go of a connection still starting when it is disposed, instead of keeping it subscribed', async () => {
    let started!: () => void;
    mockStart.mockImplementationOnce(() => new Promise<void>((resolve) => { started = resolve; }));
    const client = new ChartSubscriptionClient();
    await client.subscribe('sensor-1');
    const connecting = client.connect('/charts-hub');
    await client.unsubscribe('sensor-1');

    await client.dispose();
    started();
    await connecting;

    expect(mockStop).toHaveBeenCalled();
    expect(mockInvoke).not.toHaveBeenCalled();
  });

  it('registers UpdateChartSvg and UpdateChart handlers on connect', async () => {
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');

    expect(mockOn).toHaveBeenCalledWith('UpdateChartSvg', expect.any(Function));
    expect(mockOn).toHaveBeenCalledWith('UpdateChart', expect.any(Function));
  });

  it('invokes onSvgUpdated callback when SVG update is received', async () => {
    const handler = vi.fn();
    const client = new ChartSubscriptionClient();
    client.onSvgUpdated(handler);
    await client.connect('/charts-hub');

    // Simulate the hub calling back
    const svgCallback = mockOn.mock.calls.find((c: string[]) => c[0] === 'UpdateChartSvg')![1];
    svgCallback('chart-1', '<svg>test</svg>');

    expect(handler).toHaveBeenCalledWith('chart-1', '<svg>test</svg>');
  });

  it('invokes onChartUpdated callback when JSON update is received', async () => {
    const handler = vi.fn();
    const client = new ChartSubscriptionClient();
    client.onChartUpdated(handler);
    await client.connect('/charts-hub');

    const jsonCallback = mockOn.mock.calls.find((c: string[]) => c[0] === 'UpdateChart')![1];
    jsonCallback('chart-2', '{"title":"Live"}');

    expect(handler).toHaveBeenCalledWith('chart-2', '{"title":"Live"}');
  });

  it('stops the connection on dispose', async () => {
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');
    await client.dispose();

    expect(mockStop).toHaveBeenCalledOnce();
  });

  it('is safe to dispose without connecting', async () => {
    const client = new ChartSubscriptionClient();
    await expect(client.dispose()).resolves.toBeUndefined();
  });
});

describe('ChartSubscriptionClient after a reconnect', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('exposes the connection the chart script sends through', async () => {
    const client = new ChartSubscriptionClient();
    expect(client.hub).toBeNull();

    await client.connect('/charts-hub');

    expect(client.hub).not.toBeNull();
    expect(typeof client.hub!.invoke).toBe('function');
  });

  it('subscribes to every chart it had subscribed to again, because a reconnect is a new connection', async () => {
    const client = new ChartSubscriptionClient();
    await client.connect('/charts-hub');
    await client.subscribe('a');
    await client.subscribe('b');
    await client.unsubscribe('b');
    mockInvoke.mockClear();

    await mockOnReconnected.mock.calls[0][0]();

    expect(mockInvoke.mock.calls).toEqual([['SubscribeToParts', 'a']]);
  });
});
