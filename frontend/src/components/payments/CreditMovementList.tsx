import type { MemberCreditMovement } from '../../models';
import { formatCOP } from '../../utils/currency';
import { formatPeriodDate } from '../../utils/membershipDebt';

/** Movimientos del saldo a favor, del más reciente al más antiguo. */
export default function CreditMovementList({ movimientos }: { movimientos: MemberCreditMovement[] }) {
  return (
    <ul role="list" className="space-y-1.5 text-xs">
      {movimientos.map((m) => (
        <li key={m.id} className="flex items-start justify-between gap-4 rounded-xl border border-slate-800 bg-slate-950 p-3">
          <div className="min-w-0">
            <p className="font-semibold text-slate-200">{m.tipo === 'GENERADO' ? 'Entró' : 'Se aplicó'}</p>
            <p className="break-words text-slate-400">
              {formatPeriodDate(m.fecha)} · {m.detalle}
            </p>
          </div>
          <p className={`shrink-0 font-semibold ${m.tipo === 'GENERADO' ? 'text-emerald-300' : 'text-slate-200'}`}>
            {m.tipo === 'GENERADO' ? '+' : '−'}
            {formatCOP(m.montoCOP)}
          </p>
        </li>
      ))}
    </ul>
  );
}
