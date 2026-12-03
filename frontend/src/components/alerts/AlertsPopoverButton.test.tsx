import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import toast from 'react-hot-toast';
import AlertsPopoverButton from './AlertsPopoverButton';
import { alertsService } from '../../services/api/alertsService';
import type { AlertsPanelResponse } from '../../models';

vi.mock('react-hot-toast', () => ({ default: vi.fn() }));
vi.mock('../../services/api/alertsService', () => ({ alertsService: { getMyAlertsPanel: vi.fn() } }));

const panel: AlertsPanelResponse = {
  rolSolicitante: 'MIEMBRO',
  fechaHoraColombia: '2026-11-24T08:00:00-05:00',
  enVentanaPagoPrimeros15Dias: false,
  enVentanaAlertaTemprana8Al15: false,
  requiereActualizarDocumentoPropio: true,
  toastsInmediatos: [
    {
      tipo: 'ACTUALIZAR_DOCUMENTO_PROVISIONAL',
      severidad: 'WARNING',
      usuarioId: 4,
      nombreUsuario: 'Mario Miembro',
      titulo: 'Actualización de Documento Obligatoria',
      mensaje: 'Tu cuenta registra un documento provisional (PROV-000004). Por favor actualízalo a tu CC o TI definitiva.',
      esToastDirecto: true,
    },
  ],
  alertasVencimiento1Semana: [],
  alertasCarteraEnMora: [],
  alertasCumpleanosCalendario7Dias: [],
};

describe('AlertsPopoverButton · avisos inmediatos', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    sessionStorage.clear();
    vi.mocked(alertsService.getMyAlertsPanel).mockResolvedValue(panel);
  });

  it('muestra el aviso del documento provisional una sola vez aunque la página se vuelva a cargar', async () => {
    const first = render(<AlertsPopoverButton />);
    await waitFor(() => expect(toast).toHaveBeenCalledTimes(1));
    expect(toast).toHaveBeenCalledWith(panel.toastsInmediatos[0].mensaje, expect.objectContaining({ icon: '⚠️' }));
    first.unmount();

    // Una carga completa vuelve a montar la campana dentro de la misma sesión del navegador
    render(<AlertsPopoverButton />);
    await screen.findByRole('button', { name: 'Alertas in-app: 1 pendientes' });
    expect(alertsService.getMyAlertsPanel).toHaveBeenCalledTimes(2);
    expect(toast).toHaveBeenCalledTimes(1);
  });

  it('sin almacenamiento de sesión el aviso se muestra igual', async () => {
    const getItem = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('Almacenamiento bloqueado');
    });
    const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('Almacenamiento bloqueado');
    });

    render(<AlertsPopoverButton />);
    await waitFor(() => expect(toast).toHaveBeenCalledTimes(1));
    await screen.findByRole('button', { name: 'Alertas in-app: 1 pendientes' });

    getItem.mockRestore();
    setItem.mockRestore();
  });

  it('muestra el aviso de documento provisional para ENTRENADOR', async () => {
    vi.mocked(alertsService.getMyAlertsPanel).mockResolvedValue({
      ...panel,
      rolSolicitante: 'ENTRENADOR',
    });

    render(<AlertsPopoverButton />);
    await waitFor(() => expect(toast).toHaveBeenCalledTimes(1));
    expect(await screen.findByTestId('inapp-alerts-badge')).toHaveTextContent('1');
    expect(screen.getByText('Documento Provisional Detectado')).toBeInTheDocument();
  });

  it.each(['ADMIN', 'CONTADOR'])('nunca muestra aviso ni toast de documento provisional para %s', async (rol) => {
    vi.mocked(alertsService.getMyAlertsPanel).mockResolvedValue({
      ...panel,
      rolSolicitante: rol,
      requiereActualizarDocumentoPropio: true,
    });

    render(<AlertsPopoverButton />);
    await waitFor(() => expect(alertsService.getMyAlertsPanel).toHaveBeenCalledTimes(1));
    expect(screen.queryByTestId('inapp-alerts-badge')).not.toBeInTheDocument();
    expect(screen.queryByText('Documento Provisional Detectado')).not.toBeInTheDocument();
    expect(toast).not.toHaveBeenCalled();
  });
});
