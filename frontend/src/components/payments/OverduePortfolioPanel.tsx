import { useCallback, useEffect, useId, useState } from 'react';
import TableRegion from '../common/TableRegion';
import toast from 'react-hot-toast';
import {
  ShieldAlert,
  CheckCircle2,
  XCircle,
  RefreshCw,
  AlertTriangle,
  DollarSign,
} from 'lucide-react';
import { OverduePortfolioItem } from '../../models';
import { paymentService } from '../../services/api/paymentService';
import { formatPeriodDate } from '../../utils/membershipDebt';
import MemberCreditDialog from './MemberCreditDialog';

const formatCurrency = (amount: number) =>
  new Intl.NumberFormat('es-CO', {
    style: 'currency',
    currency: 'COP',
    minimumFractionDigits: 0,
  }).format(amount);

export type OverduePortfolioViewFilter = 'todos' | 'por-vencer' | 'en-mora';

interface OverduePortfolioPanelProps {
  initialView?: OverduePortfolioViewFilter;
}

export default function OverduePortfolioPanel({ initialView = 'todos' }: OverduePortfolioPanelProps = {}) {
  const captionId = useId();
  const [items, setItems] = useState<OverduePortfolioItem[]>([]);
  const [viewFilter, setViewFilter] = useState<OverduePortfolioViewFilter>(initialView);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [togglingId, setTogglingId] = useState<number | null>(null);
  const [creditUserId, setCreditUserId] = useState<number | null>(null);

  useEffect(() => {
    setViewFilter(initialView);
  }, [initialView]);

  const fetchPortfolio = useCallback(async () => {
    if (typeof paymentService.getOverduePortfolio !== 'function') return;
    setLoading(true);
    setError(null);
    try {
      const data = await paymentService.getOverduePortfolio();
      setItems(data ?? []);
    } catch (err: any) {
      setError(
        err?.response?.data?.message ||
          'No fue posible consultar la cartera en mora acumulable.'
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchPortfolio();
  }, [fetchPortfolio]);

  const handleToggleAuthorization = async (item: OverduePortfolioItem) => {
    if (typeof paymentService.authorizeOverdueTraining !== 'function') return;
    const nextAuth = !item.autorizadoEntrenarEnMora;
    setTogglingId(item.usuarioId);
    try {
      const updated = await paymentService.authorizeOverdueTraining(
        item.usuarioId,
        nextAuth
      );
      setItems((prev) =>
        prev.map((row) => (row.usuarioId === item.usuarioId ? updated : row))
      );
      toast.success(
        nextAuth
          ? `${item.nombreCompleto} quedó autorizado para seguir entrenando en mora (Carnet QR ACTIVO).`
          : `Se revocó la autorización de entrenamiento en mora para ${item.nombreCompleto}.`
      );
    } catch (err: any) {
      toast.error(
        err?.response?.data?.message ||
          'No fue posible actualizar la autorización de entrenamiento en mora.'
      );
    } finally {
      setTogglingId(null);
    }
  };

  const totalDeudaCOP = items.reduce((acc, cur) => acc + (cur.deudaAcumuladaCOP || 0), 0);
  const totalPorPagarCOP = items.reduce((acc, cur) => acc + (cur.porPagarCOP || 0), 0);
  const visibleItems = items.filter((item) => {
    if (viewFilter === 'por-vencer') return item.cuotasPorPagar > 0;
    if (viewFilter === 'en-mora') return item.mesesEnMora > 0;
    return true;
  });

  return (
    <div className="space-y-5">
      <div className="bg-slate-900/90 border border-slate-800 rounded-2xl p-5 flex flex-wrap items-center justify-between gap-4">
        <div>
          <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
            <ShieldAlert size={18} className="text-amber-400" /> Cartera en Mora Acumulable (Sin Intereses ni Recargos)
          </h2>
          <p className="text-xs text-slate-400 mt-0.5">
            Se paga mes vencido: la cuota de un periodo se paga desde que termina hasta el día 15 siguiente, y desde el 16 queda vencida. Cada cuota vale la mensualidad, sin intereses, impuestos ni recargos. Los pagos cubren primero la cuota más antigua y lo que sobra queda como saldo a favor del deportista. Al cancelarse una membresía su deuda deja de crecer. Puedes autorizar que el deportista siga entrenando y mantenga activo su Carnet QR mientras se pone al día.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <div className="inline-flex rounded-xl bg-slate-950 border border-slate-800 p-1 text-xs">
            {(
              [
                { key: 'todos', label: 'Todos' },
                { key: 'por-vencer', label: 'Por pagar a tiempo' },
                { key: 'en-mora', label: 'En mora' },
              ] as const
            ).map((opt) => (
              <button
                key={opt.key}
                type="button"
                aria-pressed={viewFilter === opt.key}
                onClick={() => setViewFilter(opt.key)}
                className={`px-2.5 py-1 rounded-lg font-semibold transition-colors ${
                  viewFilter === opt.key
                    ? 'bg-blue-600 text-white'
                    : 'text-slate-400 hover:text-slate-200'
                }`}
              >
                {opt.label}
              </button>
            ))}
          </div>
          <div className="px-3.5 py-2 rounded-xl bg-slate-950 border border-slate-800 text-xs">
            <span className="text-slate-400">Por Pagar a Tiempo: </span>
            <strong className="text-slate-100 font-bold">{formatCurrency(totalPorPagarCOP)}</strong>
          </div>
          <div className="px-3.5 py-2 rounded-xl bg-slate-950 border border-slate-800 text-xs">
            <span className="text-slate-400">Deuda Acumulada Total: </span>
            <strong className="text-amber-300 font-bold">{formatCurrency(totalDeudaCOP)}</strong>
          </div>
          <button
            type="button"
            onClick={fetchPortfolio}
            disabled={loading}
            className="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 text-xs font-semibold"
          >
            <RefreshCw size={13} className={loading ? 'animate-spin text-blue-400' : ''} />
            Actualizar
          </button>
        </div>
      </div>

      {error && (
        <div role="alert" className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl text-xs flex items-center gap-2">
          <AlertTriangle size={16} /> {error}
        </div>
      )}

      <div className="bg-slate-900/90 border border-slate-800 rounded-2xl overflow-hidden">
        <TableRegion captionId={captionId}>
          <table className="w-full text-left border-collapse">
            <caption id={captionId} className="sr-only">Cartera en mora por deportista</caption>
            <thead>
              <tr className="bg-slate-950/70 border-b border-slate-800 text-xs uppercase tracking-wider text-slate-400">
                <th scope="col" className="p-4 font-semibold">Deportista</th>
                <th scope="col" className="p-4 font-semibold">Por Pagar</th>
                <th scope="col" className="p-4 font-semibold text-center">Cuotas Vencidas</th>
                <th scope="col" className="p-4 font-semibold">Total Liquidado</th>
                <th scope="col" className="p-4 font-semibold">Abonos Aprobados</th>
                <th scope="col" className="p-4 font-semibold">Deuda Acumulada</th>
                <th scope="col" className="p-4 font-semibold">Saldo a Favor</th>
                <th scope="col" className="p-4 font-semibold text-center">Permiso Entrenar / QR</th>
                <th scope="col" className="p-4 font-semibold text-right">Acción</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-800/80 text-xs">
              {loading && items.length === 0 ? (
                [1, 2].map((r) => (
                  <tr key={r} className="animate-pulse">
                    <td colSpan={9} className="p-4">
                      <div className="h-8 bg-slate-800 rounded-lg" />
                    </td>
                  </tr>
                ))
              ) : visibleItems.length === 0 ? (
                <tr>
                  <td colSpan={9} className="p-10 text-center text-slate-400">
                    <DollarSign size={24} className="mx-auto text-emerald-400 mb-2" />
                    {viewFilter === 'por-vencer'
                      ? 'No hay deportistas con cuotas por pagar a tiempo en este momento.'
                      : viewFilter === 'en-mora'
                        ? 'No hay deportistas con cuotas vencidas en mora en este momento.'
                        : 'Excelente: No hay deportistas con cartera en mora ni saldos vencidos pendientes.'}
                  </td>
                </tr>
              ) : (
                visibleItems.map((item) => (
                  <tr key={item.usuarioId} className="hover:bg-slate-800/40 transition-colors">
                    <th scope="row" className="p-4 text-left font-normal">
                      <div className="font-bold text-slate-100 text-sm">{item.nombreCompleto}</div>
                      <div className="text-[11px] text-slate-400 mt-0.5">
                        {item.tipoDocumento} {item.numeroDocumento} · {item.modalidad}{' '}
                        {item.categoria ? `(${item.categoria})` : ''}
                      </div>
                    </th>
                    <td className="p-4 text-slate-300 font-medium">
                      {formatCurrency(item.porPagarCOP)}
                      {item.cuotasPorPagar > 0 && item.mesesEnMora === 0 && item.fechaLimitePago && (
                        <p className="mt-0.5 text-[11px] font-normal text-slate-400">
                          Hasta el {formatPeriodDate(item.fechaLimitePago)}
                        </p>
                      )}
                    </td>
                    <td className="p-4 text-center">
                      <span className="px-2.5 py-1 rounded-full bg-rose-500/15 text-rose-300 border border-rose-500/30 font-bold">
                        {item.mesesEnMora} {item.mesesEnMora === 1 ? 'cuota' : 'cuotas'}
                      </span>
                    </td>
                    <td className="p-4 text-slate-300 font-medium">
                      {formatCurrency(item.totalLiquidadoSinRecargosCOP)}
                    </td>
                    <td className="p-4 text-emerald-300 font-medium">
                      {formatCurrency(item.totalAbonadoAprobadoCOP)}
                    </td>
                    <td className="p-4 font-bold text-amber-300 text-sm">
                      {formatCurrency(item.deudaAcumuladaCOP)}
                      {item.membresias.some((d) => d.moraCongelada && d.cuotasVencidas > 0) && (
                        <p className="mt-0.5 text-[11px] font-normal text-slate-400">
                          Incluye la deuda congelada de una membresía cancelada o reemplazada.
                        </p>
                      )}
                    </td>
                    <td className="p-4 text-slate-300 font-medium">
                      {formatCurrency(item.saldoFavorCOP)}
                      {item.tieneMovimientosSaldoFavor && (
                        <button
                          type="button"
                          onClick={() => setCreditUserId(item.usuarioId)}
                          aria-label={`Ver el saldo a favor de ${item.nombreCompleto}`}
                          className="mt-1 block whitespace-nowrap rounded-lg border border-slate-700 bg-slate-800 px-2.5 py-1 text-[11px] font-semibold text-slate-200 hover:bg-slate-700"
                        >
                          {item.saldoFavorCOP > 0 ? 'Ver o aplicar' : 'Ver movimientos'}
                        </button>
                      )}
                    </td>
                    <td className="p-4 text-center">
                      {item.autorizadoEntrenarEnMora ? (
                        <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-emerald-500/15 text-emerald-300 border border-emerald-500/30 font-bold">
                          <CheckCircle2 size={12} /> Autorizado (QR Activo)
                        </span>
                      ) : (
                        <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-slate-800 text-slate-300 border border-slate-700 font-semibold">
                          <XCircle size={12} /> No autorizado
                        </span>
                      )}
                    </td>
                    <td className="p-4 text-right">
                      <button
                        type="button"
                        disabled={togglingId === item.usuarioId}
                        onClick={() => handleToggleAuthorization(item)}
                        className={`px-3 py-1.5 rounded-xl text-xs font-semibold transition-colors ${
                          item.autorizadoEntrenarEnMora
                            ? 'bg-rose-500/15 text-rose-300 border border-rose-500/30 hover:bg-rose-500/25'
                            : 'bg-emerald-700 hover:bg-emerald-800 text-white'
                        }`}
                      >
                        {item.autorizadoEntrenarEnMora
                          ? 'Revocar permiso'
                          : 'Autorizar entrenar en mora'}
                      </button>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </TableRegion>
      </div>

      <MemberCreditDialog
        usuarioId={creditUserId}
        onApplied={fetchPortfolio}
        onClose={() => setCreditUserId(null)}
      />
    </div>
  );
}
