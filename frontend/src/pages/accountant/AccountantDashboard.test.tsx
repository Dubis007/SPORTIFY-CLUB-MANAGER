import { describe, it, expect, vi } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import AccountantDashboard from './AccountantDashboard';

const viewModel = vi.hoisted(() => ({
  payments: [],
  summary: null,
  profile: null,
  options: null,
  loading: false,
  error: null,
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
