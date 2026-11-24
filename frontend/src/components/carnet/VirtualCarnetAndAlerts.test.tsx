import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import VirtualCarnetCard from './VirtualCarnetCard';
import PublicCarnetVerifyPage from '../../pages/common/PublicCarnetVerifyPage';
import AlertsPopoverButton from '../alerts/AlertsPopoverButton';
import { carnetService } from '../../services/api/carnetService';
import { alertsService } from '../../services/api/alertsService';

vi.mock('react-hot-toast', () => ({
  default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock('../../services/api/carnetService', () => ({
  carnetService: {
    getMyCarnet: vi.fn(),
    getUserCarnet: vi.fn(),
    uploadMyPhoto: vi.fn(),
    uploadUserPhoto: vi.fn(),
    verifyPublicQr: vi.fn(),
    resolvePhotoUrl: vi.fn(() => 'http://localhost:5000/api/carnet/verify/tok-123/photo'),
  },
}));

vi.mock('../../services/api/alertsService', () => ({
  alertsService: {
    getMyAlertsPanel: vi.fn(),
  },
}));

describe('Carnet Virtual, Verificación Pública QR y Panel de Alertas In-App', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('renderiza el Carnet Virtual del usuario con su estado ACTIVO y código QR', async () => {
    vi.mocked(carnetService.getMyCarnet).mockResolvedValue({
      usuarioId: 4,
      nombreCompleto: 'Mario Patinador',
      rol: 'MIEMBRO',
      modalidad: 'CLUB',
      categoria: 'TRANSICION',
      estadoCarnet: 'ACTIVO',
      motivoEstado: 'Membresía activa al día',
      autorizadoEntrenarEnMora: false,
      tieneFoto: false,
      fotoUrl: null,
      qrToken: 'UUID-TOKEN-9999-ABCD',
      qrVerificationPath: '/api/carnet/verify/UUID-TOKEN-9999-ABCD',
      emitidoEnColombia: '2026-11-23T15:00:00',
    });

    render(
      <MemoryRouter>
        <VirtualCarnetCard />
      </MemoryRouter>
    );

    expect(await screen.findByText('Mario Patinador')).toBeInTheDocument();
    expect(screen.getByText('ACTIVO')).toBeInTheDocument();
    expect(screen.getByText('TRANSICION')).toBeInTheDocument();
    expect(
      screen.getByRole('img', { name: /Código QR de verificación UUID-TOKEN-9999-ABCD/i })
    ).toBeInTheDocument();
  });

  it('muestra la página pública de verificación QR sin sesión con estado ACTIVO y elegibilidad comercial', async () => {
    vi.mocked(carnetService.verifyPublicQr).mockResolvedValue({
      nombreCompleto: 'Mario Patinador',
      rol: 'MIEMBRO',
      modalidad: 'CLUB',
      categoria: 'TRANSICION',
      estadoCarnet: 'ACTIVO',
      aptoBeneficiosComerciales: true,
      tieneFoto: true,
      fotoUrl: '/api/carnet/verify/tok-123/photo',
      verificadoEnColombia: '2026-11-23T15:30:00',
    });

    render(
      <MemoryRouter initialEntries={['/carnet/verify/tok-123']}>
        <Routes>
          <Route path="/carnet/verify/:qrToken" element={<PublicCarnetVerifyPage />} />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByText('ESTADO: ACTIVO')).toBeInTheDocument();
    expect(
      screen.getByText(/Apto para convenios, descuentos comerciales e ingreso deportivo/i)
    ).toBeInTheDocument();
  });

  it('muestra el contador y detalle del Panel Unificado de Alertas In-App (vencimientos, mora y cumpleaños)', async () => {
    vi.mocked(alertsService.getMyAlertsPanel).mockResolvedValue({
      rolSolicitante: 'ADMIN',
      fechaHoraColombia: '2026-11-23T15:00:00',
      enVentanaPagoPrimeros15Dias: false,
      enVentanaAlertaTemprana8Al15: false,
      requiereActualizarDocumentoPropio: true,
      toastsInmediatos: [
        {
          tipo: 'CUMPLEANOS_HOY_TOAST',
          severidad: 'CELEBRATION',
          usuarioId: 4,
          nombreUsuario: 'Mario Patinador',
          titulo: '¡Cumpleaños hoy!',
          mensaje: 'Hoy cumple años Mario Patinador',
          esToastDirecto: true,
        },
      ],
      alertasVencimiento1Semana: [
        {
          tipo: 'MEMBRESIA_POR_VENCER_7_DIAS',
          severidad: 'WARNING',
          usuarioId: 4,
          nombreUsuario: 'Mario Patinador',
          titulo: 'Membresía vence en 5 días',
          mensaje: 'Plan Club próximo a vencer',
          esToastDirecto: false,
        },
      ],
      alertasCarteraEnMora: [],
      alertasCumpleanosCalendario7Dias: [],
    });

    render(<AlertsPopoverButton />);

    const badge = await screen.findByTestId('inapp-alerts-badge');
    expect(badge).toHaveTextContent('2');

    fireEvent.click(screen.getByRole('button', { name: /Abrir panel de alertas in-app/i }));
    expect(screen.getByText('Membresía vence en 5 días')).toBeInTheDocument();
    expect(screen.getByText('Documento Provisional Detectado')).toBeInTheDocument();
  });
});
