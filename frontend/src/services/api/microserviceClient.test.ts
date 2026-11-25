import axios from 'axios';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { microserviceClient } from './microserviceClient';

afterEach(() => vi.restoreAllMocks());

describe('microserviceClient.getAnalyticalAggregation', () => {
  it('entrega el informe calculado con los datos de la API', async () => {
    const report = { dataSource: 'CORE_API_LIVE', financialSummary: { approvedRevenue: 1037000 } };
    vi.spyOn(axios, 'post').mockResolvedValue({ data: report });

    expect(await microserviceClient.getAnalyticalAggregation()).toBe(report);
  });

  it('las cifras de ejemplo, o no tener respuesta, son no tener informe', async () => {
    const post = vi.spyOn(axios, 'post').mockResolvedValue({ data: { dataSource: 'ANALYTICAL_CACHE' } });
    expect(await microserviceClient.getAnalyticalAggregation()).toBeNull();

    post.mockRejectedValue(new Error('sin conexión'));
    expect(await microserviceClient.getAnalyticalAggregation()).toBeNull();
  });
});
