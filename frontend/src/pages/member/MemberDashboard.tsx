import React, { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
  CreditCard,
  Upload,
  Check,
  X,
  Clock,
  AlertTriangle,
  FileUp,
  User,
  Lock,
  Calendar,
  Target,
  Medal,
  Activity,
  Cake,
  Ban,
  MailCheck,
  Eye,
  HeartPulse,
  QrCode,
  FileCheck,
} from 'lucide-react';
import { useMemberViewModel } from '../../viewmodels/useMemberViewModel';
import { escapeSafeText } from '../../utils/xssSanitizer';
import { MAX_UPLOAD_FILE_SIZE_MB, validateUploadFile } from '../../utils/fileValidation';
import { DOCUMENT_NUMBER_HINT, documentNumberInputProps } from '../../utils/documentNumber';
import { profileService } from '../../services/profile/profileService';
import ConfirmDialogModal, { useConfirmDialog } from '../../components/common/ConfirmDialogModal';
import DocumentViewerModal from '../../components/common/DocumentViewerModal';
import { useDocumentViewer } from '../../components/common/useDocumentViewer';
import MedicalRecordModal from '../../components/medical/MedicalRecordModal';
import VirtualCarnetCard from '../../components/carnet/VirtualCarnetCard';

export default function MemberDashboard() {
  const {
    profile,
    paymentsData,
    activitiesData,
    loading,
    error,
    uploading,
    changePassword,
    updateBirthDate,
    createPaymentAndUpload,
    getReceiptPreview,
    respondToInvitation,
    cancelMembership,
    refresh,
  } = useMemberViewModel();

  const { requestConfirm, confirmDialogProps } = useConfirmDialog();
  const { openDocument, viewerProps } = useDocumentViewer();
  const [showMedicalModal, setShowMedicalModal] = useState(false);
  const [docType, setDocType] = useState<'CC' | 'TI'>('CC');
  const [docNumber, setDocNumber] = useState('');
  const [savingDoc, setSavingDoc] = useState(false);

  const handleViewReceipt = async (pagoId: number) => {
    const file = await getReceiptPreview(pagoId);
    if (file) {
      openDocument({
        url: file.url,
        mimeType: file.mimeType,
        title: `Comprobante del pago #${pagoId}`,
        downloadName: file.fileName,
      });
    } else {
      toast.error('No fue posible abrir tu comprobante. Intenta de nuevo.');
    }
  };

  const [searchParams] = useSearchParams();
  const activeTab = searchParams.get('tab') || 'membresias';

  // El personal convoca; la inscripción queda PENDIENTE hasta que el deportista la acepta o la rechaza.
  const competitions: any[] = activitiesData.competitions ?? [];
  const pendingInvitations = competitions.filter((c) => c.estadoInscripcion === 'PENDIENTE');
  const myCompetitions = competitions.filter((c) => c.estadoInscripcion !== 'PENDIENTE');

  const handleAcceptInvitation = async (invitation: any) => {
    const ok = await respondToInvitation(invitation.inscripcionId, true);
    if (ok) {
      toast.success(`Convocatoria aceptada: quedaste inscrito en ${invitation.nombre}.`);
    } else {
      toast.error('No se pudo aceptar la convocatoria.');
    }
  };

  const handleDeclineInvitation = (invitation: any) => {
    requestConfirm({
      title: 'Rechazar convocatoria',
      description: `¿Deseas rechazar la convocatoria a ${invitation.nombre}? No quedarás inscrito en el torneo.`,
      confirmLabel: 'Rechazar convocatoria',
      cancelLabel: 'Volver',
      variant: 'warning',
      onConfirm: async () => {
        const ok = await respondToInvitation(invitation.inscripcionId, false);
        if (ok) {
          toast.success('Convocatoria rechazada.');
        } else {
          toast.error('No se pudo rechazar la convocatoria.');
        }
      },
    });
  };

  const [selectedMembership, setSelectedMembership] = useState<any | null>(null);
  const [monto, setMonto] = useState<string>('');
  const [file, setFile] = useState<File | null>(null);

  const [pwdData, setPwdData] = useState({
    currentPassword: '',
    newPassword: '',
    confirmPassword: '',
  });
  const [pwdSuccess, setPwdSuccess] = useState('');

  const handlePaymentSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedMembership || !monto || !file) return;

    const fileCheck = validateUploadFile(file);
    if (!fileCheck.valid) {
      toast.error(fileCheck.error || 'Archivo inválido.');
      return;
    }

    const montoNum = parseFloat(monto);
    if (isNaN(montoNum) || montoNum < 1000) {
      toast.error('El monto debe ser un número válido mayor a $1.000 COP');
      return;
    }

    const success = await createPaymentAndUpload(selectedMembership.id, montoNum, file);
    if (success) {
      toast.success('Pago registrado y comprobante enviado a auditoría contable.');
      setSelectedMembership(null);
      setMonto('');
      setFile(null);
    }
  };

  const handleChangePassword = async (e: React.FormEvent) => {
    e.preventDefault();
    setPwdSuccess('');
    if (pwdData.newPassword !== pwdData.confirmPassword) {
      toast.error('Las contraseñas no coinciden.');
      return;
    }
    const success = await changePassword({
      currentPassword: pwdData.currentPassword,
      newPassword: pwdData.newPassword,
    });
    if (success) {
      setPwdSuccess('¡Contraseña actualizada correctamente!');
      toast.success('Contraseña actualizada.');
      setPwdData({ currentPassword: '', newPassword: '', confirmPassword: '' });
    }
  };

  const getStatusBadge = (estado: string) => {
    switch (estado) {
      case 'ACTIVA':
      case 'APROBADO':
      case 'CONFIRMADA':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-400 border border-emerald-500/30">
            <Check size={12} /> {estado}
          </span>
        );
      case 'VENCIDA':
      case 'CANCELADA':
      case 'RECHAZADO':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-rose-500/15 text-rose-400 border border-rose-500/30">
            <X size={12} /> {estado}
          </span>
        );
      default:
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-amber-500/15 text-amber-400 border border-amber-500/30">
            <Clock size={12} /> {estado}
          </span>
        );
    }
  };

  const getAttendanceBadge = (estadoRaw?: string) => {
    const estado = (estadoRaw || 'PRESENTE').toUpperCase();
    switch (estado) {
      case 'TARDE':
        return {
          label: 'Tarde',
          cls: 'bg-amber-500/15 text-amber-300 border-amber-500/30',
        };
      case 'EXCUSA':
        return {
          label: 'Excusa',
          cls: 'bg-sky-500/15 text-sky-300 border-sky-500/30',
        };
      case 'AUSENTE':
        return {
          label: 'Ausente',
          cls: 'bg-rose-500/15 text-rose-400 border-rose-500/30',
        };
      default:
        return {
          label: 'Presente',
          cls: 'bg-emerald-500/15 text-emerald-400 border-emerald-500/30',
        };
    }
  };

  if (loading) {
    return (
      <div aria-busy="true" className="space-y-4">
        <div className="h-20 bg-slate-900 border border-slate-800 rounded-xl animate-pulse" />
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="h-64 bg-slate-900 border border-slate-800 rounded-xl animate-pulse" />
          <div className="h-64 bg-slate-900 border border-slate-800 rounded-xl animate-pulse" />
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col md:flex-row md:items-end justify-between border-b border-slate-800 pb-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Mi Espacio Deportivo
          </span>
          <h1 className="text-2xl font-bold text-slate-100 mt-0.5">
            Hola, {profile?.nombre || 'Mario'} {profile?.apellido || 'Miembro'}
          </h1>
          <p className="text-slate-400 text-xs mt-1">
            Consulta tu membresía, reporta pagos y revisa tus entrenamientos y torneos
          </p>
        </div>
      </div>

      {error && (
        <div className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl flex items-center text-xs">
          <AlertTriangle size={18} className="mr-2" /> {error}
        </div>
      )}

      {/* SECCIÓN 1: MEMBRESÍAS Y PAGOS */}
      {activeTab === 'membresias' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden">
            <div className="p-4 border-b border-slate-800 bg-slate-950/50">
              <h2 className="font-bold text-slate-100 text-sm flex items-center gap-2">
                <CreditCard size={17} className="text-blue-400" /> Mis Membresías
              </h2>
            </div>
            <div>
              {paymentsData.memberships.length === 0 ? (
                <p className="p-6 text-center text-slate-400 text-sm">
                  No tienes membresías registradas.
                </p>
              ) : (
                <ul className="divide-y divide-slate-800">
                  {paymentsData.memberships.map((m) => (
                    <li key={m.id} className="p-5 hover:bg-slate-800/40 transition-colors">
                      <div className="flex justify-between items-start mb-2">
                        <h4 className="font-bold text-slate-100 text-base">{m.plan}</h4>
                        {getStatusBadge(m.estado)}
                      </div>
                      <div className="text-xs text-slate-400 space-y-1 mb-4">
                        <p>
                          <strong className="text-slate-300">Vigencia desde:</strong>{' '}
                          {new Date(m.fechaInicio).toLocaleDateString('es-CO')}
                        </p>
                        <p>
                          <strong className="text-slate-300">Fecha de corte:</strong>{' '}
                          {new Date(m.fechaFin).toLocaleDateString('es-CO')}
                        </p>
                      </div>
                      <div className="flex flex-col sm:flex-row gap-2">
                        <button
                          type="button"
                          onClick={() => setSelectedMembership(m)}
                          className="flex-1 py-2.5 px-3 bg-blue-600 hover:bg-blue-500 text-white rounded-xl transition-colors text-xs font-semibold flex justify-center items-center gap-2"
                        >
                          <Upload size={15} /> Subir Comprobante de Pago
                        </button>
                        {(m.estado === 'ACTIVA' || m.estado === 'PENDIENTE') && (
                          <button
                            type="button"
                            onClick={() =>
                              requestConfirm({
                                title: 'Cancelar membresía',
                                description: `¿Deseas cancelar tu membresía ${m.plan}? Quedará suspendida de inmediato, sin penalidades ni cobros ocultos. Administración puede reactivarla si lo solicitas.`,
                                confirmLabel: 'Confirmar baja',
                                cancelLabel: 'Conservar membresía',
                                variant: 'warning',
                                onConfirm: async () => {
                                  const ok = await cancelMembership(m.id);
                                  if (ok) {
                                    toast.success('Membresía cancelada correctamente.');
                                  } else {
                                    toast.error('No se pudo cancelar la membresía.');
                                  }
                                },
                              })
                            }
                            className="py-2.5 px-3 bg-slate-800 hover:bg-rose-950/60 text-slate-200 hover:text-rose-300 border border-slate-700 hover:border-rose-800/60 rounded-xl transition-colors text-xs font-semibold flex justify-center items-center gap-1.5"
                          >
                            <Ban size={14} /> Cancelar Membresía
                          </button>
                        )}
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </div>

          <div className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden">
            <div className="p-4 border-b border-slate-800 bg-slate-950/50">
              <h2 className="font-bold text-slate-100 text-sm flex items-center gap-2">
                <FileUp size={17} className="text-emerald-400" /> Historial de Pagos
              </h2>
            </div>
            <div>
              {paymentsData.payments.length === 0 ? (
                <p className="p-6 text-center text-slate-400 text-sm">
                  No tienes pagos registrados.
                </p>
              ) : (
                <ul className="divide-y divide-slate-800">
                  {paymentsData.payments.map((p) => (
                    <li key={p.id} className="p-5 hover:bg-slate-800/40 transition-colors">
                      <div className="flex justify-between items-start mb-1">
                        <h4 className="font-bold text-slate-100 text-base">
                          ${p.montoCOP.toLocaleString('es-CO')} COP
                        </h4>
                        {getStatusBadge(p.estado)}
                      </div>
                      <div className="text-xs text-slate-400">
                        <p className="text-slate-300 font-medium">{p.plan}</p>
                        <p className="mt-1">
                          Fecha de registro: {new Date(p.fechaPago).toLocaleDateString('es-CO')}
                        </p>
                      </div>
                      {p.tieneComprobante && (
                        <button
                          type="button"
                          onClick={() => handleViewReceipt(p.id)}
                          aria-label={`Ver el comprobante que enviaste del pago #${p.id}`}
                          className="mt-3 inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-medium bg-blue-600/20 text-blue-300 hover:bg-blue-600/30 border border-blue-500/30 transition-colors"
                        >
                          <Eye size={13} aria-hidden="true" /> Ver mi comprobante
                        </button>
                      )}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </div>
        </div>
      )}

      {/* SECCIÓN 2: MIS ACTIVIDADES Y TORNEOS */}
      {activeTab === 'actividades' && (
        <div className="space-y-6">
          <div
            className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden"
            data-testid="member-pending-invitations"
          >
            <div className="p-4 border-b border-slate-800 bg-slate-950/50">
              <h2 className="font-bold text-slate-100 text-sm flex items-center gap-2">
                <MailCheck size={17} className="text-amber-400" /> Convocatorias Pendientes
              </h2>
              <p className="text-xs text-slate-400 mt-1">
                Tu entrenador o la administración te convocan a los torneos. Quedas inscrito solo cuando aceptas.
              </p>
            </div>
            {pendingInvitations.length === 0 ? (
              <p className="p-6 text-center text-slate-400 text-sm">
                No tienes convocatorias pendientes por responder.
              </p>
            ) : (
              <ul className="divide-y divide-slate-800">
                {pendingInvitations.map((c) => (
                  <li
                    key={c.inscripcionId}
                    className="p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3"
                  >
                    <div>
                      <h4 className="font-bold text-slate-100 text-sm">{c.nombre}</h4>
                      <p className="text-xs text-slate-400 mt-0.5">
                        {new Date(c.fechaInicio).toLocaleDateString('es-CO')} · {c.ubicacion}
                      </p>
                    </div>
                    <div className="flex gap-2 shrink-0">
                      <button
                        type="button"
                        onClick={() => handleAcceptInvitation(c)}
                        aria-label={`Aceptar convocatoria a ${c.nombre}`}
                        className="px-3 py-2 bg-blue-600 hover:bg-blue-500 text-white rounded-xl text-xs font-semibold flex items-center gap-1.5 transition-colors"
                      >
                        <Check size={14} aria-hidden="true" /> Aceptar
                      </button>
                      <button
                        type="button"
                        onClick={() => handleDeclineInvitation(c)}
                        aria-label={`Rechazar convocatoria a ${c.nombre}`}
                        className="px-3 py-2 bg-slate-800 hover:bg-rose-950/60 text-slate-200 hover:text-rose-300 border border-slate-700 hover:border-rose-800/60 rounded-xl text-xs font-semibold flex items-center gap-1.5 transition-colors"
                      >
                        <X size={14} aria-hidden="true" /> Rechazar
                      </button>
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
            <div className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden flex flex-col">
              <div className="p-4 border-b border-slate-800 bg-slate-950/50">
                <h2 className="font-bold text-slate-100 text-sm flex items-center gap-2">
                  <Medal size={17} className="text-blue-400" /> Mis Competencias Inscritas
                </h2>
              </div>
              <ul className="divide-y divide-slate-800 flex-1 overflow-y-auto max-h-80">
                {myCompetitions.length === 0 ? (
                  <p className="p-6 text-center text-slate-400 text-sm">
                    No estás inscrito en competencias.
                  </p>
                ) : (
                  myCompetitions.map((c: any, i: number) => (
                    <li key={i} className="p-4 hover:bg-slate-800/40">
                      <div className="flex justify-between items-start mb-1.5">
                        <h4 className="font-bold text-slate-100 text-sm">{c.nombre}</h4>
                        {getStatusBadge(c.estadoInscripcion)}
                      </div>
                      <p className="text-xs text-slate-400 flex items-center gap-1.5">
                        <Calendar size={12} className="text-blue-400" />{' '}
                        {new Date(c.fechaInicio).toLocaleDateString('es-CO')}
                      </p>
                      <p className="text-xs text-slate-400 flex items-center gap-1.5 mt-1">
                        <Target size={12} className="text-emerald-400" /> {c.ubicacion}
                      </p>
                    </li>
                  ))
                )}
              </ul>
            </div>

            <div className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden flex flex-col">
              <div className="p-4 border-b border-slate-800 bg-slate-950/50">
                <h2 className="font-bold text-slate-100 text-sm flex items-center gap-2">
                  <Clock size={17} className="text-emerald-400" /> Próximos Entrenamientos
                </h2>
              </div>
              <ul className="divide-y divide-slate-800 flex-1 overflow-y-auto max-h-80">
                {activitiesData.upcomingTrainings?.length === 0 ? (
                  <p className="p-6 text-center text-slate-400 text-sm">
                    No hay entrenamientos programados próximos.
                  </p>
                ) : (
                  activitiesData.upcomingTrainings?.slice(0, 5).map((t: any, i: number) => (
                    <li key={i} className="p-4 hover:bg-slate-800/40">
                      <h4 className="font-bold text-slate-100 text-sm mb-1">{t.titulo}</h4>
                      <p className="text-xs text-slate-400 flex items-center gap-1.5">
                        <Calendar size={12} className="text-blue-400" />
                        {new Date(t.fechaHora).toLocaleDateString('es-CO')} ·{' '}
                        {new Date(t.fechaHora).toLocaleTimeString([], {
                          hour: '2-digit',
                          minute: '2-digit',
                        })}
                      </p>
                    </li>
                  ))
                )}
              </ul>
            </div>
          </div>

          <div className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden">
            <div className="p-4 border-b border-slate-800 bg-slate-950/50">
              <h2 className="font-bold text-slate-100 text-sm flex items-center gap-2">
                <Activity size={17} className="text-blue-400" /> Historial de Asistencias
              </h2>
            </div>
            <ul className="divide-y divide-slate-800">
              {activitiesData.attendances?.length === 0 ? (
                <p className="p-6 text-center text-slate-400 text-sm">
                  No tienes registros de asistencia todavía.
                </p>
              ) : (
                activitiesData.attendances?.map((a: any, i: number) => {
                  const badge = getAttendanceBadge(a.estado);
                  return (
                    <li
                      key={i}
                      className="p-4 hover:bg-slate-800/40 flex justify-between items-start gap-3"
                    >
                      <div>
                        <h4 className="font-bold text-slate-100 text-sm">{a.titulo}</h4>
                        <p className="text-xs text-slate-400 mt-0.5">
                          {new Date(a.fechaHora).toLocaleDateString('es-CO')}
                        </p>
                        {a.observaciones && (
                          <p className="text-xs text-slate-300 mt-1 italic">
                            “{escapeSafeText(a.observaciones)}”
                          </p>
                        )}
                      </div>
                      <span
                        className={`${badge.cls} border text-xs px-2.5 py-0.5 rounded-full font-semibold shrink-0`}
                      >
                        {badge.label}
                      </span>
                    </li>
                  );
                })
              )}
            </ul>
          </div>
        </div>
      )}

      {/* SECCIÓN 3: PERFIL, FICHA MÉDICA Y CARNET VIRTUAL */}
      {activeTab === 'perfil' && (
        <div className="space-y-6">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
            <div className="bg-slate-900/90 rounded-2xl border border-slate-800 p-6">
              <div className="flex items-center justify-between mb-4">
                <h3 className="font-bold text-base text-slate-100 flex items-center gap-2">
                  <User size={18} className="text-blue-400" /> Ficha del Atleta
                </h3>
                <button
                  type="button"
                  onClick={() => setShowMedicalModal(true)}
                  className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-rose-500/15 hover:bg-rose-500/25 text-rose-300 border border-rose-500/30 text-xs font-semibold transition-colors"
                >
                  <HeartPulse size={14} /> Ficha Médica y Acudientes
                </button>
              </div>
              <div className="space-y-4 text-sm">
                <div>
                  <p className="text-xs text-slate-400 font-semibold uppercase">Nombre Completo</p>
                  <p className="text-slate-100 font-medium mt-0.5">
                    {profile?.nombre} {profile?.apellido}
                  </p>
                </div>
                <div>
                  <p className="text-xs text-slate-400 font-semibold uppercase">Correo Electrónico</p>
                  <p className="text-slate-100 font-medium mt-0.5">{profile?.correo}</p>
                </div>
                <div className="flex flex-wrap items-center gap-3">
                  <div>
                    <p className="text-xs text-slate-400 font-semibold uppercase">Estado en el Club</p>
                    <span className="inline-block mt-1 px-2.5 py-0.5 rounded bg-emerald-500/15 text-emerald-400 border border-emerald-500/30 text-xs font-bold">
                      {profile?.activo ? 'MIEMBRO ACTIVO' : 'INACTIVO'}
                    </span>
                  </div>
                  {profile?.modalidad && (
                    <div>
                      <p className="text-xs text-slate-400 font-semibold uppercase">Modalidad / Categoría</p>
                      <span className="inline-block mt-1 px-2.5 py-0.5 rounded bg-blue-500/15 text-blue-300 border border-blue-500/30 text-xs font-bold">
                        {profile.modalidad} {profile.categoria ? `· ${profile.categoria}` : ''}
                      </span>
                    </div>
                  )}
                </div>

                {/* Actualización de Documento CC / TI */}
                <div className="pt-3 border-t border-slate-800 space-y-2">
                  <div className="flex items-center justify-between">
                    <span className="text-xs text-slate-400 font-semibold uppercase flex items-center gap-1.5">
                      <FileCheck size={14} className="text-blue-400" /> Documento Oficial (CC / TI)
                    </span>
                    {profile?.requiereActualizarDocumento && (
                      <span className="px-2 py-0.5 rounded bg-amber-500/15 text-amber-300 border border-amber-500/30 text-[10px] font-bold">
                        Provisional: Actualización Requerida
                      </span>
                    )}
                  </div>
                  <p className="text-xs text-slate-300">
                    Actual: <strong>{profile?.tipoDocumento || 'CC'}</strong>{' '}
                    <span className="font-mono">{profile?.numeroDocumento || 'Sin registrar'}</span>
                  </p>
                  <form
                    onSubmit={async (e) => {
                      e.preventDefault();
                      if (!docNumber.trim()) return;
                      setSavingDoc(true);
                      try {
                        await profileService.updateDocument(docType, docNumber.trim());
                        toast.success('Documento de identidad actualizado exitosamente.');
                        setDocNumber('');
                        await refresh();
                      } catch (err: any) {
                        toast.error(
                          err?.response?.data?.message || 'No se pudo actualizar el documento.'
                        );
                      } finally {
                        setSavingDoc(false);
                      }
                    }}
                    className="flex flex-wrap items-center gap-2"
                  >
                    <select
                      aria-label="Tipo de documento"
                      value={docType}
                      onChange={(e) => setDocType(e.target.value as 'CC' | 'TI')}
                      className="px-2.5 py-1.5 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100"
                    >
                      <option value="CC">CC</option>
                      <option value="TI">TI</option>
                    </select>
                    <label htmlFor="member-doc-number" className="sr-only">
                      Número de documento
                    </label>
                    <input
                      id="member-doc-number"
                      name="numeroDocumento"
                      type="text"
                      required
                      placeholder="Nuevo número CC o TI..."
                      aria-describedby="member-doc-number-hint"
                      {...documentNumberInputProps()}
                      value={docNumber}
                      onChange={(e) => setDocNumber(e.target.value)}
                      className="flex-1 px-3 py-1.5 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500 [&:user-invalid]:border-red-500"
                    />
                    <button
                      type="submit"
                      disabled={savingDoc}
                      className="px-3 py-1.5 bg-blue-600 hover:bg-blue-500 text-white rounded-xl text-xs font-semibold"
                    >
                      {savingDoc ? 'Guardando...' : 'Guardar CC/TI'}
                    </button>
                    <p id="member-doc-number-hint" className="basis-full text-[11px] text-slate-400">
                      {DOCUMENT_NUMBER_HINT}
                    </p>
                  </form>
                </div>

                <div className="pt-2 border-t border-slate-800">
                  <label
                    htmlFor="member-birthdate"
                    className="text-xs text-slate-400 font-semibold uppercase flex items-center gap-1.5"
                  >
                    <Cake size={14} className="text-amber-400" /> Fecha de Cumpleaños
                  </label>
                  <div className="flex items-center gap-2 mt-1.5">
                    <input
                      id="member-birthdate"
                      type="date"
                      defaultValue={profile?.fechaNacimiento ? profile.fechaNacimiento.slice(0, 10) : ''}
                      onChange={async (e) => {
                        const val = e.target.value || null;
                        const ok = await updateBirthDate(val);
                        if (ok) toast.success('Fecha de cumpleaños actualizada en el calendario.');
                      }}
                      className="bg-slate-950 border border-slate-800 rounded-xl px-3 py-1.5 text-xs text-slate-100 outline-none focus:border-blue-500"
                    />
                  </div>
                </div>
              </div>
            </div>

            <div className="bg-slate-900/90 rounded-2xl border border-slate-800 p-6">
              <h3 className="font-bold text-base text-slate-100 mb-4 flex items-center gap-2">
                <Lock size={18} className="text-blue-400" /> Seguridad de la Cuenta
              </h3>
              {pwdSuccess && (
                <div className="mb-4 p-3 bg-emerald-500/15 border border-emerald-500/30 text-emerald-300 rounded-xl text-xs font-semibold">
                  {pwdSuccess}
                </div>
              )}
              <form onSubmit={handleChangePassword} className="space-y-4">
                <div>
                  <label htmlFor="member-current-password" className="block text-xs text-slate-300 mb-1">Contraseña Actual</label>
                  <input
                    id="member-current-password"
                    autoComplete="current-password"
                    type="password"
                    required
                    value={pwdData.currentPassword}
                    onChange={(e) => setPwdData({ ...pwdData, currentPassword: e.target.value })}
                    className="w-full bg-slate-950 border border-slate-800 rounded-xl px-3.5 py-2 text-sm text-slate-100 outline-none"
                  />
                </div>
                <div>
                  <label htmlFor="member-new-password" className="block text-xs text-slate-300 mb-1">Nueva Contraseña</label>
                  <input
                    id="member-new-password"
                    autoComplete="new-password"
                    type="password"
                    required
                    value={pwdData.newPassword}
                    onChange={(e) => setPwdData({ ...pwdData, newPassword: e.target.value })}
                    className="w-full bg-slate-950 border border-slate-800 rounded-xl px-3.5 py-2 text-sm text-slate-100 outline-none"
                  />
                </div>
                <div>
                  <label htmlFor="member-confirm-password" className="block text-xs text-slate-300 mb-1">
                    Confirmar Nueva Contraseña
                  </label>
                  <input
                    id="member-confirm-password"
                    autoComplete="new-password"
                    type="password"
                    required
                    value={pwdData.confirmPassword}
                    onChange={(e) => setPwdData({ ...pwdData, confirmPassword: e.target.value })}
                    className="w-full bg-slate-950 border border-slate-800 rounded-xl px-3.5 py-2 text-sm text-slate-100 outline-none"
                  />
                </div>
                <button
                  type="submit"
                  className="bg-blue-600 hover:bg-blue-500 text-white px-4 py-2.5 rounded-xl font-semibold text-xs w-full transition-colors"
                >
                  Actualizar Contraseña
                </button>
              </form>
            </div>
          </div>

          {/* Carnet Virtual con QR del Deportista */}
          <div className="space-y-2">
            <h3 className="text-sm font-bold text-slate-100 flex items-center gap-2">
              <QrCode size={17} className="text-blue-400" /> Mi Carnet Virtual y Código QR Comercial
            </h3>
            <VirtualCarnetCard allowPhotoUpload={true} />
          </div>
        </div>
      )}

      {/* Modal Subir Comprobante */}
      {selectedMembership && (
        <div className="fixed inset-0 bg-slate-950/80 backdrop-blur-sm flex items-center justify-center p-4 z-50">
          <div className="bg-slate-900 border border-slate-800 rounded-2xl shadow-2xl max-w-md w-full p-6">
            <h2 className="text-lg font-bold text-slate-100 mb-2 flex items-center gap-2">
              <FileUp size={20} className="text-blue-400" /> Reportar Comprobante de Pago
            </h2>
            <p className="text-xs text-slate-400 mb-3">
              Plan asociado: <strong className="text-slate-200">{selectedMembership.plan}</strong>
            </p>
            <div className="mb-4 p-3 rounded-xl bg-slate-950 border border-slate-800 text-xs text-slate-300 space-y-1">
              <p className="font-semibold text-blue-300">Desglose transparente de pago</p>
              <p className="text-slate-400">
                $0 COP en recargos por auditoría • Sin costos ocultos ni renovación automática forzosa.
              </p>
            </div>

            <form onSubmit={handlePaymentSubmit} className="space-y-4">
              <div>
                <label htmlFor="member-payment-monto" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                  Valor Pagado (COP)
                </label>
                <input
                  id="member-payment-monto"
                  type="number"
                  required
                  min="1000"
                  value={monto}
                  onChange={(e) => setMonto(e.target.value)}
                  className="w-full px-3.5 py-2.5 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 outline-none"
                  placeholder="Ej: 120000"
                />
              </div>

              <div>
                <label htmlFor="member-payment-archivo" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                  Archivo de Soporte (JPG, PNG o PDF — máx. {MAX_UPLOAD_FILE_SIZE_MB} MB)
                </label>
                <input
                  id="member-payment-archivo"
                  type="file"
                  required
                  accept=".jpg,.jpeg,.png,.pdf"
                  onChange={(e) => {
                    const selected = e.target.files ? e.target.files[0] : null;
                    if (!selected) {
                      setFile(null);
                      return;
                    }
                    const validation = validateUploadFile(selected);
                    if (!validation.valid) {
                      toast.error(validation.error || 'Archivo no permitido.');
                      e.target.value = '';
                      setFile(null);
                      return;
                    }
                    setFile(selected);
                  }}
                  className="w-full px-3.5 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-300 outline-none"
                />
                <p className="text-[11px] text-slate-400 mt-1">
                  Formatos permitidos: .jpg, .jpeg, .png, .pdf • Peso máximo: {MAX_UPLOAD_FILE_SIZE_MB} MB.
                </p>
              </div>

              <div className="flex justify-end gap-2.5 pt-2">
                <button
                  type="button"
                  onClick={() => setSelectedMembership(null)}
                  className="px-4 py-2 text-xs font-semibold text-slate-300 bg-slate-800 hover:bg-slate-700 rounded-xl"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={uploading}
                  className="px-4 py-2 text-xs font-semibold bg-blue-600 text-white rounded-xl hover:bg-blue-500 disabled:opacity-50"
                >
                  {uploading ? 'Subiendo archivo...' : 'Enviar Comprobante'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      <MedicalRecordModal
        open={showMedicalModal}
        targetUser={
          profile
            ? {
                id: profile.id,
                nombre: profile.nombre,
                apellido: profile.apellido,
                tipoDocumento: profile.tipoDocumento,
                numeroDocumento: profile.numeroDocumento,
              }
            : null
        }
        readOnly={false}
        isOwnRecord={true}
        onClose={() => setShowMedicalModal(false)}
        onSaved={refresh}
      />

      <ConfirmDialogModal {...confirmDialogProps} />
      <DocumentViewerModal {...viewerProps} />
    </div>
  );
}
