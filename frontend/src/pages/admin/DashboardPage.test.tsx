import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import DashboardPage from './DashboardPage';
import { apiClient } from '../../services/api/apiClient';
import { dashboardService } from '../../services/api/dashboardService';

const viewModel = vi.hoisted(() => ({
  stats: null as unknown,
  loading: false,
  refreshing: false,
  lastUpdated: null,
  error: null as string | null,
  refresh: () => {},
}));

const getAnalyticalAggregationMock = vi.hoisted(() =>
  vi.fn<(...args: unknown[]) => Promise<unknown>>(async () => null)
);

vi.mock('../../viewmodels/useAdminDashboardViewModel', () => ({
  useAdminDashboardViewModel: () => viewModel,
  REFRESH_INTERVAL_MS: 30_000,
}));
vi.mock('../../services/api/microserviceClient', () => ({
  microserviceClient: { getAnalyticalAggregation: getAnalyticalAggregationMock },
}));
vi.mock('../../services/users/userService', () => ({ userService: { getUpcomingBirthdays: async () => [] } }));
vi.mock('../../services/api/apiClient', () => ({ apiClient: { get: vi.fn() } }));
vi.mock('../../services/api/dashboardService', () => ({
  dashboardService: {
    getStats: vi.fn(),
    getAlertsDetail: vi.fn(),
  },
}));
// jsdom no mide el contenedor de las gráficas; exponemos los puntos de BarChart para verificar las series 12M/6M
vi.mock('recharts', () => {
  const Nada = () => null;
  return {
    Bar: Nada,
    BarChart: ({ data }: { data?: unknown[] }) => (
      <div data-testid="recharts-bar-chart" data-points={JSON.stringify(data ?? [])} />
    ),
    CartesianGrid: Nada,
    Cell: Nada,
    LabelList: Nada,
    ResponsiveContainer: ({ children }: { children?: React.ReactNode }) => <div>{children}</div>,
    Tooltip: Nada,
    XAxis: Nada,
    YAxis: Nada,
  };
});

const STATS = { usuariosActivos: 12, ingresosMesCOP: 500000, pagosPendientes: 0 };
const abrir = () => render(<DashboardPage />, { wrapper: MemoryRouter });

describe('DashboardPage · avisos', () => {
  beforeEach(() => {
    viewModel.stats = null;
    viewModel.error = null;
  });

  it('si la primera carga falla, anuncia el motivo', async () => {
    viewModel.error = 'Servidor ocupado.';
    abrir();

    expect(await screen.findByRole('alert')).toHaveTextContent('Servidor ocupado.');
    expect(screen.getByRole('button', { name: 'Reintentar sincronización' })).toBeInTheDocument();
  });

  it('si después deja de actualizarse, lo anuncia y conserva los últimos datos', async () => {
    viewModel.stats = STATS;
    viewModel.error = 'No se pudieron actualizar las métricas';
    abrir();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'No se pudieron actualizar las métricas. Se muestran los últimos indicadores sincronizados.'
    );
    expect(screen.getByText('Usuarios Activos')).toBeInTheDocument();
  });
});

describe('DashboardPage · reportes', () => {
  beforeEach(() => {
    viewModel.stats = STATS;
    viewModel.error = null;
  });
  afterEach(() => vi.restoreAllMocks());

  it('al descargar un reporte libera el archivo de la memoria', async () => {
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:reporte');
    const liberar = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    const descargar = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    vi.mocked(apiClient.get).mockResolvedValueOnce({ data: 'pdf' });
    abrir();

    fireEvent.click(screen.getByRole('button', { name: 'Reporte Financiero (PDF)' }));

    await waitFor(() => expect(liberar).toHaveBeenCalledWith('blob:reporte'));
    expect(descargar).toHaveBeenCalledTimes(1);
    expect(apiClient.get).toHaveBeenCalledWith('/api/reports/payments/pdf', { responseType: 'blob' });
  });
});

describe('DashboardPage · gráfica Ingresos por mes (12M / 6M)', () => {
  const serie12M = [
    { anio: 2026, mes: 1, totalCOP: 0 },
    { anio: 2026, mes: 2, totalCOP: 100000 },
    { anio: 2026, mes: 3, totalCOP: 0 },
    { anio: 2026, mes: 4, totalCOP: 0 },
    { anio: 2026, mes: 5, totalCOP: 250000 },
    { anio: 2026, mes: 6, totalCOP: 0 },
    { anio: 2026, mes: 7, totalCOP: 0 },
    { anio: 2026, mes: 8, totalCOP: 150000 },
    { anio: 2026, mes: 9, totalCOP: 0 },
    { anio: 2026, mes: 10, totalCOP: 0 },
    { anio: 2026, mes: 11, totalCOP: 300000 },
    { anio: 2026, mes: 12, totalCOP: 200000 },
  ];

  beforeEach(() => {
    viewModel.error = null;
  });

  it('conecta 12M y 6M con los datos reales, conserva los meses en $0 y cuadra el total anual con la suma', () => {
    viewModel.stats = {
      ...STATS,
      ingresosAnualesCOP: 9999999, // Aunque difiera, el total anual cuadra con la suma de los 12 meses (1.000.000)
      ingresosUltimos12Meses: serie12M,
      ingresosPorMes: serie12M.slice(-6),
    };
    abrir();

    // Total anual = 100k + 250k + 150k + 300k + 200k = 1.000.000
    expect(screen.getByText(/Total anual: \$[\s\u00a0]?1\.000\.000/)).toBeInTheDocument();
    expect(screen.getByText(/12M: \$[\s\u00a0]?1\.000\.000/)).toBeInTheDocument();

    const lista12M = screen.getByRole('list', { name: 'Detalle mensual de ingresos aprobados' });
    const items12M = within(lista12M).getAllByRole('listitem');
    expect(items12M).toHaveLength(12);
    expect(items12M[0]).toHaveTextContent(/\$[\s\u00a0]?0/);

    const firstChart = screen.getAllByTestId('recharts-bar-chart')[0];
    const points12M = JSON.parse(firstChart.getAttribute('data-points') ?? '[]');
    expect(points12M).toHaveLength(12);
    expect(points12M[0].total).toBe(0);

    // Cambiar a 6 Meses actualiza la serie y muestra el total 6M (650.000) + total anual (1.000.000)
    fireEvent.click(screen.getByRole('button', { name: '6 Meses' }));
    expect(screen.getByText(/Total 6M: \$[\s\u00a0]?650\.000/)).toBeInTheDocument();
    const items6M = within(
      screen.getByRole('list', { name: 'Detalle mensual de ingresos aprobados' })
    ).getAllByRole('listitem');
    expect(items6M).toHaveLength(6);
    expect(items6M[0]).toHaveTextContent(/\$[\s\u00a0]?0/);
  });

  it('muestra estado vacío claro y los meses en $0 cuando no hay pagos aprobados en el periodo', () => {
    const mesesEnCero = serie12M.map((m) => ({ ...m, totalCOP: 0 }));
    viewModel.stats = {
      ...STATS,
      ingresosMesCOP: 0,
      ingresosAnualesCOP: 0,
      ingresosUltimos12Meses: mesesEnCero,
      ingresosPorMes: mesesEnCero.slice(-6),
    };
    abrir();

    const empty = screen.getByTestId('revenue-empty-state');
    expect(empty).toHaveTextContent('No hay pagos aprobados en este periodo');
    expect(within(empty).getAllByRole('listitem')).toHaveLength(12);
    expect(within(empty).getAllByRole('listitem')[0]).toHaveTextContent(/\$[\s\u00a0]?0/);

    fireEvent.click(screen.getByRole('button', { name: '6 Meses' }));
    expect(within(screen.getByTestId('revenue-empty-state')).getAllByRole('listitem')).toHaveLength(6);
  });
});

describe('DashboardPage · alertas operativas accionables y panel desplegable', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    viewModel.error = null;
    viewModel.stats = {
      ...STATS,
      alertasAccionables: {
        miembrosSinAsistencia21Dias: 2,
        membresiasPorVencer7Dias: 1,
        deportistasEnMora: 3,
        pagosPendientesRevision: 4,
        totalAlertas: 10,
      },
    };
  });

  it('muestra conteos reales, enlaces prefiltrados y despliega el detalle del backend debajo de las tarjetas', async () => {
    vi.mocked(dashboardService.getAlertsDetail).mockResolvedValueOnce({
      generadoEn: '2026-12-02T10:00:00',
      tipoFiltro: 'en-mora',
      resumen: {
        miembrosSinAsistencia21Dias: 2,
        membresiasPorVencer7Dias: 1,
        deportistasEnMora: 3,
        pagosPendientesRevision: 4,
        totalAlertas: 10,
      },
      sinAsistencia21Dias: [],
      cuotasPorVencer7Dias: [],
      deportistasEnMora: [
        {
          usuarioId: 14,
          nombreCompleto: 'Camilo Torres',
          cuotasVencidas: 2,
          deudaAcumuladaCOP: 240000,
          autorizadoEntrenarEnMora: false,
        },
      ],
      pagosPendientesRevision: [],
    });

    abrir();

    expect(screen.getByRole('link', { name: /Revisar asistencias/i })).toHaveAttribute('href', '/admin/trainings');
    expect(screen.getByRole('link', { name: /Ver cuotas por vencer/i })).toHaveAttribute(
      'href',
      '/admin/payments?tab=mora&vista=por-vencer'
    );
    expect(screen.getByRole('link', { name: /Gestionar cartera/i })).toHaveAttribute(
      'href',
      '/admin/payments?tab=mora&vista=en-mora'
    );
    expect(screen.getByRole('link', { name: /Auditar pagos/i })).toHaveAttribute(
      'href',
      '/admin/payments?tab=pagos&estado=PENDIENTE'
    );

    const btnMora = screen.getByRole('button', { name: /Ver detalle de cartera en mora/i });
    expect(btnMora).toHaveAttribute('aria-expanded', 'false');
    fireEvent.click(btnMora);

    await waitFor(() => expect(dashboardService.getAlertsDetail).toHaveBeenCalledWith('en-mora'));
    expect(btnMora).toHaveAttribute('aria-expanded', 'true');
    const panel = await screen.findByTestId('dashboard-alert-detail-panel');
    expect(panel).toHaveTextContent('Camilo Torres');
    expect(panel).toHaveTextContent('2 cuotas vencidas');
    expect(panel).toHaveTextContent(/240\.000/);

    // Cerrar el panel desplegable
    fireEvent.click(screen.getByRole('button', { name: 'Cerrar panel de detalle de alerta' }));
    expect(screen.queryByTestId('dashboard-alert-detail-panel')).not.toBeInTheDocument();
  });
});

describe('DashboardPage · analítica real de Microservicio 2 (:5102)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    viewModel.error = null;
    viewModel.stats = { ...STATS, ingresosMesCOP: 500000 };
  });

  it('muestra la analítica real sin textos de relleno ni ID técnico del reporte', async () => {
    getAnalyticalAggregationMock.mockResolvedValueOnce({
      reportId: 'RPT-999999',
      generatedAt: '2026-12-02T10:00:00Z',
      dataSource: 'CORE_API_LIVE',
      financialSummary: {
        currency: 'COP',
        approvedRevenue: 820000,
        pendingPaymentsCount: 1,
        rejectedPaymentsCount: 0,
        estimatedPendingRevenue: 120000,
        projectedMonthlyRevenue: 940000,
        collectionEfficiencyPct: 87.2,
      },
      membershipSummary: {
        totalMemberships: 10,
        activeCount: 9,
        expiredCount: 1,
        pendingCount: 0,
        retentionRatePct: 90,
      },
      sportsOperations: {
        scheduledTrainings: 4,
        activeCompetitions: 2,
        averageAttendancePct: 78.5,
      },
      monthlySeries: [],
      questPdfMetadata: {
        documentTitle: 'Informe',
        issuer: 'MS2',
        readyForQuestPdf: true,
      },
    });

    abrir();

    expect(await screen.findByText('Sincronizado')).toBeInTheDocument();
    expect(screen.getByText(/940\.000/)).toBeInTheDocument();
    expect(screen.getByText('87.2%')).toBeInTheDocument();
    expect(screen.getByText('78.5%')).toBeInTheDocument();
    expect(screen.queryByText(/LIVE SYNC/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/STANDBY/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/RPT-999999/)).not.toBeInTheDocument();
    expect(screen.queryByText(/ID Reporte/i)).not.toBeInTheDocument();
  });

  it('si MS2 no responde muestra Sin conexión con la analítica y no inventa la proyección copiando ingresos del mes', async () => {
    getAnalyticalAggregationMock.mockResolvedValueOnce(null);
    viewModel.stats = { ...STATS, ingresosMesCOP: 777000 };
    abrir();

    expect(await screen.findByText('Sin conexión con la analítica')).toBeInTheDocument();
    expect(screen.getAllByText('Sin datos')).toHaveLength(3);
    expect(screen.queryByText(/LIVE SYNC|STANDBY/i)).not.toBeInTheDocument();
    // La proyección no copia los $777.000 de ingresosMesCOP
    const proyeccionCard = screen.getByText('Proyección Cierre Mensual').closest('div')!;
    expect(proyeccionCard).toHaveTextContent('Sin datos');
    expect(proyeccionCard).not.toHaveTextContent(/777\.000/);
  });
});
