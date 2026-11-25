import { useCallback, useEffect, useId, useRef, useState } from 'react';
import { AlertCircle, CheckCircle2, PiggyBank, X } from 'lucide-react';
import type { MemberCredit } from '../../models';
import { memberCreditService } from '../../services/api/memberCreditService';
import { formatCOP } from '../../utils/currency';
import { markAutofocus } from '../../utils/dialogAutofocus';
import { formatPeriodDate } from '../../utils/membershipDebt';
import CreditMovementList from './CreditMovementList';

interface MemberCreditDialogProps {
  /** Deportista cuyo saldo se consulta; con null el diálogo está cerrado. */
  usuarioId: number | null;
  /** Se aplicó el saldo a una cuota: la cartera cambió. */
  onApplied: () => void;
  /** El diálogo se cerró: con Cerrar o con Esc. */
  onClose: () => void;
}

/**
 * Saldo a favor de un deportista para administración y contabilidad: sus movimientos y la cuota a la que se aplica.
 *
 * <dialog> nativo abierto con showModal(), como MemberPaymentDialog. El resultado se muestra dentro: un aviso flotante
 * quedaría detrás del diálogo.
 */
export default function MemberCreditDialog({ usuarioId, onApplied, onClose }: MemberCreditDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  const isOpen = usuarioId !== null;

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
      className="m-auto w-[calc(100%-2rem)] max-w-lg rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
    >
      {usuarioId !== null && (
        <CreditContent
          key={usuarioId}
          titleId={titleId}
          usuarioId={usuarioId}
          onApplied={onApplied}
          onClose={close}
        />
      )}
    </dialog>
  );
}

interface CreditContentProps {
  titleId: string;
  usuarioId: number;
  onApplied: () => void;
  onClose: () => void;
}

const serverReason = (err: unknown): string | null => {
  const message = (err as { response?: { data?: { message?: unknown } } } | null)?.response?.data?.message;
  return typeof message === 'string' && message.trim() ? message : null;
};

function CreditContent({ titleId, usuarioId, onApplied, onClose }: CreditContentProps) {
  const [credit, setCredit] = useState<MemberCredit | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [applying, setApplying] = useState(false);
  const [applyError, setApplyError] = useState<string | null>(null);
  const [aplicado, setAplicado] = useState('');

  const load = useCallback(async () => {
    setLoadError(null);
    try {
      setCredit(await memberCreditService.get(usuarioId));
    } catch (err: unknown) {
      setLoadError(serverReason(err) ?? 'No fue posible consultar el saldo a favor.');
    }
  }, [usuarioId]);

  useEffect(() => {
    load();
  }, [load]);

  const handleApply = async () => {
    if (applying) return;
    setApplying(true);
    setApplyError(null);
    setAplicado('');
    try {
      const updated = await memberCreditService.apply(usuarioId);
      setCredit(updated);
      // El más reciente de los movimientos es el que se acaba de registrar
      const monto = updated.movimientos.find((m) => m.tipo === 'APLICADO')?.montoCOP ?? 0;
      setAplicado(`Se aplicaron ${formatCOP(monto)} a la cuota.`);
      onApplied();
    } catch (err: unknown) {
      setApplyError(serverReason(err) ?? 'No fue posible aplicar el saldo a favor. Revisa tu conexión e intenta de nuevo.');
    } finally {
      setApplying(false);
    }
  };

  return (
    <div className="space-y-4">
      <div className="flex items-start justify-between gap-3 border-b border-slate-800 pb-3">
        <h1 id={titleId} className="flex items-center gap-2 text-base font-bold text-slate-100">
          <PiggyBank size={18} className="shrink-0 text-emerald-400" aria-hidden="true" />
          Saldo a favor{credit ? ` · ${credit.nombreCompleto}` : ''}
        </h1>
        <button
          ref={markAutofocus}
          type="button"
          onClick={onClose}
          aria-label="Cerrar el saldo a favor"
          className="text-slate-400 hover:text-slate-200"
        >
          <X size={18} aria-hidden="true" />
        </button>
      </div>

      {loadError ? (
        <div role="alert" className="flex flex-wrap items-center gap-2 text-xs text-rose-300">
          <AlertCircle size={14} className="shrink-0" aria-hidden="true" />
          {loadError}
          <button
            type="button"
            onClick={load}
            className="rounded-lg border border-slate-700 bg-slate-800 px-2.5 py-1 font-semibold text-slate-200 hover:bg-slate-700"
          >
            Reintentar
          </button>
        </div>
      ) : !credit ? (
        <p className="text-xs text-slate-400">Cargando el saldo a favor…</p>
      ) : (
        <>
          <dl className="grid grid-cols-[1fr_auto] gap-x-4 gap-y-1 rounded-xl border border-slate-800 bg-slate-950 p-3 text-xs text-slate-400">
            <dt>Saldo a favor</dt>
            <dd className="text-right text-sm font-bold text-emerald-300">{formatCOP(credit.saldoFavorCOP)}</dd>
            {credit.periodoDesde && credit.periodoHasta && (
              <>
                <dt>Cuota más antigua ({credit.plan})</dt>
                <dd className="text-right text-slate-200">
                  {formatPeriodDate(credit.periodoDesde)} al {formatPeriodDate(credit.periodoHasta)}
                </dd>
                <dt>Falta de esa cuota</dt>
                <dd className="text-right text-slate-200">{formatCOP(credit.saldoCuotaCOP)}</dd>
              </>
            )}
          </dl>

          {credit.saldoFavorCOP > 0 && credit.aplicableCOP <= 0 && (
            <p className="text-xs text-slate-300">
              No tiene una cuota a la cual aplicarlo. El saldo se conserva para su próxima membresía.
            </p>
          )}

          {credit.movimientos.length > 0 ? (
            <div className="space-y-2">
              <h2 className="text-xs font-semibold uppercase text-slate-300">Movimientos</h2>
              <CreditMovementList movimientos={credit.movimientos} />
            </div>
          ) : (
            <p className="text-xs text-slate-400">No tiene movimientos de saldo a favor.</p>
          )}
        </>
      )}

      {applyError && (
        <p
          role="alert"
          className="flex items-start gap-1.5 rounded-xl border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300"
        >
          <AlertCircle size={14} className="mt-px shrink-0" aria-hidden="true" />
          <span>
            <span className="sr-only">Error:</span> {applyError}
          </span>
        </p>
      )}
      <p role="status" className="flex items-center gap-1.5 text-xs font-semibold text-emerald-300">
        {aplicado && (
          <>
            <CheckCircle2 size={14} className="shrink-0" aria-hidden="true" /> {aplicado}
          </>
        )}
      </p>

      <div className="flex flex-wrap justify-end gap-2.5">
        <button
          type="button"
          onClick={onClose}
          className="rounded-xl bg-slate-800 px-4 py-2 text-xs font-semibold text-slate-300 hover:bg-slate-700"
        >
          Cerrar
        </button>
        {credit && credit.aplicableCOP > 0 && (
          <button
            type="button"
            onClick={handleApply}
            disabled={applying}
            className="rounded-xl bg-blue-600 px-4 py-2 text-xs font-semibold text-white hover:bg-blue-500 disabled:opacity-50"
          >
            {applying ? 'Aplicando…' : `Aplicar ${formatCOP(credit.aplicableCOP)} a la cuota`}
          </button>
        )}
      </div>
    </div>
  );
}
