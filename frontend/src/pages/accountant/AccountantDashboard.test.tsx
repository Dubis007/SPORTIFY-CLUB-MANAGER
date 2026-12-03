import { describe, it, expect, vi } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import AccountantDashboard from './AccountantDashboard';

const viewModel = vi.hoisted(() => ({
  payments: [] as unknown[],
  summary: { pendientes: 0, totalAprobadoCOP: 0, totalPendienteCOP: 0 },
  profile: null,
  options: null as unknown,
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

const getAnalyticalAggregation = vi.hoisted(() => vi.fn<(params: unknown) => Promise<unknown>>(async () => null));

vi.mock('../../viewmodels/useAccountantViewModel', () => ({ useAccountantViewModel: () => viewModel }));
vi.mock('../../services/competitions/competitionService', () => ({
  competitionService: { getAll: () => Promise.resolve([]) },
}));
vi.mock('../../services/api/microserviceClient', () => ({
  microserviceClient: { getAnalyticalAggregation },
}));
vi.mock('../../components/payments/AttendanceBillingPanel', () => ({ default: () => <p>Panel de liquidación</p> }));
vi.mock('../../components/payments/OverduePortfolioPanel', () => ({ default: () => <p>Panel de cartera en mora</p> }));
vi.mock('../admin/MembershipsPage', () => ({
  default: ({ embedded }: { embedded?: boolean }) => <p>{embedded ? 'Membresías dentro del panel' : 'Membresías como página propia'}</p>,
}));
vi.mock('../../components/carnet/VirtualCarnetCard', () => ({ default: () => null }));

const renderAt = (url: string) =>
  render(
    <MemoryRouter initialEntries={[url]}>
      <AccountantDashboard />
    </MemoryRouter>
  );

describe('AccountantDashboard · pagos', () => {
  it('muestra máximo 20 pagos por página', () => {
    renderAt('/accountant/dashboard?tab=pagos');

    const opciones = within(screen.getByLabelText('Filas por página')).getAllByRole('option');
    expect(opciones.map((o) => o.textContent)).toEqual(['10', '20']);
  });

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

  it('los botones de revisión dicen de qué pago y de quién son', () => {
    viewModel.payments = [31, 32].map((id) => ({
      id, nombreUsuario: `Deportista ${id}`, tipoPago: 'ABONO_PARCIAL', montoCOP: 20000, estado: 'PENDIENTE', fechaPago: '2026-11-20T08:00:00',
    }));
    renderAt('/accountant/dashboard?tab=pagos');

    for (const id of [31, 32]) {
      expect(screen.getByRole('button', { name: `Aprobar pago #${id} de Deportista ${id}` })).toHaveTextContent(/^Aprobar$/);
      expect(screen.getByRole('button', { name: `Rechazar pago #${id} de Deportista ${id}` })).toHaveTextContent(/^Rechazar$/);
    }
    viewModel.payments = [];
  });

  it('solo aprueba un pago con comprobante', () => {
    const aprobar = vi.spyOn(viewModel, 'approvePayment');
    viewModel.payments = [41, 42].map((id) => ({
      id, nombreUsuario: 'Ana', montoCOP: 20000, estado: 'PENDIENTE', fechaPago: '2026-11-20T08:00:00', tieneComprobante: id === 42,
    }));
    renderAt('/accountant/dashboard?tab=pagos');

    fireEvent.click(screen.getByRole('button', { name: 'Aprobar pago #41 de Ana' }));
    expect(aprobar).not.toHaveBeenCalled();
    expect(screen.getByText('#41').closest('tr')).toHaveTextContent('Sin comprobante: no se puede aprobar');

    fireEvent.click(screen.getByRole('button', { name: 'Aprobar pago #42 de Ana' }));
    expect(aprobar).toHaveBeenCalledExactlyOnceWith(42);
    aprobar.mockRestore();
    viewModel.payments = [];
  });
});

describe('AccountantDashboard · ingreso manual', () => {
  it('no registra centavos y lo dice junto al monto', async () => {
    const registrar = vi.spyOn(viewModel, 'registerManualPayment');
    viewModel.options = { members: [{ id: 4, nombre: 'Ana', apellido: 'Alarcón' }], memberships: [] };
    renderAt('/accountant/dashboard?tab=manual');
    const monto = screen.getByLabelText('Monto Recibido (COP)');
    const enviar = () => fireEvent.click(screen.getByRole('button', { name: 'Confirmar y Contabilizar Ingreso' }));

    fireEvent.change(screen.getByLabelText('Miembro / Atleta'), { target: { value: '4' } });
    fireEvent.change(monto, { target: { value: '35000.5' } });
    enviar();

    await waitFor(() => expect(monto).toHaveAccessibleDescription('El monto debe ser un valor en pesos, sin centavos'));
    expect(monto).toHaveAttribute('aria-invalid', 'true');
    expect(registrar).not.toHaveBeenCalled();

    fireEvent.change(monto, { target: { value: '35000' } });
    await waitFor(() => expect(monto).not.toHaveAccessibleDescription());
    expect(monto).toHaveAttribute('aria-invalid', 'false');
    enviar();

    await waitFor(() => expect(registrar).toHaveBeenCalledWith(expect.objectContaining({ usuarioId: 4, montoCOP: 35000 })));
    registrar.mockRestore();
    viewModel.options = null;
  });

  it('rechaza montos menores a $1.000 COP y enlaza los errores de miembro y monto con aria-describedby', async () => {
    const registrar = vi.spyOn(viewModel, 'registerManualPayment');
    viewModel.options = { members: [{ id: 4, nombre: 'Ana', apellido: 'Alarcón' }], memberships: [] };
    renderAt('/accountant/dashboard?tab=manual');
    const miembro = screen.getByLabelText('Miembro / Atleta');
    const monto = screen.getByLabelText('Monto Recibido (COP)');

    fireEvent.change(monto, { target: { value: '999' } });
    fireEvent.click(screen.getByRole('button', { name: 'Confirmar y Contabilizar Ingreso' }));

    await waitFor(() => expect(miembro).toHaveAccessibleDescription('Debes seleccionar un miembro'));
    expect(miembro).toHaveAttribute('aria-invalid', 'true');
    expect(monto).toHaveAccessibleDescription('El monto mínimo permitido es $1.000 COP');
    expect(monto).toHaveAttribute('aria-invalid', 'true');
    expect(registrar).not.toHaveBeenCalled();

    registrar.mockRestore();
    viewModel.options = null;
  });
});

describe('AccountantDashboard · rechazo', () => {
  it('el motivo de un rechazo cancelado no queda escrito para el siguiente y usa <dialog> nativo', async () => {
    viewModel.payments = [21, 22].map((id) => ({
      id, nombreUsuario: `Deportista ${id}`, tipoPago: 'ABONO_PARCIAL', montoCOP: 20000, estado: 'PENDIENTE', fechaPago: '2026-11-20T08:00:00',
    }));
    renderAt('/accountant/dashboard?tab=pagos');
    const motivo = () => screen.getByLabelText('Causal de rechazo del comprobante');

    fireEvent.click(screen.getAllByRole('button', { name: /Rechazar/ })[0]);
    const dialog1 = screen.getByRole('dialog', { name: /Rechazar Pago #21/ });
    expect(dialog1.tagName).toBe('DIALOG');
    expect(dialog1).not.toHaveAttribute('aria-modal');
    expect(motivo()).toHaveAttribute('autofocus');
    fireEvent.change(motivo(), { target: { value: 'No corresponde a la fecha' } });
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    fireEvent.click(screen.getAllByRole('button', { name: /Rechazar/ })[1]);

    expect(screen.getByRole('dialog', { name: /Rechazar Pago #22/ })).toBeInTheDocument();
    expect(motivo()).toHaveValue('');
    viewModel.payments = [];
  });
});

describe('AccountantDashboard · totales', () => {
  it('salen de todos los pagos, no de la página que está a la vista', async () => {
    viewModel.summary = { pendientes: 2, totalAprobadoCOP: 1037000, totalPendienteCOP: 63000 };
    viewModel.payments = [{ id: 1, nombreUsuario: 'Ana', montoCOP: 50000, estado: 'APROBADO', fechaPago: '2026-11-20T08:00:00' }];
    getAnalyticalAggregation.mockResolvedValueOnce({ financialSummary: { projectedMonthlyRevenue: 1090550 } });
    renderAt('/accountant/dashboard?tab=analitica');

    expect(await screen.findByText(/1\.090\.550/)).toBeInTheDocument();
    expect(screen.getByText(/1\.037\.000/)).toBeInTheDocument();
    expect(screen.getByText(/63\.000/)).toBeInTheDocument();
    expect(getAnalyticalAggregation).toHaveBeenLastCalledWith({ requestedByRole: 'CONTADOR' });
    viewModel.payments = [];
  });

  it('sin la analítica no inventa cifras', async () => {
    viewModel.summary = { pendientes: 0, totalAprobadoCOP: 0, totalPendienteCOP: 0 };
    renderAt('/accountant/dashboard?tab=analitica');

    expect(await screen.findByText('Sin datos')).toBeInTheDocument();
    expect(screen.getByText('Sin conexión con la analítica')).toBeInTheDocument();
  });

  it('la eficiencia de cobranza es lo aprobado sobre lo recibido', () => {
    viewModel.summary = { pendientes: 1, totalAprobadoCOP: 90000, totalPendienteCOP: 30000 };
    const { unmount } = renderAt('/accountant/dashboard?tab=pagos');
    expect(screen.getByText(/^75\s%$/)).toBeInTheDocument();
    unmount();

    viewModel.summary = { pendientes: 0, totalAprobadoCOP: 0, totalPendienteCOP: 0 };
    renderAt('/accountant/dashboard?tab=pagos');
    expect(screen.getByText('Sin pagos')).toBeInTheDocument();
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

describe('AccountantDashboard · pestaña de membresías', () => {
  it('muestra las membresías bajo el único h1 del panel', () => {
    renderAt('/accountant/dashboard?tab=membresias');

    expect(screen.getByText('Membresías dentro del panel')).toBeInTheDocument();
    expect(screen.getAllByRole('heading', { level: 1 })).toHaveLength(1);
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Panel de Contaduría');
  });
});
