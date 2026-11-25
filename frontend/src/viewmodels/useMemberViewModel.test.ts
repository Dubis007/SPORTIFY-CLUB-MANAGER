import { renderHook, act, waitFor } from '@testing-library/react';
import { describe, expect, it, vi, beforeEach } from 'vitest';
import { BALANCE_ERROR_MESSAGE, useMemberViewModel } from './useMemberViewModel';
import { memberService } from '../services/members/memberService';
import { paymentService } from '../services/api/paymentService';
import type { OverduePortfolioItem } from '../models';

vi.mock('../services/members/memberService', () => ({
  memberService: {
    getProfile: vi.fn(),
    getPayments: vi.fn(),
    getActivities: vi.fn(),
    changePassword: vi.fn(),
    updateBirthDate: vi.fn(),
    cancelMembership: vi.fn(),
    acceptInvitation: vi.fn(),
    declineInvitation: vi.fn(),
  },
}));

vi.mock('../services/api/paymentService', () => ({
  paymentService: { getOverduePortfolio: vi.fn(), reportWithReceipt: vi.fn(), getReceiptFile: vi.fn() },
}));

const activeMembership = {
  id: 1,
  plan: 'Plan Premium',
  estado: 'ACTIVA',
  fechaInicio: '2026-11-01T00:00:00',
  fechaFin: '2026-12-01T00:00:00',
};

// GET /api/payments/overdue-portfolio: para un MIEMBRO el servidor devuelve solo su propia fila
const balanceItem: OverduePortfolioItem = {
  usuarioId: 4,
  nombreCompleto: 'Mario Miembro',
  tipoDocumento: 'CC',
  numeroDocumento: '1010101010',
  modalidad: 'CLUB',
  categoria: 'JUVENIL',
  membresiaId: 1,
  estadoMembresia: 'ACTIVA',
  fechaFinMembresia: '2026-12-01T00:00:00',
  cuotasPorPagar: 0,
  porPagarCOP: 0,
  fechaLimitePago: '2026-12-15T00:00:00',
  mesesEnMora: 0,
  totalLiquidadoSinRecargosCOP: 0,
  totalAbonadoAprobadoCOP: 0,
  deudaAcumuladaCOP: 0,
  autorizadoEntrenarEnMora: false,
  valorCuotaCOP: 120000,
  saldoCuotaCOP: 120000,
  saldoFavorCOP: 0,
  tieneMovimientosSaldoFavor: false,
  membresias: [
    {
      membresiaId: 1,
      plan: 'Plan Premium',
      estado: 'ACTIVA',
      fechaFin: '2026-12-01T00:00:00',
      cuotasPorPagar: 0,
      porPagarCOP: 0,
      cuotasVencidas: 0,
      deudaCOP: 0,
      periodoDesde: '2026-11-01T00:00:00',
      periodoHasta: '2026-12-01T00:00:00',
      fechaLimitePago: '2026-12-15T00:00:00',
      valorCuotaCOP: 120000,
      abonadoCuotaCOP: 0,
      abonosPendientesCOP: 0,
      saldoCuotaCOP: 120000,
      fechaCorteMora: '2026-11-24T00:00:00',
      moraCongelada: false,
      admitePagos: true,
    },
  ],
};

const receipt = new File(['%PDF-1.4'], 'comprobante.pdf', { type: 'application/pdf' });
const abono = { membresiaId: 1, tipoPago: 'ABONO_PARCIAL' as const, montoCOP: 40000, archivo: receipt };

const pendingInvitation = {
  inscripcionId: 7,
  competenciaId: 9,
  nombre: 'Copa Regional',
  fechaInicio: '2026-12-05T09:00:00',
  ubicacion: 'Coliseo Central',
  estadoInscripcion: 'PENDIENTE',
};

describe('useMemberViewModel — portal del deportista', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(memberService.getProfile).mockResolvedValue({ id: 4, nombre: 'Mario', apellido: 'Miembro' });
    // Mismo contrato camelCase que devuelve GET /api/members/me/payments
    vi.mocked(memberService.getPayments).mockResolvedValue({
      memberships: [activeMembership],
      payments: [
        {
          id: 7,
          montoCOP: 120000,
          estado: 'APROBADO',
          fechaPago: '2026-11-01T00:00:00',
          plan: 'Plan Premium',
          tieneComprobante: true,
        },
      ],
    });
    vi.mocked(memberService.getActivities).mockResolvedValue({
      upcomingTrainings: [],
      attendances: [],
      competitions: [pendingInvitation],
    });
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([balanceItem]);
  });

  it('carga las membresías y los pagos del socio', async () => {
    const { result } = renderHook(() => useMemberViewModel());

    await waitFor(() => expect(result.current.loading).toBe(false));

    expect(result.current.paymentsData.memberships).toHaveLength(1);
    expect(result.current.paymentsData.memberships[0].plan).toBe('Plan Premium');
    expect(result.current.paymentsData.payments[0].montoCOP).toBe(120000);
  });

  it('carga el estado de cuenta de cada membresía desde la cartera en mora', async () => {
    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    // Sin usuarioId: el servidor toma al socio de la sesión
    expect(paymentService.getOverduePortfolio).toHaveBeenCalledWith();
    expect(result.current.balance?.membresias[0].saldoCuotaCOP).toBe(120000);
    expect(result.current.balanceError).toBeNull();
  });

  it('si el saldo no se puede consultar, el resto del portal carga y el aviso es solo sobre los pagos', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockRejectedValue({ response: { status: 500 } });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    expect(result.current.paymentsData.memberships).toHaveLength(1);
    expect(result.current.balance).toBeNull();
    expect(result.current.balanceError).toBe(BALANCE_ERROR_MESSAGE);
    expect(result.current.error).toBeNull();
  });

  it('reporta un abono con su comprobante y recarga historial y saldo sin recargar todo el portal', async () => {
    vi.mocked(paymentService.reportWithReceipt).mockResolvedValue(undefined);
    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    let motivo: string | null = 'sin respuesta';
    await act(async () => {
      motivo = await result.current.reportPayment(abono);
    });

    expect(motivo).toBeNull();
    expect(paymentService.reportWithReceipt).toHaveBeenCalledWith(abono);
    expect(memberService.getPayments).toHaveBeenCalledTimes(2);
    expect(paymentService.getOverduePortfolio).toHaveBeenCalledTimes(2);
    // El perfil y las actividades no cambian con un pago: no se vuelve a la pantalla de carga
    expect(memberService.getProfile).toHaveBeenCalledTimes(1);
    expect(result.current.loading).toBe(false);
    expect(result.current.uploading).toBe(false);
  });

  it('devuelve el motivo del rechazo para mostrarlo en el formulario, no en el aviso de la página', async () => {
    vi.mocked(paymentService.reportWithReceipt).mockRejectedValue({
      response: {
        status: 400,
        data: { message: 'El abono parcial (40.000 COP) supera el saldo pendiente de la cuota (30.000 COP).' },
      },
    });
    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    let motivo: string | null = null;
    await act(async () => {
      motivo = await result.current.reportPayment(abono);
    });

    expect(motivo).toBe('El abono parcial (40.000 COP) supera el saldo pendiente de la cuota (30.000 COP).');
    expect(result.current.error).toBeNull();
    expect(memberService.getPayments).toHaveBeenCalledTimes(1);
  });

  it('distingue el archivo rechazado antes de enviarlo de una falla de conexión', async () => {
    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    vi.mocked(paymentService.reportWithReceipt).mockRejectedValueOnce(
      new Error("Formato '.exe' no permitido. Solo se aceptan archivos .jpg, .jpeg, .png, .pdf de hasta 5 MB.")
    );
    let motivo: string | null = null;
    await act(async () => {
      motivo = await result.current.reportPayment(abono);
    });
    expect(motivo).toMatch(/^Formato '\.exe' no permitido/);

    // Sin respuesta del servidor el texto técnico de axios ("Network Error") no le sirve al deportista
    vi.mocked(paymentService.reportWithReceipt).mockRejectedValueOnce(
      Object.assign(new Error('Network Error'), { isAxiosError: true })
    );
    await act(async () => {
      motivo = await result.current.reportPayment(abono);
    });
    expect(motivo).toBe('No fue posible enviar el pago. Revisa tu conexión e intenta de nuevo.');
  });

  it('sigue en envío mientras recarga el historial, para que el pago no se pueda enviar dos veces', async () => {
    vi.mocked(paymentService.reportWithReceipt).mockResolvedValue(undefined);
    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    let terminarRecarga: (value: Awaited<ReturnType<typeof memberService.getPayments>>) => void = () => {};
    vi.mocked(memberService.getPayments).mockReturnValueOnce(
      new Promise((resolve) => {
        terminarRecarga = resolve;
      })
    );

    let envio: Promise<string | null> = Promise.resolve(null);
    act(() => {
      envio = result.current.reportPayment(abono);
    });
    await waitFor(() => expect(paymentService.getOverduePortfolio).toHaveBeenCalledTimes(2));
    expect(result.current.uploading).toBe(true);

    await act(async () => {
      terminarRecarga({ memberships: [activeMembership], payments: [] });
      await envio;
    });
    expect(result.current.uploading).toBe(false);
  });

  it('avisa cuando el pago quedó registrado pero el historial no se pudo recargar', async () => {
    vi.mocked(paymentService.reportWithReceipt).mockResolvedValue(undefined);
    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));
    vi.mocked(memberService.getPayments).mockRejectedValueOnce({ response: { status: 503 } });

    let motivo: string | null = 'sin respuesta';
    await act(async () => {
      motivo = await result.current.reportPayment(abono);
    });

    expect(motivo).toBeNull();
    expect(result.current.error).toMatch(/Tu pago quedó registrado/);
  });

  it('entrega al deportista el comprobante que envió, descargado con su sesión', async () => {
    vi.mocked(paymentService.getReceiptFile).mockResolvedValue({
      url: 'blob:http://localhost/recibo-7',
      mimeType: 'image/png',
      fileName: 'Comprobante_Pago_7.png',
    });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    const file = await result.current.getReceiptPreview(7);

    expect(paymentService.getReceiptFile).toHaveBeenCalledWith(7);
    expect(file?.mimeType).toBe('image/png');
  });

  it('devuelve null cuando el servidor no entrega el comprobante (p. ej. un pago ajeno)', async () => {
    vi.mocked(paymentService.getReceiptFile).mockRejectedValue({ response: { status: 404 } });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    expect(await result.current.getReceiptPreview(99)).toBeNull();
  });

  it('cancela la membresía propia en el servidor y refresca los datos', async () => {
    vi.mocked(memberService.cancelMembership).mockResolvedValue({ id: 1, estado: 'SUSPENDIDA' });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    vi.mocked(memberService.getPayments).mockResolvedValue({
      memberships: [{ ...activeMembership, estado: 'SUSPENDIDA' }],
      payments: [],
    });

    let reason: string | null = 'sin respuesta';
    await act(async () => {
      reason = await result.current.cancelMembership(1);
    });

    expect(reason).toBeNull();
    expect(memberService.cancelMembership).toHaveBeenCalledWith(1);
    expect(result.current.paymentsData.memberships[0].estado).toBe('SUSPENDIDA');
    expect(result.current.error).toBeNull();
  });

  it('no simula éxito cuando el servidor rechaza la cancelación', async () => {
    vi.mocked(memberService.cancelMembership).mockRejectedValue({
      response: { status: 400, data: { message: 'Solo se pueden cancelar membresías activas o pendientes.' } },
    });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    let reason: string | null = null;
    await act(async () => {
      reason = await result.current.cancelMembership(1);
    });

    expect(reason).toBe('Solo se pueden cancelar membresías activas o pendientes.');
    expect(result.current.paymentsData.memberships[0].estado).toBe('ACTIVA');
  });

  it('acepta una convocatoria propia y refresca las actividades', async () => {
    vi.mocked(memberService.acceptInvitation).mockResolvedValue({ id: 7, estado: 'CONFIRMADA' });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    vi.mocked(memberService.getActivities).mockResolvedValue({
      upcomingTrainings: [],
      attendances: [],
      competitions: [{ ...pendingInvitation, estadoInscripcion: 'CONFIRMADA' }],
    });

    let reason: string | null = 'sin respuesta';
    const loadings: boolean[] = [];
    await act(async () => {
      reason = await result.current.respondToInvitation(7, true);
      loadings.push(result.current.loading);
    });

    expect(reason).toBeNull();
    // Sin volver a la pantalla de carga: ahí se perdían la posición y el foco
    expect(loadings).toEqual([false]);
    expect(memberService.acceptInvitation).toHaveBeenCalledWith(7);
    expect(memberService.declineInvitation).not.toHaveBeenCalled();
    expect(result.current.activitiesData.competitions[0].estadoInscripcion).toBe('CONFIRMADA');
  });

  it('rechaza una convocatoria propia', async () => {
    vi.mocked(memberService.declineInvitation).mockResolvedValue({ id: 7, estado: 'CANCELADA' });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    let reason: string | null = 'sin respuesta';
    await act(async () => {
      reason = await result.current.respondToInvitation(7, false);
    });

    expect(reason).toBeNull();
    expect(memberService.declineInvitation).toHaveBeenCalledWith(7);
    expect(memberService.acceptInvitation).not.toHaveBeenCalled();
  });

  it('informa el motivo cuando no se puede aceptar la convocatoria (p. ej. sin membresía activa)', async () => {
    vi.mocked(memberService.acceptInvitation).mockRejectedValue({
      response: {
        status: 400,
        data: { message: 'Para aceptar la convocatoria necesitas una membresía activa (RN-03).' },
      },
    });

    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));

    let reason: string | null = null;
    await act(async () => {
      reason = await result.current.respondToInvitation(7, true);
    });

    expect(reason).toBe('Para aceptar la convocatoria necesitas una membresía activa (RN-03).');
    expect(result.current.activitiesData.competitions[0].estadoInscripcion).toBe('PENDIENTE');
  });

  it('si ya la había respondido en otro dispositivo, la lista queda al día', async () => {
    vi.mocked(memberService.declineInvitation).mockRejectedValue({
      response: { status: 400, data: { message: 'La convocatoria ya fue respondida y no admite cambios.' } },
    });
    const { result } = renderHook(() => useMemberViewModel());
    await waitFor(() => expect(result.current.loading).toBe(false));
    vi.mocked(memberService.getActivities).mockResolvedValue({
      upcomingTrainings: [],
      attendances: [],
      competitions: [{ ...pendingInvitation, estadoInscripcion: 'CONFIRMADA' }],
    });

    await act(async () => {
      await result.current.respondToInvitation(7, false);
    });

    expect(result.current.activitiesData.competitions[0].estadoInscripcion).toBe('CONFIRMADA');
  });
});
