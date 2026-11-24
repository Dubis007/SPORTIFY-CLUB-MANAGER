import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import toast from 'react-hot-toast';
import {
  Calculator,
  CheckCircle2,
  AlertTriangle,
  Search,
  RefreshCw,
  FileCheck,
  X,
} from 'lucide-react';
import { AttendanceBillingAuditItem } from '../../models';
import { attendanceBillingService } from '../../services/api/attendanceBillingService';
import { getColombiaDateParts } from '../../utils/colombiaTime';

const CATEGORIES = [
  'PRINCIPIANTE',
  'INTERMEDIO',
  'AVANZADO',
  'PRECLUB',
  'MENORES',
  'TRANSICION',
  'PREJUVENIL',
  'JUVENIL',
  'MAYORES',
];

const formatCurrency = (amount: number) =>
  new Intl.NumberFormat('es-CO', {
    style: 'currency',
    currency: 'COP',
    minimumFractionDigits: 0,
  }).format(amount);

// React aplica `autoFocus` llamando a focus() al montar, con el diálogo todavía cerrado. Con el atributo real
// es el propio <dialog> el que enfoca este campo al abrirse con showModal().
const markAutofocus = (element: HTMLElement | null) => {
  element?.setAttribute('autofocus', '');
};

export default function AttendanceBillingPanel() {
  const settleDialogRef = useRef<HTMLDialogElement>(null);
  const currentCol = useMemo(() => getColombiaDateParts(), []);
  const [year, setYear] = useState<number>(currentCol.year);
  const [month, setMonth] = useState<number>(currentCol.month);
  const [search, setSearch] = useState<string>('');
  const [categoria, setCategoria] = useState<string>('ALL');

  const [items, setItems] = useState<AttendanceBillingAuditItem[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const [settlingItem, setSettlingItem] = useState<AttendanceBillingAuditItem | null>(null);
  const [selectedTipo, setSelectedTipo] = useState<'COMPLETO' | 'MITAD' | 'CASO_ESPECIAL'>(
    'COMPLETO'
  );
  const [observacion, setObservacion] = useState<string>('');
  const [saving, setSaving] = useState<boolean>(false);

  const fetchAudit = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await attendanceBillingService.getMonthlyAudit({
        year,
        month,
        search: search.trim() || undefined,
        categoria: categoria !== 'ALL' ? categoria : undefined,
      });
      setItems(data ?? []);
    } catch (err: any) {
      setError(
        err?.response?.data?.message ||
          'No fue posible consultar la auditoría de asistencias para cobros.'
      );
    } finally {
      setLoading(false);
    }
  }, [year, month, search, categoria]);

  useEffect(() => {
    fetchAudit();
  }, [fetchAudit]);

  // <dialog> nativo abierto como modal: página inerte, foco contenido, cierre con Esc y foco de vuelta al
  // botón de la fila que lo abrió, sin role, aria-modal ni manejadores de teclado propios.
  const isSettleOpen = settlingItem !== null;
  useEffect(() => {
    const dialog = settleDialogRef.current;
    if (!dialog) return;

    if (isSettleOpen && !dialog.open) {
      dialog.showModal();
    } else if (!isSettleOpen && dialog.open) {
      dialog.close();
    }
  }, [isSettleOpen]);

  const closeSettleDialog = () => settleDialogRef.current?.close();

  const openSettleModal = (
    item: AttendanceBillingAuditItem,
    presetTipo?: 'COMPLETO' | 'MITAD' | 'CASO_ESPECIAL'
  ) => {
    setSettlingItem(item);
    const initialTipo =
      presetTipo ||
      (item.tipoLiquidacionAplicada as 'COMPLETO' | 'MITAD' | 'CASO_ESPECIAL') ||
      (item.tipoLiquidacionSugerida === 'COMPLETO' ? 'COMPLETO' : 'MITAD');
    setSelectedTipo(initialTipo);
    setObservacion(item.observacionLiquidacion || '');
  };

  const handleQuickAutomaticSettle = async (item: AttendanceBillingAuditItem) => {
    try {
      const updated = await attendanceBillingService.settleMonthlyBilling({
        usuarioId: item.usuarioId,
        anio: item.anio,
        mes: item.mes,
        tipoLiquidacion: 'AUTOMATICO',
      });
      setItems((prev) =>
        prev.map((row) => (row.usuarioId === item.usuarioId ? updated : row))
      );
      toast.success(
        `Liquidación ${updated.tipoLiquidacionAplicada} (${formatCurrency(
          updated.montoFinalCobrarCOP
        )}) registrada para ${item.nombreCompleto}.`
      );
    } catch (err: any) {
      toast.error(err?.response?.data?.message || 'No fue posible guardar la liquidación.');
    }
  };

  const handleSaveSettlement = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!settlingItem) return;

    if (selectedTipo === 'CASO_ESPECIAL' && observacion.trim().length < 5) {
      toast.error(
        'Para aplicar Caso Especial ((PrecioPlan / 30) * díasAsistidos) es obligatorio registrar una observación.'
      );
      return;
    }

    setSaving(true);
    try {
      const updated = await attendanceBillingService.settleMonthlyBilling({
        usuarioId: settlingItem.usuarioId,
        anio: settlingItem.anio,
        mes: settlingItem.mes,
        tipoLiquidacion: selectedTipo,
        observacion: observacion.trim() || null,
      });
      setItems((prev) =>
        prev.map((row) => (row.usuarioId === settlingItem.usuarioId ? updated : row))
      );
      toast.success(
        `Liquidación guardada: ${updated.tipoLiquidacionAplicada} por ${formatCurrency(
          updated.montoFinalCobrarCOP
        )}.`
      );
      closeSettleDialog();
    } catch (err: any) {
      toast.error(
        err?.response?.data?.message || 'No fue posible registrar la liquidación mensual.'
      );
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-5">
      <div className="bg-slate-900/90 border border-slate-800 rounded-2xl p-5 space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-800 pb-3">
          <div>
            <h2 className="text-base font-bold text-slate-100 flex items-center gap-2">
              <Calculator size={18} className="text-emerald-400" /> Auditoría Mensual de Asistencias y Liquidación de Cobros
            </h2>
            <p className="text-xs text-slate-400 mt-0.5">
              Solo suman al cobro <strong className="text-emerald-300">PRESENTE</strong> y{' '}
              <strong className="text-amber-300">TARDE</strong>: &ge; 16 asistencias ={' '}
              <strong>100% Mes Completo</strong> · &le; 15 asistencias = <strong>50% Medio Mes</strong> ·{' '}
              <strong>Caso Especial</strong>: (PrecioPlan / 30) &times; díasAsistidos con observación obligatoria.
            </p>
          </div>
          <button
            type="button"
            onClick={fetchAudit}
            disabled={loading}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 text-xs font-semibold"
          >
            <RefreshCw size={13} className={loading ? 'animate-spin text-blue-400' : ''} />
            Recalcular
          </button>
        </div>

        {/* Filtros de Mes, Año, Categoría y Deportista */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
          <div className="relative">
            <Search
              size={14}
              className="absolute left-3 top-1/2 -translate-y-1/2 text-slate-400"
            />
            <input
              type="text"
              aria-label="Buscar deportista en liquidación"
              placeholder="Buscar deportista o documento..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="w-full pl-9 pr-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500"
            />
          </div>

          <select
            aria-label="Mes de liquidación"
            value={month}
            onChange={(e) => setMonth(Number(e.target.value))}
            className="px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100"
          >
            {[1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12].map((m) => (
              <option key={m} value={m}>
                Mes {m} / {year}
              </option>
            ))}
          </select>

          <input
            type="number"
            aria-label="Año de liquidación"
            min={2024}
            max={2030}
            value={year}
            onChange={(e) => setYear(Number(e.target.value))}
            className="px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100"
          />

          <select
            aria-label="Categoría en liquidación"
            value={categoria}
            onChange={(e) => setCategoria(e.target.value)}
            className="px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100"
          >
            <option value="ALL">Todas las categorías</option>
            {CATEGORIES.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </div>
      </div>

      {error && (
        <div className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl text-xs flex items-center gap-2">
          <AlertTriangle size={16} /> {error}
        </div>
      )}

      <div className="bg-slate-900/90 border border-slate-800 rounded-2xl overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse">
            <caption className="sr-only">Liquidación mensual de asistencias por deportista</caption>
            <thead>
              <tr className="bg-slate-950/70 border-b border-slate-800 text-xs uppercase tracking-wider text-slate-400">
                <th scope="col" className="p-4 font-semibold">Deportista</th>
                <th scope="col" className="p-4 font-semibold">Plan Base</th>
                <th scope="col" className="p-4 font-semibold text-center">Asistencias Efectivas</th>
                <th scope="col" className="p-4 font-semibold">Sugerido (&ge;16 / &le;15)</th>
                <th scope="col" className="p-4 font-semibold">Caso Especial (/30*días)</th>
                <th scope="col" className="p-4 font-semibold">Liquidación Aplicada</th>
                <th scope="col" className="p-4 font-semibold text-right">Acciones</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-800/80 text-xs">
              {loading && items.length === 0 ? (
                [1, 2, 3].map((r) => (
                  <tr key={r} className="animate-pulse">
                    <td colSpan={7} className="p-4">
                      <div className="h-8 bg-slate-800 rounded-lg" />
                    </td>
                  </tr>
                ))
              ) : items.length === 0 ? (
                <tr>
                  <td colSpan={7} className="p-10 text-center text-slate-400">
                    No hay deportistas para liquidar en el periodo y filtros seleccionados.
                  </td>
                </tr>
              ) : (
                items.map((item) => (
                  <tr key={item.usuarioId} className="hover:bg-slate-800/40 transition-colors">
                    <td className="p-4">
                      <div className="font-bold text-slate-100 text-sm">{item.nombreCompleto}</div>
                      <div className="text-[11px] text-slate-400 mt-0.5">
                        {item.tipoDocumento} {item.numeroDocumento} · {item.modalidad}{' '}
                        {item.categoria ? `(${item.categoria})` : ''}
                      </div>
                    </td>
                    <td className="p-4">
                      <div className="font-semibold text-slate-200">{item.planNombre}</div>
                      <div className="text-slate-400">{formatCurrency(item.precioBasePlanCOP)}</div>
                    </td>
                    <td className="p-4 text-center">
                      <span
                        className={`inline-block px-2.5 py-1 rounded-full font-bold ${
                          item.asistenciasEfectivas >= 16
                            ? 'bg-emerald-500/15 text-emerald-300 border border-emerald-500/30'
                            : 'bg-amber-500/15 text-amber-300 border border-amber-500/30'
                        }`}
                      >
                        {item.asistenciasEfectivas} días
                      </span>
                      <div className="text-[10px] text-slate-400 mt-1">
                        P:{item.totalPresente} T:{item.totalTarde} | A:{item.totalAusente} E:{item.totalExcusa}
                      </div>
                    </td>
                    <td className="p-4">
                      <span className="font-bold text-slate-100">
                        {formatCurrency(item.montoSugeridoCOP)}
                      </span>
                      <div className="text-[10px] text-blue-300 font-semibold">
                        {item.tipoLiquidacionSugerida} (
                        {item.tipoLiquidacionSugerida === 'COMPLETO' ? '100%' : '50%'})
                      </div>
                    </td>
                    <td className="p-4">
                      <span className="font-semibold text-indigo-300">
                        {formatCurrency(item.montoCasoEspecialSugeridoCOP)}
                      </span>
                      <div className="text-[10px] text-slate-400">
                        ({formatCurrency(item.precioBasePlanCOP)} / 30) &times;{' '}
                        {item.asistenciasEfectivas}
                      </div>
                    </td>
                    <td className="p-4">
                      <div className="flex items-center gap-1.5">
                        <span
                          className={`px-2 py-0.5 rounded-full text-[10px] font-bold ${
                            item.estadoLiquidacionActual === 'LIQUIDADA'
                              ? 'bg-emerald-500/15 text-emerald-300 border border-emerald-500/30'
                              : 'bg-slate-800 text-slate-300 border border-slate-700'
                          }`}
                        >
                          {item.estadoLiquidacionActual} · {item.tipoLiquidacionAplicada}
                        </span>
                      </div>
                      <div className="font-bold text-sm text-slate-100 mt-1">
                        {formatCurrency(item.montoFinalCobrarCOP)}
                      </div>
                      {item.observacionLiquidacion && (
                        <div className="text-[11px] text-amber-300 italic mt-0.5">
                          “{item.observacionLiquidacion}”
                        </div>
                      )}
                    </td>
                    <td className="p-4 text-right space-x-1.5 whitespace-nowrap">
                      <button
                        type="button"
                        onClick={() => handleQuickAutomaticSettle(item)}
                        className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-emerald-600/20 text-emerald-300 border border-emerald-500/30 hover:bg-emerald-600/30"
                      >
                        <CheckCircle2 size={12} /> Liquidar Sugerido
                      </button>
                      <button
                        type="button"
                        onClick={() => openSettleModal(item, 'CASO_ESPECIAL')}
                        className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-indigo-600/20 text-indigo-300 border border-indigo-500/30 hover:bg-indigo-600/30"
                      >
                        <FileCheck size={12} /> Caso Especial / Ajustar
                      </button>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Modal de Liquidación y Caso Especial con Observación Obligatoria */}
      <dialog
        ref={settleDialogRef}
        aria-labelledby="settle-dialog-title"
        onClose={() => setSettlingItem(null)}
        className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {settlingItem && (
          <div className="space-y-4">
            <div className="flex items-center justify-between border-b border-slate-800 pb-3">
              <div>
                <h1 id="settle-dialog-title" className="text-base font-bold text-slate-100">
                  Liquidar Mes · {settlingItem.nombreCompleto}
                </h1>
                <p className="text-xs text-slate-400">
                  Asistencias efectivas: <strong>{settlingItem.asistenciasEfectivas} días</strong> ·
                  Plan: {settlingItem.planNombre} ({formatCurrency(settlingItem.precioBasePlanCOP)})
                </p>
              </div>
              <button
                type="button"
                onClick={closeSettleDialog}
                aria-label="Cerrar liquidación"
                className="text-slate-400 hover:text-slate-200"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>

            <form onSubmit={handleSaveSettlement} noValidate className="space-y-4">
              <div>
                <label htmlFor="settle-tipo" className="block text-xs font-semibold text-slate-300 mb-1">
                  Modalidad de Liquidación Mensual
                </label>
                <select
                  ref={markAutofocus}
                  id="settle-tipo"
                  name="tipoLiquidacion"
                  value={selectedTipo}
                  onChange={(e) =>
                    setSelectedTipo(
                      e.target.value as 'COMPLETO' | 'MITAD' | 'CASO_ESPECIAL'
                    )
                  }
                  className="w-full px-3.5 py-2.5 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100"
                >
                  <option value="COMPLETO">
                    COMPLETO (100%) — {formatCurrency(settlingItem.precioBasePlanCOP)}
                  </option>
                  <option value="MITAD">
                    MITAD (50%) — {formatCurrency(settlingItem.precioBasePlanCOP * 0.5)}
                  </option>
                  <option value="CASO_ESPECIAL">
                    CASO ESPECIAL ((PrecioPlan/30)*{settlingItem.asistenciasEfectivas}) —{' '}
                    {formatCurrency(settlingItem.montoCasoEspecialSugeridoCOP)}
                  </option>
                </select>
              </div>

              <div>
                <label htmlFor="settle-observacion" className="block text-xs font-semibold text-slate-300 mb-1">
                  Observación de Auditoría{' '}
                  {selectedTipo === 'CASO_ESPECIAL' ? (
                    <span className="text-rose-400">(Obligatoria para Caso Especial *)</span>
                  ) : (
                    '(Opcional)'
                  )}
                </label>
                <textarea
                  id="settle-observacion"
                  name="observacion"
                  rows={3}
                  required={selectedTipo === 'CASO_ESPECIAL'}
                  value={observacion}
                  onChange={(e) => setObservacion(e.target.value)}
                  placeholder="Ej. Se autoriza liquidación proporcional por incapacidad médica o ingreso a mitad de mes..."
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 resize-none"
                />
              </div>

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={closeSettleDialog}
                  className="px-4 py-2 text-xs font-semibold bg-slate-800 text-slate-300 rounded-xl"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-xs font-semibold bg-blue-600 hover:bg-blue-500 disabled:opacity-50 text-white rounded-xl"
                >
                  {saving ? 'Guardando...' : 'Confirmar Liquidación'}
                </button>
              </div>
            </form>
          </div>
        )}
      </dialog>
    </div>
  );
}
