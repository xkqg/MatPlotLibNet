// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import { useState, useEffect } from 'react';
import { ChartSubscriptionClient, type MplHub } from '@matplotlibnet/client';

/** Return type for the useMplLiveChart hook. */
export interface UseMplLiveChartResult {
  svgContent: string;
  isConnected: boolean;
  /** The connection the chart's script sends its gestures through, or `null` until connected. */
  hub: MplHub | null;
}

/**
 * React hook that subscribes to real-time chart updates via SignalR.
 *
 * @param chartId - The identifier of the chart to subscribe to.
 * @param hubUrl - The SignalR hub URL (defaults to "/charts-hub").
 * @returns The current SVG content and connection state.
 */
export function useMplLiveChart(chartId: string, hubUrl: string = '/charts-hub'): UseMplLiveChartResult {
  const [svgContent, setSvgContent] = useState('');
  const [isConnected, setIsConnected] = useState(false);
  const [hub, setHub] = useState<MplHub | null>(null);

  useEffect(() => {
    const client = new ChartSubscriptionClient();
    let mounted = true;

    client.onSvgUpdated((id, svg) => {
      if (id === chartId) {
        setSvgContent(svg);
      }
    });

    // The chart is watched at once: the client joins it on the hub as soon as it is connected.
    client.subscribe(chartId).catch(() => undefined);
    client.connect(hubUrl)
      .then(() => {
        if (!mounted) return;
        setIsConnected(client.isConnected);
        setHub(client.hub ?? null);
      })
      .catch(() => undefined);

    // Cleaned up however far the connect got: a leave that fails (a connection still starting) still lets the client go.
    return () => {
      mounted = false;
      setIsConnected(false);
      setHub(null);
      client.unsubscribe(chartId)
        .catch(() => undefined)
        .finally(() => client.dispose());
    };
  }, [chartId, hubUrl]);

  return { svgContent, isConnected, hub };
}
