import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import OverduePortfolioPanel from './OverduePortfolioPanel';
import { paymentService } from '../../services/api/paymentService';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

vi.mock('../../services/api/paymentService', () => ({
  paymentService: {
    getOverduePortfolio: vi.fn(),
    authorizeOverdueTraining: vi.fn(),
  },
}));

describe('OverduePortfolioPanel — Cartera en Mora Acumulable y Autorización de Entrenamiento', () => {
  const overdueItem = {
    usuarioId: 4,
    nombreCompleto: 'Mario Deudor',
    tipoDocumento: 'CC',
    numeroDocumento: '10102020',
    modalidad: 'CLUB',
    categoria: 'JUVENIL',
    membresiaId: 2,
    estadoMembresia: 'VENCIDA',
    fechaFinMembresia: '2026-10-15T00:00:00',
    mesesEnMora: 2,
    totalLiquidadoSinRecargosCOP: 240000,
    totalAbonadoAprobadoCOP: 60000,
    deudaAcumuladaCOP: 180000,
    autorizadoEntrenarEnMora: false,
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
    expect(screen.getByText('2 meses')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Autorizar entrenar en mora/i }));

    await waitFor(() => {
      expect(paymentService.authorizeOverdueTraining).toHaveBeenCalledWith(4, true);
    });
    expect(await screen.findByText(/Autorizado \(QR Activo\)/i)).toBeInTheDocument();
  });
});
