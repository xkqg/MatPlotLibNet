// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import { ref, readonly, onMounted, onUnmounted, watch, toValue, type Ref, type MaybeRefOrGetter } from 'vue';
import { ChartSubscriptionClient, type MplHub } from '@matplotlibnet/client';

/** Return type for the useMplLiveChart composable. */
export interface UseMplLiveChartResult {
  svgContent: Readonly<Ref<string>>;
  isConnected: Readonly<Ref<boolean>>;
  /** The connection the chart's script sends its gestures through, or `null` until connected. */
  hub: Readonly<Ref<MplHub | null>>;
}

/**
 * Vue composable that subscribes to real-time chart updates via SignalR.
 *
 * @param chartId - The identifier of the chart to subscribe to: a value, or a ref or getter that the chart follows when it changes.
 * @param hubUrl - The SignalR hub URL (defaults to "/charts-hub").
 * @returns The current SVG content and connection state as readonly refs.
 */
export function useMplLiveChart(chartId: MaybeRefOrGetter<string>, hubUrl: string = '/charts-hub'): UseMplLiveChartResult {
  const svgContent = ref('');
  const isConnected = ref(false);
  const hub = ref<MplHub | null>(null);
  const client = new ChartSubscriptionClient();
  let watched: string | null = null;

  onMounted(async () => {
    client.onSvgUpdated((id, svg) => {
      if (id === toValue(chartId)) {
        svgContent.value = svg;
      }
    });

    // The chart is watched at once: the client joins it on the hub as soon as it is connected.
    watched = toValue(chartId);
    await client.subscribe(watched).catch(() => undefined);
    try {
      await client.connect(hubUrl);
    } catch {
      return;
    }
    isConnected.value = client.isConnected;
    hub.value = (client.hub as MplHub | null) ?? null;
  });

  // The same component given another chart watches that chart instead.
  watch(() => toValue(chartId), async (next) => {
    if (watched === null || next === watched) return;
    const old = watched;
    watched = next;
    await client.unsubscribe(old).catch(() => undefined);
    await client.subscribe(next).catch(() => undefined);
  });

  // Cleaned up however far the connect got: a leave that fails still lets the client go.
  onUnmounted(async () => {
    isConnected.value = false;
    hub.value = null;
    if (watched !== null) await client.unsubscribe(watched).catch(() => undefined);
    await client.dispose();
  });

  return {
    svgContent: readonly(svgContent),
    isConnected: readonly(isConnected),
    hub: readonly(hub) as Readonly<Ref<MplHub | null>>,
  };
}
