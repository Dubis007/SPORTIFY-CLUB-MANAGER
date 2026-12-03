import { useId, useState } from 'react';
import { Search } from 'lucide-react';
import type { PaymentFilters } from '../../services/api/paymentService';

interface PaymentFiltersBarProps {
  filters: PaymentFilters;
  totalCount: number;
  loading: boolean;
  onApply: (filters: PaymentFilters) => void;
}

const ESTADOS: { estado: PaymentFilters['estado']; label: string }[] = [
  { estado: undefined, label: 'Todos' },
  { estado: 'PENDIENTE', label: 'Pendientes' },
  { estado: 'APROBADO', label: 'Aprobados' },
  { estado: 'RECHAZADO', label: 'Rechazados' },
];

const inputClass =
  'w-full rounded-lg border border-slate-800 bg-slate-950 px-3 py-2 text-xs text-slate-100 outline-none focus:border-blue-500';
const labelClass = 'mb-1 block text-[11px] font-semibold text-slate-400';

/** Filtros del listado de pagos (HU-CONT-01): deportista o documento, fechas y estado. Los aplica el servidor. */
export default function PaymentFiltersBar({ filters, totalCount, loading, onApply }: PaymentFiltersBarProps) {
  const id = useId();
  const [buscar, setBuscar] = useState(filters.buscar ?? '');
  const [desde, setDesde] = useState(filters.desde ?? '');
  const [hasta, setHasta] = useState(filters.hasta ?? '');

  const apply = (estado: PaymentFilters['estado']) =>
    onApply({ estado, buscar: buscar.trim() || undefined, desde: desde || undefined, hasta: hasta || undefined });

  const clear = () => {
    setBuscar('');
    setDesde('');
    setHasta('');
    onApply({});
  };

  return (
    <search className="block space-y-3 rounded-xl border border-slate-800 bg-slate-900/70 p-3.5">
      <form
        onSubmit={(e) => {
          e.preventDefault();
          apply(filters.estado);
        }}
        className="flex flex-wrap items-end gap-3"
      >
        <div className="min-w-56 flex-1">
          <label htmlFor={`${id}-buscar`} className={labelClass}>
            Deportista, documento o número de pago
          </label>
          <input
            id={`${id}-buscar`}
            type="search"
            name="buscar"
            maxLength={100}
            value={buscar}
            onChange={(e) => setBuscar(e.target.value)}
            className={inputClass}
          />
        </div>
        <div>
          <label htmlFor={`${id}-desde`} className={labelClass}>
            Desde
          </label>
          <input
            id={`${id}-desde`}
            type="date"
            name="desde"
            max={hasta || undefined}
            value={desde}
            onChange={(e) => setDesde(e.target.value)}
            className={inputClass}
          />
        </div>
        <div>
          <label htmlFor={`${id}-hasta`} className={labelClass}>
            Hasta
          </label>
          <input
            id={`${id}-hasta`}
            type="date"
            name="hasta"
            min={desde || undefined}
            value={hasta}
            onChange={(e) => setHasta(e.target.value)}
            className={inputClass}
          />
        </div>
        <button
          type="submit"
          className="inline-flex items-center gap-1.5 rounded-lg bg-blue-600 px-3.5 py-2 text-xs font-semibold text-white hover:bg-blue-700"
        >
          <Search size={14} aria-hidden="true" /> Buscar pagos
        </button>
        <button
          type="button"
          onClick={clear}
          className="rounded-lg border border-slate-700 bg-slate-800 px-3.5 py-2 text-xs font-semibold text-slate-200 hover:bg-slate-700"
        >
          Quitar filtros
        </button>
      </form>
      <div role="group" aria-label="Estado del pago" className="flex flex-wrap items-center gap-1.5">
        {ESTADOS.map(({ estado, label }) => (
          <button
            key={label}
            type="button"
            aria-pressed={filters.estado === estado}
            onClick={() => apply(estado)}
            className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition-colors ${
              filters.estado === estado
                ? 'bg-blue-600 text-white'
                : 'border border-slate-800 bg-slate-950 text-slate-300 hover:bg-slate-800'
            }`}
          >
            {label}
          </button>
        ))}
      </div>
      <p role="status" className="sr-only">
        {!loading && `${totalCount} ${totalCount === 1 ? 'pago' : 'pagos'} con estos filtros`}
      </p>
    </search>
  );
}
