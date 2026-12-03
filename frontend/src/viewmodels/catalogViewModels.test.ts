import { describe, expect, it, vi } from 'vitest';
import { act, renderHook, waitFor } from '@testing-library/react';
import { usePlansViewModel } from './usePlansViewModel';
import { useLocationsViewModel } from './useLocationsViewModel';
import { planService } from '../services/api/planService';
import { locationService } from '../services/api/locationService';

vi.mock('../services/api/planService', () => ({ planService: { getAll: vi.fn(), delete: vi.fn(), setStatus: vi.fn() } }));
vi.mock('../services/api/locationService', () => ({
  locationService: { getAll: vi.fn(), delete: vi.fn(), setStatus: vi.fn() },
}));

const rechazo = (message: string) => ({ response: { status: 400, data: { message } } });

describe('listas de planes y sedes', () => {
  it('el error de un borrado se quita cuando el siguiente sale bien', async () => {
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

  it('activar o desactivar una sede muestra el motivo si el servidor lo rechaza y devuelve el traslado al desactivar oficial', async () => {
    vi.mocked(locationService.getAll).mockResolvedValue([]);
    vi.mocked(locationService.setStatus)
      .mockRejectedValueOnce(rechazo('No se puede desactivar la última modalidad oficial activa.'))
      .mockResolvedValueOnce({
        id: 1,
        nombre: 'ESCUELA',
        activo: false,
        deportistasTrasladados: 6,
        sedeDestinoId: 2,
        sedeDestinoNombre: 'CLUB',
      });
    const { result } = renderHook(() => useLocationsViewModel());

    let res: unknown;
    await act(async () => { res = await result.current.setLocationStatus(2, false); });
    expect(res).toBe(false);
    expect(result.current.error).toMatch(/última modalidad oficial activa/);

    await act(async () => { res = await result.current.setLocationStatus(1, false); });
    expect(res).toEqual(expect.objectContaining({ deportistasTrasladados: 6, sedeDestinoNombre: 'CLUB' }));
    expect(locationService.setStatus).toHaveBeenLastCalledWith(1, false);
    await waitFor(() => expect(result.current.error).toBeNull());
  });

  it('activar o desactivar un plan muestra el motivo si el servidor lo rechaza', async () => {
    vi.mocked(planService.getAll).mockResolvedValue([]);
    vi.mocked(planService.setStatus)
      .mockRejectedValueOnce(rechazo("No se puede desactivar el plan 'Plan Básico' porque no queda otro plan activo."))
      .mockResolvedValueOnce(undefined);
    const { result } = renderHook(() => usePlansViewModel());

    let ok: boolean | undefined;
    await act(async () => { ok = await result.current.setPlanStatus(1, false); });
    expect(ok).toBe(false);
    expect(result.current.error).toMatch(/no queda otro plan activo/);

    await act(async () => { ok = await result.current.setPlanStatus(2, true); });
    expect(ok).toBe(true);
    expect(planService.setStatus).toHaveBeenLastCalledWith(2, true);
    await waitFor(() => expect(result.current.error).toBeNull());
  });
});
