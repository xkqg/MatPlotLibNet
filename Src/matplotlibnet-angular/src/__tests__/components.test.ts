// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import { describe, it, expect, vi, beforeEach } from 'vitest';
import { Subject } from 'rxjs';
import { SimpleChange } from '@angular/core';

const mounted: string[] = [];
const client = {
  subscribe: vi.fn().mockResolvedValue(undefined),
  unsubscribe: vi.fn().mockResolvedValue(undefined),
  connect: vi.fn().mockResolvedValue(undefined),
  dispose: vi.fn().mockResolvedValue(undefined),
  onSvgUpdated: vi.fn(),
  hub: null,
};

vi.mock('@matplotlibnet/client', () => ({
  ChartSubscriptionClient: vi.fn().mockImplementation(() => client),
  mountSvg: (_host: unknown, svg: string) => mounted.push(svg),
}));

const { MplChartComponent } = await import('../lib/mpl-chart.component');
const { MplLiveChartComponent } = await import('../lib/mpl-live-chart.component');

const host = { nativeElement: {} as HTMLElement };

describe('MplChartComponent', () => {
  beforeEach(() => { mounted.length = 0; });

  it('shows the chart of its latest address, whichever answer comes last, and nothing after it is gone', () => {
    const answers: Record<string, Subject<string>> = { '/a.svg': new Subject(), '/b.svg': new Subject() };
    const component = new MplChartComponent({ getSvg: (url: string) => answers[url] } as never);
    component.host = host as never;

    component.chartUrl = '/a.svg';
    component.ngOnChanges({ chartUrl: new SimpleChange(undefined, '/a.svg', true) });
    component.chartUrl = '/b.svg';
    component.ngOnChanges({ chartUrl: new SimpleChange('/a.svg', '/b.svg', false) });
    answers['/b.svg'].next('<svg>b</svg>');
    answers['/a.svg'].next('<svg>a</svg>');   // the slower, older answer
    component.ngOnDestroy();
    answers['/b.svg'].next('<svg>late</svg>');

    expect(mounted).toEqual(['<svg>b</svg>']);
  });
});

describe('MplLiveChartComponent', () => {
  beforeEach(() => { vi.clearAllMocks(); mounted.length = 0; });

  it('follows a chart id that changes: the new chart is watched and the old one left', async () => {
    const component = new MplLiveChartComponent();
    component.host = host as never;
    component.chartId = 'chart-1';
    await component.ngOnInit();

    component.chartId = 'chart-2';
    await component.ngOnChanges({ chartId: new SimpleChange('chart-1', 'chart-2', false) });

    expect(client.subscribe.mock.calls).toEqual([['chart-1'], ['chart-2']]);
    expect(client.unsubscribe).toHaveBeenCalledWith('chart-1');
  });

  it('lets the client go when it is destroyed, also when its leave fails', async () => {
    client.unsubscribe.mockRejectedValueOnce(new Error('not connected'));
    const component = new MplLiveChartComponent();
    component.host = host as never;
    component.chartId = 'chart-1';
    await component.ngOnInit();

    await component.ngOnDestroy();

    expect(client.dispose).toHaveBeenCalled();
  });
});
