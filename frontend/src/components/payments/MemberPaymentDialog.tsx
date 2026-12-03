import { useEffect, useId, useRef, useState } from 'react';
import type { ChangeEvent, FormEvent, ReactNode } from 'react';
import { AlertCircle, FileUp, X } from 'lucide-react';
import type { OverdueMembershipDetail } from '../../models';
import { MIN_PAYMENT_COP } from '../../services/api/paymentService';
import type { MemberPaymentReport } from '../../services/api/paymentService';
import { formatCOP, parseCOP } from '../../utils/currency';
import { markAutofocus } from '../../utils/dialogAutofocus';
import { MAX_UPLOAD_FILE_SIZE_MB, validateUploadFile } from '../../utils/fileValidation';
import { cuotasPorPagarTexto, cuotasVencidasTexto, formatPeriodDate } from '../../utils/membershipDebt';

type TipoPagoMiembro = MemberPaymentReport['tipoPago'];

interface MemberPaymentDialogProps {
  /** Estado de cuenta de la membresía a la que va el pago; con null el diálogo está cerrado. */
  debt: OverdueMembershipDetail | null;
  submitting: boolean;
  /** Envía el pago. Devuelve null si el servidor lo aceptó, o el motivo del rechazo, que se muestra sin cerrar. */
  onSubmit: (report: MemberPaymentReport) => Promise<string | null>;
  /** El diálogo se cerró: con Cancelar, con Esc o después de un envío aceptado. */
  onClose: () => void;
}

/**
 * Reporte de pago del deportista: elige la mensualidad completa o un abono a la cuota pendiente, ve cuánto le falta
 * y adjunta el comprobante. El contador lo aprueba después, como cualquier otro pago.
 *
 * <dialog> nativo abierto con showModal(): el navegador deja inerte la página, contiene el foco, cierra con Esc y
 * devuelve el foco al botón que lo abrió.
 */
export default function MemberPaymentDialog({ debt, submitting, onSubmit, onClose }: MemberPaymentDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  const isOpen = debt !== null;

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;

    if (isOpen && !dialog.open) {
      dialog.showModal();
    } else if (!isOpen && dialog.open) {
      dialog.close();
    }
  }, [isOpen]);

  const close = () => dialogRef.current?.close();

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={titleId}
      onClose={onClose}
      className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
    >
      {debt && (
        <PaymentForm
          key={debt.membresiaId}
          titleId={titleId}
          debt={debt}
          submitting={submitting}
          onSubmit={onSubmit}
          onClose={close}
        />
      )}
    </dialog>
  );
}

interface PaymentFormProps {
  titleId: string;
  debt: OverdueMembershipDetail;
  submitting: boolean;
  onSubmit: MemberPaymentDialogProps['onSubmit'];
  onClose: () => void;
}

function PaymentForm({ titleId, debt, submitting, onSubmit, onClose }: PaymentFormProps) {
  const id = useId();
  const ids = {
    mensualidad: `${id}-mensualidad`,
    abono: `${id}-abono`,
    abonoNota: `${id}-abono-nota`,
    monto: `${id}-monto`,
    montoAyuda: `${id}-monto-ayuda`,
    montoError: `${id}-monto-error`,
    archivo: `${id}-archivo`,
    archivoAyuda: `${id}-archivo-ayuda`,
    archivoError: `${id}-archivo-error`,
  };

  // El abono no pasa de lo que falta de la cuota después de los abonos aprobados; los que esperan revisión no descuentan
  const saldo = Math.floor(debt.saldoCuotaCOP);
  const puedeAbonar = saldo >= MIN_PAYMENT_COP;

  const [tipoPago, setTipoPago] = useState<TipoPagoMiembro>('MENSUALIDAD_TOTAL');
  const [monto, setMonto] = useState('');
  const [montoEditado, setMontoEditado] = useState(false);
  const [montoError, setMontoError] = useState<string | null>(null);
  const [archivo, setArchivo] = useState<File | null>(null);
  const [archivoError, setArchivoError] = useState<string | null>(null);
  const [motivoRechazo, setMotivoRechazo] = useState<string | null>(null);
  const [aviso, setAviso] = useState('');
  const avisoTimer = useRef<number | undefined>(undefined);
  const montoRef = useRef<HTMLInputElement>(null);
  const archivoRef = useRef<HTMLInputElement>(null);

  useEffect(() => () => window.clearTimeout(avisoTimer.current), []);

  // Un solo aviso cortés para el formulario, medio segundo después para no hablar encima del campo que recibe el foco
  const anunciar = (texto: string) => {
    window.clearTimeout(avisoTimer.current);
    setAviso('');
    avisoTimer.current = window.setTimeout(() => setAviso(texto), 500);
  };

  const validarMonto = (texto: string): string | null => {
    if (texto.trim() === '') return 'Escribe el valor del abono.';
    const valor = parseCOP(texto);
    if (valor === null) return 'Escribe solo el número en pesos, por ejemplo 50000 o 50.000.';
    if (valor < MIN_PAYMENT_COP) return `El abono mínimo es de ${formatCOP(MIN_PAYMENT_COP)}.`;
    if (valor > saldo) return `El abono no puede superar lo que falta de la cuota: ${formatCOP(saldo)}.`;
    return null;
  };

  const elegirTipo = (tipo: TipoPagoMiembro) => {
    setTipoPago(tipo);
    setMontoError(null);
    setMotivoRechazo(null);
  };

  const handleMontoChange = (e: ChangeEvent<HTMLInputElement>) => {
    const texto = e.target.value;
    setMonto(texto);
    setMontoEditado(true);
    // Mientras escribe solo se quita el error que ya se corrigió; uno nuevo se muestra al salir del campo
    if (montoError && validarMonto(texto) === null) {
      setMontoError(null);
      setAviso('');
    }
  };

  const handleMontoBlur = () => {
    if (!montoEditado) return;
    const error = validarMonto(monto);
    setMontoError(error);
    if (error) anunciar(`Valor del abono: ${error}`);
  };

  const handleArchivoChange = (e: ChangeEvent<HTMLInputElement>) => {
    const seleccionado = e.target.files?.[0] ?? null;
    setMotivoRechazo(null);
    if (!seleccionado) {
      setArchivo(null);
      return;
    }

    const validacion = validateUploadFile(seleccionado);
    if (!validacion.valid) {
      const error = validacion.error ?? 'El archivo no está permitido.';
      e.target.value = '';
      setArchivo(null);
      setArchivoError(error);
      anunciar(`Comprobante de pago: ${error}`);
      return;
    }

    setArchivo(seleccionado);
    setArchivoError(null);
  };

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (submitting) return;
    setMotivoRechazo(null);

    const errorMonto = tipoPago === 'ABONO_PARCIAL' ? validarMonto(monto) : null;
    setMontoError(errorMonto);
    setArchivoError(archivo ? null : 'Adjunta el comprobante del pago.');

    // El foco va al primer campo con error, y así se lee su mensaje
    if (errorMonto) {
      montoRef.current?.focus();
      return;
    }
    if (!archivo) {
      archivoRef.current?.focus();
      return;
    }

    const montoCOP = tipoPago === 'ABONO_PARCIAL' ? (parseCOP(monto) ?? 0) : debt.valorCuotaCOP;
    const motivo = await onSubmit({ membresiaId: debt.membresiaId, tipoPago, montoCOP, archivo });
    if (motivo) {
      setMotivoRechazo(motivo);
      return;
    }
    onClose();
  };

  const montoAbono = tipoPago === 'ABONO_PARCIAL' && validarMonto(monto) === null ? parseCOP(monto) : null;
  const etiquetaEnviar =
    tipoPago === 'MENSUALIDAD_TOTAL'
      ? `Enviar pago de ${formatCOP(debt.valorCuotaCOP)}`
      : montoAbono !== null
        ? `Enviar abono de ${formatCOP(montoAbono)}`
        : 'Enviar abono';

  return (
    <div className="space-y-4">
      <div className="flex items-start justify-between gap-3 border-b border-slate-800 pb-3">
        <h1 id={titleId} className="flex items-center gap-2 text-base font-bold text-slate-100">
          <FileUp size={18} className="shrink-0 text-blue-400" aria-hidden="true" />
          Reportar pago · {debt.plan}
        </h1>
        <button
          type="button"
          onClick={onClose}
          aria-label="Cerrar el reporte de pago"
          className="text-slate-400 hover:text-slate-200"
        >
          <X size={18} aria-hidden="true" />
        </button>
      </div>

      <div className="space-y-2 rounded-xl border border-slate-800 bg-slate-950 p-3 text-xs">
        {debt.cuotasVencidas > 0 && (
          <p className="font-semibold text-amber-300">
            Debes {cuotasVencidasTexto(debt.cuotasVencidas)} por {formatCOP(debt.deudaCOP)}. Este pago cubre la más
            antigua.
          </p>
        )}
        {debt.cuotasVencidas === 0 && debt.cuotasPorPagar > 0 && (
          <p className="font-semibold text-blue-300">
            Debes {cuotasPorPagarTexto(debt.cuotasPorPagar)} por {formatCOP(debt.porPagarCOP)} hasta el{' '}
            {formatPeriodDate(debt.fechaLimitePago)}.{' '}
            {debt.cuotasPorPagar === 1 ? 'Este pago la cubre.' : 'Este pago cubre la más antigua.'}
          </p>
        )}
        {debt.cuotasVencidas + debt.cuotasPorPagar === 0 && (
          <p className="text-slate-300">Estás al día: este pago adelanta la cuota del periodo en curso.</p>
        )}
        <dl className="grid grid-cols-[1fr_auto] gap-x-4 gap-y-1 text-slate-400">
          <dt>Periodo</dt>
          <dd className="text-right text-slate-200">
            {formatPeriodDate(debt.periodoDesde)} al {formatPeriodDate(debt.periodoHasta)}
          </dd>
          <dt>Fecha límite de pago</dt>
          <dd className="text-right text-slate-200">{formatPeriodDate(debt.fechaLimitePago)}</dd>
          <dt>Valor de la cuota</dt>
          <dd className="text-right font-semibold text-slate-100">{formatCOP(debt.valorCuotaCOP)}</dd>
          {debt.abonadoCuotaCOP > 0 && (
            <>
              <dt>Abonos aprobados</dt>
              <dd className="text-right text-slate-200">{formatCOP(debt.abonadoCuotaCOP)}</dd>
            </>
          )}
          <dt>Falta de esa cuota</dt>
          <dd className="text-right font-semibold text-slate-100">{formatCOP(debt.saldoCuotaCOP)}</dd>
        </dl>
        {debt.abonosPendientesCOP > 0 && (
          <p className="border-t border-slate-800 pt-2 text-slate-300">
            Abonos en revisión: {formatCOP(debt.abonosPendientesCOP)}. No descuentan de la cuota hasta que se aprueben.
          </p>
        )}
        <p className="text-slate-400">
          Sin intereses, impuestos ni recargos. El contador revisa el comprobante y aprueba el pago. Si sumando lo ya
          abonado pagas más que la cuota, lo que sobre queda como saldo a favor.
        </p>
      </div>

      <form onSubmit={handleSubmit} noValidate className="space-y-4">
        <p className="text-[11px] text-slate-400">Los campos con * son obligatorios.</p>

        <fieldset className="space-y-2">
          <legend className="mb-2 text-xs font-semibold uppercase text-slate-300">¿Qué vas a pagar?</legend>
          <div className="flex items-center gap-2.5 rounded-xl border border-slate-800 ps-3">
            <input
              ref={markAutofocus}
              type="radio"
              id={ids.mensualidad}
              name="tipoPago"
              value="MENSUALIDAD_TOTAL"
              checked={tipoPago === 'MENSUALIDAD_TOTAL'}
              onChange={() => elegirTipo('MENSUALIDAD_TOTAL')}
              className="h-4 w-4 shrink-0 accent-blue-600"
            />
            <label htmlFor={ids.mensualidad} className="flex-1 cursor-pointer py-3.5 pe-3 text-sm text-slate-200">
              Mensualidad completa: {formatCOP(debt.valorCuotaCOP)}
            </label>
          </div>
          <div className="flex items-center gap-2.5 rounded-xl border border-slate-800 ps-3">
            <input
              type="radio"
              id={ids.abono}
              name="tipoPago"
              value="ABONO_PARCIAL"
              checked={tipoPago === 'ABONO_PARCIAL'}
              disabled={!puedeAbonar}
              aria-describedby={puedeAbonar ? undefined : ids.abonoNota}
              onChange={() => elegirTipo('ABONO_PARCIAL')}
              className="h-4 w-4 shrink-0 accent-blue-600"
            />
            <label
              htmlFor={ids.abono}
              className={`flex-1 py-3.5 pe-3 text-sm ${puedeAbonar ? 'cursor-pointer text-slate-200' : 'text-slate-400'}`}
            >
              Abono parcial{puedeAbonar ? ` (hasta ${formatCOP(saldo)})` : ''}
            </label>
          </div>
          {!puedeAbonar && (
            <p id={ids.abonoNota} className="text-[11px] text-slate-400">
              {saldo <= 0
                ? 'No hay saldo para abonar: la cuota ya quedó cubierta con abonos aprobados.'
                : `Lo que falta (${formatCOP(saldo)}) es menor que el abono mínimo de ${formatCOP(MIN_PAYMENT_COP)}: paga la mensualidad completa.`}
            </p>
          )}
        </fieldset>

        {tipoPago === 'ABONO_PARCIAL' && (
          <div>
            <label htmlFor={ids.monto} className="block text-xs font-semibold uppercase text-slate-300">
              Valor del abono (COP) <span aria-hidden="true">*</span>
            </label>
            <p id={ids.montoAyuda} className="mb-1.5 mt-0.5 text-[11px] text-slate-400">
              Entre {formatCOP(MIN_PAYMENT_COP)} y {formatCOP(saldo)}, con o sin puntos.
            </p>
            <input
              ref={montoRef}
              id={ids.monto}
              name="montoCOP"
              type="text"
              inputMode="numeric"
              autoComplete="off"
              required
              value={monto}
              onChange={handleMontoChange}
              onBlur={handleMontoBlur}
              aria-invalid={montoError ? 'true' : 'false'}
              aria-describedby={montoError ? `${ids.montoAyuda} ${ids.montoError}` : ids.montoAyuda}
              className="w-full rounded-xl border border-slate-800 bg-slate-950 px-3.5 py-2.5 text-base text-slate-100 aria-[invalid=true]:border-rose-500"
            />
            {montoError && <FieldError id={ids.montoError}>{montoError}</FieldError>}
          </div>
        )}

        <div>
          <label htmlFor={ids.archivo} className="block text-xs font-semibold uppercase text-slate-300">
            Comprobante de pago <span aria-hidden="true">*</span>
          </label>
          <p id={ids.archivoAyuda} className="mb-1.5 mt-0.5 text-[11px] text-slate-400">
            JPG, PNG o PDF de hasta {MAX_UPLOAD_FILE_SIZE_MB} MB.
          </p>
          <input
            ref={archivoRef}
            id={ids.archivo}
            name="archivo"
            type="file"
            required
            accept=".jpg,.jpeg,.png,.pdf"
            onChange={handleArchivoChange}
            aria-invalid={archivoError ? 'true' : 'false'}
            aria-describedby={archivoError ? `${ids.archivoAyuda} ${ids.archivoError}` : ids.archivoAyuda}
            className="w-full rounded-xl border border-slate-800 bg-slate-950 px-3.5 py-2 text-xs text-slate-300 aria-[invalid=true]:border-rose-500"
          />
          {archivoError && <FieldError id={ids.archivoError}>{archivoError}</FieldError>}
        </div>

        {motivoRechazo && (
          <p
            role="alert"
            className="flex items-start gap-1.5 rounded-xl border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300"
          >
            <AlertCircle size={14} className="mt-px shrink-0" aria-hidden="true" />
            <span>
              <span className="sr-only">Error:</span> {motivoRechazo}
            </span>
          </p>
        )}
        <p aria-live="polite" className="sr-only">
          {aviso}
        </p>

        <div className="flex justify-end gap-2.5 pt-1">
          <button
            type="button"
            onClick={onClose}
            className="rounded-xl bg-slate-800 px-4 py-2 text-xs font-semibold text-slate-300 hover:bg-slate-700"
          >
            Cancelar
          </button>
          <button
            type="submit"
            disabled={submitting}
            className="rounded-xl bg-blue-600 px-4 py-2 text-xs font-semibold text-white hover:bg-blue-500 disabled:opacity-50"
          >
            {submitting ? 'Enviando…' : etiquetaEnviar}
          </button>
        </div>
      </form>
    </div>
  );
}

/** Error de un campo: icono y la palabra "Error" para quien no ve el color, y cómo corregirlo. */
function FieldError({ id, children }: { id: string; children: ReactNode }) {
  return (
    <p id={id} className="mt-1 flex items-start gap-1.5 text-xs text-rose-300">
      <AlertCircle size={14} className="mt-px shrink-0" aria-hidden="true" />
      <span>
        <span className="sr-only">Error:</span> {children}
      </span>
    </p>
  );
}
