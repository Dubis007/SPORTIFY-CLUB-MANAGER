import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import MemberCreditCard from './MemberCreditCard';
import { memberCreditService } from '../../services/api/memberCreditService';

vi.mock('../../services/api/memberCreditService', () => ({
  memberCreditService: { get: vi.fn(), apply: vi.fn() },
}));

const openMovements = () => {
  const details = screen.getByText('Ver movimientos').closest('details')!;
  details.open = true;
  fireEvent(details, new Event('toggle'));
};

describe('MemberCreditCard — saldo a favor en el portal del deportista', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(memberCreditService.get).mockResolvedValue({
      usuarioId: 4,
      nombreCompleto: 'Mario Miembro',
      saldoFavorCOP: 30000,
      aplicableCOP: 30000,
      saldoCuotaCOP: 120000,
      movimientos: [
        { id: 1, tipo: 'GENERADO', montoCOP: 30000, detalle: 'Pago #8', fecha: '2026-11-20T10:00:00' },
      ],
    });
  });

  it('muestra el saldo y pide los movimientos solo al abrirlos', async () => {
    render(<MemberCreditCard usuarioId={4} saldoFavorCOP={30000} />);

    expect(screen.getByRole('region', { name: 'Saldo a favor' })).toHaveTextContent(/\$\s?30\.000/);
    expect(memberCreditService.get).not.toHaveBeenCalled();

    openMovements();

    expect(await screen.findByRole('listitem')).toHaveTextContent(/20\/11\/2026 · Pago #8/);
    expect(memberCreditService.get).toHaveBeenCalledWith(4);
    // Solo administración o contabilidad lo aplican
    expect(screen.queryByRole('button', { name: /Aplicar/ })).not.toBeInTheDocument();
  });

  it('avisa si no se pudieron consultar los movimientos', async () => {
    vi.mocked(memberCreditService.get).mockRejectedValue({ response: { status: 500 } });
    render(<MemberCreditCard usuarioId={4} saldoFavorCOP={30000} />);

    openMovements();

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent(/No fue posible consultar los movimientos/));
  });
});
