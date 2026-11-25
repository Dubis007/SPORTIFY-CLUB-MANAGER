import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import OverduePortfolioPanel from './OverduePortfolioPanel';
import { paymentService } from '../../services/api/paymentService';
import { memberCreditService } from '../../services/api/memberCreditService';
import type { OverdueMembershipDetail, OverduePortfolioItem } from '../../models';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

vi.mock('../../services/api/paymentService', () => ({
  paymentService: {
    getOverduePortfolio: vi.fn(),
    authorizeOverdueTraining: vi.fn(),
  },
}));

vi.mock('../../services/api/memberCreditService', () => ({
  memberCreditService: { get: vi.fn(), apply: vi.fn() },
}));

describe('OverduePortfolioPanel — Cartera en Mora Acumulable y Autorización de Entrenamiento', () => {
  const membershipDebt: OverdueMembershipDetail = {
    membresiaId: 2,
    plan: 'Plan Club',
    estado: 'VENCIDA',
    fechaFin: '2026-09-15T00:00:00',
    cuotasPorPagar: 0,
    porPagarCOP: 0,
    cuotasVencidas: 2,
    deudaCOP: 180000,
    periodoDesde: '2026-08-17T00:00:00',
    periodoHasta: '2026-09-15T00:00:00',
    fechaLimitePago: '2026-10-15T00:00:00',
    valorCuotaCOP: 120000,
    abonadoCuotaCOP: 60000,
    abonosPendientesCOP: 0,
    saldoCuotaCOP: 60000,
    fechaCorteMora: '2026-11-20T00:00:00',
    moraCongelada: false,
    admitePagos: true,
  };

  const overdueItem: OverduePortfolioItem = {
    usuarioId: 4,
    nombreCompleto: 'Mario Deudor',
    tipoDocumento: 'CC',
    numeroDocumento: '10102020',
    modalidad: 'CLUB',
    categoria: 'JUVENIL',
    membresiaId: 2,
    estadoMembresia: 'VENCIDA',
    fechaFinMembresia: '2026-09-15T00:00:00',
    cuotasPorPagar: 0,
    porPagarCOP: 0,
    fechaLimitePago: '2026-10-15T00:00:00',
    mesesEnMora: 2,
    totalLiquidadoSinRecargosCOP: 240000,
    totalAbonadoAprobadoCOP: 60000,
    deudaAcumuladaCOP: 180000,
    autorizadoEntrenarEnMora: false,
    valorCuotaCOP: 120000,
    saldoCuotaCOP: 60000,
    saldoFavorCOP: 0,
    tieneMovimientosSaldoFavor: false,
    membresias: [membershipDebt],
  };

  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([overdueItem]);
  });

  it('muestra la deuda acumulada sin recargos y permite autorizar al deportista a seguir entrenando en mora', async () => {
    vi.mocked(paymentService.authorizeOverdueTraining).mockResolvedValue({
      ...overdueItem,
      autorizadoEntrenarEnMora: true,
    });

    render(<OverduePortfolioPanel />);

    expect(await screen.findByText('Mario Deudor')).toBeInTheDocument();
    // Con el teclado se llega a la tabla con Tab y se desplaza con las flechas
    expect(screen.getByRole('region', { name: 'Cartera en mora por deportista' })).toHaveAttribute('tabindex', '0');
    // La mora se cuenta en cuotas del plan, no en meses calendario
    expect(screen.getByRole('columnheader', { name: 'Cuotas Vencidas' })).toBeInTheDocument();
    expect(screen.getByText('2 cuotas')).toBeInTheDocument();
    expect(screen.queryByText(/deuda congelada/)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Autorizar entrenar en mora/i }));

    await waitFor(() => {
      expect(paymentService.authorizeOverdueTraining).toHaveBeenCalledWith(4, true);
    });
    expect(await screen.findByText(/Autorizado \(QR Activo\)/i)).toBeInTheDocument();
  });

  it('muestra lo que se paga a tiempo y su fecha límite', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      {
        ...overdueItem,
        cuotasPorPagar: 1,
        porPagarCOP: 120000,
        fechaLimitePago: '2026-12-15T00:00:00',
        mesesEnMora: 0,
        deudaAcumuladaCOP: 0,
      },
    ]);

    render(<OverduePortfolioPanel />);

    const row = (await screen.findByRole('rowheader', { name: /Mario Deudor/ })).closest('tr')!;
    expect(within(row).getByText('Hasta el 15/12/2026')).toBeInTheDocument();
    expect(screen.getByText('Por Pagar a Tiempo:').parentElement).toHaveTextContent(/120\.000/);
  });

  it('abre el saldo a favor y refresca la cartera al aplicarlo', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      { ...overdueItem, saldoFavorCOP: 50000, tieneMovimientosSaldoFavor: true },
    ]);
    const credit = {
      usuarioId: 4,
      nombreCompleto: 'Mario Deudor',
      saldoFavorCOP: 50000,
      aplicableCOP: 50000,
      plan: 'Plan Club',
      periodoDesde: '2026-08-17T00:00:00',
      periodoHasta: '2026-09-15T00:00:00',
      saldoCuotaCOP: 60000,
      movimientos: [],
    };
    vi.mocked(memberCreditService.get).mockResolvedValue(credit);
    vi.mocked(memberCreditService.apply).mockResolvedValue({ ...credit, saldoFavorCOP: 0, aplicableCOP: 0 });

    render(<OverduePortfolioPanel />);

    const row = (await screen.findByRole('rowheader', { name: /Mario Deudor/ })).closest('tr')!;
    fireEvent.click(within(row).getByRole('button', { name: 'Ver el saldo a favor de Mario Deudor' }));
    const dialog = await screen.findByRole('dialog', { name: 'Saldo a favor · Mario Deudor' });
    fireEvent.click(within(dialog).getByRole('button', { name: /Aplicar \$\s?50\.000 a la cuota/ }));

    await waitFor(() => expect(paymentService.getOverduePortfolio).toHaveBeenCalledTimes(2));
    expect(memberCreditService.apply).toHaveBeenCalledWith(4);
  });

  it('no ofrece el saldo a favor de quien nunca lo tuvo', async () => {
    render(<OverduePortfolioPanel />);

    expect(await screen.findByRole('columnheader', { name: 'Saldo a Favor' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /saldo a favor/ })).not.toBeInTheDocument();
  });

  it('señala la deuda congelada de una membresía cancelada o reemplazada', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      {
        ...overdueItem,
        membresias: [{ ...membershipDebt, estado: 'SUSPENDIDA', moraCongelada: true, fechaCorteMora: '2026-10-20T00:00:00' }],
      },
    ]);

    render(<OverduePortfolioPanel />);

    expect(
      await screen.findByText('Incluye la deuda congelada de una membresía cancelada o reemplazada.')
    ).toBeInTheDocument();
  });
});
