import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import MemberCreditDialog from './MemberCreditDialog';
import { memberCreditService } from '../../services/api/memberCreditService';
import type { MemberCredit } from '../../models';

vi.mock('../../services/api/memberCreditService', () => ({
  memberCreditService: { get: vi.fn(), apply: vi.fn() },
}));

const credit: MemberCredit = {
  usuarioId: 4,
  nombreCompleto: 'Mario Miembro',
  saldoFavorCOP: 50000,
  aplicableCOP: 20000,
  plan: 'Plan Premium',
  periodoDesde: '2026-10-25T00:00:00',
  periodoHasta: '2026-11-23T00:00:00',
  saldoCuotaCOP: 20000,
  movimientos: [
    {
      id: 1,
      tipo: 'GENERADO',
      montoCOP: 50000,
      detalle: 'Pago #8: sobró de la cuota del 25/09/2026 al 24/10/2026',
      fecha: '2026-11-20T10:00:00',
    },
  ],
};

const renderDialog = () => {
  const onApplied = vi.fn();
  const onClose = vi.fn();
  render(<MemberCreditDialog usuarioId={4} onApplied={onApplied} onClose={onClose} />);
  return { onApplied, onClose };
};

describe('MemberCreditDialog — saldo a favor de un deportista', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(memberCreditService.get).mockResolvedValue(credit);
  });

  it('muestra en un <dialog> nativo el saldo, la cuota más antigua y los movimientos', async () => {
    renderDialog();

    const dialog = await screen.findByRole('dialog', { name: 'Saldo a favor · Mario Miembro' });
    expect(dialog.tagName).toBe('DIALOG');
    expect(dialog).not.toHaveAttribute('aria-modal');
    expect(within(dialog).getByText('Saldo a favor', { selector: 'dt' }).nextElementSibling).toHaveTextContent(/50\.000/);
    expect(within(dialog).getByText('25/10/2026 al 23/11/2026')).toBeInTheDocument();
    expect(within(dialog).getByRole('listitem')).toHaveTextContent(/Entró.*20\/11\/2026 · Pago #8.*\+\$\s?50\.000/);
    // El foco empieza en cerrar: aplicar mueve dinero
    expect(within(dialog).getByRole('button', { name: 'Cerrar el saldo a favor' })).toHaveAttribute('autofocus');
  });

  it('aplica el saldo a la cuota y lo confirma dentro del diálogo', async () => {
    vi.mocked(memberCreditService.apply).mockResolvedValue({
      ...credit,
      saldoFavorCOP: 30000,
      aplicableCOP: 30000,
      movimientos: [
        { id: 2, tipo: 'APLICADO', montoCOP: 20000, detalle: 'Cuota del 25/10/2026 al 23/11/2026', fecha: '2026-11-24T10:00:00' },
        ...credit.movimientos,
      ],
    });
    const { onApplied, onClose } = renderDialog();

    fireEvent.click(await screen.findByRole('button', { name: /Aplicar \$\s?20\.000 a la cuota/ }));

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent(/Se aplicaron \$\s?20\.000 a la cuota/));
    expect(memberCreditService.apply).toHaveBeenCalledWith(4);
    expect(onApplied).toHaveBeenCalledTimes(1);
    expect(onClose).not.toHaveBeenCalled();
    expect(screen.getAllByRole('listitem')[0]).toHaveTextContent(/Se aplicó.*−\$\s?20\.000/);
  });

  it('muestra el motivo si el servidor no lo aplica', async () => {
    vi.mocked(memberCreditService.apply).mockRejectedValue({
      response: { data: { message: 'El deportista no tiene saldo a favor.' } },
    });
    const { onApplied } = renderDialog();

    fireEvent.click(await screen.findByRole('button', { name: /Aplicar/ }));

    expect(await screen.findByRole('alert')).toHaveTextContent('El deportista no tiene saldo a favor.');
    expect(onApplied).not.toHaveBeenCalled();
  });

  it('sin una cuota a la cual aplicarlo, lo explica y no ofrece aplicarlo', async () => {
    vi.mocked(memberCreditService.get).mockResolvedValue({
      ...credit,
      aplicableCOP: 0,
      plan: null,
      periodoDesde: null,
      periodoHasta: null,
      saldoCuotaCOP: 0,
    });
    renderDialog();

    expect(await screen.findByText(/No tiene una cuota a la cual aplicarlo/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Aplicar/ })).not.toBeInTheDocument();
  });

  it('si no se pudo consultar permite reintentar', async () => {
    vi.mocked(memberCreditService.get).mockRejectedValueOnce({ response: { status: 500 } });
    renderDialog();

    expect(await screen.findByRole('alert')).toHaveTextContent('No fue posible consultar el saldo a favor.');
    fireEvent.click(screen.getByRole('button', { name: 'Reintentar' }));

    expect(await screen.findByRole('button', { name: /Aplicar/ })).toBeInTheDocument();
  });

  it('se cierra con el botón', async () => {
    const { onClose } = renderDialog();

    fireEvent.click(await screen.findByRole('button', { name: 'Cerrar' }));

    expect(onClose).toHaveBeenCalled();
  });
});
