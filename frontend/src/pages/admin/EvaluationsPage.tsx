import React, { useEffect, useId, useRef, useState } from 'react';
import TableRegion from '../../components/common/TableRegion';
import toast from 'react-hot-toast';
import {
  Star,
  Plus,
  Edit2,
  Trash2,
  AlertTriangle,
  X,
  ListChecks,
  PenTool,
} from 'lucide-react';
import { useEvaluationsViewModel } from '../../viewmodels/useEvaluationsViewModel';
import { Evaluation } from '../../models';
import { escapeSafeText } from '../../utils/xssSanitizer';
import Pagination from '../../components/Pagination';
import ConfirmDialogModal, {
  useConfirmDialog,
} from '../../components/common/ConfirmDialogModal';
import FormError from '../../components/common/FormError';
import { markAutofocus } from '../../utils/dialogAutofocus';

export default function EvaluationsPage() {
  const captionId = useId();
  const modalTitleId = useId();
  const dialogRef = useRef<HTMLDialogElement>(null);
  const {
    evaluations,
    options,
    presetObservations,
    loading,
    error,
    formError,
    clearFormError,
    page,
    pageSize,
    totalCount,
    totalPages,
    setPage,
    changePageSize,
    createEvaluation,
    updateEvaluation,
    deleteEvaluation,
  } = useEvaluationsViewModel();
  const [showModal, setShowModal] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingEvaluation, setEditingEvaluation] = useState<Evaluation | null>(null);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (showModal && !dialog.open) {
      dialog.showModal();
    } else if (!showModal && dialog.open) {
      dialog.close();
    }
  }, [showModal]);

  // Regla Excluyente 1 de 2 (XOR): PREDETERMINADA (1 de las 10 oficiales) O PROPIA (texto libre)
  const [observationMode, setObservationMode] = useState<'PREDETERMINADA' | 'PROPIA'>(
    'PREDETERMINADA'
  );

  const [formData, setFormData] = useState({
    inscripcionId: '',
    puntaje: '',
    desempeno: 'Bueno',
    observacionPredeterminadaId: '1',
    observacionPropia: '',
  });

  const handleAddNew = () => {
    clearFormError();
    setEditingEvaluation(null);
    setObservationMode('PREDETERMINADA');
    setFormData({
      inscripcionId: '',
      puntaje: '8.0',
      desempeno: 'Bueno',
      observacionPredeterminadaId: '1',
      observacionPropia: '',
    });
    setShowModal(true);
  };

  const handleEdit = (evaluation: Evaluation) => {
    clearFormError();
    setEditingEvaluation(evaluation);
    const isPreset =
      evaluation.tipoObservacion === 'PREDETERMINADA' ||
      (evaluation.observacionPredeterminadaId && evaluation.observacionPredeterminadaId > 0);
    setObservationMode(isPreset ? 'PREDETERMINADA' : 'PROPIA');
    setFormData({
      inscripcionId: evaluation.inscripcionId.toString(),
      puntaje: evaluation.puntaje?.toString() || '0',
      desempeno: evaluation.desempeno || 'Bueno',
      observacionPredeterminadaId: evaluation.observacionPredeterminadaId
        ? String(evaluation.observacionPredeterminadaId)
        : '1',
      observacionPropia: isPreset ? '' : evaluation.comentarios || '',
    });
    setShowModal(true);
  };

  const { requestConfirm, confirmDialogProps } = useConfirmDialog();

  const athleteOf = (e: Evaluation) => e.usuarioNombre || `la inscripción #${e.inscripcionId}`;

  const handleDelete = (evaluation: Evaluation) => {
    requestConfirm({
      title: 'Eliminar observación técnica',
      description: `¿Deseas eliminar definitivamente la observación de ${athleteOf(evaluation)}${
        evaluation.competenciaNombre ? ` en ${evaluation.competenciaNombre}` : ''
      }?`,
      confirmLabel: 'Sí, eliminar',
      variant: 'danger',
      onConfirm: async () => {
        const ok = await deleteEvaluation(evaluation.id);
        if (ok !== false) toast.success('Observación eliminada.');
      },
    });
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();

    if (observationMode === 'PREDETERMINADA') {
      const presetId = parseInt(formData.observacionPredeterminadaId, 10);
      if (!presetId || presetId < 1 || presetId > 10) {
        toast.error('Selecciona una de las 10 observaciones predeterminadas de patinaje.');
        return;
      }
    } else {
      if (!formData.observacionPropia.trim()) {
        toast.error(
          'Debes redactar la observación propia o elegir una de las 10 predeterminadas (regla 1 de 2).'
        );
        return;
      }
    }

    setSaving(true);
    const payload: Partial<Evaluation> = {
      inscripcionId: parseInt(formData.inscripcionId, 10),
      puntaje: parseFloat(formData.puntaje) || 0,
      desempeno: formData.desempeno,
      observacionPredeterminadaId:
        observationMode === 'PREDETERMINADA'
          ? parseInt(formData.observacionPredeterminadaId, 10)
          : null,
      observacionPropia:
        observationMode === 'PROPIA' ? formData.observacionPropia.trim() : null,
      comentarios:
        observationMode === 'PROPIA' ? formData.observacionPropia.trim() : undefined,
    };

    const success = editingEvaluation
      ? await updateEvaluation(editingEvaluation.id, payload)
      : await createEvaluation(payload);
    setSaving(false);

    if (success) {
      toast.success(editingEvaluation ? 'Observación actualizada.' : 'Observación registrada.');
      setShowModal(false);
    }
  };

  const getPerformanceBadge = (desempeno?: string) => {
    switch (desempeno) {
      case 'SOBRESALIENTE':
        return 'bg-violet-500/15 text-violet-300 border border-violet-500/30';
      case 'Excelente':
        return 'bg-emerald-500/15 text-emerald-300 border border-emerald-500/30';
      case 'Bueno':
        return 'bg-blue-500/15 text-blue-300 border border-blue-500/30';
      default:
        return 'bg-amber-500/15 text-amber-300 border border-amber-500/30';
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between border-b border-slate-800 pb-4 gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Seguimiento Técnico Post-Competencia · Regla Excluyente 1 de 2
          </span>
          <h1 className="text-2xl font-bold text-slate-100 mt-0.5 flex items-center gap-2">
            <Star size={22} className="text-amber-400" /> Observaciones y Puntajes Post-Competencia
          </h1>
          <p className="text-slate-400 text-xs mt-1">
            Evalúa el rendimiento tras cada competencia eligiendo 1 de las 10 observaciones oficiales de patinaje O redactando una observación propia (nunca ambas a la vez).
          </p>
        </div>
        <button
          type="button"
          onClick={handleAddNew}
          className="inline-flex items-center gap-2 bg-blue-600 hover:bg-blue-700 text-white px-4 py-2.5 rounded-xl text-xs font-semibold shadow-sm transition-colors self-start sm:self-auto"
        >
          <Plus size={16} /> Nueva Observación
        </button>
      </div>

      {error && (
        <div role="alert" className="bg-rose-500/10 border border-rose-500/30 text-rose-300 p-4 rounded-xl text-xs flex items-center gap-2">
          <AlertTriangle size={16} className="shrink-0" /> {error}
        </div>
      )}

      {loading && evaluations.length === 0 ? (
        <div className="space-y-3 animate-pulse" aria-busy="true">
          {[1, 2, 3, 4].map((row) => (
            <div key={row} className="h-16 bg-slate-900 border border-slate-800 rounded-xl" />
          ))}
        </div>
      ) : (
        <div className="bg-slate-900/90 border border-slate-800 rounded-2xl overflow-hidden">
          <TableRegion captionId={captionId}>
            <table className="min-w-full text-left border-collapse">
              <caption id={captionId} className="sr-only">Observaciones y puntajes post-competencia</caption>
              <thead>
                <tr className="bg-slate-950/70 border-b border-slate-800 text-xs text-slate-400 uppercase tracking-wider">
                  <th scope="col" className="px-5 py-3.5 font-semibold">Deportista</th>
                  <th scope="col" className="px-5 py-3.5 font-semibold">Competencia</th>
                  <th scope="col" className="px-5 py-3.5 font-semibold">Puntaje</th>
                  <th scope="col" className="px-5 py-3.5 font-semibold">Desempeño</th>
                  <th scope="col" className="px-5 py-3.5 font-semibold">Observación (1 de 2)</th>
                  <th scope="col" className="px-5 py-3.5 font-semibold">Fecha</th>
                  <th scope="col" className="px-5 py-3.5 font-semibold text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800/80 text-sm">
                {evaluations.length === 0 ? (
                  <tr>
                    <td colSpan={7} className="px-6 py-12 text-center">
                      <Star size={28} className="mx-auto text-slate-600 mb-2" />
                      <p className="text-slate-300 font-medium text-sm">
                        Sin observaciones registradas
                      </p>
                      <p className="text-slate-500 text-xs mt-1">
                        Registra puntajes y comentarios técnicos tras cada torneo.
                      </p>
                    </td>
                  </tr>
                ) : (
                  evaluations.map((e) => (
                    <tr key={e.id} className="hover:bg-slate-800/40 transition-colors">
                      <td className="px-5 py-4 font-semibold text-slate-100">
                        {e.usuarioNombre || `Inscripción #${e.inscripcionId}`}
                      </td>
                      <td className="px-5 py-4 text-xs text-slate-300">
                        {e.competenciaNombre || '-'}
                      </td>
                      <td className="px-5 py-4 font-bold text-amber-300">{e.puntaje}</td>
                      <td className="px-5 py-4">
                        <span
                          className={`px-2.5 py-1 inline-flex text-xs font-semibold rounded-full ${getPerformanceBadge(
                            e.desempeno
                          )}`}
                        >
                          {e.desempeno || 'N/A'}
                        </span>
                      </td>
                      <td className="px-5 py-4 text-xs text-slate-300 max-w-sm">
                        <div className="mb-1">
                          {e.observacionPredeterminadaId ? (
                            <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded bg-indigo-500/15 text-indigo-300 border border-indigo-500/30 text-[10px] font-bold">
                              <ListChecks size={10} /> Catálogo #{e.observacionPredeterminadaId}
                            </span>
                          ) : (
                            <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded bg-emerald-500/15 text-emerald-300 border border-emerald-500/30 text-[10px] font-bold">
                              <PenTool size={10} /> Observación Propia
                            </span>
                          )}
                        </div>
                        <div className="line-clamp-2">
                          {e.comentarios ? (
                            escapeSafeText(e.comentarios)
                          ) : (
                            <span className="text-slate-500">Sin comentarios</span>
                          )}
                        </div>
                      </td>
                      <td className="px-5 py-4 text-xs text-slate-400 whitespace-nowrap">
                        {new Date(e.evaluadoEn).toLocaleDateString('es-CO')}
                      </td>
                      <td className="px-5 py-4 text-right space-x-1.5 whitespace-nowrap">
                        <button
                          type="button"
                          onClick={() => handleEdit(e)}
                          className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-medium bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 transition-colors"
                          title="Editar observación"
                          aria-label={`Editar observación de ${athleteOf(e)}`}
                        >
                          <Edit2 size={13} /> Editar
                        </button>
                        <button
                          type="button"
                          onClick={() => handleDelete(e)}
                          className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-medium bg-rose-500/10 hover:bg-rose-500/20 text-rose-300 border border-rose-500/25 transition-colors"
                          aria-label={`Eliminar observación de ${athleteOf(e)}`}
                          title="Eliminar observación"
                        >
                          <Trash2 size={13} />
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </TableRegion>
          <Pagination
            page={page}
            pageSize={pageSize}
            totalCount={totalCount}
            totalPages={totalPages}
            loading={loading}
            onPageChange={setPage}
            onPageSizeChange={changePageSize}
          />
        </div>
      )}

      <dialog
        ref={dialogRef}
        aria-labelledby={modalTitleId}
        onClose={() => {
          if (showModal && !dialogRef.current?.open) {
            setShowModal(false);
          }
        }}
        className="m-auto w-[calc(100%-2rem)] max-w-lg rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {showModal && (
          <>
            <div className="flex items-center justify-between border-b border-slate-800 pb-3 mb-4">
              <h1 id={modalTitleId} className="text-lg font-bold text-slate-100">
                {editingEvaluation ? 'Editar Observación Post-Competencia' : 'Nueva Observación Post-Competencia'}
              </h1>
              <button
                type="button"
                onClick={() => setShowModal(false)}
                className="text-slate-400 hover:text-slate-200 p-1"
                aria-label="Cerrar"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <form onSubmit={handleSubmit} className="space-y-4">
              <div>
                <label
                  htmlFor="evaluation-inscripcion-select"
                  className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                >
                  Participación / Deportista
                </label>
                <select
                  ref={editingEvaluation ? undefined : markAutofocus}
                  id="evaluation-inscripcion-select"
                  required
                  disabled={!!editingEvaluation}
                  className="w-full bg-slate-950 border border-slate-800 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500 disabled:opacity-60"
                  value={formData.inscripcionId}
                  onChange={(e) => setFormData({ ...formData, inscripcionId: e.target.value })}
                >
                  {editingEvaluation ? (
                    <option value={editingEvaluation.inscripcionId}>
                      {editingEvaluation.usuarioNombre} — {editingEvaluation.competenciaNombre}
                    </option>
                  ) : (
                    <>
                      <option value="">Seleccione una inscripción confirmada...</option>
                      {options?.map((opt) => (
                        <option key={opt.id} value={opt.id}>
                          {opt.usuarioNombre} — {opt.competenciaNombre} (
                          {new Date(opt.fechaInicio).toLocaleDateString('es-CO')})
                        </option>
                      ))}
                    </>
                  )}
                </select>
                {options?.length === 0 && !editingEvaluation && (
                  <p className="text-xs text-amber-400 mt-1">
                    No hay inscripciones confirmadas o pagas pendientes por evaluar.
                  </p>
                )}
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label htmlFor="evaluation-puntaje" className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1">
                    Puntaje (0 - 10)
                  </label>
                  <input
                    ref={editingEvaluation ? markAutofocus : undefined}
                    id="evaluation-puntaje"
                    type="number"
                    step="0.1"
                    min="0"
                    max="10"
                    required
                    className="w-full bg-slate-950 border border-slate-800 rounded-xl px-3.5 py-2 text-sm text-slate-100 outline-none focus:border-blue-500"
                    placeholder="9.0"
                    value={formData.puntaje}
                    onChange={(e) => setFormData({ ...formData, puntaje: e.target.value })}
                  />
                </div>

                <div>
                  <label htmlFor="evaluation-nivel" className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1">
                    Nivel de Desempeño
                  </label>
                  <select
                    id="evaluation-nivel"
                    required
                    className="w-full bg-slate-950 border border-slate-800 rounded-xl px-3.5 py-2 text-sm text-slate-100 outline-none focus:border-blue-500"
                    value={formData.desempeno}
                    onChange={(e) => setFormData({ ...formData, desempeno: e.target.value })}
                  >
                    <option value="Mejorar">Mejorar</option>
                    <option value="Bueno">Bueno</option>
                    <option value="Excelente">Excelente</option>
                    <option value="SOBRESALIENTE">SOBRESALIENTE</option>
                  </select>
                </div>
              </div>

              {/* Regla Excluyente 1 de 2 (XOR): Predeterminada (1..10) O Propia. Dos opciones excluyentes y
                  siempre visibles: radios nativos en un fieldset (se eligen con las flechas y se anuncia cuál está marcada) */}
              <fieldset className="min-w-0 p-3.5 rounded-xl bg-slate-950/80 border border-slate-800">
                <legend className="float-left w-full text-xs font-bold uppercase tracking-wider text-blue-300">
                  Regla Excluyente 1 de 2 (Elige una opción) *
                </legend>

                <div className="clear-both grid grid-cols-2 gap-2 pt-3">
                  <label
                    htmlFor="observation-mode-preset"
                    className={`cursor-pointer px-3 py-2 rounded-xl text-xs font-semibold border flex items-center justify-center gap-1.5 transition-colors has-[:focus-visible]:outline has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-blue-400 ${
                      observationMode === 'PREDETERMINADA'
                        ? 'bg-blue-600 text-white border-blue-500'
                        : 'bg-slate-900 text-slate-300 border-slate-800 hover:bg-slate-800'
                    }`}
                  >
                    <input
                      id="observation-mode-preset"
                      type="radio"
                      name="observationMode"
                      value="PREDETERMINADA"
                      checked={observationMode === 'PREDETERMINADA'}
                      onChange={() => setObservationMode('PREDETERMINADA')}
                      className="accent-blue-600"
                    />
                    <ListChecks size={14} /> 1. Catálogo (10 Oficiales)
                  </label>
                  <label
                    htmlFor="observation-mode-custom"
                    className={`cursor-pointer px-3 py-2 rounded-xl text-xs font-semibold border flex items-center justify-center gap-1.5 transition-colors has-[:focus-visible]:outline has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-blue-400 ${
                      observationMode === 'PROPIA'
                        ? 'bg-emerald-700 text-white border-emerald-600'
                        : 'bg-slate-900 text-slate-300 border-slate-800 hover:bg-slate-800'
                    }`}
                  >
                    <input
                      id="observation-mode-custom"
                      type="radio"
                      name="observationMode"
                      value="PROPIA"
                      checked={observationMode === 'PROPIA'}
                      onChange={() => setObservationMode('PROPIA')}
                      className="accent-emerald-600"
                    />
                    <PenTool size={14} /> 2. Redactar Propia
                  </label>
                </div>

                {observationMode === 'PREDETERMINADA' ? (
                  <div className="mt-3">
                    <label
                      htmlFor="preset-observation-select"
                      className="block text-xs font-semibold text-slate-300 mb-1"
                    >
                      Observación Predeterminada de Patinaje (1 a 10)
                    </label>
                    <select
                      id="preset-observation-select"
                      value={formData.observacionPredeterminadaId}
                      onChange={(e) =>
                        setFormData({
                          ...formData,
                          observacionPredeterminadaId: e.target.value,
                        })
                      }
                      className="w-full bg-slate-900 border border-slate-800 rounded-xl px-3 py-2.5 text-xs text-slate-100 outline-none focus:border-blue-500"
                    >
                      {presetObservations.map((preset) => (
                        <option key={preset.id} value={String(preset.id)}>
                          #{preset.id} — {preset.texto}
                        </option>
                      ))}
                    </select>
                  </div>
                ) : (
                  <div className="mt-3">
                    <label
                      htmlFor="custom-observation-textarea"
                      className="block text-xs font-semibold text-slate-300 mb-1"
                    >
                      Observación Técnica Propia *
                    </label>
                    <textarea
                      id="custom-observation-textarea"
                      rows={3}
                      required
                      maxLength={1000}
                      className="w-full bg-slate-900 border border-slate-800 rounded-xl px-3.5 py-2 text-xs text-slate-100 outline-none focus:border-blue-500 resize-none"
                      placeholder="Redacta tu observación técnica personalizada post-competencia..."
                      value={formData.observacionPropia}
                      onChange={(e) =>
                        setFormData({ ...formData, observacionPropia: e.target.value })
                      }
                    />
                  </div>
                )}
              </fieldset>

              <FormError message={formError} />
              <div className="flex justify-end gap-2.5 pt-3 border-t border-slate-800">
                <button
                  type="button"
                  onClick={() => setShowModal(false)}
                  className="px-4 py-2 rounded-xl text-xs font-semibold bg-slate-800 hover:bg-slate-700 text-slate-300 transition-colors"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 rounded-xl text-xs font-semibold bg-blue-600 hover:bg-blue-700 disabled:opacity-50 text-white transition-colors"
                >
                  {saving ? 'Guardando...' : 'Guardar Observación'}
                </button>
              </div>
            </form>
          </>
        )}
      </dialog>

      <ConfirmDialogModal {...confirmDialogProps} />
    </div>
  );
}
