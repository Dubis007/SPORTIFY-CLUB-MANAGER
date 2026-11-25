import { act, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { useSessionKeeper } from './useSessionKeeper';
import { testToken } from '../test/sessionTokens';

const MINUTE = 60_000;

const advance = (milliseconds: number) =>
  act(async () => {
    await vi.advanceTimersByTimeAsync(milliseconds);
  });

const interact = (name = 'pointermove') =>
  act(async () => {
    window.dispatchEvent(new Event(name));
    await vi.advanceTimersByTimeAsync(0);
  });

describe('useSessionKeeper — la sesión de 60 minutos', () => {
  const renew = vi.fn<() => Promise<void>>();
  const onExpired = vi.fn();

  const mount = (token: string | null) =>
    renderHook((props: { token: string | null }) => useSessionKeeper({ ...props, renew, onExpired }), {
      initialProps: { token },
    });

  beforeEach(() => {
    vi.useFakeTimers({ now: new Date('2026-11-25T15:00:00Z') });
    renew.mockReset().mockResolvedValue(undefined);
    onExpired.mockReset();
  });

  afterEach(() => vi.useRealTimers());

  it('a quien la está usando se la renueva en silencio cuando le quedan 10 minutos', async () => {
    const { result, rerender } = mount(testToken());

    await advance(49 * MINUTE);
    await interact();
    expect(renew).not.toHaveBeenCalled();

    await advance(1 * MINUTE);
    expect(renew).toHaveBeenCalledTimes(1);
    expect(result.current.warning).toBeNull();

    // Con el token nuevo empieza otra hora
    rerender({ token: testToken({ id: 'b' }) });
    await interact();
    await advance(49 * MINUTE);
    expect(renew).toHaveBeenCalledTimes(1);
    expect(onExpired).not.toHaveBeenCalled();
  });

  it.each(['pointerdown', 'pointermove', 'keydown', 'scroll', 'focusin'])('%s cuenta como estar usándola', async (name) => {
    mount(testToken());
    await advance(52 * MINUTE);
    expect(renew).not.toHaveBeenCalled();

    await interact(name);
    expect(renew).toHaveBeenCalledTimes(1);
  });

  it('a quien no la usa le avisa 5 minutos antes y la cierra al vencer', async () => {
    const { result } = mount(testToken());
    const expiresAt = Date.now() + 60 * MINUTE;

    await advance(54 * MINUTE + 50_000);
    expect(result.current.warning).toBeNull();

    await advance(10_000);
    expect(result.current.warning).toEqual({ expiresAt, reason: 'idle' });
    expect(renew).not.toHaveBeenCalled();

    await advance(5 * MINUTE);
    expect(onExpired).toHaveBeenCalledTimes(1);
    expect(result.current.warning).toBeNull();

    await advance(30 * MINUTE);
    expect(onExpired).toHaveBeenCalledTimes(1);
  });

  it('con el aviso abierto, moverse no la renueva a escondidas', async () => {
    const { result } = mount(testToken());
    await advance(55 * MINUTE);
    expect(result.current.warning).not.toBeNull();

    await interact();
    await interact('keydown');
    expect(renew).not.toHaveBeenCalled();
    expect(result.current.warning).not.toBeNull();
  });

  it('«seguir conectado» la renueva y cierra el aviso', async () => {
    const { result } = mount(testToken());
    await advance(56 * MINUTE);

    await act(() => result.current.extend());

    expect(renew).toHaveBeenCalledTimes(1);
    expect(result.current.warning).toBeNull();
  });

  it('si no se pudo alargar, el aviso sigue abierto y quien llamó se entera', async () => {
    const { result } = mount(testToken());
    await advance(56 * MINUTE);
    renew.mockRejectedValue(new Error('sin red'));

    await act(async () => {
      await expect(result.current.extend()).rejects.toThrow('sin red');
    });

    expect(result.current.warning).not.toBeNull();
    await advance(4 * MINUTE + 10_000);
    expect(onExpired).toHaveBeenCalledTimes(1);
  });

  it('si cierra el aviso sin alargarla, vuelve en el último minuto', async () => {
    const { result } = mount(testToken({ minutes: 60, limitMinutes: 60 }));
    await advance(56 * MINUTE);
    expect(result.current.warning?.reason).toBe('limit');

    act(() => result.current.dismiss());
    expect(result.current.warning).toBeNull();
    await advance(2 * MINUTE);
    expect(result.current.warning).toBeNull();

    await advance(1 * MINUTE);
    expect(result.current.warning?.reason).toBe('limit');
    act(() => result.current.dismiss());
    await advance(30_000);
    expect(result.current.warning).toBeNull();

    await advance(1 * MINUTE);
    expect(onExpired).toHaveBeenCalledTimes(1);
  });

  it('al llegar al tiempo máximo avisa también a quien la está usando, sin intentar renovarla', async () => {
    const { result } = mount(testToken({ minutes: 20, limitMinutes: 20, lifetimeMinutes: 20 }));
    for (let minute = 0; minute < 14; minute++) {
      await interact();
      await advance(MINUTE);
    }
    expect(result.current.warning).toBeNull();

    await interact();
    await advance(MINUTE);
    expect(result.current.warning?.reason).toBe('limit');
    expect(renew).not.toHaveBeenCalled();
  });

  it('un token anterior, sin tiempo máximo, no se renueva', async () => {
    const { result } = mount(testToken({ minutes: 8, limitMinutes: null }));
    await interact();
    await advance(4 * MINUTE);

    expect(renew).not.toHaveBeenCalled();
    expect(result.current.warning?.reason).toBe('limit');
  });

  it('si la renovación falla reintenta cada 30 segundos y avisa cuando queda poco', async () => {
    renew.mockRejectedValue(new Error('sin red'));
    const { result } = mount(testToken());
    await advance(49 * MINUTE);
    await interact();
    await advance(MINUTE);
    expect(renew).toHaveBeenCalledTimes(1);
    expect(result.current.warning).toBeNull();

    await advance(20_000);
    expect(renew).toHaveBeenCalledTimes(1);
    await advance(10_000);
    expect(renew).toHaveBeenCalledTimes(2);

    await interact();
    await advance(4 * MINUTE + 30_000);
    expect(result.current.warning?.reason).toBe('error');
    const attempts = renew.mock.calls.length;
    await advance(MINUTE);
    expect(renew).toHaveBeenCalledTimes(attempts); // Con el aviso abierto ya no insiste
  });

  it('si la respuesta no cambia el token, no insiste sin parar', async () => {
    mount(testToken({ minutes: 9 }));
    await advance(0);
    expect(renew).toHaveBeenCalledTimes(1);

    await interact();
    await interact('keydown');
    await advance(20_000);
    expect(renew).toHaveBeenCalledTimes(1);
  });

  it('no pide dos renovaciones a la vez', async () => {
    let finish: () => void = () => undefined;
    renew.mockImplementation(() => new Promise((resolve) => (finish = resolve)));
    mount(testToken({ minutes: 9 }));
    await interact();
    await advance(20_000);
    await interact('keydown');
    expect(renew).toHaveBeenCalledTimes(1);
    await act(async () => finish());
  });

  it('al despertar el equipo con la sesión vencida la cierra de una vez', async () => {
    mount(testToken());
    // Los temporizadores no corrieron mientras dormía
    vi.setSystemTime(Date.now() + 3 * 60 * MINUTE);
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'));
    });

    expect(onExpired).toHaveBeenCalledTimes(1);
    expect(renew).not.toHaveBeenCalled();
  });

  it('cuando otra pestaña la renueva se quita el aviso', async () => {
    const { result, rerender } = mount(testToken());
    await advance(56 * MINUTE);
    expect(result.current.warning).not.toBeNull();

    rerender({ token: testToken({ id: 'b' }) });
    expect(result.current.warning).toBeNull();
    await advance(5 * MINUTE);
    expect(onExpired).not.toHaveBeenCalled();
  });

  it('con tokens más cortos los tiempos se reducen en proporción', async () => {
    // 20 minutos: se renueva a los 5 de vencer y se avisa a los 2 y medio
    const { result } = mount(testToken({ minutes: 20, lifetimeMinutes: 20 }));
    await advance(14 * MINUTE);
    await interact();
    expect(renew).not.toHaveBeenCalled();
    await advance(1 * MINUTE);
    expect(renew).toHaveBeenCalledTimes(1);

    await advance(2 * MINUTE);
    expect(result.current.warning).toBeNull();
    await advance(30_000);
    expect(result.current.warning?.reason).toBe('idle');
  });

  it.each([[null], ['token-de-prueba']])('sin una sesión con vencimiento no hace nada: %s', async (token) => {
    const { result } = mount(token);
    await interact();
    await advance(120 * MINUTE);

    expect(result.current.warning).toBeNull();
    expect(renew).not.toHaveBeenCalled();
    expect(onExpired).not.toHaveBeenCalled();
  });

  it('al cerrar la sesión deja de vigilarla', async () => {
    const { rerender } = mount(testToken());
    rerender({ token: null });
    await interact();
    await advance(120 * MINUTE);

    expect(renew).not.toHaveBeenCalled();
    expect(onExpired).not.toHaveBeenCalled();
  });
});
