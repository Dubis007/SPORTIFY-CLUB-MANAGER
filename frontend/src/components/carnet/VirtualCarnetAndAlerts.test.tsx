import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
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
import type { VirtualCarnet } from '../../models';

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

  it('muestra la página pública de verificación QR sin sesión, en su región principal, con estado ACTIVO y elegibilidad comercial', async () => {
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
    const principal = screen.getByRole('main');
    expect(principal).toContainElement(screen.getByRole('heading', { level: 1, name: 'SPORTIFY CLUB MANAGER' }));
    expect(principal).toContainElement(screen.getByText('ESTADO: ACTIVO'));
  });

  it('muestra CLUB SUSPENDIDO TEMPORALMENTE en la verificación pública QR cuando el club está suspendido en cascada', async () => {
    vi.mocked(carnetService.verifyPublicQr).mockResolvedValue({
      nombreCompleto: 'Camila Pantera',
      rol: 'MIEMBRO',
      modalidad: 'CLUB',
      categoria: 'INFANTIL',
      clubNombre: 'Club Panteras',
      clubSuspendido: true,
      estadoCarnet: 'CLUB_SUSPENDIDO',
      motivoEstado: 'Club suspendido temporalmente por licencia vencida.',
      aptoBeneficiosComerciales: false,
      tieneFoto: false,
      fotoUrl: null,
      verificadoEnColombia: '2026-12-03T16:00:00',
    });

    render(
      <MemoryRouter initialEntries={['/carnet/verify/tok-suspended']}>
        <Routes>
          <Route path="/carnet/verify/:qrToken" element={<PublicCarnetVerifyPage />} />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByText('CLUB SUSPENDIDO TEMPORALMENTE')).toBeInTheDocument();
    expect(screen.getByText('Organización: Club Panteras')).toBeInTheDocument();
    expect(
      screen.getByText('Club suspendido temporalmente por licencia vencida.')
    ).toBeInTheDocument();
  });

  it('muestra el contador y detalle del Panel Unificado de Alertas In-App (vencimientos, mora y cumpleaños)', async () => {
    vi.mocked(alertsService.getMyAlertsPanel).mockResolvedValue({
      rolSolicitante: 'ENTRENADOR',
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

describe('Carnet Virtual — el código QR siempre es el vigente', () => {
  const carnet = (overrides: Partial<VirtualCarnet> = {}): VirtualCarnet => ({
    usuarioId: 4,
    nombreCompleto: 'Mario Patinador',
    rol: 'MIEMBRO',
    modalidad: 'CLUB',
    categoria: 'TRANSICION',
    estadoCarnet: 'ACTIVO',
    motivoEstado: 'Membresía activa y al día',
    autorizadoEntrenarEnMora: false,
    tieneFoto: false,
    fotoUrl: null,
    qrToken: 'codigo-uno-0000',
    qrVerificationPath: '/api/carnet/verify/codigo-uno-0000',
    emitidoEnColombia: '2026-11-25T10:00:00',
    ...overrides,
  });
  const card = (targetUserId?: number) => (
    <MemoryRouter>
      <VirtualCarnetCard targetUserId={targetUserId} />
    </MemoryRouter>
  );
  const pending = () => {
    let resolve: (value: VirtualCarnet) => void = () => undefined;
    const promise = new Promise<VirtualCarnet>((r) => (resolve = r));
    return { promise, resolve };
  };
  const comeBack = () =>
    act(async () => {
      document.dispatchEvent(new Event('visibilitychange'));
    });

  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(carnetService.getMyCarnet).mockReset();
    vi.mocked(carnetService.getUserCarnet).mockReset();
  });

  it('al volver a la pestaña muestra los datos y el código que haya en ese momento', async () => {
    vi.mocked(carnetService.getMyCarnet).mockResolvedValueOnce(carnet());
    render(card());
    expect(await screen.findByText(/codigo-uno-0/)).toBeInTheDocument();

    vi.mocked(carnetService.getMyCarnet).mockResolvedValueOnce(
      carnet({ nombreCompleto: 'Mario Andrés Patinador', qrToken: 'codigo-dos-0000' })
    );
    await comeBack();

    expect(screen.getByText('Mario Andrés Patinador')).toBeInTheDocument();
    expect(screen.getByText(/codigo-dos-0/)).toBeInTheDocument();
    expect(screen.queryByText(/codigo-uno-0/)).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Probar escaneo QR' })).toHaveAttribute('href', '/carnet/verify/codigo-dos-0000');
  });

  it('avisa que el código anterior deja de servir', async () => {
    vi.mocked(carnetService.getMyCarnet).mockResolvedValue(carnet());
    render(card());

    expect(await screen.findByText('Si cambian tus datos o tu foto se genera otro código y este deja de servir.')).toBeInTheDocument();
  });

  it('una respuesta que llega tarde no reemplaza al código más reciente', async () => {
    const slow = pending();
    vi.mocked(carnetService.getMyCarnet).mockReturnValueOnce(slow.promise);
    vi.mocked(carnetService.getMyCarnet).mockResolvedValueOnce(carnet({ qrToken: 'codigo-dos-0000' }));
    render(card());
    await comeBack();
    expect(screen.getByText(/codigo-dos-0/)).toBeInTheDocument();

    await act(async () => slow.resolve(carnet()));
    expect(screen.getByText(/codigo-dos-0/)).toBeInTheDocument();
  });

  it('ni reemplaza al de la foto que se acaba de subir', async () => {
    vi.mocked(carnetService.getMyCarnet).mockResolvedValueOnce(carnet());
    render(card());
    await screen.findByText(/codigo-uno-0/);

    const upload = pending();
    const slow = pending();
    vi.mocked(carnetService.uploadMyPhoto).mockReturnValueOnce(upload.promise);
    vi.mocked(carnetService.getMyCarnet).mockReturnValueOnce(slow.promise);
    fireEvent.change(screen.getByLabelText('Subir / Cambiar Foto'), {
      target: { files: [new File(['x'], 'foto.png', { type: 'image/png' })] },
    });
    await comeBack();
    await act(async () => upload.resolve(carnet({ tieneFoto: true, qrToken: 'codigo-foto-000' })));
    await act(async () => slow.resolve(carnet()));

    expect(screen.getByText(/codigo-foto-/)).toBeInTheDocument();
  });

  it('si no se puede consultar lo dice y deja intentar de nuevo, sin mostrar el carnet de otra persona', async () => {
    vi.mocked(carnetService.getUserCarnet).mockResolvedValueOnce(carnet());
    const { rerender } = render(card(4));
    expect(await screen.findByText('Mario Patinador')).toBeInTheDocument();

    vi.mocked(carnetService.getUserCarnet).mockRejectedValueOnce(new Error('404'));
    rerender(card(99));
    expect(await screen.findByRole('alert')).toHaveTextContent('No fue posible cargar el carnet.');
    expect(screen.queryByText('Mario Patinador')).not.toBeInTheDocument();

    vi.mocked(carnetService.getUserCarnet).mockResolvedValueOnce(carnet({ usuarioId: 99, nombreCompleto: 'Nadia Nueva' }));
    fireEvent.click(screen.getByRole('button', { name: 'Intentar de nuevo' }));
    await waitFor(() => expect(screen.getByText('Nadia Nueva')).toBeInTheDocument());
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('un fallo al refrescar conserva el carnet que ya se estaba viendo', async () => {
    vi.mocked(carnetService.getMyCarnet).mockResolvedValueOnce(carnet());
    render(card());
    await screen.findByText('Mario Patinador');

    vi.mocked(carnetService.getMyCarnet).mockRejectedValueOnce(new Error('sin red'));
    await comeBack();

    expect(screen.getByText('Mario Patinador')).toBeInTheDocument();
  });
});
