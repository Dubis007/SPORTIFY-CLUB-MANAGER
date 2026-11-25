import { fireEvent, render, screen, waitFor } from '@testing-library/react';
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
// jsdom no mide el contenedor de las gráficas, y aquí no se prueban
vi.mock('recharts', () => {
  const Nada = () => null;
  return {
    Bar: Nada,
    BarChart: Nada,
    CartesianGrid: Nada,
    Cell: Nada,
    LabelList: Nada,
    ResponsiveContainer: Nada,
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
