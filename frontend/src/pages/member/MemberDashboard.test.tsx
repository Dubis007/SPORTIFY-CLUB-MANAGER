import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import toast from 'react-hot-toast';
import MemberDashboard from './MemberDashboard';
import { memberService } from '../../services/members/memberService';
import { paymentService } from '../../services/api/paymentService';
import { getColombiaTodayIsoDate } from '../../utils/colombiaTime';
import { mockScrollRegionOverflow } from '../../test/scrollRegionOverflow';
import type { OverdueMembershipDetail, OverduePortfolioItem } from '../../models';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

vi.mock('../../services/members/memberService', () => ({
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

vi.mock('../../services/api/paymentService', () => ({
  MIN_PAYMENT_COP: 1000,
  paymentService: { getOverduePortfolio: vi.fn(), reportWithReceipt: vi.fn(), getReceiptFile: vi.fn() },
}));

vi.mock('../../components/carnet/VirtualCarnetCard', () => ({ default: () => null }));

// Detalle por membresía de GET /api/payments/overdue-portfolio (para un MIEMBRO, solo su fila)
const membershipDebt = (overrides: Partial<OverdueMembershipDetail> = {}): OverdueMembershipDetail => ({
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
  ...overrides,
});

const balanceWith = (debt: OverdueMembershipDetail, autorizadoEntrenarEnMora = false): OverduePortfolioItem => ({
  usuarioId: 4,
  nombreCompleto: 'Mario Miembro',
  tipoDocumento: 'CC',
  numeroDocumento: '1010101010',
  modalidad: 'CLUB',
  categoria: 'JUVENIL',
  membresiaId: debt.membresiaId,
  estadoMembresia: debt.estado,
  fechaFinMembresia: debt.fechaFin,
  cuotasPorPagar: debt.cuotasPorPagar,
  porPagarCOP: debt.porPagarCOP,
  fechaLimitePago: debt.fechaLimitePago,
  mesesEnMora: debt.cuotasVencidas,
  totalLiquidadoSinRecargosCOP: debt.deudaCOP + debt.abonadoCuotaCOP,
  totalAbonadoAprobadoCOP: debt.abonadoCuotaCOP,
  deudaAcumuladaCOP: debt.deudaCOP,
  autorizadoEntrenarEnMora,
  valorCuotaCOP: debt.valorCuotaCOP,
  saldoCuotaCOP: debt.saldoCuotaCOP,
  saldoFavorCOP: 0,
  tieneMovimientosSaldoFavor: false,
  membresias: [debt],
});

const enMora = membershipDebt({
  cuotasVencidas: 2,
  deudaCOP: 220000,
  abonadoCuotaCOP: 20000,
  abonosPendientesCOP: 30000,
  saldoCuotaCOP: 100000,
});

const renderAt = (tab: string) =>
  render(
    <MemoryRouter initialEntries={[`/member/dashboard?tab=${tab}`]}>
      <MemberDashboard />
    </MemoryRouter>
  );

describe('MemberDashboard — membresías y pagos del deportista', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(memberService.getProfile).mockResolvedValue({
      id: 4,
      nombre: 'Mario',
      apellido: 'Miembro',
      correo: 'miembro@sportify.com',
      activo: true,
    });
    // Mismo contrato camelCase que devuelve la API real
    vi.mocked(memberService.getPayments).mockResolvedValue({
      memberships: [
        { id: 1, plan: 'Plan Premium', estado: 'ACTIVA', fechaInicio: '2026-11-01T00:00:00', fechaFin: '2026-12-01T00:00:00' },
      ],
      payments: [
        {
          id: 7,
          montoCOP: 120000,
          estado: 'APROBADO',
          fechaPago: '2026-11-01T00:00:00',
          plan: 'Plan Premium',
          tieneComprobante: true,
        },
        {
          id: 8,
          montoCOP: 50000,
          estado: 'APROBADO',
          fechaPago: '2026-10-01T00:00:00',
          plan: 'Plan Básico',
          tieneComprobante: false,
        },
        {
          id: 9,
          montoCOP: 25000,
          estado: 'RECHAZADO',
          fechaPago: '2026-11-20T08:00:00',
          plan: 'Plan Premium',
          tipoPago: 'ABONO_PARCIAL',
          fechaAprobacion: '2026-11-21T10:00:00',
          comentarioRechazo: 'El comprobante no corresponde a esta fecha.',
          tieneComprobante: true,
        },
      ],
    });
    vi.mocked(memberService.getActivities).mockResolvedValue({
      upcomingTrainings: [],
      attendances: [],
      competitions: [
        {
          inscripcionId: 7,
          competenciaId: 9,
          nombre: 'Copa Regional',
          fechaInicio: '2026-12-05T09:00:00',
          ubicacion: 'Coliseo Central',
          estadoInscripcion: 'PENDIENTE',
        },
        {
          inscripcionId: 3,
          competenciaId: 2,
          nombre: 'Torneo Relámpago',
          fechaInicio: '2026-11-16T09:00:00',
          ubicacion: 'Sede Principal Norte',
          estadoInscripcion: 'CONFIRMADA',
        },
      ],
    });
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([balanceWith(membershipDebt())]);
  });

  it('muestra la membresía vigente con sus acciones y el historial de pagos', async () => {
    renderAt('membresias');

    await waitFor(() => {
      expect(screen.getByRole('heading', { name: 'Plan Premium' })).toBeInTheDocument();
    });

    expect(screen.getByRole('button', { name: /Reportar pago o abono/ })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Cancelar Membresía/ })).toBeInTheDocument();
    expect(screen.getByText(/120\.000 COP/)).toBeInTheDocument();
    expect(screen.getByText('Al día. El periodo en curso se paga cuando termina.')).toBeInTheDocument();
    expect(screen.getByText('Periodo').nextElementSibling).toHaveTextContent('01/11/2026 al 01/12/2026');
    expect(screen.getByText('Fecha límite de pago').nextElementSibling).toHaveTextContent('15/12/2026');
  });

  it('un pago rechazado dice por qué, cuándo se revisó y qué se estaba pagando', async () => {
    renderAt('membresias');

    const pago = (await screen.findByText(/25\.000 COP/)).closest('li')!;
    expect(pago).toHaveTextContent('Abono · Plan Premium');
    expect(pago).toHaveTextContent(/Rechazado el 21\/11\/2026/);
    expect(pago).toHaveTextContent('Motivo del rechazo: El comprobante no corresponde a esta fecha.');
    expect(screen.getByText(/120\.000 COP/).closest('li')).not.toHaveTextContent('Motivo del rechazo');
  });

  it('avisa de la cuota del periodo que terminó y hasta cuándo se paga', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      balanceWith(membershipDebt({ cuotasPorPagar: 1, porPagarCOP: 120000 })),
    ]);
    renderAt('membresias');

    expect(await screen.findByText(/1 cuota por pagar: \$\s?120\.000 hasta el 15\/12\/2026/)).toBeInTheDocument();
    expect(screen.queryByText(/carnet QR aparece inactivo/)).not.toBeInTheDocument();
  });

  it('muestra las cuotas vencidas, la deuda sin recargos y lo que falta de la cuota', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([balanceWith(enMora)]);
    renderAt('membresias');

    expect(await screen.findByText(/2 cuotas vencidas: debes \$\s?220\.000 sin recargos/)).toBeInTheDocument();
    expect(screen.getByText('Abonos aprobados').nextElementSibling).toHaveTextContent(/20\.000/);
    expect(screen.getByText('Falta de esa cuota').nextElementSibling).toHaveTextContent(/100\.000/);
    // Los abonos por revisar van aparte: no descuentan de la cuota
    expect(screen.getByText(/Abonos en revisión: \$\s?30\.000\. No descuentan/)).toBeInTheDocument();
    // Sin saldo a favor no se muestra la tarjeta
    expect(screen.queryByRole('region', { name: 'Saldo a favor' })).not.toBeInTheDocument();
    // Sin autorización para entrenar en mora el carnet aparece inactivo
    expect(screen.getByText(/tu carnet QR aparece inactivo/)).toBeInTheDocument();
  });

  it('muestra el saldo a favor que dejaron sus pagos', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      { ...balanceWith(membershipDebt()), saldoFavorCOP: 30000, tieneMovimientosSaldoFavor: true },
    ]);
    renderAt('membresias');

    expect(await screen.findByRole('region', { name: 'Saldo a favor' })).toHaveTextContent(/\$\s?30\.000/);
  });

  it('indica cuándo dejó de crecer la deuda de una membresía cancelada', async () => {
    vi.mocked(memberService.getPayments).mockResolvedValue({
      memberships: [
        { id: 1, plan: 'Plan Premium', estado: 'SUSPENDIDA', fechaInicio: '2026-08-01T00:00:00', fechaFin: '2026-09-30T00:00:00' },
      ],
      payments: [],
    });
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      balanceWith(membershipDebt({ ...enMora, estado: 'SUSPENDIDA', moraCongelada: true, fechaCorteMora: '2026-10-20T00:00:00' })),
    ]);
    renderAt('membresias');

    expect(await screen.findByText(/La deuda dejó de crecer el 20\/10\/2026/)).toBeInTheDocument();
    // Con cuotas pendientes la cancelada todavía recibe pagos
    expect(screen.getByRole('button', { name: /Reportar pago o abono/ })).toBeInTheDocument();
  });

  it('una membresía cancelada o reemplazada sin saldo no ofrece reportar pagos', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      balanceWith(membershipDebt({ estado: 'SUSPENDIDA', moraCongelada: true, admitePagos: false })),
    ]);
    renderAt('membresias');

    expect(await screen.findByText(/Sin saldo pendiente/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Reportar pago o abono/ })).not.toBeInTheDocument();
  });

  it('si no se pudo consultar el saldo no ofrece pagos y permite reintentar', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockRejectedValueOnce({ response: { status: 500 } });
    renderAt('membresias');

    expect(await screen.findByText(/No fue posible consultar tu saldo pendiente/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Reportar pago o abono/ })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Reintentar' }));

    expect(await screen.findByRole('button', { name: /Reportar pago o abono/ })).toBeInTheDocument();
  });

  it('reporta un abono desde el portal y confirma el envío', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([balanceWith(enMora)]);
    vi.mocked(paymentService.reportWithReceipt).mockResolvedValue(undefined);
    renderAt('membresias');

    fireEvent.click(await screen.findByRole('button', { name: /Reportar pago o abono/ }));
    const dialog = screen.getByRole('dialog', { name: /Reportar pago · Plan Premium/ });
    fireEvent.click(within(dialog).getByRole('radio', { name: /Abono parcial \(hasta \$\s?100\.000\)/ }));
    fireEvent.change(within(dialog).getByLabelText(/Valor del abono/), { target: { value: '70.000' } });
    const file = new File(['%PDF-1.4'], 'comprobante.pdf', { type: 'application/pdf' });
    fireEvent.change(within(dialog).getByLabelText(/Comprobante de pago/), { target: { files: [file] } });

    fireEvent.click(within(dialog).getByRole('button', { name: /Enviar abono de \$\s?70\.000/ }));

    await waitFor(() => {
      expect(paymentService.reportWithReceipt).toHaveBeenCalledWith({
        membresiaId: 1,
        tipoPago: 'ABONO_PARCIAL',
        montoCOP: 70000,
        archivo: file,
      });
    });
    await waitFor(() => {
      expect(toast.success).toHaveBeenCalledWith(
        expect.stringMatching(/^Abono de \$\s?70\.000 enviado\. El contador lo revisará con tu comprobante\.$/)
      );
    });
    expect(dialog).not.toHaveAttribute('open');
  });

  it('la confirmación de baja explica que lo vencido se cobra y la deuda deja de crecer', async () => {
    vi.mocked(paymentService.getOverduePortfolio).mockResolvedValue([
      balanceWith({ ...enMora, cuotasPorPagar: 1, porPagarCOP: 120000 }),
    ]);
    renderAt('membresias');

    expect(await screen.findByText(/Además, 1 cuota por pagar: \$\s?120\.000/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Cancelar Membresía/ }));

    const confirm = screen.getByRole('alertdialog');
    expect(confirm).toHaveTextContent(/los periodos que ya terminaron \(\$\s?340\.000\) se sigue cobrando/);
    expect(confirm).toHaveTextContent(/la deuda deja de crecer/);
    expect(confirm).toHaveTextContent(/solo se cobran los días que entrenaste/);
    expect(confirm).toHaveTextContent(/te asigna una membresía nueva/);
  });

  it('ofrece ver el comprobante solo en los pagos que lo tienen y lo abre en el visor', async () => {
    vi.mocked(paymentService.getReceiptFile).mockResolvedValue({
      url: 'blob:http://localhost/recibo-7',
      mimeType: 'image/png',
      fileName: 'Comprobante_Pago_7.png',
    });
    renderAt('membresias');

    const viewButton = await screen.findByRole('button', {
      name: 'Ver el comprobante que enviaste del pago #7',
    });
    // El pago #8 se registró sin soporte: no hay nada que mostrar
    expect(
      screen.queryByRole('button', { name: 'Ver el comprobante que enviaste del pago #8' })
    ).not.toBeInTheDocument();

    fireEvent.click(viewButton);

    const viewer = await screen.findByRole('dialog', { name: 'Comprobante del pago #7' });
    expect(paymentService.getReceiptFile).toHaveBeenCalledWith(7);
    expect(within(viewer).getByRole('img', { name: 'Comprobante del pago #7' })).toHaveAttribute(
      'src',
      'blob:http://localhost/recibo-7'
    );
  });

  it('avisa cuando el servidor no entrega el comprobante y no abre el visor', async () => {
    vi.mocked(paymentService.getReceiptFile).mockRejectedValue({ response: { status: 404 } });
    renderAt('membresias');

    fireEvent.click(
      await screen.findByRole('button', { name: 'Ver el comprobante que enviaste del pago #7' })
    );

    await waitFor(() => {
      expect(toast.error).toHaveBeenCalledWith('No fue posible abrir tu comprobante. Intenta de nuevo.');
    });
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('cancela la membresía tras confirmar y avisa solo cuando el servidor lo acepta', async () => {
    vi.mocked(memberService.cancelMembership).mockResolvedValue({ id: 1, estado: 'SUSPENDIDA' });
    renderAt('membresias');

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /Cancelar Membresía/ })).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: /Cancelar Membresía/ }));
    expect(screen.getByRole('alertdialog')).toBeInTheDocument();
    expect(memberService.cancelMembership).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Confirmar baja' }));

    await waitFor(() => {
      expect(memberService.cancelMembership).toHaveBeenCalledWith(1);
    });
    await waitFor(() => {
      expect(toast.success).toHaveBeenCalledWith('Membresía cancelada correctamente.');
    });
  });

  it('informa el motivo cuando el servidor rechaza la cancelación', async () => {
    vi.mocked(memberService.cancelMembership).mockRejectedValue({
      response: { status: 400, data: { message: 'Solo se pueden cancelar membresías activas o pendientes.' } },
    });
    renderAt('membresias');

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /Cancelar Membresía/ })).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: /Cancelar Membresía/ }));
    fireEvent.click(screen.getByRole('button', { name: 'Confirmar baja' }));

    await waitFor(() => {
      expect(toast.error).toHaveBeenCalledWith('Solo se pueden cancelar membresías activas o pendientes.');
    });
    expect(toast.success).not.toHaveBeenCalled();
  });

  it('guarda la fecha de cumpleaños solo al pulsar el botón', async () => {
    renderAt('perfil');

    const campo = await screen.findByLabelText('Fecha de Cumpleaños');
    expect(campo).toHaveAttribute('min', '1900-01-01');
    expect(campo).toHaveAttribute('max', getColombiaTodayIsoDate());

    // Con el teclado el campo pasa por años a medio escribir: ninguno se envía
    fireEvent.change(campo, { target: { value: '0020-03-10' } });
    fireEvent.change(campo, { target: { value: '2012-03-10' } });
    expect(memberService.updateBirthDate).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Guardar Fecha' }));
    await waitFor(() => expect(memberService.updateBirthDate).toHaveBeenCalledWith('2012-03-10'));
    expect(memberService.updateBirthDate).toHaveBeenCalledTimes(1);
  });

  it('separa las convocatorias pendientes de las competencias ya inscritas', async () => {
    renderAt('actividades');

    const pending = await screen.findByTestId('member-pending-invitations');
    expect(within(pending).getByText('Copa Regional')).toBeInTheDocument();
    expect(within(pending).queryByText('Torneo Relámpago')).not.toBeInTheDocument();
    expect(within(pending).getByRole('button', { name: 'Aceptar convocatoria a Copa Regional' })).toBeInTheDocument();
    expect(within(pending).getByRole('button', { name: 'Rechazar convocatoria a Copa Regional' })).toBeInTheDocument();

    // La autoinscripción directa ya no existe: el deportista solo responde convocatorias.
    expect(screen.queryByRole('button', { name: /Inscribirse a Competencia/ })).not.toBeInTheDocument();
    expect(screen.getByText('Torneo Relámpago')).toBeInTheDocument();
  });

  it('cuando no hay nada que listar, cada aviso queda como texto y no dentro de una lista vacía', async () => {
    vi.mocked(memberService.getActivities).mockResolvedValue({ upcomingTrainings: [], attendances: [], competitions: [] });
    renderAt('actividades');

    for (const aviso of [
      'No tienes convocatorias pendientes por responder.',
      'No estás inscrito en competencias.',
      'No hay entrenamientos programados próximos.',
      'No tienes registros de asistencia todavía.',
    ]) {
      // Un lector de pantalla anunciaría «lista, 0 elementos» antes del aviso (WCAG 1.3.1)
      expect((await screen.findByText(aviso)).closest('ul, ol')).toBeNull();
    }
  });

  it('con datos, las competencias inscritas, los próximos entrenamientos y las asistencias son listas', async () => {
    vi.mocked(memberService.getActivities).mockResolvedValue({
      upcomingTrainings: [{ titulo: 'Técnica de salida', fechaHora: '2026-12-07T08:00:00' }],
      attendances: [{ titulo: 'Fondo aeróbico', fechaHora: '2026-11-28T08:00:00', estado: 'PRESENTE' }],
      competitions: [
        {
          inscripcionId: 3,
          competenciaId: 2,
          nombre: 'Torneo Relámpago',
          fechaInicio: '2026-11-16T09:00:00',
          ubicacion: 'Sede Principal Norte',
          estadoInscripcion: 'CONFIRMADA',
        },
      ],
    });
    renderAt('actividades');

    for (const titulo of ['Torneo Relámpago', 'Técnica de salida', 'Fondo aeróbico']) {
      const item = (await screen.findByText(titulo)).closest('li');
      expect(item).not.toBeNull();
      expect(item?.parentElement?.tagName).toBe('UL');
    }
  });

  it('las competencias y los próximos entrenamientos que no caben en su tarjeta se recorren con el teclado', async () => {
    // Con cinco sesiones la lista pasa del alto de su tarjeta y sus filas no tienen nada que reciba el foco: sin esto,
    // quien usa solo el teclado no llega a la última (WCAG 2.1.1; axe scrollable-region-focusable en el recorrido 54)
    const overflow = mockScrollRegionOverflow(480);
    try {
      vi.mocked(memberService.getActivities).mockResolvedValue({
        upcomingTrainings: [1, 2, 3, 4, 5].map((n) => ({ titulo: `Serie ${n}`, fechaHora: `2026-12-0${n + 2}T17:00:00` })),
        attendances: [],
        competitions: [
          {
            inscripcionId: 3,
            competenciaId: 2,
            nombre: 'Torneo Relámpago',
            fechaInicio: '2026-11-16T09:00:00',
            ubicacion: 'Sede Principal Norte',
            estadoInscripcion: 'CONFIRMADA',
          },
        ],
      });
      renderAt('actividades');

      for (const [titulo, fila] of [
        ['Mis Competencias Inscritas', 'Torneo Relámpago'],
        ['Próximos Entrenamientos', 'Serie 5'],
      ] as const) {
        const region = await screen.findByRole('region', { name: titulo });
        expect(region).toHaveAttribute('tabindex', '0');
        expect(within(region).getByText(fila).closest('li')?.parentElement?.tagName).toBe('UL');
      }
    } finally {
      overflow.restore();
    }
  });

  it('acepta una convocatoria y confirma la inscripción', async () => {
    vi.mocked(memberService.acceptInvitation).mockResolvedValue({ id: 7, estado: 'CONFIRMADA' });
    renderAt('actividades');

    fireEvent.click(await screen.findByRole('button', { name: 'Aceptar convocatoria a Copa Regional' }));

    await waitFor(() => {
      expect(memberService.acceptInvitation).toHaveBeenCalledWith(7);
    });
    await waitFor(() => {
      expect(toast.success).toHaveBeenCalledWith('Convocatoria aceptada: quedaste inscrito en Copa Regional.');
    });
  });

  it('dice por qué no se pudo aceptar, en la página y no en un aviso que desaparece', async () => {
    vi.mocked(memberService.acceptInvitation).mockRejectedValue({
      response: { status: 400, data: { message: 'Para aceptar la convocatoria necesitas una membresía activa (RN-03).' } },
    });
    renderAt('actividades');

    fireEvent.click(await screen.findByRole('button', { name: 'Aceptar convocatoria a Copa Regional' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Copa Regional: Para aceptar la convocatoria necesitas una membresía activa (RN-03).'
    );
    expect(toast.error).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Aceptar convocatoria a Copa Regional' })).toBeInTheDocument();
  });

  it('con doble pulsación la acepta una vez y el foco pasa al título de la lista', async () => {
    vi.mocked(memberService.acceptInvitation).mockResolvedValue({ id: 7, estado: 'CONFIRMADA' });
    renderAt('actividades');
    const accept = await screen.findByRole('button', { name: 'Aceptar convocatoria a Copa Regional' });
    vi.mocked(memberService.getActivities).mockResolvedValue({ upcomingTrainings: [], attendances: [], competitions: [] });

    fireEvent.click(accept);
    fireEvent.click(accept);

    expect(await screen.findByText('No tienes convocatorias pendientes por responder.')).toBeInTheDocument();
    expect(memberService.acceptInvitation).toHaveBeenCalledOnce();
    expect(screen.getByRole('heading', { name: 'Convocatorias Pendientes' })).toHaveFocus();
  });

  it('pide confirmación antes de rechazar una convocatoria', async () => {
    vi.mocked(memberService.declineInvitation).mockResolvedValue({ id: 7, estado: 'CANCELADA' });
    renderAt('actividades');

    fireEvent.click(await screen.findByRole('button', { name: 'Rechazar convocatoria a Copa Regional' }));
    expect(screen.getByRole('alertdialog')).toBeInTheDocument();
    expect(memberService.declineInvitation).not.toHaveBeenCalled();

    fireEvent.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Rechazar convocatoria' }));

    await waitFor(() => {
      expect(memberService.declineInvitation).toHaveBeenCalledWith(7);
    });
    await waitFor(() => {
      expect(toast.success).toHaveBeenCalledWith('Convocatoria rechazada.');
    });
  });
});
