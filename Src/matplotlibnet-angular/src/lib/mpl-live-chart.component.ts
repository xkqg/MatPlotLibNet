// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import { Component, ElementRef, Input, OnChanges, OnInit, OnDestroy, SimpleChanges, ViewChild } from '@angular/core';
import { ChartSubscriptionClient, mountSvg, type MplHub } from '@matplotlibnet/client';

/**
 * Live chart component that receives real-time updates via SignalR.
 * Mirrors MplLiveChart.razor from MatPlotLibNet.Blazor.
 *
 * Usage:
 * <mpl-live-chart [chartId]="'sensor-1'" [hubUrl]="'/charts-hub'" [cssClass]="'live'"></mpl-live-chart>
 */
@Component({
  selector: 'mpl-live-chart',
  template: `
    <div class="mpl-chart mpl-live" [ngClass]="cssClass">
      <div #host></div>
    </div>
  `,
  standalone: true,
  imports: []
})
export class MplLiveChartComponent implements OnInit, OnChanges, OnDestroy {
  @Input() chartId: string = '';
  @Input() hubUrl: string = '/charts-hub';
  @Input() cssClass: string = '';
  @Input() initialSvg: string = '';

  svgContent: string = '';

  @ViewChild('host', { static: true }) host!: ElementRef<HTMLElement>;

  private client = new ChartSubscriptionClient();
  // The chart watched on the client, and whether the component has gone (a connect may still end after it).
  private watched: string | null = null;
  private destroyed = false;

  async ngOnInit(): Promise<void> {
    this.show(this.initialSvg);

    this.client.onSvgUpdated((id, svg) => {
      if (id === this.chartId) {
        this.show(svg);
      }
    });

    // The chart is watched at once: the client joins it on the hub as soon as it is connected.
    this.watched = this.chartId;
    await this.client.subscribe(this.chartId).catch(() => undefined);
    try {
      await this.client.connect(this.hubUrl);
    } catch {
      return;
    }
    if (this.destroyed) return;
    // The chart is mounted again with the connection now there: its script looks for it when it starts.
    this.show(this.svgContent);
  }

  /** The same component given another chart id watches that chart instead. */
  async ngOnChanges(changes: SimpleChanges): Promise<void> {
    const change = changes['chartId'];
    if (!change || change.firstChange || this.watched === null || this.watched === this.chartId) return;
    const old = this.watched;
    this.watched = this.chartId;
    await this.client.unsubscribe(old).catch(() => undefined);
    await this.client.subscribe(this.chartId).catch(() => undefined);
  }

  /** Mounts the markup so that the script inside it runs (a script that arrives through innerHTML never does). */
  private show(svg: string): void {
    this.svgContent = svg;
    mountSvg(this.host.nativeElement, svg, (this.client.hub as MplHub | null) ?? undefined);
  }

  /** Cleaned up however far the connect got: a leave that fails (a connection still starting) still lets the client go. */
  async ngOnDestroy(): Promise<void> {
    this.destroyed = true;
    if (this.watched !== null) await this.client.unsubscribe(this.watched).catch(() => undefined);
    await this.client.dispose();
  }
}
