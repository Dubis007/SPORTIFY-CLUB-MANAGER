import { describe, expect, it, vi } from 'vitest';
import { act, renderHook, waitFor } from '@testing-library/react';
import { usePlansViewModel } from './usePlansViewModel';
import { useLocationsViewModel } from './useLocationsViewModel';
import { planService } from '../services/api/planService';
import { locationService } from '../services/api/locationService';

vi.mock('../services/api/planService', () => ({ planService: { getAll: vi.fn(), delete: vi.fn() } }));
vi.mock('../services/api/locationService', () => ({ locationService: { getAll: vi.fn(), delete: vi.fn() } }));

const rechazo = (message: string) => ({ response: { status: 400, data: { message } } });

describe('listas de planes y sedes', () => {
  it('el error de una desactivación se quita cuando la siguiente sale bien', async () => {
    vi.mocked(planService.getAll).mockResolvedValue([]);
    vi.mocked(planService.delete).mockRejectedValueOnce(rechazo('Plan en uso.')).mockResolvedValueOnce(undefined);
    const { result } = renderHook(() => usePlansViewModel());

    await act(async () => { await result.current.deletePlan(1); });
    expect(result.current.error).toBe('Plan en uso.');

    await act(async () => { await result.current.deletePlan(2); });
    await waitFor(() => expect(result.current.error).toBeNull());
  });

  it('también en las sedes', async () => {
    vi.mocked(locationService.getAll).mockResolvedValue([]);
    vi.mocked(locationService.delete).mockRejectedValueOnce(rechazo('Sede en uso.')).mockResolvedValueOnce(undefined);
    const { result } = renderHook(() => useLocationsViewModel());

    await act(async () => { await result.current.deleteLocation(3); });
    expect(result.current.error).toBe('Sede en uso.');

    await act(async () => { await result.current.deleteLocation(4); });
    await waitFor(() => expect(result.current.error).toBeNull());
  });
});
