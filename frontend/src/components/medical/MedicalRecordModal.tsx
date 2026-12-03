import React, { useEffect, useRef, useState } from 'react';
import toast from 'react-hot-toast';
import {
  HeartPulse,
  ShieldCheck,
  UserPlus,
  Trash2,
  X,
  AlertTriangle,
  Lock,
} from 'lucide-react';
import {
  GuardianDto,
  SaveMedicalRecordDto,
  User,
} from '../../models';
import {
  BLOOD_TYPES,
  medicalRecordService,
} from '../../services/api/medicalRecordService';
import { DOCUMENT_NUMBER_HINT, documentNumberInputProps } from '../../utils/documentNumber';

interface MedicalRecordModalProps {
  open: boolean;
  targetUser: Pick<
    User,
    'id' | 'nombre' | 'apellido' | 'tipoDocumento' | 'numeroDocumento'
  > | null;
  readOnly?: boolean;
  isOwnRecord?: boolean;
  onClose: () => void;
  onSaved?: () => void;
}

const emptyGuardian = (orden: number): GuardianDto => ({
  orden,
  nombres: '',
  apellidos: '',
  telefono: '',
  tipoDocumento: 'CC',
  identificacion: '',
  tipoSangre: 'O+',
});

const TITLE_ID = 'medical-record-modal-title';
const UNSAVED_HINT_ID = 'medical-unsaved-hint';

const fieldClass =
  'w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70';
const labelClass = 'block text-xs font-semibold text-slate-300 mb-1';
const guardianLabelClass = 'block text-[11px] font-semibold text-slate-300 mb-1';

export default function MedicalRecordModal({
  open,
  targetUser,
  readOnly = false,
  isOwnRecord = false,
  onClose,
  onSaved,
}: MedicalRecordModalProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const firstFieldRef = useRef<HTMLInputElement>(null);
  const closeButtonRef = useRef<HTMLButtonElement>(null);
  const discardButtonRef = useRef<HTMLButtonElement>(null);

  const isVisible = open && targetUser !== null;
  const [loading, setLoading] = useState(isVisible);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [hasExistingRecord, setHasExistingRecord] = useState(false);
  const [dirty, setDirty] = useState(false);
  const [unsavedWarning, setUnsavedWarning] = useState(false);

  const [form, setForm] = useState<SaveMedicalRecordDto>({
    apellidos: '',
    tipoDocumento: 'CC',
    identificacion: '',
    tipoSangre: 'O+',
    eps: '',
    polizaSeguro: '',
    acudientes: [emptyGuardian(1)],
  });

  // Se depende de valores primitivos y no del objeto: MemberDashboard crea un targetUser nuevo en cada render y,
  // con el objeto como dependencia, la ficha se recargaba y se perdía lo escrito cada vez que el padre se pintaba.
  const targetId = targetUser?.id;
  const targetApellido = targetUser?.apellido;
  const targetTipoDocumento = targetUser?.tipoDocumento;
  const targetNumeroDocumento = targetUser?.numeroDocumento;

  // Al abrir, el primer render ya muestra la carga: el diálogo no se abre enseñando la ficha de la vez anterior
  const [prevVisible, setPrevVisible] = useState(isVisible);
  if (isVisible !== prevVisible) {
    setPrevVisible(isVisible);
    if (isVisible) {
      setLoading(true);
      setError(null);
      setDirty(false);
      setUnsavedWarning(false);
    }
  }

  useEffect(() => {
    if (!open || targetId === undefined) return;
    let active = true;
    setLoading(true);
    setError(null);

    const loadRecord = async () => {
      try {
        const record = isOwnRecord
          ? await medicalRecordService.getMyRecord()
          : await medicalRecordService.getByUserId(targetId);
        if (!active) return;

        if (record) {
          setHasExistingRecord(true);
          setForm({
            apellidos: record.apellidos || targetApellido || '',
            tipoDocumento: record.tipoDocumento === 'TI' ? 'TI' : 'CC',
            identificacion: record.identificacion || targetNumeroDocumento || '',
            tipoSangre: record.tipoSangre || 'O+',
            eps: record.eps || '',
            polizaSeguro: record.polizaSeguro || '',
            acudientes:
              record.acudientes && record.acudientes.length > 0
                ? record.acudientes.slice(0, 2)
                : [emptyGuardian(1)],
          });
        } else {
          setHasExistingRecord(false);
          setForm({
            apellidos: targetApellido || '',
            tipoDocumento: targetTipoDocumento === 'TI' ? 'TI' : 'CC',
            identificacion:
              targetNumeroDocumento && !targetNumeroDocumento.startsWith('PROV-')
                ? targetNumeroDocumento
                : '',
            tipoSangre: 'O+',
            eps: '',
            polizaSeguro: '',
            acudientes: [emptyGuardian(1)],
          });
        }
        setDirty(false);
      } catch (err: any) {
        if (!active) return;
        setError(
          err?.response?.data?.message ||
            'No fue posible consultar la ficha médica cifrada.'
        );
      } finally {
        if (active) setLoading(false);
      }
    };

    loadRecord();
    return () => {
      active = false;
    };
  }, [open, targetId, targetApellido, targetTipoDocumento, targetNumeroDocumento, isOwnRecord]);

  // <dialog> nativo abierto como modal: el navegador deja inerte la página, contiene el foco, cierra con Esc
  // y devuelve el foco al botón que lo abrió. No hace falta role, aria-modal ni manejadores de teclado.
  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;

    if (isVisible && !dialog.open) {
      dialog.showModal();
    } else if (!isVisible && dialog.open) {
      dialog.close();
    }
  }, [isVisible]);

  // La ficha llega después de abrir el diálogo: al terminar la carga el foco pasa al primer campo (o al botón
  // de cerrar en modo consulta), salvo que el usuario ya lo haya movido a otro control.
  useEffect(() => {
    const dialog = dialogRef.current;
    if (!isVisible || loading || !dialog) return;

    const active = document.activeElement;
    const focusStillAtStart =
      !active || active === document.body || active === dialog || active === closeButtonRef.current;
    if (!focusStillAtStart) return;

    (readOnly ? closeButtonRef.current : firstFieldRef.current ?? closeButtonRef.current)?.focus();
  }, [isVisible, loading, readOnly]);

  const showUnsavedWarning = () => {
    if (unsavedWarning) {
      discardButtonRef.current?.focus();
    } else {
      setUnsavedWarning(true);
    }
  };

  // El botón de descartar aparece con el aviso: se enfoca al montarse para que el lector lea el motivo
  useEffect(() => {
    if (unsavedWarning) discardButtonRef.current?.focus();
  }, [unsavedWarning]);

  // Esc (evento cancel), la X y "Cerrar" no descartan en silencio lo que se escribió en la ficha
  const requestClose = () => {
    if (saving) return;
    if (dirty) {
      showUnsavedWarning();
      return;
    }
    dialogRef.current?.close();
  };

  const handleCancel = (e: React.SyntheticEvent<HTMLDialogElement>) => {
    if (!saving && !dirty) return;
    e.preventDefault();
    if (!saving) showUnsavedWarning();
  };

  const discardChanges = () => {
    setDirty(false);
    setUnsavedWarning(false);
    dialogRef.current?.close();
  };

  const editForm = (patch: Partial<SaveMedicalRecordDto>) => {
    setForm((prev) => ({ ...prev, ...patch }));
    setDirty(true);
  };

  const updateGuardian = (idx: number, field: keyof GuardianDto, value: string) => {
    setForm((prev) => {
      const next = [...prev.acudientes];
      next[idx] = { ...next[idx], [field]: value };
      return { ...prev, acudientes: next };
    });
    setDirty(true);
  };

  const addSecondGuardian = () => {
    if (form.acudientes.length >= 2) return;
    setForm((prev) => ({
      ...prev,
      acudientes: [...prev.acudientes, emptyGuardian(2)],
    }));
    setDirty(true);
  };

  const removeSecondGuardian = () => {
    if (form.acudientes.length <= 1) return;
    setForm((prev) => ({
      ...prev,
      acudientes: [prev.acudientes[0]],
    }));
    setDirty(true);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (readOnly || !targetUser) return;

    if (form.acudientes.length < 1 || form.acudientes.length > 2) {
      setError('Debes registrar mínimo 1 acudiente obligatorio y máximo 2.');
      return;
    }

    setSaving(true);
    setError(null);
    try {
      const payload: SaveMedicalRecordDto = {
        ...form,
        polizaSeguro: form.polizaSeguro?.trim() ? form.polizaSeguro.trim() : null,
        acudientes: form.acudientes.map((g, i) => ({
          ...g,
          orden: i + 1,
        })),
      };

      if (isOwnRecord) {
        await medicalRecordService.upsertMyRecord(payload);
      } else {
        await medicalRecordService.upsertByUserId(targetUser.id, payload);
      }

      setDirty(false);
      setUnsavedWarning(false);
      toast.success('Ficha médica y acudientes guardados con cifrado AES-256-GCM.');
      onSaved?.();
      dialogRef.current?.close();
    } catch (err: any) {
      setError(
        err?.response?.data?.message ||
          'No se pudo guardar la ficha médica. Verifica los campos obligatorios.'
      );
    } finally {
      setSaving(false);
    }
  };

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={TITLE_ID}
      onCancel={handleCancel}
      onClose={onClose}
      className="m-auto w-[calc(100%-2rem)] max-w-2xl max-h-[90vh] rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm open:flex open:flex-col"
    >
      {isVisible && targetUser && (
        <>
          <div className="flex items-start justify-between gap-3 border-b border-slate-800 pb-3 mb-4">
            <div>
              <span className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-emerald-400">
                <ShieldCheck size={13} aria-hidden="true" /> Datos Protegidos AES-256-GCM
              </span>
              <h1 id={TITLE_ID} className="text-lg font-bold text-slate-100 flex items-center gap-2 mt-0.5">
                <HeartPulse size={20} className="text-rose-400" aria-hidden="true" /> Ficha Médica y Acudientes ·{' '}
                {targetUser.nombre} {targetUser.apellido}
              </h1>
            </div>
            <button
              ref={closeButtonRef}
              type="button"
              onClick={requestClose}
              aria-label="Cerrar ficha médica"
              className="text-slate-400 hover:text-slate-200 p-1 rounded-lg"
            >
              <X size={18} aria-hidden="true" />
            </button>
          </div>

          {readOnly && (
            <div className="mb-3 p-3 rounded-xl bg-sky-500/10 border border-sky-500/30 text-sky-300 text-xs flex items-center gap-2">
              <Lock size={14} className="shrink-0" aria-hidden="true" />
              Modo consulta (Entrenador): puedes visualizar los datos de emergencia y acudientes, pero solo el deportista o el Administrador pueden editarlos.
            </div>
          )}

          {error && (
            <div
              role="alert"
              className="mb-3 p-3 rounded-xl bg-rose-500/10 border border-rose-500/30 text-rose-300 text-xs flex items-center gap-2"
            >
              <AlertTriangle size={15} className="shrink-0" aria-hidden="true" /> {error}
            </div>
          )}

          {loading ? (
            <div role="status" className="py-12 space-y-3 animate-pulse">
              <span className="sr-only">Cargando ficha médica…</span>
              <div className="h-10 bg-slate-800 rounded-xl" />
              <div className="h-24 bg-slate-800 rounded-xl" />
              <div className="h-24 bg-slate-800 rounded-xl" />
            </div>
          ) : readOnly && !hasExistingRecord ? (
            <div className="py-10 text-center space-y-2">
              <HeartPulse size={28} className="mx-auto text-slate-500" aria-hidden="true" />
              <p className="text-sm font-semibold text-slate-300">
                Este deportista aún no ha diligenciado su ficha médica.
              </p>
              <p className="text-xs text-slate-400">
                El deportista o la administración pueden registrarla desde su perfil.
              </p>
            </div>
          ) : (
            <form
              onSubmit={handleSubmit}
              aria-labelledby={TITLE_ID}
              className="flex-1 overflow-y-auto pr-1 space-y-5"
            >
              {/* Datos Médicos e Identificación del Deportista */}
              <div className="p-4 rounded-xl bg-slate-950/70 border border-slate-800 space-y-3">
                <h2 className="text-xs font-bold uppercase tracking-wider text-blue-400">
                  1. Datos Clínicos y Documento del Deportista
                </h2>
                <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                  <div>
                    <label htmlFor="medical-member-apellidos" className={labelClass}>
                      Apellidos *
                    </label>
                    <input
                      ref={firstFieldRef}
                      id="medical-member-apellidos"
                      maxLength={100}
                      name="apellidos"
                      type="text"
                      required
                      disabled={readOnly}
                      autoComplete={isOwnRecord ? 'family-name' : 'off'}
                      value={form.apellidos}
                      onChange={(e) => editForm({ apellidos: e.target.value })}
                      className={fieldClass}
                    />
                  </div>
                  <div>
                    <label htmlFor="medical-member-tipo-documento" className={labelClass}>
                      Tipo Documento (CC / TI) *
                    </label>
                    <select
                      id="medical-member-tipo-documento"
                      name="tipoDocumento"
                      disabled={readOnly}
                      value={form.tipoDocumento}
                      onChange={(e) => editForm({ tipoDocumento: e.target.value })}
                      className={fieldClass}
                    >
                      <option value="CC">CC — Cédula de Ciudadanía</option>
                      <option value="TI">TI — Tarjeta de Identidad</option>
                    </select>
                  </div>
                  <div>
                    <label htmlFor="medical-member-identificacion" className={labelClass}>
                      Número de Identificación *
                    </label>
                    <input
                      id="medical-member-identificacion"
                      name="identificacion"
                      type="text"
                      required
                      disabled={readOnly}
                      placeholder="Ej. 1020304050"
                      aria-describedby={readOnly ? undefined : 'medical-document-hint'}
                      {...documentNumberInputProps()}
                      value={form.identificacion}
                      onChange={(e) => editForm({ identificacion: e.target.value })}
                      className={`${fieldClass} [&:user-invalid]:border-red-500`}
                    />
                    {!readOnly && (
                      <p id="medical-document-hint" className="mt-1 text-[11px] text-slate-400">
                        {DOCUMENT_NUMBER_HINT}
                      </p>
                    )}
                  </div>
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                  <div>
                    <label htmlFor="medical-member-tipo-sangre" className={labelClass}>
                      Grupo Sanguíneo y RH *
                    </label>
                    <select
                      id="medical-member-tipo-sangre"
                      name="tipoSangre"
                      disabled={readOnly}
                      value={form.tipoSangre}
                      onChange={(e) => editForm({ tipoSangre: e.target.value })}
                      className={fieldClass}
                    >
                      {BLOOD_TYPES.map((bt) => (
                        <option key={bt} value={bt}>
                          {bt}
                        </option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label htmlFor="medical-member-eps" className={labelClass}>
                      EPS Vigente *
                    </label>
                    <input
                      id="medical-member-eps"
                      maxLength={150}
                      name="eps"
                      type="text"
                      required
                      disabled={readOnly}
                      placeholder="Ej. Sanitas, Sura, Compensar..."
                      value={form.eps}
                      onChange={(e) => editForm({ eps: e.target.value })}
                      className={fieldClass}
                    />
                  </div>
                  <div>
                    <label htmlFor="medical-member-poliza" className={labelClass}>
                      Póliza / Seguro (Opcional)
                    </label>
                    <input
                      id="medical-member-poliza"
                      maxLength={150}
                      name="polizaSeguro"
                      type="text"
                      disabled={readOnly}
                      placeholder="Ej. Póliza Deportiva Allianz"
                      value={form.polizaSeguro ?? ''}
                      onChange={(e) => editForm({ polizaSeguro: e.target.value })}
                      className={fieldClass}
                    />
                  </div>
                </div>
              </div>

              {/* Acudientes (Mínimo 1 obligatorio, máximo 2) */}
              <div className="space-y-3">
                <div className="flex items-center justify-between">
                  <h2 className="text-xs font-bold uppercase tracking-wider text-emerald-400">
                    2. Acudientes de Emergencia (Mínimo 1 obligatorio, Máximo 2)
                  </h2>
                  {!readOnly && form.acudientes.length < 2 && (
                    <button
                      type="button"
                      onClick={addSecondGuardian}
                      className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-semibold bg-emerald-500/15 text-emerald-300 border border-emerald-500/30 hover:bg-emerald-500/25"
                    >
                      <UserPlus size={13} aria-hidden="true" /> Agregar 2.º Acudiente
                    </button>
                  )}
                </div>

                {form.acudientes.map((guardian, idx) => {
                  const fieldId = (campo: string) => `medical-guardian-${idx}-${campo}`;
                  return (
                    // Un grupo por acudiente: los dos tienen campos "Nombres", "Apellidos"... y la leyenda dice de cuál es cada uno
                    <fieldset
                      key={idx}
                      className="relative min-w-0 p-4 rounded-xl bg-slate-950/70 border border-slate-800"
                    >
                      <legend className="float-left w-full pr-20 text-xs font-bold text-slate-200">
                        Acudiente #{idx + 1} {idx === 0 ? '(Principal Obligatorio)' : '(Secundario)'}
                      </legend>
                      {!readOnly && idx === 1 && (
                        <button
                          type="button"
                          onClick={removeSecondGuardian}
                          className="absolute right-4 top-4 inline-flex items-center gap-1 text-xs text-rose-400 hover:text-rose-300"
                        >
                          <Trash2 size={13} aria-hidden="true" /> Quitar
                        </button>
                      )}

                      <div className="clear-both pt-3 space-y-3">
                        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                          <div>
                            <label htmlFor={fieldId('nombres')} className={guardianLabelClass}>
                              Nombres *
                            </label>
                            <input
                              id={fieldId('nombres')}
                              maxLength={100}
                              name={`acudientes.${idx}.nombres`}
                              type="text"
                              required
                              disabled={readOnly}
                              autoComplete="off"
                              value={guardian.nombres}
                              onChange={(e) => updateGuardian(idx, 'nombres', e.target.value)}
                              className={fieldClass}
                            />
                          </div>
                          <div>
                            <label htmlFor={fieldId('apellidos')} className={guardianLabelClass}>
                              Apellidos *
                            </label>
                            <input
                              id={fieldId('apellidos')}
                              maxLength={100}
                              name={`acudientes.${idx}.apellidos`}
                              type="text"
                              required
                              disabled={readOnly}
                              autoComplete="off"
                              value={guardian.apellidos}
                              onChange={(e) => updateGuardian(idx, 'apellidos', e.target.value)}
                              className={fieldClass}
                            />
                          </div>
                          <div>
                            <label htmlFor={fieldId('telefono')} className={guardianLabelClass}>
                              Teléfono Contacto *
                            </label>
                            {/* Es el teléfono del acudiente, no el del usuario: teclado telefónico, sin autocompletar el propio */}
                            <input
                              id={fieldId('telefono')}
                              maxLength={50}
                              name={`acudientes.${idx}.telefono`}
                              type="tel"
                              inputMode="tel"
                              required
                              disabled={readOnly}
                              autoComplete="off"
                              placeholder="Ej. 3001234567"
                              value={guardian.telefono}
                              onChange={(e) => updateGuardian(idx, 'telefono', e.target.value)}
                              className={fieldClass}
                            />
                          </div>
                        </div>

                        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                          <div>
                            <label htmlFor={fieldId('tipo-documento')} className={guardianLabelClass}>
                              Tipo Documento *
                            </label>
                            <select
                              id={fieldId('tipo-documento')}
                              name={`acudientes.${idx}.tipoDocumento`}
                              disabled={readOnly}
                              value={guardian.tipoDocumento}
                              onChange={(e) => updateGuardian(idx, 'tipoDocumento', e.target.value)}
                              className={fieldClass}
                            >
                              <option value="CC">CC</option>
                              <option value="TI">TI</option>
                            </select>
                          </div>
                          <div>
                            <label htmlFor={fieldId('identificacion')} className={guardianLabelClass}>
                              Identificación *
                            </label>
                            <input
                              id={fieldId('identificacion')}
                              name={`acudientes.${idx}.identificacion`}
                              type="text"
                              required
                              disabled={readOnly}
                              aria-describedby={readOnly ? undefined : 'medical-document-hint'}
                              {...documentNumberInputProps()}
                              value={guardian.identificacion}
                              onChange={(e) => updateGuardian(idx, 'identificacion', e.target.value)}
                              className={`${fieldClass} [&:user-invalid]:border-red-500`}
                            />
                          </div>
                          <div>
                            <label htmlFor={fieldId('tipo-sangre')} className={guardianLabelClass}>
                              Grupo Sanguíneo *
                            </label>
                            <select
                              id={fieldId('tipo-sangre')}
                              name={`acudientes.${idx}.tipoSangre`}
                              disabled={readOnly}
                              value={guardian.tipoSangre}
                              onChange={(e) => updateGuardian(idx, 'tipoSangre', e.target.value)}
                              className={fieldClass}
                            >
                              {BLOOD_TYPES.map((bt) => (
                                <option key={bt} value={bt}>
                                  {bt}
                                </option>
                              ))}
                            </select>
                          </div>
                        </div>
                      </div>
                    </fieldset>
                  );
                })}
              </div>

              <div className="pt-3 border-t border-slate-800 space-y-2">
                {/* Espacio reservado (visibility): el aviso aparece sin mover los botones bajo el puntero */}
                {!readOnly && (
                  <p
                    id={UNSAVED_HINT_ID}
                    className={`text-right text-[11px] text-amber-300 ${unsavedWarning ? 'visible' : 'invisible'}`}
                  >
                    Hay cambios sin guardar. Guárdalos o descártalos para cerrar la ficha.
                  </p>
                )}
                <div className="flex justify-end gap-2.5">
                  {unsavedWarning && (
                    <button
                      ref={discardButtonRef}
                      type="button"
                      onClick={discardChanges}
                      aria-describedby={UNSAVED_HINT_ID}
                      className="px-4 py-2 text-xs font-semibold text-rose-200 bg-rose-600/20 border border-rose-500/40 hover:bg-rose-600/30 rounded-xl"
                    >
                      Descartar cambios
                    </button>
                  )}
                  <button
                    type="button"
                    onClick={requestClose}
                    className="px-4 py-2 text-xs font-semibold text-slate-300 bg-slate-800 hover:bg-slate-700 rounded-xl"
                  >
                    Cerrar
                  </button>
                  {!readOnly && (
                    <button
                      type="submit"
                      disabled={saving}
                      className="px-4 py-2 text-xs font-semibold bg-blue-600 hover:bg-blue-700 disabled:opacity-50 text-white rounded-xl"
                    >
                      {saving ? 'Cifrando y guardando...' : 'Guardar Ficha Médica'}
                    </button>
                  )}
                </div>
              </div>
            </form>
          )}
        </>
      )}
    </dialog>
  );
}
