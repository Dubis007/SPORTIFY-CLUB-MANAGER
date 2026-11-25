import { describe, it, expect, vi } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import AccountantDashboard from './AccountantDashboard';

const viewModel = vi.hoisted(() => ({
  payments: [] as unknown[],
  summary: { pendientes: 0, totalAprobadoCOP: 0 },
  profile: null,
  options: null,
  loading: false,
  loaded: true,
  error: null,
  filters: {},
  applyFilters: () => {},
  page: 1,
  pageSize: 10,
  totalCount: 0,
  totalPages: 1,
  setPage: () => {},
  changePageSize: () => {},
  approvePayment: async () => null,
  rejectPayment: async () => true,
  registerManualPayment: async () => null,
  downloadReport: () => {},
  getVoucherPreviewUrl: () => '',
  getReceiptPreview: async () => null,
  downloadAttachment: async () => {},
  changePassword: async () => null,
}));

vi.mock('../../viewmodels/useAccountantViewModel', () => ({ useAccountantViewModel: () => viewModel }));
vi.mock('../../services/competitions/competitionService', () => ({
  competitionService: { getAll: () => Promise.resolve([]) },
}));
vi.mock('../../services/api/microserviceClient', () => ({
  microserviceClient: { getAnalyticalAggregation: () => Promise.resolve(null) },
}));
vi.mock('../../components/payments/AttendanceBillingPanel', () => ({ default: () => <p>Panel de liquidación</p> }));
vi.mock('../../components/payments/OverduePortfolioPanel', () => ({ default: () => <p>Panel de cartera en mora</p> }));
vi.mock('../admin/MembershipsPage', () => ({ default: () => null }));
vi.mock('../../components/carnet/VirtualCarnetCard', () => ({ default: () => null }));

const renderAt = (url: string) =>
  render(
    <MemoryRouter initialEntries={[url]}>
      <AccountantDashboard />
    </MemoryRouter>
  );

describe('AccountantDashboard · pagos', () => {
  it('dice qué paga cada uno y por qué se rechazó', () => {
    viewModel.payments = [
      {
        id: 12,
        usuarioId: 4,
        nombreUsuario: 'Mario Miembro',
        tipoPago: 'ABONO_PARCIAL',
        montoCOP: 25000,
        estado: 'RECHAZADO',
        fechaPago: '2026-11-20T08:00:00',
        comentarioRechazo: 'El comprobante no corresponde a esta fecha.',
        tieneComprobante: false,
      },
      {
        id: 13,
        usuarioId: 5,
        nombreUsuario: 'Ana Alarcón',
        tipoPago: 'COMPETENCIA',
        competenciaNombre: 'Torneo Relámpago',
        descripcionConcepto: 'Inscripción a competencia: Torneo Relámpago',
        montoCOP: 50000,
        estado: 'PENDIENTE',
        fechaPago: '2026-11-21T08:00:00',
        tieneComprobante: true,
      },
    ];
    renderAt('/accountant/dashboard?tab=pagos');

    const fila = (id: string) => screen.getByText(id).closest('tr')!;
    expect(fila('#12')).toHaveTextContent('Mario MiembroAbono');
    expect(fila('#12')).toHaveTextContent('Motivo: El comprobante no corresponde a esta fecha.');
    expect(fila('#13')).toHaveTextContent('Competencia · Torneo Relámpago');
    expect(fila('#13')).not.toHaveTextContent('Motivo:');
    viewModel.payments = [];
  });
});

describe('AccountantDashboard · accesos a liquidación y cartera en mora', () => {
  it('anuncia cuál de las dos vistas está abierta, no solo con el color', () => {
    renderAt('/accountant/dashboard?tab=liquidacion');

    expect(screen.getByText('Panel de liquidación')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Liquidación por Asistencias' })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('button', { name: 'Cartera en Mora' })).not.toHaveAttribute('aria-current');

    fireEvent.click(screen.getByRole('button', { name: 'Cartera en Mora' }));

    expect(screen.getByText('Panel de cartera en mora')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Cartera en Mora' })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('button', { name: 'Liquidación por Asistencias' })).not.toHaveAttribute('aria-current');
  });

  it('con otra pestaña abierta ninguno de los dos accesos queda como actual', () => {
    renderAt('/accountant/dashboard?tab=membresias');

    expect(screen.getByRole('button', { name: 'Liquidación por Asistencias' })).not.toHaveAttribute('aria-current');
    expect(screen.getByRole('button', { name: 'Cartera en Mora' })).not.toHaveAttribute('aria-current');
  });
});
