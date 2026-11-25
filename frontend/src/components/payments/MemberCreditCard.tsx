import { useEffect, useState } from 'react';
import type { SyntheticEvent } from 'react';
import { PiggyBank } from 'lucide-react';
import type { MemberCreditMovement } from '../../models';
import { memberCreditService } from '../../services/api/memberCreditService';
import { formatCOP } from '../../utils/currency';
import CreditMovementList from './CreditMovementList';

interface MemberCreditCardProps {
  usuarioId: number;
  saldoFavorCOP: number;
}

/** Saldo a favor en el portal del deportista. Los movimientos se piden al abrirlos. */
export default function MemberCreditCard({ usuarioId, saldoFavorCOP }: MemberCreditCardProps) {
  const [movimientos, setMovimientos] = useState<MemberCreditMovement[] | null>(null);
  const [abierto, setAbierto] = useState(false);
  const [fallo, setFallo] = useState(false);

  // Se vuelven a pedir si el saldo cambió mientras estaban a la vista
  useEffect(() => {
    if (!abierto) return;
    let vigente = true;
    memberCreditService
      .get(usuarioId)
      .then((credito) => {
        if (!vigente) return;
        setMovimientos(credito.movimientos);
        setFallo(false);
      })
      .catch(() => {
        if (vigente) setFallo(true);
      });
    return () => {
      vigente = false;
    };
  }, [abierto, usuarioId, saldoFavorCOP]);

  return (
    <section
      aria-label="Saldo a favor"
      className="space-y-2 rounded-2xl border border-slate-800 bg-slate-900/90 p-5 text-xs"
    >
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="flex items-center gap-2 text-sm font-bold text-slate-100">
          <PiggyBank size={17} className="shrink-0 text-emerald-400" aria-hidden="true" /> Saldo a favor
        </h2>
        <p className="text-base font-bold text-emerald-300">{formatCOP(saldoFavorCOP)}</p>
      </div>
      <p className="text-slate-400">
        Es lo que sobró de tus pagos. Administración o contabilidad lo aplican a tu cuota más antigua.
      </p>
      <details onToggle={(e: SyntheticEvent<HTMLDetailsElement>) => setAbierto(e.currentTarget.open)}>
        <summary className="w-fit cursor-pointer py-1 font-semibold text-blue-400 hover:text-blue-300">
          Ver movimientos
        </summary>
        <div className="pt-2">
          {fallo ? (
            <p role="alert" className="text-amber-300">
              No fue posible consultar los movimientos. Ciérralos y vuelve a abrirlos para intentar de nuevo.
            </p>
          ) : movimientos === null ? (
            <p className="text-slate-400">Cargando movimientos…</p>
          ) : (
            <CreditMovementList movimientos={movimientos} />
          )}
        </div>
      </details>
    </section>
  );
}
