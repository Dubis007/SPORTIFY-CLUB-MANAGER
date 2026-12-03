import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import DashboardPage from './DashboardPage';
import { apiClient } from '../../services/api/apiClient';

const viewModel = vi.hoisted(() => ({
  stats: null as unknown,
  loading: false,
  refreshing: false,
  lastUpdated: null,
  error: null as string | null,
  refresh: () => {},
}));

vi.mock('../../viewmodels/useAdminDashboardViewModel', () => ({
  useAdminDashboardViewModel: () => viewModel,
  REFRESH_INTERVAL_MS: 30_000,
}));
vi.mock('../../services/api/microserviceClient', () => ({
  microserviceClient: { getAnalyticalAggregation: async () => null },
}));
vi.mock('../../services/users/userService', () => ({ userService: { getUpcomingBirthdays: async () => [] } }));
vi.mock('../../services/api/apiClient', () => ({ apiClient: { get: vi.fn() } }));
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
