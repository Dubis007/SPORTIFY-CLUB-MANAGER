import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { encode } from 'uqr';
import VirtualCarnetCard from './VirtualCarnetCard';
import { buildCarnetVerifyUrl, qrModulesToPath } from '../../utils/carnetQr';
import PublicCarnetVerifyPage from '../../pages/common/PublicCarnetVerifyPage';
import AlertsPopoverButton from '../alerts/AlertsPopoverButton';

const ALERTS_PANEL_ID = 'inapp-alerts-panel';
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

    // QR real con la URL de verificación; el nombre accesible ya no lee el token completo
    const qr = screen.getByRole('img', { name: 'Código QR para verificar el carnet de Mario Patinador' });
    expect(qr.getAttribute('aria-label')).not.toContain('UUID-TOKEN-9999-ABCD');
    const expected = encode(buildCarnetVerifyUrl('UUID-TOKEN-9999-ABCD'), { ecc: 'M', border: 4 });
    expect(qr.getAttribute('viewBox')).toBe(`0 0 ${expected.size} ${expected.size}`);
    expect(qr.querySelector('path')?.getAttribute('d')).toBe(qrModulesToPath(expected.data));
  });

  it('el QR del carnet usa la página pública de verificación y un tamaño que los lectores aceptan', () => {
    const url = buildCarnetVerifyUrl('a'.repeat(64), 'https://sportify.example');
    expect(url).toBe(`https://sportify.example/carnet/verify/${'a'.repeat(64)}`);

    const qr = encode(url, { ecc: 'M', border: 4 });
    // Versión 1 = 21 módulos; cada versión suma 4. Con 4 de margen por lado:
    expect((qr.size - 8 - 17) % 4).toBe(0);
    expect(qr.version).toBeGreaterThanOrEqual(1);
    expect(qr.version).toBeLessThanOrEqual(10);
    // Patrones de posición en tres esquinas (fila superior del patrón superior izquierdo)
    expect(qr.data[4].slice(4, 11).every(Boolean)).toBe(true);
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
          tipo: 'CUOTA_POR_PAGAR_7_DIAS',
          severidad: 'WARNING',
          usuarioId: 4,
          nombreUsuario: 'Mario Patinador',
          titulo: 'Mensualidad por pagar',
          mensaje: 'La cuota de Mario Patinador (Plan Club) se paga hasta el 15/12/2026.',
          esToastDirecto: false,
        },
      ],
      alertasCarteraEnMora: [],
      alertasCumpleanosCalendario7Dias: [],
    });

    render(<AlertsPopoverButton />);

    const badge = await screen.findByTestId('inapp-alerts-badge');
    expect(badge).toHaveTextContent('2');

    // La campana abre un popover nativo: el navegador lo muestra, lo cierra con Esc/clic fuera y expone aria-expanded
    const bell = screen.getByRole('button', { name: 'Alertas in-app: 2 pendientes' });
    expect(bell).toHaveAttribute('popovertarget', ALERTS_PANEL_ID);
    const panel = document.getElementById(ALERTS_PANEL_ID)!;
    expect(panel.tagName).toBe('DIALOG');
    expect(panel).toHaveAttribute('popover', 'auto');
    expect(panel).toHaveAttribute('aria-labelledby', 'inapp-alerts-title');
    expect(screen.getByRole('button', { name: 'Cerrar panel de alertas', hidden: true })).toHaveAttribute(
      'popovertargetaction',
      'hide'
    );

    expect(screen.getByText('Mensualidad por pagar')).toBeInTheDocument();
    expect(screen.getByText('Documento Provisional Detectado')).toBeInTheDocument();
  });
});
