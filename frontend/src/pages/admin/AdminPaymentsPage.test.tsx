import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import AdminPaymentsPage from './AdminPaymentsPage';

const viewModel = vi.hoisted(() => ({
  payments: [] as unknown[],
  summary: { pendientes: 0, totalAprobadoCOP: 0, totalPendienteCOP: 0 },
  options: { members: [], memberships: [] },
  filters: {},
  applyFilters: () => {},
  loading: false,
  loaded: true,
  saving: false,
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
  downloadAttachment: async () => true,
  getReceiptPreview: async () => null,
  getVoucherPreviewUrl: async () => null,
  downloadReport: () => {},
}));

vi.mock('../../viewmodels/useAdminPaymentsViewModel', () => ({ useAdminPaymentsViewModel: () => viewModel }));
vi.mock('../../services/competitions/competitionService', () => ({
  competitionService: { getAll: () => Promise.resolve([]) },
}));

describe('AdminPaymentsPage', () => {
  it('muestra máximo 20 pagos por página', () => {
    render(<AdminPaymentsPage />);

    const opciones = within(screen.getByLabelText('Filas por página')).getAllByRole('option');
    expect(opciones.map((o) => o.textContent)).toEqual(['10', '20']);
  });

  it('solo aprueba un pago con comprobante', () => {
    const aprobar = vi.spyOn(viewModel, 'approvePayment');
    viewModel.payments = [41, 42].map((id) => ({
      id, nombreUsuario: 'Ana', montoCOP: 20000, estado: 'PENDIENTE', fechaPago: '2026-11-20T08:00:00', tieneComprobante: id === 42,
    }));
    render(<AdminPaymentsPage />);

    fireEvent.click(screen.getByRole('button', { name: 'Aprobar pago #41 de Ana' }));
    expect(aprobar).not.toHaveBeenCalled();
    expect(screen.getByText('#41').closest('tr')).toHaveTextContent('Sin comprobante: no se puede aprobar');

    fireEvent.click(screen.getByRole('button', { name: 'Aprobar pago #42 de Ana' }));
    expect(aprobar).toHaveBeenCalledExactlyOnceWith(42);
    aprobar.mockRestore();
    viewModel.payments = [];
  });
});
