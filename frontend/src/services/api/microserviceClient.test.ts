import axios from 'axios';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { microserviceClient } from './microserviceClient';

beforeEach(() => {
  localStorage.clear();
});

afterEach(() => {
  localStorage.clear();
  vi.restoreAllMocks();
});

describe('microserviceClient.getAnalyticalAggregation', () => {
  it('envía la sesión JWT vigente y entrega el informe calculado con datos reales de la API', async () => {
    localStorage.setItem('token', 'jwt-sesion-activa');
    const report = { dataSource: 'CORE_API_LIVE', financialSummary: { approvedRevenue: 1037000 } };
    const post = vi.spyOn(axios, 'post').mockResolvedValue({ data: report });

    expect(await microserviceClient.getAnalyticalAggregation({ requestedByRole: 'ADMIN' })).toBe(report);
    expect(post).toHaveBeenCalledWith(
      expect.stringMatching(/\/reports\/aggregate$/),
      expect.any(Object),
      expect.objectContaining({
        headers: { Authorization: 'Bearer jwt-sesion-activa' },
      })
    );
  });

  it('sin respuesta, con 401/503 o sin dataSource CORE_API_LIVE devuelve null sin inventar cifras', async () => {
    const post = vi.spyOn(axios, 'post').mockResolvedValue({ data: { dataSource: 'ANALYTICAL_CACHE' } });
    expect(await microserviceClient.getAnalyticalAggregation()).toBeNull();

    post.mockRejectedValue({ response: { status: 401 } });
    expect(await microserviceClient.getAnalyticalAggregation()).toBeNull();

    post.mockRejectedValue(new Error('sin conexión'));
    expect(await microserviceClient.getAnalyticalAggregation()).toBeNull();
  });
});
