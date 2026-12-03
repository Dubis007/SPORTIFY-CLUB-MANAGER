import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import AdminPaymentsPage from './AdminPaymentsPage';

const viewModel = vi.hoisted(() => ({
  payments: [] as unknown[],
  summary: { pendientes: 0, totalAprobadoCOP: 0, totalPendienteCOP: 0 },
  options: {
    members: [] as Array<{ id: number; nombre: string; apellido: string }>,
    memberships: [] as unknown[],
  },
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

const useAdminPaymentsViewModelMock = vi.hoisted(() => vi.fn(() => viewModel));

vi.mock('../../viewmodels/useAdminPaymentsViewModel', () => ({
  useAdminPaymentsViewModel: useAdminPaymentsViewModelMock,
}));
vi.mock('../../services/competitions/competitionService', () => ({
  competitionService: { getAll: () => Promise.resolve([]) },
}));
vi.mock('../../components/payments/OverduePortfolioPanel', () => ({
  default: ({ initialView }: { initialView?: string }) => (
    <div data-testid="overdue-portfolio-panel" data-initial-view={initialView ?? 'todos'} />
  ),
}));

const renderPage = (initialRoute = '/admin/payments') =>
  render(
    <MemoryRouter initialEntries={[initialRoute]}>
      <AdminPaymentsPage />
    </MemoryRouter>
  );

describe('AdminPaymentsPage', () => {
  it('muestra máximo 20 pagos por página', () => {
    renderPage();

    const opciones = within(screen.getByLabelText('Filas por página')).getAllByRole('option');
    expect(opciones.map((o) => o.textContent)).toEqual(['10', '20']);
  });

  it('solo aprueba un pago con comprobante', () => {
    const aprobar = vi.spyOn(viewModel, 'approvePayment');
    viewModel.payments = [41, 42].map((id) => ({
      id, nombreUsuario: 'Ana', montoCOP: 20000, estado: 'PENDIENTE', fechaPago: '2026-11-20T08:00:00', tieneComprobante: id === 42,
    }));
    renderPage();

    fireEvent.click(screen.getByRole('button', { name: 'Aprobar pago #41 de Ana' }));
    expect(aprobar).not.toHaveBeenCalled();
    expect(screen.getByText('#41').closest('tr')).toHaveTextContent('Sin comprobante: no se puede aprobar');

    fireEvent.click(screen.getByRole('button', { name: 'Aprobar pago #42 de Ana' }));
    expect(aprobar).toHaveBeenCalledExactlyOnceWith(42);
    aprobar.mockRestore();
    viewModel.payments = [];
  });

  it('el ingreso manual exige mínimo $1.000 COP y enlaza el error al campo con aria-describedby', async () => {
    const registrar = vi.spyOn(viewModel, 'registerManualPayment');
    viewModel.options = { members: [{ id: 4, nombre: 'Ana', apellido: 'Alarcón' }], memberships: [] };
    renderPage();

    fireEvent.click(screen.getByRole('button', { name: /Registrar Ingreso Manual/i }));
    const miembro = screen.getByLabelText('Miembro');
    const monto = screen.getByLabelText('Monto (COP)');

    fireEvent.change(miembro, { target: { value: '4' } });
    fireEvent.change(monto, { target: { value: '500' } });
    fireEvent.click(screen.getByRole('button', { name: 'Registrar Pago en Sistema' }));

    await waitFor(() => expect(monto).toHaveAccessibleDescription(/mínimo permitido es \$1\.000 COP/i));
    expect(monto).toHaveAttribute('aria-invalid', 'true');
    expect(monto).toHaveFocus();
    expect(registrar).not.toHaveBeenCalled();

    fireEvent.change(monto, { target: { value: '1000' } });
    expect(monto).toHaveAttribute('aria-invalid', 'false');
    expect(monto).not.toHaveAccessibleDescription();
    fireEvent.click(screen.getByRole('button', { name: 'Registrar Pago en Sistema' }));

    await waitFor(() => expect(registrar).toHaveBeenCalledWith(expect.objectContaining({ usuarioId: 4, montoCOP: 1000 })));
    registrar.mockRestore();
    viewModel.options = { members: [], memberships: [] };
  });

  it('el modal de rechazo usa <dialog> nativo con autofocus en el motivo y devuelve el foco al cancelar', async () => {
    viewModel.payments = [
      { id: 55, nombreUsuario: 'Ana', montoCOP: 20000, estado: 'PENDIENTE', fechaPago: '2026-11-20T08:00:00', tieneComprobante: true },
    ];
    renderPage();
    const rejectBtn = screen.getByRole('button', { name: 'Rechazar pago #55 de Ana' });
    rejectBtn.focus();
    fireEvent.click(rejectBtn);

    const dialog = screen.getByRole('dialog', { name: /Rechazar Pago #55/ });
    expect(dialog.tagName).toBe('DIALOG');
    expect(dialog).not.toHaveAttribute('aria-modal');
    expect(screen.getByLabelText('Motivo del rechazo del pago')).toHaveAttribute('autofocus');

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancelar' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(rejectBtn).toHaveFocus();
    viewModel.payments = [];
  });

  it('abre la pestaña de cartera prefiltrada desde los parámetros URL de alertas del dashboard', () => {
    renderPage('/admin/payments?tab=mora&vista=en-mora');
    expect(screen.getByTestId('overdue-portfolio-panel')).toHaveAttribute('data-initial-view', 'en-mora');
  });

  it('inicializa el filtro de estado PENDIENTE cuando llega desde la alerta de pagos pendientes', () => {
    useAdminPaymentsViewModelMock.mockClear();
    renderPage('/admin/payments?tab=pagos&estado=PENDIENTE');
    expect(useAdminPaymentsViewModelMock).toHaveBeenCalledWith({ estado: 'PENDIENTE' });
  });
});
