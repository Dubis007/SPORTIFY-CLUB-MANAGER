import type { OverdueMembershipDetail } from '../../models';
import { formatCOP } from '../../utils/currency';
import { cuotasPorPagarTexto, cuotasVencidasTexto, formatPeriodDate } from '../../utils/membershipDebt';

interface MembershipBalanceProps {
  debt: OverdueMembershipDetail;
  /** ADMIN o CONTADOR autorizaron que siga entrenando (y con el carnet QR activo) mientras se pone al día. */
  autorizadoEntrenarEnMora: boolean;
}

const describirEstado = (debt: OverdueMembershipDetail): { texto: string; clase: string } => {
  if (debt.cuotasVencidas > 0) {
    return {
      texto: `${cuotasVencidasTexto(debt.cuotasVencidas)}: debes ${formatCOP(debt.deudaCOP)} sin recargos`,
      clase: 'text-amber-300',
    };
  }
  if (debt.cuotasPorPagar > 0) {
    return {
      texto: `${cuotasPorPagarTexto(debt.cuotasPorPagar)}: ${formatCOP(debt.porPagarCOP)} hasta el ${formatPeriodDate(debt.fechaLimitePago)}`,
      clase: 'text-amber-300',
    };
  }
  if (!debt.admitePagos) {
    return { texto: 'Sin saldo pendiente. Los pagos nuevos van a tu membresía vigente.', clase: 'text-slate-400' };
  }
  return { texto: 'Al día. El periodo en curso se paga cuando termina.', clase: 'text-emerald-300' };
};

/** Estado de cuenta de una membresía en el portal del deportista, sin intereses, impuestos ni recargos. */
export default function MembershipBalance({ debt, autorizadoEntrenarEnMora }: MembershipBalanceProps) {
  const enMora = debt.cuotasVencidas > 0;
  const estado = describirEstado(debt);

  return (
    <div className="mb-4 space-y-1.5 rounded-xl border border-slate-800 bg-slate-950 p-3 text-xs">
      <p className={`font-semibold ${estado.clase}`}>{estado.texto}</p>
      {enMora && debt.cuotasPorPagar > 0 && (
        <p className="text-slate-300">
          Además, {cuotasPorPagarTexto(debt.cuotasPorPagar)}: {formatCOP(debt.porPagarCOP)}.
        </p>
      )}
      {debt.moraCongelada && debt.admitePagos && (
        <p className="text-slate-400">
          La deuda dejó de crecer el {formatPeriodDate(debt.fechaCorteMora)}, cuando esta membresía se canceló o se
          reemplazó.
        </p>
      )}
      {debt.admitePagos && (
        <dl className="grid grid-cols-[1fr_auto] gap-x-4 gap-y-0.5 text-slate-400">
          <dt>Próxima cuota</dt>
          <dd className="text-right text-slate-200">{formatCOP(debt.valorCuotaCOP)}</dd>
          <dt>Periodo</dt>
          <dd className="text-right text-slate-200">
            {formatPeriodDate(debt.periodoDesde)} al {formatPeriodDate(debt.periodoHasta)}
          </dd>
          <dt>Fecha límite de pago</dt>
          <dd className="text-right text-slate-200">{formatPeriodDate(debt.fechaLimitePago)}</dd>
          {debt.abonadoCuotaCOP > 0 && (
            <>
              <dt>Abonos aprobados</dt>
              <dd className="text-right text-slate-200">{formatCOP(debt.abonadoCuotaCOP)}</dd>
            </>
          )}
          <dt>Falta de esa cuota</dt>
          <dd className="text-right font-semibold text-slate-100">{formatCOP(debt.saldoCuotaCOP)}</dd>
        </dl>
      )}
      {debt.abonosPendientesCOP > 0 && (
        <p className="border-t border-slate-800 pt-1.5 text-slate-300">
          Abonos en revisión: {formatCOP(debt.abonosPendientesCOP)}. No descuentan de la cuota hasta que se aprueben.
        </p>
      )}
      {enMora && !debt.moraCongelada && (
        <p className="text-slate-400">
          {autorizadoEntrenarEnMora
            ? 'Tienes autorización para seguir entrenando mientras te pones al día.'
            : 'Mientras debas cuotas vencidas tu carnet QR aparece inactivo, salvo que administración o contabilidad autoricen que sigas entrenando.'}
        </p>
      )}
    </div>
  );
}
