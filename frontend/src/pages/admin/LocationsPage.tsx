import React, { useEffect, useRef, useState } from 'react';
import toast from 'react-hot-toast';
import {
  Plus,
  Edit2,
  Trash2,
  Download,
  MapPin,
  Phone,
  Building2,
  AlertTriangle,
  X,
  Power,
  PowerOff,
} from 'lucide-react';
import { useLocationsViewModel } from '../../viewmodels/useLocationsViewModel';
import type { LocationDto } from '../../services/api/locationService';
import ConfirmDialogModal, {
  useConfirmDialog,
} from '../../components/common/ConfirmDialogModal';
import FormError from '../../components/common/FormError';
import { markAutofocus } from '../../utils/dialogAutofocus';

/** Lo que impide borrarla: la base no deja borrar una sede a la que apuntan usuarios o entrenamientos */
const describeHistory = (location: LocationDto) => {
  const parts: string[] = [];
  if (location.usuariosVinculados) parts.push(`${location.usuariosVinculados} usuario(s)`);
  if (location.entrenamientosVinculados) parts.push(`${location.entrenamientosVinculados} entrenamiento(s)`);
  return parts.length > 0 ? parts.join(' y ') : null;
};

export default function LocationsPage() {
  const {
    locations,
    loading,
    error,
    formError,
    clearFormError,
    createLocation,
    updateLocation,
    setLocationStatus,
    deleteLocation,
    downloadReport,
  } = useLocationsViewModel();

  const [showModal, setShowModal] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingLocation, setEditingLocation] = useState<LocationDto | null>(null);
  const [formData, setFormData] = useState({
    nombre: '',
    direccion: '',
    ciudad: '',
    telefono: '',
    activo: true,
  });
  const formDialogRef = useRef<HTMLDialogElement>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);
  const focusHeadingAfterConfirm = useRef(false);

  useEffect(() => {
    const dialog = formDialogRef.current;
    if (!dialog) return;
    if (showModal && !dialog.open) dialog.showModal();
    else if (!showModal && dialog.open) dialog.close();
  }, [showModal]);

  const closeFormDialog = () => formDialogRef.current?.close();

  const openCreateModal = () => {
    clearFormError();
    setEditingLocation(null);
    setFormData({ nombre: '', direccion: '', ciudad: '', telefono: '', activo: true });
    setShowModal(true);
  };

  const openEditModal = (loc: LocationDto) => {
    clearFormError();
    setEditingLocation(loc);
    setFormData({
      nombre: loc.nombre,
      direccion: loc.direccion,
      ciudad: loc.ciudad,
      telefono: loc.telefono || '',
      activo: loc.activo,
    });
    setShowModal(true);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    const success = editingLocation
      ? await updateLocation(editingLocation.id, formData)
      : await createLocation(formData);
    setSaving(false);

    if (success) {
      toast.success(editingLocation ? 'Sede actualizada.' : 'Nueva sede registrada.');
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

  const activeOfficialCount = locations.filter((l) => l.esModalidadOficial && l.activo).length;
  const getOtherOfficial = (loc: LocationDto) =>
    locations.find((l) => l.esModalidadOficial && l.id !== loc.id);

  const handleStatusToggle = async (location: LocationDto) => {
    const deactivate = location.activo;

    if (location.esModalidadOficial) {
      // No se permite desactivar la última sede oficial activa
      if (deactivate && activeOfficialCount <= 1) return;

      // Reactivar una modalidad oficial inactiva es directo desde la tarjeta
      if (!deactivate) {
        const res = await setLocationStatus(location.id, true);
        if (res) toast.success(`Sede ${location.nombre} activada.`);
        return;
      }

      const otherOfficial = getOtherOfficial(location);
      const targetName = otherOfficial?.nombre ?? (location.id === 1 ? 'CLUB' : 'ESCUELA');
      const athletesToMove = location.deportistasVinculados ?? location.usuariosActivos ?? 0;

      // Doble confirmación: primero se avisa el traslado; en la segunda se indica cuántos deportistas pasan a la otra sede
      requestConfirm({
        title: `Desactivar modalidad oficial ${location.nombre}`,
        description: `Al desactivar ${location.nombre}, todos sus deportistas pasarán automáticamente a ${targetName} y se recalculará su categoría. Podrás reactivarla desde esta misma pantalla.`,
        confirmLabel: 'Continuar',
        variant: 'warning',
        onConfirm: () => {
          const transferSummary =
            athletesToMove === 0
              ? `No hay deportistas vinculados a ${location.nombre} por trasladar a ${targetName}.`
              : athletesToMove === 1
                ? `1 deportista pasará automáticamente a ${targetName} con categoría recalculada.`
                : `${athletesToMove} deportistas pasarán automáticamente a ${targetName} con categoría recalculada.`;

          requestConfirm({
            title: `Confirmar traslado desde ${location.nombre}`,
            description: `${transferSummary} ¿Confirmas desactivar ${location.nombre}?`,
            confirmLabel: 'Sí, desactivar y trasladar',
            variant: 'danger',
            onConfirm: async () => {
              const res = await setLocationStatus(location.id, false);
              if (res) {
                const moved =
                  typeof res === 'object' && res !== null && 'deportistasTrasladados' in res
                    ? res.deportistasTrasladados
                    : athletesToMove;
                const dest =
                  typeof res === 'object' && res !== null && res.sedeDestinoNombre
                    ? res.sedeDestinoNombre
                    : targetName;
                toast.success(
                  moved > 0
                    ? `Sede ${location.nombre} desactivada. Se trasladaron ${moved} deportista(s) a ${dest}.`
                    : `Sede ${location.nombre} desactivada.`
                );
              }
            },
          });
        },
      });
      return;
    }

    requestConfirm({
      title: deactivate ? 'Desactivar sede' : 'Activar sede',
      description: deactivate
        ? `La sede ${location.nombre} ya no se podrá elegir para nuevos entrenamientos ni para asignar usuarios. Su historial se conserva y puede activarla de nuevo cuando quiera.`
        : `La sede ${location.nombre} volverá a estar disponible para entrenamientos y usuarios.`,
      confirmLabel: deactivate ? 'Desactivar' : 'Activar',
      variant: deactivate ? 'warning' : 'primary',
      onConfirm: async () => {
        const res = await setLocationStatus(location.id, !deactivate);
        if (res) toast.success(deactivate ? 'Sede desactivada.' : 'Sede activada.');
      },
    });
  };

  const handleDelete = (location: LocationDto) => {
    // El botón queda con aria-disabled para que se pueda enfocar y leer el motivo, así que el clic se ignora aquí
    if (location.esModalidadOficial || describeHistory(location)) return;
    requestConfirm({
      title: 'Eliminar sede permanentemente',
      description: `Se eliminará la sede ${location.nombre} de forma definitiva. No tiene usuarios ni entrenamientos en su historial.`,
      confirmLabel: 'Sí, eliminar',
      variant: 'danger',
      onConfirm: async () => {
        const ok = await deleteLocation(location.id);
        if (ok) {
          toast.success('Sede eliminada.');
          focusHeadingAfterConfirm.current = true;
        }
      },
    });
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between border-b border-slate-800 pb-4 gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Modalidades Oficiales (ESCUELA Id=1 · CLUB Id=2)
          </span>
          <h1
            ref={headingRef}
            tabIndex={-1}
            className="text-2xl font-bold text-slate-100 mt-0.5 flex items-center gap-2 focus:outline-none"
          >
            <Building2 size={22} className="text-blue-400" aria-hidden="true" /> Modalidades y Sedes (Escuela / Club)
          </h1>
          <p className="text-slate-400 text-xs mt-1">
            ESCUELA (Principiante, Intermedio, Avanzado) y CLUB por edades (Preclub &lt;7, Menores 7-10, Transición 11-13, Prejuvenil 14, Juvenil 15-17 y Mayores 18+).
          </p>
          <p className="text-slate-400 text-xs mt-1">
            Las demás sedes se pueden desactivar en cualquier momento y eliminar mientras no tengan usuarios ni entrenamientos.
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            onClick={downloadReport}
            className="inline-flex items-center gap-2 px-4 py-2 bg-slate-800 hover:bg-slate-700 text-slate-100 border border-slate-700 text-xs font-semibold rounded-xl transition-colors"
          >
            <Download size={15} className="text-blue-400" aria-hidden="true" /> Reporte PDF
          </button>
          <button
            type="button"
            onClick={openCreateModal}
            className="inline-flex items-center gap-2 px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white text-xs font-semibold rounded-xl transition-colors shadow-sm"
          >
            <Plus size={16} aria-hidden="true" /> Nueva Sede
          </button>
        </div>
      </div>

      {error && (
        <div role="alert" className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl text-xs flex items-center gap-2">
          <AlertTriangle size={16} className="shrink-0" aria-hidden="true" /> {error}
        </div>
      )}

      {loading && locations.length === 0 ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5 animate-pulse" aria-busy="true">
          {[1, 2, 3].map((k) => (
            <div key={k} className="h-56 bg-slate-900 border border-slate-800 rounded-2xl" />
          ))}
        </div>
      ) : locations.length === 0 ? (
        <div className="bg-slate-900/90 border border-slate-800 rounded-2xl p-12 text-center">
          <Building2 size={30} className="mx-auto text-slate-600 mb-2" aria-hidden="true" />
          <p className="text-slate-300 font-medium text-sm">No hay sedes registradas</p>
          <p className="text-slate-500 text-xs mt-1">
            Registra la primera sede del club para asociar entrenamientos y deportistas.
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
          {locations.map((loc) => {
            const history = describeHistory(loc);
            const deleteReasonId = `location-${loc.id}-delete-reason`;
            const deactivateReasonId = `location-${loc.id}-deactivate-reason`;
            const isLastActiveOfficial = Boolean(
              loc.esModalidadOficial && loc.activo && activeOfficialCount <= 1
            );
            return (
              <div
                key={loc.id}
                className="bg-slate-900/90 rounded-2xl border border-slate-800 p-6 flex flex-col"
              >
                <div className="flex justify-between items-start gap-2 mb-4">
                  <h2 className="text-lg font-bold text-slate-100">{loc.nombre}</h2>
                  <span
                    className={`px-2.5 py-0.5 rounded-full text-xs font-bold shrink-0 ${
                      loc.activo
                        ? 'bg-emerald-500/15 text-emerald-300 border border-emerald-500/30'
                        : 'bg-rose-500/15 text-rose-300 border border-rose-500/30'
                    }`}
                  >
                    {loc.activo ? 'ACTIVA' : 'INACTIVA'}
                  </span>
                </div>

                <div className="space-y-2.5 flex-1 mb-5 text-xs text-slate-300">
                  <p className="flex items-center gap-2">
                    <MapPin size={14} className="text-blue-400 shrink-0" aria-hidden="true" />
                    <span>
                      {loc.ciudad} · {loc.direccion}
                    </span>
                  </p>
                  <p className="flex items-center gap-2 text-slate-400">
                    <Phone size={14} className="text-slate-500 shrink-0" aria-hidden="true" />
                    <span>{loc.telefono || 'Sin teléfono registrado'}</span>
                  </p>

                  <div className="pt-4 mt-4 border-t border-slate-800 grid grid-cols-2 gap-3">
                    <div className="bg-slate-950/70 border border-slate-800/80 rounded-xl p-2.5 text-center">
                      <p className="text-xl font-bold text-blue-400">{loc.usuariosActivos ?? 0}</p>
                      <p className="text-[11px] text-slate-400 font-semibold uppercase">Miembros</p>
                    </div>
                    <div className="bg-slate-950/70 border border-slate-800/80 rounded-xl p-2.5 text-center">
                      <p className="text-xl font-bold text-slate-200">{loc.empleados ?? 0}</p>
                      <p className="text-[11px] text-slate-400 font-semibold uppercase">Staff</p>
                    </div>
                  </div>
                </div>

                <div className="pt-3 border-t border-slate-800 space-y-2.5">
                  {loc.esModalidadOficial ? (
                    <p
                      id={isLastActiveOfficial ? deactivateReasonId : undefined}
                      className="text-[11px] text-slate-400"
                    >
                      {isLastActiveOfficial
                        ? 'Es la última sede oficial activa: activa primero la otra sede oficial antes de desactivarla. No se puede eliminar.'
                        : loc.activo
                          ? 'Modalidad oficial: no se puede eliminar. Al desactivarla, sus deportistas pasan a la otra sede oficial.'
                          : 'Modalidad oficial inactiva: puedes reactivarla en cualquier momento.'}
                    </p>
                  ) : (
                    history && (
                      <p id={deleteReasonId} className="text-[11px] text-slate-400">
                        Tiene {history} en su historial: no se puede eliminar, solo desactivar.
                      </p>
                    )
                  )}
                  <div className="flex flex-wrap gap-2 justify-end">
                    <button
                      type="button"
                      onClick={() => openEditModal(loc)}
                      aria-label={`Editar sede ${loc.nombre}`}
                      className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium text-slate-200 bg-slate-800 hover:bg-slate-700 border border-slate-700 rounded-lg transition-colors"
                    >
                      <Edit2 size={13} aria-hidden="true" /> Editar
                    </button>
                    <button
                      type="button"
                      onClick={() => void handleStatusToggle(loc)}
                      aria-label={`${loc.activo ? 'Desactivar' : 'Activar'} sede ${loc.nombre}`}
                      aria-disabled={isLastActiveOfficial ? true : undefined}
                      aria-describedby={isLastActiveOfficial ? deactivateReasonId : undefined}
                      className={`inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium border rounded-lg transition-colors aria-disabled:cursor-not-allowed aria-disabled:opacity-50 ${
                        loc.activo
                          ? 'text-amber-300 bg-amber-500/10 hover:bg-amber-500/20 border-amber-500/25'
                          : 'text-emerald-300 bg-emerald-500/10 hover:bg-emerald-500/20 border-emerald-500/25'
                      }`}
                    >
                      {loc.activo ? (
                        <PowerOff size={13} aria-hidden="true" />
                      ) : (
                        <Power size={13} aria-hidden="true" />
                      )}
                      {loc.activo ? 'Desactivar' : 'Activar'}
                    </button>
                    {!loc.esModalidadOficial && (
                      <button
                        type="button"
                        onClick={() => handleDelete(loc)}
                        aria-label={`Eliminar sede ${loc.nombre}`}
                        aria-disabled={history ? true : undefined}
                        aria-describedby={history ? deleteReasonId : undefined}
                        className="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium text-rose-300 bg-rose-500/10 hover:bg-rose-500/20 border border-rose-500/25 rounded-lg transition-colors aria-disabled:cursor-not-allowed aria-disabled:opacity-50 aria-disabled:hover:bg-rose-500/10"
                      >
                        <Trash2 size={13} aria-hidden="true" /> Eliminar
                      </button>
                    )}
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}

      <dialog
        ref={formDialogRef}
        aria-labelledby="location-dialog-title"
        onClose={() => setShowModal(false)}
        className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {showModal && (
          <>
            <div className="flex items-center justify-between border-b border-slate-800 pb-3 mb-4">
              <h1 id="location-dialog-title" className="text-lg font-bold text-slate-100">
                {editingLocation ? 'Editar Sede' : 'Nueva Sede'}
              </h1>
              <button
                type="button"
                onClick={closeFormDialog}
                className="text-slate-400 hover:text-slate-200 p-1"
                aria-label="Cerrar formulario de sede"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <form onSubmit={handleSubmit} className="space-y-4">
              <div>
                <label
                  htmlFor="location-form-nombre"
                  className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                >
                  Nombre de la Sede
                </label>
                <input
                  ref={markAutofocus}
                  id="location-form-nombre"
                  required
                  maxLength={150}
                  type="text"
                  placeholder="Ej. Sede Norte Principal"
                  value={formData.nombre}
                  onChange={(e) => setFormData({ ...formData, nombre: e.target.value })}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label
                    htmlFor="location-form-ciudad"
                    className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                  >
                    Ciudad
                  </label>
                  <input
                    id="location-form-ciudad"
                    required
                    maxLength={100}
                    type="text"
                    value={formData.ciudad}
                    onChange={(e) => setFormData({ ...formData, ciudad: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                  />
                </div>
                <div>
                  <label
                    htmlFor="location-form-telefono"
                    className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                  >
                    Teléfono
                  </label>
                  <input
                    id="location-form-telefono"
                    type="tel"
                    maxLength={30}
                    value={formData.telefono}
                    onChange={(e) => setFormData({ ...formData, telefono: e.target.value })}
                    className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                  />
                </div>
              </div>
              <div>
                <label
                  htmlFor="location-form-direccion"
                  className="block text-xs font-semibold uppercase tracking-wider text-slate-300 mb-1"
                >
                  Dirección
                </label>
                <input
                  id="location-form-direccion"
                  required
                  maxLength={150}
                  type="text"
                  value={formData.direccion}
                  onChange={(e) => setFormData({ ...formData, direccion: e.target.value })}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none focus:border-blue-500"
                />
              </div>
              {editingLocation?.esModalidadOficial ? (
                <p className="text-xs text-slate-300 pt-1">
                  El estado de las modalidades oficiales se cambia desde los botones Activar o Desactivar de la tarjeta.
                </p>
              ) : (
                <label className="flex items-center gap-2 text-xs text-slate-300 cursor-pointer pt-1">
                  <input
                    type="checkbox"
                    checked={formData.activo}
                    onChange={(e) => setFormData({ ...formData, activo: e.target.checked })}
                    className="rounded border-slate-700 bg-slate-950 text-blue-600 focus:ring-blue-500"
                  />
                  Sede habilitada operativamente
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
                  {saving ? 'Guardando...' : 'Guardar Sede'}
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
