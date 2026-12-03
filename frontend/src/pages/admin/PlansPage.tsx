import React, { useEffect, useRef, useState } from 'react';
import toast from 'react-hot-toast';
import {
  Plus,
  Edit2,
  Trash2,
  CalendarDays,
  Tags,
  AlertTriangle,
  X,
  Power,
  PowerOff,
} from 'lucide-react';
import { usePlansViewModel } from '../../viewmodels/usePlansViewModel';
import type { PlanDto } from '../../services/api/planService';
import ConfirmDialogModal, {
  useConfirmDialog,
} from '../../components/common/ConfirmDialogModal';
import FormError from '../../components/common/FormError';
import { markAutofocus } from '../../utils/dialogAutofocus';

const NONE_ACTIVE_ID = 'plans-none-active';

export default function PlansPage() {
  const {
    plans,
    loading,
    error,
    formError,
    clearFormError,
    createPlan,
    updatePlan,
    setPlanStatus,
    deletePlan,
  } = usePlansViewModel();

  const [showModal, setShowModal] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingPlan, setEditingPlan] = useState<PlanDto | null>(null);
  const [formData, setFormData] = useState({
    nombre: '',
    descripcion: '',
    precioCOP: 0,
    duracionDias: 30,
    activo: true,
  });
  const formDialogRef = useRef<HTMLDialogElement>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);
  const focusHeadingAfterConfirm = useRef(false);

  // Sin un plan activo no se pueden asignar membresías: el servidor no deja desactivar ni eliminar el último
  const activeCount = plans.filter((p) => p.activo).length;
  const isOnlyActive = (plan: PlanDto) => plan.activo && activeCount === 1;
  const noneActive = plans.length > 0 && activeCount === 0;
  const editingIsOnlyActive =
    editingPlan !== null && plans.some((p) => p.id === editingPlan.id && isOnlyActive(p));
  const editingUsage = editingPlan?.membresiasVinculadas ?? 0;

  useEffect(() => {
    const dialog = formDialogRef.current;
    if (!dialog) return;
    if (showModal && !dialog.open) dialog.showModal();
    else if (!showModal && dialog.open) dialog.close();
  }, [showModal]);

  const closeFormDialog = () => formDialogRef.current?.close();

  const openCreateModal = () => {
    clearFormError();
    setEditingPlan(null);
    setFormData({
      nombre: '',
      descripcion: '',
      precioCOP: 0,
      duracionDias: 30,
      activo: true,
    });
    setShowModal(true);
  };

  const openEditModal = (plan: PlanDto) => {
    clearFormError();
    setEditingPlan(plan);
    setFormData({
      nombre: plan.nombre,
      descripcion: plan.descripcion,
      precioCOP: plan.precioCOP,
      duracionDias: plan.duracionDias,
      activo: plan.activo,
    });
    setShowModal(true);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    const success = editingPlan
      ? await updatePlan(editingPlan.id, formData)
      : await createPlan(formData);
    setSaving(false);

    if (success) {
      toast.success(editingPlan ? 'Plan actualizado.' : 'Nuevo plan creado.');
      setShowModal(false);
    }
  };

  const { requestConfirm, confirmDialogProps } = useConfirmDialog();

  // La tarjeta eliminada se lleva el botón que abrió la confirmación: el foco pasa al título de la página
  useEffect(() => {
    if (confirmDialogProps.isOpen || !focusHeadingAfterConfirm.current) return;
    focusHeadingAfterConfirm.current = false;
    headingRef.current?.focus();
  }, [confirmDialogProps.isOpen]);

  const handleStatusToggle = (plan: PlanDto) => {
    // Los botones bloqueados quedan con aria-disabled para que se puedan enfocar y leer el motivo: el clic se ignora aquí
    if (isOnlyActive(plan)) return;
    const deactivate = plan.activo;
    requestConfirm({
      title: deactivate ? 'Desactivar plan' : 'Activar plan',
      description: deactivate
        ? `El plan ${plan.nombre} dejará de ofrecerse para nuevas suscripciones. Las membresías que ya lo usan no cambian y puede activarlo de nuevo cuando quiera.`
        : `El plan ${plan.nombre} volverá a ofrecerse para nuevas suscripciones.`,
      confirmLabel: deactivate ? 'Desactivar' : 'Activar',
      variant: deactivate ? 'warning' : 'primary',
      onConfirm: async () => {
        const ok = await setPlanStatus(plan.id, !deactivate);
        if (ok) toast.success(deactivate ? 'Plan desactivado.' : 'Plan activado.');
      },
    });
  };

  const handleDelete = (plan: PlanDto) => {
    if (plan.membresiasVinculadas || isOnlyActive(plan) || noneActive) return;
    requestConfirm({
      title: 'Eliminar plan permanentemente',
      description: `Se eliminará el plan ${plan.nombre} de forma definitiva. Ninguna membresía lo usa.`,
      confirmLabel: 'Sí, eliminar',
      variant: 'danger',
      onConfirm: async () => {
        const ok = await deletePlan(plan.id);
        if (ok) {
          toast.success('Plan eliminado.');
          focusHeadingAfterConfirm.current = true;
        }
      },
    });
  };

  const formatCurrency = (amount: number) =>
    new Intl.NumberFormat('es-CO', {
      style: 'currency',
      currency: 'COP',
      minimumFractionDigits: 0,
    }).format(amount);

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between border-b border-slate-800 pb-4 gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Catálogo Comercial
          </span>
          <h1
            ref={headingRef}
            tabIndex={-1}
            className="text-2xl font-bold text-slate-100 mt-0.5 flex items-center gap-2 focus:outline-none"
          >
            <Tags size={22} className="text-blue-400" aria-hidden="true" /> Planes de Membresía
          </h1>
          <p className="text-slate-400 text-xs mt-1">
            Configura las modalidades de suscripción (mensual, trimestral, anual) disponibles en el club.
          </p>
          <p className="text-slate-400 text-xs mt-1">
            Un plan se puede desactivar cuando ya no se ofrece y eliminar mientras ninguna membresía lo use. Siempre queda al menos uno activo.
          </p>
        </div>
        <button
          type="button"
          onClick={openCreateModal}
          className="inline-flex items-center gap-2 px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-xs font-semibold rounded-xl transition-colors shadow-sm self-start sm:self-auto"
        >
          <Plus size={16} aria-hidden="true" /> Nuevo Plan
        </button>
      </div>

      {error && (
        <div role="alert" className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl text-xs flex items-center gap-2">
          <AlertTriangle size={16} className="shrink-0" aria-hidden="true" /> {error}
        </div>
      )}

      {noneActive && (
        <p
          id={NONE_ACTIVE_ID}
          className="p-4 bg-amber-500/10 border border-amber-500/30 text-amber-300 rounded-xl text-xs"
        >
          No hay ningún plan activo, así que no se pueden asignar membresías nuevas. Active o cree uno; mientras tanto ningún plan se puede eliminar.
        </p>
      )}

      {loading && plans.length === 0 ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5 animate-pulse" aria-busy="true">
          {[1, 2, 3].map((k) => (
            <div key={k} className="h-56 bg-slate-900 border border-slate-800 rounded-2xl" />
          ))}
        </div>
      ) : plans.length === 0 ? (
        <div className="bg-slate-900/90 border border-slate-800 rounded-2xl p-12 text-center">
          <Tags size={30} className="mx-auto text-slate-600 mb-2" aria-hidden="true" />
          <p className="text-slate-300 font-medium text-sm">No hay planes configurados</p>
          <p className="text-slate-500 text-xs mt-1">
            Crea el primer plan de membresía para asignar suscripciones.
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
          {plans.map((plan) => {
            const usage = plan.membresiasVinculadas ?? 0;
            const onlyActive = isOnlyActive(plan);
            const usageReasonId = `plan-${plan.id}-usage-reason`;
            const activeReasonId = `plan-${plan.id}-active-reason`;
            const deleteReasonId =
              usage > 0 ? usageReasonId : onlyActive ? activeReasonId : noneActive ? NONE_ACTIVE_ID : undefined;
            return (
              <div
                key={plan.id}
                className="bg-slate-900/90 rounded-2xl border border-slate-800 p-6 flex flex-col relative overflow-hidden"
              >
                <div className="flex items-start justify-between gap-2 mb-3">
                  <h2 className="text-lg font-bold text-slate-100 uppercase tracking-wide">
                    {plan.nombre}
                  </h2>
                  <span
                    className={`px-2.5 py-0.5 rounded-full text-[11px] font-bold shrink-0 ${
                      plan.activo
                        ? 'bg-emerald-500/15 text-emerald-300 border border-emerald-500/30'
                        : 'bg-rose-500/15 text-rose-300 border border-rose-500/30'
                    }`}
                  >
                    {plan.activo ? 'ACTIVO' : 'INACTIVO'}
                  </span>
                </div>

                <p className="text-3xl font-bold text-blue-400 mb-1">
                  {formatCurrency(plan.precioCOP)}
                </p>
                <p className="text-[11px] text-slate-300 font-medium mb-3">
                  Tarifa total final • Sin cargos ocultos ni permanencia forzosa
                </p>
                <p className="text-slate-400 text-xs mb-5 flex-1">{plan.descripcion}</p>

                <div className="flex items-center gap-2 text-slate-300 text-xs font-semibold mb-5">
                  <CalendarDays size={15} className="text-blue-400" aria-hidden="true" />
                  Vigencia de {plan.duracionDias} días
                </div>

                <div className="pt-3 border-t border-slate-800 space-y-2.5">
                  {usage > 0 && (
                    <p id={usageReasonId} className="text-[11px] text-slate-400">
                      Lo usan {usage} membresía(s): no se puede eliminar, solo desactivar.
                    </p>
                  )}
                  {onlyActive && (
                    <p id={activeReasonId} className="text-[11px] text-slate-400">
                      {usage > 0
                        ? 'Es el único plan activo: active o cree otro antes de desactivarlo.'
                        : 'Es el único plan activo: active o cree otro antes de desactivarlo o eliminarlo.'}
                    </p>
                  )}
                  <div className="flex flex-wrap gap-2 justify-end">
                    <button
                      type="button"
                      onClick={() => openEditModal(plan)}
                      aria-label={`Editar plan ${plan.nombre}`}
                      className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium text-slate-200 bg-slate-800 hover:bg-slate-700 border border-slate-700 rounded-lg transition-colors"
                    >
                      <Edit2 size={13} aria-hidden="true" /> Editar
                    </button>
                    <button
                      type="button"
                      onClick={() => handleStatusToggle(plan)}
                      aria-label={`${plan.activo ? 'Desactivar' : 'Activar'} plan ${plan.nombre}`}
                      aria-disabled={onlyActive ? true : undefined}
                      aria-describedby={onlyActive ? activeReasonId : undefined}
                      className={`inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium border rounded-lg transition-colors aria-disabled:cursor-not-allowed aria-disabled:opacity-50 ${
                        plan.activo
                          ? 'text-amber-300 bg-amber-500/10 hover:bg-amber-500/20 border-amber-500/25 aria-disabled:hover:bg-amber-500/10'
                          : 'text-emerald-300 bg-emerald-500/10 hover:bg-emerald-500/20 border-emerald-500/25'
                      }`}
                    >
                      {plan.activo ? (
                        <PowerOff size={13} aria-hidden="true" />
                      ) : (
                        <Power size={13} aria-hidden="true" />
                      )}
                      {plan.activo ? 'Desactivar' : 'Activar'}
                    </button>
                    <button
                      type="button"
                      onClick={() => handleDelete(plan)}
                      aria-label={`Eliminar plan ${plan.nombre}`}
                      aria-disabled={deleteReasonId ? true : undefined}
                      aria-describedby={deleteReasonId}
                      className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium text-rose-300 bg-rose-500/10 hover:bg-rose-500/20 border border-rose-500/25 rounded-lg transition-colors aria-disabled:cursor-not-allowed aria-disabled:opacity-50 aria-disabled:hover:bg-rose-500/10"
                    >
                      <Trash2 size={13} aria-hidden="true" /> Eliminar
                    </button>
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}

      <dialog
        ref={formDialogRef}
        aria-labelledby="plan-dialog-title"
        onClose={() => setShowModal(false)}
        className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {showModal && (
          <>
            <div className="flex items-center justify-between border-b border-slate-800 pb-3 mb-4">
              <h1 id="plan-dialog-title" className="text-lg font-bold text-slate-100">
                {editingPlan ? 'Editar Plan' : 'Nuevo Plan de Membresía'}
              </h1>
              <button
                type="button"
                onClick={closeFormDialog}
                className="text-slate-400 hover:text-slate-200 p-1"
                aria-label="Cerrar formulario de plan"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <form onSubmit={handleSubmit} className="space-y-4">
              <div>
                <label
                  htmlFor="plan-form-nombre"
                  className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                >
                  Nombre del Plan
                </label>
                <input
                  ref={markAutofocus}
                  id="plan-form-nombre"
                  required
                  maxLength={100}
                  type="text"
                  placeholder="Ej. Trimestral Competitivo"
                  value={formData.nombre}
                  onChange={(e) => setFormData({ ...formData, nombre: e.target.value })}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label
                    htmlFor="plan-form-precio"
                    className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                  >
                    Precio (COP)
                  </label>
                  <input
                    id="plan-form-precio"
                    required
                    type="number"
                    min={1000}
                    max={999_999_999}
                    value={formData.precioCOP}
                    onChange={(e) =>
                      setFormData({ ...formData, precioCOP: Number(e.target.value) })
                    }
                    aria-describedby={editingUsage > 0 ? 'plan-form-usage-note' : undefined}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                  />
                </div>
                <div>
                  <label
                    htmlFor="plan-form-duracion"
                    className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                  >
                    Duración (Días)
                  </label>
                  <input
                    id="plan-form-duracion"
                    required
                    type="number"
                    min={1}
                    max={3650}
                    value={formData.duracionDias}
                    onChange={(e) =>
                      setFormData({ ...formData, duracionDias: Number(e.target.value) })
                    }
                    aria-describedby={editingUsage > 0 ? 'plan-form-usage-note' : undefined}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                  />
                </div>
              </div>
              {editingUsage > 0 && (
                <p id="plan-form-usage-note" className="text-xs text-slate-300">
                  Lo usan {editingUsage} membresía(s): cambiar precio o duración solo aplicará a las nuevas membresías que se asignen con este plan; las existentes conservan sus condiciones pactadas.
                </p>
              )}
              <div>
                <label
                  htmlFor="plan-form-descripcion"
                  className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                >
                  Beneficios incluidos
                </label>
                <textarea
                  id="plan-form-descripcion"
                  required
                  maxLength={500}
                  rows={2}
                  placeholder="Descripción breve de lo que incluye el plan..."
                  value={formData.descripcion}
                  onChange={(e) => setFormData({ ...formData, descripcion: e.target.value })}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500 resize-none"
                />
              </div>
              {editingIsOnlyActive ? (
                <p className="text-xs text-slate-300 pt-1">
                  Es el único plan activo, así que sigue habilitado. Para desactivarlo, active o cree otro plan primero.
                </p>
              ) : (
                <label className="flex items-center gap-2 text-xs text-slate-300 cursor-pointer pt-1">
                  <input
                    type="checkbox"
                    checked={formData.activo}
                    onChange={(e) => setFormData({ ...formData, activo: e.target.checked })}
                    className="rounded border-slate-700 bg-slate-950 text-blue-600 focus:ring-blue-500"
                  />
                  Plan habilitado para nuevas suscripciones
                </label>
              )}

              <FormError message={formError} />
              <div className="flex justify-end gap-2.5 pt-3 border-t border-slate-800">
                <button
                  type="button"
                  onClick={closeFormDialog}
                  className="px-4 py-2 text-xs font-semibold text-slate-300 bg-slate-800 hover:bg-slate-700 rounded-xl transition-colors"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-xs font-semibold bg-blue-600 hover:bg-blue-700 disabled:opacity-50 text-white rounded-xl transition-colors"
                >
                  {saving ? 'Guardando...' : 'Guardar Plan'}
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
