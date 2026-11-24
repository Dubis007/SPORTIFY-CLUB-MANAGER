import React, { useEffect, useState } from 'react';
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

export default function MedicalRecordModal({
  open,
  targetUser,
  readOnly = false,
  isOwnRecord = false,
  onClose,
  onSaved,
}: MedicalRecordModalProps) {
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [hasExistingRecord, setHasExistingRecord] = useState(false);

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

  if (!open || !targetUser) return null;

  const updateGuardian = (idx: number, field: keyof GuardianDto, value: string) => {
    setForm((prev) => {
      const next = [...prev.acudientes];
      next[idx] = { ...next[idx], [field]: value };
      return { ...prev, acudientes: next };
    });
  };

  const addSecondGuardian = () => {
    if (form.acudientes.length >= 2) return;
    setForm((prev) => ({
      ...prev,
      acudientes: [...prev.acudientes, emptyGuardian(2)],
    }));
  };

  const removeSecondGuardian = () => {
    if (form.acudientes.length <= 1) return;
    setForm((prev) => ({
      ...prev,
      acudientes: [prev.acudientes[0]],
    }));
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (readOnly) return;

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

      toast.success('Ficha médica y acudientes guardados con cifrado AES-256-GCM.');
      onSaved?.();
      onClose();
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
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="medical-record-modal-title"
      className="fixed inset-0 bg-slate-950/80 backdrop-blur-sm flex items-center justify-center p-4 z-50"
    >
      <div className="bg-slate-900 border border-slate-800 rounded-2xl shadow-2xl max-w-2xl w-full p-6 max-h-[90vh] flex flex-col">
        <div className="flex items-start justify-between gap-3 border-b border-slate-800 pb-3 mb-4">
          <div>
            <span className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-emerald-400">
              <ShieldCheck size={13} /> Datos Protegidos AES-256-GCM
            </span>
            <h2 id="medical-record-modal-title" className="text-lg font-bold text-slate-100 flex items-center gap-2 mt-0.5">
              <HeartPulse size={20} className="text-rose-400" /> Ficha Médica y Acudientes ·{' '}
              {targetUser.nombre} {targetUser.apellido}
            </h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Cerrar ficha médica"
            className="text-slate-400 hover:text-slate-200 p-1 rounded-lg"
          >
            <X size={18} />
          </button>
        </div>

        {readOnly && (
          <div className="mb-3 p-3 rounded-xl bg-sky-500/10 border border-sky-500/30 text-sky-300 text-xs flex items-center gap-2">
            <Lock size={14} className="shrink-0" />
            Modo consulta (Entrenador): puedes visualizar los datos de emergencia y acudientes, pero solo el deportista o el Administrador pueden editarlos.
          </div>
        )}

        {error && (
          <div className="mb-3 p-3 rounded-xl bg-rose-500/10 border border-rose-500/30 text-rose-300 text-xs flex items-center gap-2">
            <AlertTriangle size={15} className="shrink-0" /> {error}
          </div>
        )}

        {loading ? (
          <div className="py-12 space-y-3 animate-pulse">
            <div className="h-10 bg-slate-800 rounded-xl" />
            <div className="h-24 bg-slate-800 rounded-xl" />
            <div className="h-24 bg-slate-800 rounded-xl" />
          </div>
        ) : readOnly && !hasExistingRecord ? (
          <div className="py-10 text-center space-y-2">
            <HeartPulse size={28} className="mx-auto text-slate-500" />
            <p className="text-sm font-semibold text-slate-300">
              Este deportista aún no ha diligenciado su ficha médica.
            </p>
            <p className="text-xs text-slate-400">
              El deportista o la administración pueden registrarla desde su perfil.
            </p>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="flex-1 overflow-y-auto pr-1 space-y-5">
            {/* Datos Médicos e Identificación del Deportista */}
            <div className="p-4 rounded-xl bg-slate-950/70 border border-slate-800 space-y-3">
              <h3 className="text-xs font-bold uppercase tracking-wider text-blue-400">
                1. Datos Clínicos y Documento del Deportista
              </h3>
              <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-300 mb-1">
                    Apellidos *
                  </label>
                  <input
                    type="text"
                    required
                    disabled={readOnly}
                    value={form.apellidos}
                    onChange={(e) => setForm({ ...form, apellidos: e.target.value })}
                    className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-300 mb-1">
                    Tipo Documento (CC / TI) *
                  </label>
                  <select
                    disabled={readOnly}
                    value={form.tipoDocumento}
                    onChange={(e) => setForm({ ...form, tipoDocumento: e.target.value })}
                    className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                  >
                    <option value="CC">CC — Cédula de Ciudadanía</option>
                    <option value="TI">TI — Tarjeta de Identidad</option>
                  </select>
                </div>
                <div>
                  <label
                    htmlFor="medical-member-identificacion"
                    className="block text-xs font-semibold text-slate-300 mb-1"
                  >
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
                    onChange={(e) => setForm({ ...form, identificacion: e.target.value })}
                    className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70 [&:user-invalid]:border-red-500"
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
                  <label className="block text-xs font-semibold text-slate-300 mb-1">
                    Grupo Sanguíneo y RH *
                  </label>
                  <select
                    disabled={readOnly}
                    value={form.tipoSangre}
                    onChange={(e) => setForm({ ...form, tipoSangre: e.target.value })}
                    className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                  >
                    {BLOOD_TYPES.map((bt) => (
                      <option key={bt} value={bt}>
                        {bt}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-300 mb-1">
                    EPS Vigente *
                  </label>
                  <input
                    type="text"
                    required
                    disabled={readOnly}
                    placeholder="Ej. Sanitas, Sura, Compensar..."
                    value={form.eps}
                    onChange={(e) => setForm({ ...form, eps: e.target.value })}
                    className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-300 mb-1">
                    Póliza / Seguro (Opcional)
                  </label>
                  <input
                    type="text"
                    disabled={readOnly}
                    placeholder="Ej. Póliza Deportiva Allianz"
                    value={form.polizaSeguro ?? ''}
                    onChange={(e) => setForm({ ...form, polizaSeguro: e.target.value })}
                    className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                  />
                </div>
              </div>
            </div>

            {/* Acudientes (Mínimo 1 obligatorio, máximo 2) */}
            <div className="space-y-3">
              <div className="flex items-center justify-between">
                <h3 className="text-xs font-bold uppercase tracking-wider text-emerald-400">
                  2. Acudientes de Emergencia (Mínimo 1 obligatorio, Máximo 2)
                </h3>
                {!readOnly && form.acudientes.length < 2 && (
                  <button
                    type="button"
                    onClick={addSecondGuardian}
                    className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-semibold bg-emerald-500/15 text-emerald-300 border border-emerald-500/30 hover:bg-emerald-500/25"
                  >
                    <UserPlus size={13} /> Agregar 2.º Acudiente
                  </button>
                )}
              </div>

              {form.acudientes.map((guardian, idx) => (
                <div
                  key={idx}
                  className="p-4 rounded-xl bg-slate-950/70 border border-slate-800 space-y-3"
                >
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-bold text-slate-200">
                      Acudiente #{idx + 1} {idx === 0 ? '(Principal Obligatorio)' : '(Secundario)'}
                    </span>
                    {!readOnly && idx === 1 && (
                      <button
                        type="button"
                        onClick={removeSecondGuardian}
                        className="inline-flex items-center gap-1 text-xs text-rose-400 hover:text-rose-300"
                      >
                        <Trash2 size={13} /> Quitar
                      </button>
                    )}
                  </div>

                  <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-300 mb-1">
                        Nombres *
                      </label>
                      <input
                        type="text"
                        required
                        disabled={readOnly}
                        value={guardian.nombres}
                        onChange={(e) => updateGuardian(idx, 'nombres', e.target.value)}
                        className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                      />
                    </div>
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-300 mb-1">
                        Apellidos *
                      </label>
                      <input
                        type="text"
                        required
                        disabled={readOnly}
                        value={guardian.apellidos}
                        onChange={(e) => updateGuardian(idx, 'apellidos', e.target.value)}
                        className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                      />
                    </div>
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-300 mb-1">
                        Teléfono Contacto *
                      </label>
                      <input
                        type="text"
                        required
                        disabled={readOnly}
                        placeholder="Ej. 3001234567"
                        value={guardian.telefono}
                        onChange={(e) => updateGuardian(idx, 'telefono', e.target.value)}
                        className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                      />
                    </div>
                  </div>

                  <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-300 mb-1">
                        Tipo Documento *
                      </label>
                      <select
                        disabled={readOnly}
                        value={guardian.tipoDocumento}
                        onChange={(e) => updateGuardian(idx, 'tipoDocumento', e.target.value)}
                        className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
                      >
                        <option value="CC">CC</option>
                        <option value="TI">TI</option>
                      </select>
                    </div>
                    <div>
                      <label
                        htmlFor={`medical-guardian-${idx}-identificacion`}
                        className="block text-[11px] font-semibold text-slate-300 mb-1"
                      >
                        Identificación *
                      </label>
                      <input
                        id={`medical-guardian-${idx}-identificacion`}
                        name={`acudientes.${idx}.identificacion`}
                        type="text"
                        required
                        disabled={readOnly}
                        aria-describedby={readOnly ? undefined : 'medical-document-hint'}
                        {...documentNumberInputProps()}
                        value={guardian.identificacion}
                        onChange={(e) => updateGuardian(idx, 'identificacion', e.target.value)}
                        className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70 [&:user-invalid]:border-red-500"
                      />
                    </div>
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-300 mb-1">
                        Grupo Sanguíneo *
                      </label>
                      <select
                        disabled={readOnly}
                        value={guardian.tipoSangre}
                        onChange={(e) => updateGuardian(idx, 'tipoSangre', e.target.value)}
                        className="w-full px-3 py-2 bg-slate-900 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 disabled:opacity-70"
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
              ))}
            </div>

            <div className="flex justify-end gap-2.5 pt-3 border-t border-slate-800">
              <button
                type="button"
                onClick={onClose}
                className="px-4 py-2 text-xs font-semibold text-slate-300 bg-slate-800 hover:bg-slate-700 rounded-xl"
              >
                Cerrar
              </button>
              {!readOnly && (
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-xs font-semibold bg-blue-600 hover:bg-blue-500 disabled:opacity-50 text-white rounded-xl"
                >
                  {saving ? 'Cifrando y guardando...' : 'Guardar Ficha Médica'}
                </button>
              )}
            </div>
          </form>
        )}
      </div>
    </div>
  );
}
