// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { of } from 'rxjs';
import { ChartService } from '../lib/chart.service';

describe('ChartService', () => {
  it('asks for the picture as text and the spec as JSON, from the address it is given', () => {
    const asked: { url: string; options?: unknown }[] = [];
    const http = { get: (url: string, options?: unknown) => { asked.push({ url, options }); return of('<svg/>'); } };
    const service = new ChartService(http as never);

    service.getSvg('/api/chart/a.svg').subscribe();
    service.getJson('/api/chart/a').subscribe();

    expect(asked).toEqual([
      { url: '/api/chart/a.svg', options: { responseType: 'text' } },
      { url: '/api/chart/a', options: undefined },
    ]);
  });
});
