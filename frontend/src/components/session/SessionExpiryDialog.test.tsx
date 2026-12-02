import { act, fireEvent, render, screen, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import SessionExpiryDialog from './SessionExpiryDialog';
import type { SessionWarning } from '../../context/useSessionKeeper';

const MINUTE = 60_000;

describe('SessionExpiryDialog — la sesión está por terminar', () => {
  const onExtend = vi.fn<() => Promise<void>>();
  const onDismiss = vi.fn();
  const onLogout = vi.fn();

  const element = (warning: SessionWarning | null) => (
    <SessionExpiryDialog warning={warning} onExtend={onExtend} onDismiss={onDismiss} onLogout={onLogout} />
  );
  const warn = (reason: SessionWarning['reason'], left = 5 * MINUTE): SessionWarning => ({
    reason,
    expiresAt: Date.now() + left,
  });
  const click = (name: string) =>
    act(async () => {
      fireEvent.click(screen.getByRole('button', { name }));
      await vi.advanceTimersByTimeAsync(0);
    });

  beforeEach(() => {
    vi.useFakeTimers({ now: new Date('2026-11-25T15:00:00Z') });
    onExtend.mockReset().mockResolvedValue(undefined);
    onDismiss.mockReset();
    onLogout.mockReset();
  });

  afterEach(() => vi.useRealTimers());

  it('sin aviso el diálogo está cerrado', () => {
    render(element(null));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('se abre en un <dialog> nativo con nombre, explicación y el foco en seguir conectado', () => {
    const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
    const { rerender } = render(element(null));
    rerender(element(warn('idle')));

    const dialog = screen.getByRole('dialog', { name: 'Tu sesión está por terminar' });
    expect(showModal).toHaveBeenCalledTimes(1);
    expect(dialog).not.toHaveAttribute('aria-modal');
    expect(dialog).toHaveAccessibleDescription(/No has usado el sistema.*se cerrará a las 10:05/);
    expect(within(dialog).getByRole('heading', { level: 1 })).toHaveTextContent('Tu sesión está por terminar');
    expect(within(dialog).getByRole('button', { name: 'Seguir conectado' })).toHaveAttribute('autofocus');
    expect(within(dialog).getByRole('button', { name: 'Cerrar sesión' })).not.toHaveAttribute('autofocus');
    showModal.mockRestore();
  });

  it('cuenta el tiempo sin anunciarlo, salvo el último minuto', () => {
    render(element(warn('idle', 2 * MINUTE)));
    const timer = screen.getByRole('timer');
    const alert = screen.getByRole('alert');

    expect(timer).toHaveTextContent(/Tiempo restante: 2 min/);
    expect(timer).not.toHaveAttribute('aria-live');
    expect(alert).toBeEmptyDOMElement();

    act(() => vi.advanceTimersByTime(30_000));
    expect(timer).toHaveTextContent(/1 min.*30 s/);
    expect(alert).toBeEmptyDOMElement();

    act(() => vi.advanceTimersByTime(30_000));
    expect(alert).toHaveTextContent('Queda menos de un minuto de sesión.');

    act(() => vi.advanceTimersByTime(90_000));
    expect(timer).toHaveTextContent('Tiempo restante: 0 segundos');
  });

  it('seguir conectado alarga la sesión una sola vez aunque se pulse varias', async () => {
    let finish: () => void = () => undefined;
    onExtend.mockImplementation(() => new Promise((resolve) => (finish = resolve)));
    const { rerender } = render(element(warn('idle')));

    await click('Seguir conectado');
    // No se deshabilita: perdería el foco
    const button = screen.getByRole('button', { name: 'Renovando…' });
    expect(button).toBeEnabled();
    await click('Renovando…');
    expect(onExtend).toHaveBeenCalledTimes(1);

    await act(async () => finish());
    rerender(element(null));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('si no se pudo, lo dice dentro del diálogo y deja intentar de nuevo', async () => {
    onExtend.mockRejectedValueOnce(new Error('sin red'));
    render(element(warn('idle')));

    await click('Seguir conectado');

    const message = screen.getAllByRole('alert').find((node) => /No se pudo renovar/.test(node.textContent ?? ''));
    expect(message).toHaveTextContent('Error: No se pudo renovar la sesión. Revisa tu conexión e intenta de nuevo.');
    expect(screen.getByRole('dialog')).toBeInTheDocument();

    await click('Seguir conectado');
    expect(onExtend).toHaveBeenCalledTimes(2);
    expect(screen.queryByText(/No se pudo renovar/)).not.toBeInTheDocument();
  });

  it('Esc es seguir conectado: el diálogo no se cierra sin alargar la sesión', async () => {
    render(element(warn('idle')));
    const dialog = screen.getByRole('dialog');

    let notPrevented = true;
    await act(async () => {
      notPrevented = fireEvent(dialog, new Event('cancel', { cancelable: true }));
    });

    expect(notPrevented).toBe(false);
    expect(onExtend).toHaveBeenCalledTimes(1);
    expect(onDismiss).not.toHaveBeenCalled();
  });

  it('si el navegador lo cierra con un segundo Esc, queda cerrado y se informa', () => {
    render(element(warn('idle')));
    act(() => (screen.getByRole('dialog') as HTMLDialogElement).close());

    expect(onDismiss).toHaveBeenCalledTimes(1);
  });

  it('en el tiempo máximo explica por qué y no ofrece alargarla', async () => {
    render(element(warn('limit')));
    const dialog = screen.getByRole('dialog');

    expect(dialog).toHaveAccessibleDescription(/llegó a su tiempo máximo.*Guarda lo que estés haciendo/);
    expect(screen.queryByRole('button', { name: 'Seguir conectado' })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Entendido' })).toHaveAttribute('autofocus');

    expect(fireEvent(dialog, new Event('cancel', { cancelable: true }))).toBe(true);
    await click('Entendido');
    expect(onDismiss).toHaveBeenCalledTimes(1);
    expect(onExtend).not.toHaveBeenCalled();
  });

  it('cuando no se pudo renovar sola, lo explica', () => {
    render(element(warn('error')));
    expect(screen.getByRole('dialog')).toHaveAccessibleDescription(/No fue posible renovar tu sesión.*Revisa tu conexión/);
  });

  it('si la hora acaba en «a. m.» o «p. m.», ese punto cierra la oración y no queda doble', () => {
    for (const reason of ['idle', 'limit', 'error'] as const) {
      const { unmount } = render(element(warn(reason)));
      const dialog = screen.getByRole('dialog');
      expect(dialog).toHaveAccessibleDescription(/a las \d{1,2}:\d{2}\s[ap]\.\sm\.\s\S/);
      expect(dialog).not.toHaveAccessibleDescription(/\.\./);
      unmount();
    }
  });

  it('también deja cerrar la sesión', async () => {
    render(element(warn('idle')));
    await click('Cerrar sesión');

    expect(onLogout).toHaveBeenCalledTimes(1);
    expect(onExtend).not.toHaveBeenCalled();
  });

  it('al volver a abrirse no arrastra el error anterior', async () => {
    onExtend.mockRejectedValueOnce(new Error('sin red'));
    const { rerender } = render(element(warn('idle')));
    await click('Seguir conectado');
    expect(screen.getByText(/No se pudo renovar/)).toBeInTheDocument();

    rerender(element(null));
    rerender(element(warn('idle', MINUTE)));
    expect(screen.queryByText(/No se pudo renovar/)).not.toBeInTheDocument();
  });
});
