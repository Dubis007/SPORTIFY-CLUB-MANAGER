import React, { useEffect, useId, useRef, useState } from 'react';
import TableRegion from '../../components/common/TableRegion';
import toast from 'react-hot-toast';
import {
  Plus,
  CreditCard,
  Check,
  X,
  Clock,
  AlertTriangle,
  Trash2,
  PowerOff,
} from 'lucide-react';
import { useMembershipsViewModel } from '../../viewmodels/useMembershipsViewModel';
import { useUsersViewModel } from '../../viewmodels/useUsersViewModel';
import { CreateMembershipDto, MembershipDto } from '../../services/api/membershipService';
import { UserRole } from '../../models';
import { useAuth } from '../../context/AuthContext';
import { getColombiaTodayIsoDate } from '../../utils/colombiaTime';
import ConfirmDialogModal, {
  useConfirmDialog,
} from '../../components/common/ConfirmDialogModal';
import { clubDateLimits } from '../../utils/clubDates';
import { markAutofocus } from '../../utils/dialogAutofocus';

const STATUS_LABELS: Record<string, string> = {
  ACTIVA: 'Activa',
  VENCIDA: 'Vencida',
  SUSPENDIDA: 'Suspendida',
  PENDIENTE: 'Pendiente',
};

// PENDIENTE no se asigna a mano: solo se ofrece en la fila que ya está así
const ASSIGNABLE_STATUSES = ['ACTIVA', 'VENCIDA', 'SUSPENDIDA'];

const rowHeaderId = (membershipId: number) => `membresia-${membershipId}`;

interface MembershipStatusFormProps {
  membership: MembershipDto;
  saving: boolean;
  error: string | null;
  onSubmit: (estado: string) => void;
}

/** El estado se guarda con el botón, no al elegirlo: con el teclado, las flechas cambian la opción de un selector. */
function MembershipStatusForm({ membership, saving, error, onSubmit }: MembershipStatusFormProps) {
  const selectId = useId();
  const errorId = useId();
  const [estado, setEstado] = useState(membership.estado);

  const options = ASSIGNABLE_STATUSES.includes(membership.estado)
    ? ASSIGNABLE_STATUSES
    : [membership.estado, ...ASSIGNABLE_STATUSES];

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        onSubmit(estado);
      }}
    >
      <div className="flex items-center justify-end gap-2">
        <label htmlFor={selectId} className="sr-only">
          Estado de la membresía de {membership.usuarioNombre}
        </label>
        <select
          id={selectId}
          name="estado"
          value={estado}
          onChange={(e) => setEstado(e.target.value)}
          aria-describedby={error ? errorId : undefined}
          className="text-xs bg-slate-950 border border-slate-700 text-slate-200 rounded-lg px-2.5 py-1.5 outline-none focus:border-blue-500"
        >
          {options.map((option) => (
            <option key={option} value={option}>
              {STATUS_LABELS[option] ?? option}
            </option>
          ))}
        </select>
        <button
          type="submit"
          disabled={saving}
          className="px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 disabled:opacity-50 transition-colors"
        >
          {saving ? 'Guardando...' : 'Guardar'}{' '}
          <span className="sr-only">el estado de {membership.usuarioNombre}</span>
        </button>
      </div>
      {error && (
        <p id={errorId} role="alert" className="mt-1.5 text-xs text-rose-300">
          {error}
        </p>
      )}
    </form>
  );
}

interface MembershipsPageProps {
  /** Dentro de otro panel que ya tiene su h1 (el del contador), el título pasa a h2. */
  embedded?: boolean;
}

export default function MembershipsPage({ embedded = false }: MembershipsPageProps = {}) {
  const Heading = embedded ? 'h2' : 'h1';
  const captionId = useId();
  const modalTitleId = useId();
  const dialogRef = useRef<HTMLDialogElement>(null);
  const { user: sessionUser } = useAuth();
  const isAdmin = !sessionUser || sessionUser.rol === UserRole.ADMIN;

  const {
    memberships,
    plans,
    loading,
    error,
    createMembership,
    updateStatus,
    checkDeleteMembership,
    deleteMembershipHard,
  } = useMembershipsViewModel();
  const { users } = useUsersViewModel();
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [savingStatusId, setSavingStatusId] = useState<number | null>(null);
  const [statusErrors, setStatusErrors] = useState<Record<number, string | null>>({});
  const { requestConfirm, confirmDialogProps } = useConfirmDialog();

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (isModalOpen && !dialog.open) {
      dialog.showModal();
    } else if (!isModalOpen && dialog.open) {
      dialog.close();
    }
  }, [isModalOpen]);

  const [formData, setFormData] = useState({
    usuarioId: 0,
    planMembresiaId: 0,
    fechaInicio: getColombiaTodayIsoDate(),
  });

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!formData.usuarioId || !formData.planMembresiaId) {
      toast.error('Selecciona un deportista y un plan de membresía.');
      return;
    }

    setSaving(true);
    const createDto: CreateMembershipDto = {
      usuarioId: formData.usuarioId,
      planMembresiaId: formData.planMembresiaId,
      fechaInicio: formData.fechaInicio,
    };

    const failure = await createMembership(createDto);
    setSaving(false);
    setFormError(failure);
    if (!failure) {
      toast.success('Membresía asignada exitosamente.');
      setIsModalOpen(false);
      setFormData({
        usuarioId: 0,
        planMembresiaId: 0,
        fechaInicio: getColombiaTodayIsoDate(),
      });
    }
  };

  const saveStatus = async (membership: MembershipDto, estado: string) => {
    setSavingStatusId(membership.id);
    const failure = await updateStatus(membership.id, estado);
    setSavingStatusId(null);
    setStatusErrors((prev) => ({ ...prev, [membership.id]: failure }));
    if (failure) return;

    toast.success(`Membresía de ${membership.usuarioNombre}: ${STATUS_LABELS[estado]}.`);
    // La fila cancelada ya no tiene formulario: el foco queda en su encabezado y no se pierde
    if (estado === 'SUSPENDIDA') document.getElementById(rowHeaderId(membership.id))?.focus();
  };

  const handleStatusSubmit = (membership: MembershipDto, estado: string) => {
    if (estado === membership.estado) {
      toast(`La membresía de ${membership.usuarioNombre} ya está ${STATUS_LABELS[estado].toLowerCase()}.`);
      return;
    }
    if (estado !== 'SUSPENDIDA') {
      void saveStatus(membership, estado);
      return;
    }

    requestConfirm({
      title: `Cancelar la membresía de ${membership.usuarioNombre}`,
      description:
        'Una membresía cancelada no se puede reactivar. Los periodos que ya terminaron se siguen cobrando y la deuda no crece más; del periodo en curso solo se cobran los días entrenados que se liquiden como caso especial. Si el deportista regresa, se le asigna una membresía nueva.',
      confirmLabel: 'Cancelar la membresía',
      cancelLabel: 'Volver sin cancelar',
      variant: 'danger',
      onConfirm: () => saveStatus(membership, estado),
    });
  };

  const describeDeleteBlock = (membership: MembershipDto): string => {
    const pending = membership.montoPendienteCOP ?? 0;
    const baseReason = membership.motivoNoEliminable?.trim();
    if (baseReason) {
      if (pending > 0 && !baseReason.includes('COP')) {
        return `${baseReason} Pendiente: ${formatCurrency(pending)} COP.`;
      }
      return baseReason;
    }
    if (pending > 0) {
      return `No se puede eliminar: tiene ${formatCurrency(pending)} COP pendientes. Usa «Desactivar» para cancelarla y conservar el historial.`;
    }
    if ((membership.pagosEnRevision ?? 0) > 0) {
      return `No se puede eliminar: tiene ${membership.pagosEnRevision} pago(s) en revisión. Usa «Desactivar» para cancelarla.`;
    }
    return 'No se puede eliminar porque no está al día. Usa «Desactivar» para cancelarla.';
  };

  const handleHardDelete = async (membership: MembershipDto) => {
    // El botón queda con aria-disabled para que el teclado/lector pueda enfocarlo y leer el motivo y monto pendiente
    if (membership.puedeEliminarse === false) return;

    const check = await checkDeleteMembership(membership.id);
    if (check && !check.puedeEliminarse) {
      toast.error(
        check.motivo ||
          `No se puede eliminar: tiene ${formatCurrency(check.montoPendienteCOP)} COP pendientes.`
      );
      return;
    }

    requestConfirm({
      title: 'Eliminar membresía físicamente (Solo ADMIN)',
      description: `La membresía #${membership.id} de ${membership.usuarioNombre} (${membership.planNombre}) está al día y se eliminará de forma física y definitiva sin dejar rastro en las tablas operativas. La acción quedará registrada en el Log Global de Auditoría.`,
      confirmLabel: 'Eliminar definitivamente',
      variant: 'danger',
      onConfirm: async () => {
        const ok = await deleteMembershipHard(membership.id);
        if (ok) {
          toast.success('Membresía eliminada físicamente de la base de datos.');
        }
      },
    });
  };

  const getStatusBadge = (estado: string) => {
    switch (estado) {
      case 'ACTIVA':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-300 border border-emerald-500/30">
            <Check size={12} /> Activa
          </span>
        );
      case 'VENCIDA':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-rose-500/15 text-rose-300 border border-rose-500/30">
            <X size={12} /> Vencida
          </span>
        );
      case 'SUSPENDIDA':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-amber-500/15 text-amber-300 border border-amber-500/30">
            <AlertTriangle size={12} /> Suspendida
          </span>
        );
      default:
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-slate-800 text-slate-300 border border-slate-700">
            <Clock size={12} /> Pendiente
          </span>
        );
    }
  };

  const formatCurrency = (amount: number) =>
    new Intl.NumberFormat('es-CO', {
      style: 'currency',
      currency: 'COP',
      minimumFractionDigits: 0,
    }).format(amount);

  const formatDate = (dateString: string) => new Date(dateString).toLocaleDateString('es-CO');

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between border-b border-slate-800 pb-4 gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Suscripciones del Club
          </span>
          <Heading className="text-2xl font-bold text-slate-100 mt-0.5 flex items-center gap-2">
            <CreditCard size={22} className="text-blue-400" /> Gestión de Membresías
          </Heading>
          <p className="text-slate-400 text-xs mt-1">
            Asigna planes activos y controla la vigencia de suscripciones de los deportistas.
          </p>
        </div>
        <button
          type="button"
          onClick={() => {
            setFormError(null);
            setIsModalOpen(true);
          }}
          className="inline-flex items-center gap-2 px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-xs font-semibold transition-colors shadow-sm self-start sm:self-auto"
        >
          <Plus size={16} /> Asignar Membresía
        </button>
      </div>

      {error && (
        <div role="alert" className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl text-xs flex items-center gap-2">
          <AlertTriangle size={16} className="shrink-0" /> {error}
        </div>
      )}

      {/* Resumen compacto de planes disponibles */}
      {plans.length > 0 && (
        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          {plans.map((plan) => (
            <div
              key={plan.id}
              className="bg-slate-900/90 rounded-2xl p-5 border border-slate-800 flex items-center justify-between gap-4"
            >
              <div className="min-w-0">
                <p className="text-xs font-bold uppercase tracking-wider text-blue-400 truncate">
                  {plan.nombre}
                </p>
                <p className="text-xl font-bold text-slate-100 mt-1">
                  {formatCurrency(plan.precioCOP)}
                </p>
                <p className="text-xs text-slate-400 mt-0.5">{plan.duracionDias} días de vigencia</p>
              </div>
              <div className="w-10 h-10 bg-blue-500/15 border border-blue-500/30 text-blue-400 rounded-xl flex items-center justify-center shrink-0">
                <CreditCard size={18} />
              </div>
            </div>
          ))}
        </div>
      )}

      {loading && memberships.length === 0 ? (
        <div className="space-y-3 animate-pulse" aria-busy="true">
          {[1, 2, 3, 4].map((row) => (
            <div key={row} className="h-16 bg-slate-900 border border-slate-800 rounded-xl" />
          ))}
        </div>
      ) : (
        <div className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden">
          <TableRegion captionId={captionId}>
            <table className="w-full text-left border-collapse">
              <caption id={captionId} className="sr-only">Membresías de los deportistas</caption>
              <thead>
                <tr className="bg-slate-950/70 border-b border-slate-800 text-xs font-semibold text-slate-400 uppercase tracking-wider">
                  <th scope="col" className="px-5 py-3.5">Deportista</th>
                  <th scope="col" className="px-5 py-3.5">Plan</th>
                  <th scope="col" className="px-5 py-3.5">Inicio</th>
                  <th scope="col" className="px-5 py-3.5">Fin del periodo por pagar</th>
                  <th scope="col" className="px-5 py-3.5 text-center">Estado</th>
                  <th scope="col" className="px-5 py-3.5 text-right">Cambiar Estado</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800/80 text-sm">
                {memberships.length === 0 ? (
                  <tr>
                    <td colSpan={6} className="px-6 py-12 text-center">
                      <CreditCard size={28} className="mx-auto text-slate-600 mb-2" />
                      <p className="text-slate-300 font-medium text-sm">
                        No hay membresías asignadas
                      </p>
                      <p className="text-slate-500 text-xs mt-1">
                        Asigna un plan a un deportista para habilitar su participación en el club.
                      </p>
                    </td>
                  </tr>
                ) : (
                  memberships.map((membership) => {
                    const canDelete = membership.puedeEliminarse !== false;
                    const deleteReasonId = `membership-${membership.id}-delete-reason`;
                    const pendingAmount = membership.montoPendienteCOP ?? 0;
                    return (
                    <tr
                      key={membership.id}
                      className="hover:bg-slate-800/40 transition-colors"
                    >
                      <th
                        scope="row"
                        id={rowHeaderId(membership.id)}
                        tabIndex={-1}
                        className="px-5 py-4 text-left font-semibold text-slate-100"
                      >
                        {membership.usuarioNombre}
                      </th>
                      <td className="px-5 py-4 text-slate-300 text-xs font-medium">
                        {membership.planNombre}
                      </td>
                      <td className="px-5 py-4 text-slate-400 text-xs">
                        {formatDate(membership.fechaInicio)}
                      </td>
                      <td className="px-5 py-4 text-slate-400 text-xs">
                        {formatDate(membership.fechaFin)}
                      </td>
                      <td className="px-5 py-4 text-center">{getStatusBadge(membership.estado)}</td>
                      <td className="px-5 py-4 text-right">
                        <div className="inline-flex flex-col items-end gap-1.5">
                          <div className="inline-flex items-start justify-end gap-2">
                            {membership.estado === 'SUSPENDIDA' ? (
                              <p className="max-w-52 text-xs text-slate-400">
                                No se reactiva. Si regresa, asígnale una membresía nueva.
                              </p>
                            ) : (
                              <MembershipStatusForm
                                membership={membership}
                                saving={savingStatusId === membership.id}
                                error={statusErrors[membership.id] ?? null}
                                onSubmit={(estado) => handleStatusSubmit(membership, estado)}
                              />
                            )}
                            {isAdmin && !canDelete && membership.estado !== 'SUSPENDIDA' && (
                              <button
                                type="button"
                                onClick={() => handleStatusSubmit(membership, 'SUSPENDIDA')}
                                aria-label={`Desactivar membresía de ${membership.usuarioNombre}`}
                                className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-amber-500/10 hover:bg-amber-500/20 text-amber-300 border border-amber-500/30 transition-colors"
                              >
                                <PowerOff size={13} aria-hidden="true" /> Desactivar
                              </button>
                            )}
                            {isAdmin && (
                              <button
                                type="button"
                                onClick={() => void handleHardDelete(membership)}
                                aria-label={`Eliminar físicamente membresía de ${membership.usuarioNombre}`}
                                aria-disabled={!canDelete ? true : undefined}
                                aria-describedby={!canDelete ? deleteReasonId : undefined}
                                className="p-1.5 rounded-lg bg-rose-500/15 hover:bg-rose-500/25 text-rose-300 border border-rose-500/30 transition-colors aria-disabled:cursor-not-allowed aria-disabled:opacity-50 aria-disabled:hover:bg-rose-500/15"
                              >
                                <Trash2 size={14} aria-hidden="true" />
                              </button>
                            )}
                          </div>
                          {isAdmin && !canDelete && (
                            <p
                              id={deleteReasonId}
                              className="max-w-xs text-right text-[11px] text-amber-300"
                            >
                              {describeDeleteBlock(membership)}
                              {pendingAmount > 0 && !membership.motivoNoEliminable && (
                                <span className="sr-only"> Monto pendiente: {formatCurrency(pendingAmount)} COP.</span>
                              )}
                            </p>
                          )}
                        </div>
                      </td>
                    </tr>
                    );
                  })
                )}
              </tbody>
            </table>
          </TableRegion>
        </div>
      )}

      <dialog
        ref={dialogRef}
        aria-labelledby={modalTitleId}
        onClose={() => {
          if (isModalOpen && !dialogRef.current?.open) {
            setIsModalOpen(false);
          }
        }}
        className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {isModalOpen && (
          <>
            <div className="flex items-center justify-between border-b border-slate-800 pb-3 mb-4">
              <h1 id={modalTitleId} className="text-lg font-bold text-slate-100">
                Asignar Nueva Membresía
              </h1>
              <button
                type="button"
                onClick={() => setIsModalOpen(false)}
                className="text-slate-400 hover:text-slate-200 p-1"
                aria-label="Cerrar"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <form onSubmit={handleSubmit} className="space-y-4">
              <div>
                <label htmlFor="membership-form-usuario" className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1">
                  Deportista
                </label>
                <select
                  ref={markAutofocus}
                  id="membership-form-usuario"
                  required
                  value={formData.usuarioId}
                  onChange={(e) =>
                    setFormData({ ...formData, usuarioId: Number(e.target.value) })
                  }
                  className="w-full px-3.5 py-2.5 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                >
                  <option value={0}>Selecciona un deportista activo...</option>
                  {users
                    .filter((u) => u.activo && u.rol === UserRole.MIEMBRO)
                    .map((u) => (
                      <option key={u.id} value={u.id}>
                        {u.nombre} {u.apellido} ({u.correo})
                      </option>
                    ))}
                </select>
              </div>

              <div>
                <label htmlFor="membership-form-plan" className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1">
                  Plan de Membresía
                </label>
                <select
                  id="membership-form-plan"
                  required
                  value={formData.planMembresiaId}
                  onChange={(e) =>
                    setFormData({ ...formData, planMembresiaId: Number(e.target.value) })
                  }
                  className="w-full px-3.5 py-2.5 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                >
                  <option value={0}>Selecciona un plan...</option>
                  {plans.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.nombre} — {formatCurrency(p.precioCOP)} ({p.duracionDias} días)
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label htmlFor="membership-form-fecha-inicio" className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1">
                  Fecha de Inicio
                </label>
                <p id="membership-form-fecha-inicio-ayuda" className="mb-1.5 text-[11px] text-slate-400">
                  Se paga mes vencido: la primera cuota se cobra cuando termina el primer periodo.
                </p>
                <input
                  id="membership-form-fecha-inicio"
                  type="date"
                  required
                  {...clubDateLimits()}
                  aria-describedby="membership-form-fecha-inicio-ayuda"
                  value={formData.fechaInicio}
                  onChange={(e) => setFormData({ ...formData, fechaInicio: e.target.value })}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                />
              </div>

              {formError && (
                <p role="alert" className="text-xs text-rose-300">
                  {formError}
                </p>
              )}

              <div className="flex justify-end gap-2.5 pt-3 border-t border-slate-800">
                <button
                  type="button"
                  onClick={() => setIsModalOpen(false)}
                  className="px-4 py-2 text-xs font-semibold text-slate-300 bg-slate-800 hover:bg-slate-700 rounded-xl transition-colors"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-xs font-semibold bg-blue-600 hover:bg-blue-700 disabled:opacity-50 text-white rounded-xl transition-colors"
                >
                  {saving ? 'Asignando...' : 'Asignar Membresía'}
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
