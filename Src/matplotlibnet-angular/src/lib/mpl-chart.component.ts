// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import { Component, Input, OnChanges, OnDestroy, SimpleChanges, ElementRef, ViewChild } from '@angular/core';
import type { Subscription } from 'rxjs';
import { ChartService } from './chart.service';
import { mountSvg } from '@matplotlibnet/client';

/**
 * Static chart component that fetches SVG from a MatPlotLibNet endpoint and renders it inline.
 * Mirrors MplChart.razor from MatPlotLibNet.Blazor.
 *
 * Usage:
 * <mpl-chart [chartUrl]="'/api/chart.svg'" [cssClass]="'my-chart'"></mpl-chart>
 */
@Component({
  selector: 'mpl-chart',
  template: `
    <div class="mpl-chart" [ngClass]="cssClass" #container>
      <div #host></div>
    </div>
  `,
  standalone: true,
  imports: []
})
export class MplChartComponent implements OnChanges, OnDestroy {
  @Input() chartUrl: string = '';
  @Input() cssClass: string = '';

  svgContent: string = '';

  @ViewChild('container') container!: ElementRef;

  @ViewChild('host', { static: true }) host!: ElementRef<HTMLElement>;

  // The one load under way: a new address drops the one before, so a slower, older answer never shows over a newer one.
  private load: Subscription | null = null;

  constructor(private chartService: ChartService) {}

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['chartUrl'] && this.chartUrl) {
      this.load?.unsubscribe();
      this.load = this.chartService.getSvg(this.chartUrl).subscribe({
        next: svg => {
          this.svgContent = svg;
          // Mounted so that the scripts of an interactive chart run (a script that arrives through innerHTML never does).
          mountSvg(this.host.nativeElement, svg);
        },
        error: err => console.error('Failed to load chart:', err)
      });
    }
  }

  /** A load still under way when the component goes shows nothing. */
  ngOnDestroy(): void {
    this.load?.unsubscribe();
    this.load = null;
  }
}
