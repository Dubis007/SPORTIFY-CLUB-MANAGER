import React, { useCallback, useEffect, useId, useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
  Building2,
  Plus,
  Power,
  PowerOff,
  CreditCard,
  BookOpen,
  Wrench,
  Eye,
  CheckCircle2,
  AlertTriangle,
  XCircle,
  Users,
  DollarSign,
  KeyRound,
  UserPlus,
  RefreshCw,
  X,
  ShieldAlert,
} from 'lucide-react';
import type {
  ClubAdminAccount,
  ClubLicenseSummary,
  CreateClubInput,
  LicensePayment,
  RegisterLicensePaymentInput,
  SuperAdminPlatformOverview,
} from '../../models';
import {
  superAdminService,
  type ClubDetailedInspection,
} from '../../services/api/superAdminService';
import TableRegion from '../../components/common/TableRegion';
import FormError from '../../components/common/FormError';
import { serverReason } from '../../utils/apiError';
import { formatColombiaDate, formatColombiaDateTime } from '../../utils/colombiaTime';
import { markAutofocus } from '../../utils/dialogAutofocus';
import { setSupportClub } from '../../utils/supportClubStore';

type SuperAdminTab = 'clubs' | 'licenses' | 'guide';

const TABS: Array<{ id: SuperAdminTab; label: string }> = [
  { id: 'clubs', label: 'Clubes y Cascada' },
  { id: 'licenses', label: 'Licencias y Cobros' },
  { id: 'guide', label: 'Guía Comercial SaaS' },
];

const formatCop = (value: number) =>
  new Intl.NumberFormat('es-CO', {
    style: 'currency',
    currency: 'COP',
    maximumFractionDigits: 0,
  }).format(value || 0);

const renderCommercialBadge = (club: ClubLicenseSummary) => {
  if (!club.estaOperativo) {
    return (
      <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-rose-500/15 border border-rose-500/40 text-rose-300 text-xs font-bold">
        <XCircle size={13} aria-hidden="true" />
        SUSPENDIDO ({club.estadoLicencia})
      </span>
    );
  }
  if (club.estadoComercial === 'MORA_VENCIDA' || club.estadoComercial === 'EN_PERIODO_GRACIA') {
    return (
      <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-amber-500/15 border border-amber-500/40 text-amber-300 text-xs font-bold">
        <AlertTriangle size={13} aria-hidden="true" />
        {club.estadoComercial === 'MORA_VENCIDA' ? 'CORTE VENCIDO' : 'EN DÍAS DE GRACIA'}
      </span>
    );
  }
  if (club.estadoComercial === 'POR_VENCER') {
    return (
      <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-amber-500/15 border border-amber-500/40 text-amber-300 text-xs font-bold">
        <AlertTriangle size={13} aria-hidden="true" />
        POR VENCER (≤ 7 días)
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg bg-emerald-500/15 border border-emerald-500/40 text-emerald-300 text-xs font-bold">
      <CheckCircle2 size={13} aria-hidden="true" />
      SERVICIO ACTIVO
    </span>
  );
};

const initialCreateClubState = (): CreateClubInput => ({
  nombre: '',
  codigo: '',
  nit: '',
  correoContacto: '',
  telefonoContacto: '',
  ciudad: 'Bogotá',
  planLicencia: 'MENSUAL',
  valorLicenciaCOP: 180000,
  diasGracia: 5,
  adminNombre: '',
  adminApellido: '',
  adminCorreo: '',
  adminContrasena: '',
  adminTipoDocumento: 'CC',
  adminNumeroDocumento: '',
  planEscuelaPrecioCOP: 60000,
  planClubPrecioCOP: 120000,
});

export default function SuperAdminPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();

  const rawTab = searchParams.get('tab');
  const activeTab: SuperAdminTab =
    rawTab === 'licenses' || rawTab === 'guide' ? rawTab : 'clubs';

  const selectTab = (tab: SuperAdminTab) => {
    setSearchParams({ tab }, { replace: true });
  };

  const tabRefs = useRef<Record<SuperAdminTab, HTMLButtonElement | null>>({
    clubs: null,
    licenses: null,
    guide: null,
  });

  const baseId = useId();
  const clubsCaptionId = `${baseId}-clubs-caption`;
  const paymentsCaptionId = `${baseId}-payments-caption`;

  const [overview, setOverview] = useState<SuperAdminPlatformOverview | null>(null);
  const [licensePayments, setLicensePayments] = useState<LicensePayment[]>([]);
  const [paymentClubFilter, setPaymentClubFilter] = useState<string>('');
  const [loading, setLoading] = useState(true);
  const [pageError, setPageError] = useState<string | null>(null);

  // Modal: Crear Club + Admin Inicial
  const [createOpen, setCreateOpen] = useState(false);
  const [createForm, setCreateForm] = useState<CreateClubInput>(initialCreateClubState);
  const [createError, setCreateError] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const createDialogRef = useRef<HTMLDialogElement>(null);

  // Modal: Suspender / Reactivar en Cascada
  const [cascadeClub, setCascadeClub] = useState<ClubLicenseSummary | null>(null);
  const [cascadeReason, setCascadeReason] = useState('');
  const [cascadeError, setCascadeError] = useState<string | null>(null);
  const [cascadeLoading, setCascadeLoading] = useState(false);
  const cascadeDialogRef = useRef<HTMLDialogElement>(null);

  // Modal: Registrar Pago de Licencia SaaS
  const [paymentClub, setPaymentClub] = useState<ClubLicenseSummary | null>(null);
  const [paymentForm, setPaymentForm] = useState<RegisterLicensePaymentInput>({
    montoCOP: 180000,
    planLicencia: 'MENSUAL',
    periodoCubierto: '',
    metodoPago: 'TRANSFERENCIA',
    referencia: '',
    reactivarClubAutomaticamente: true,
    observaciones: '',
  });
  const [paymentError, setPaymentError] = useState<string | null>(null);
  const [paymentSaving, setPaymentSaving] = useState(false);
  const paymentDialogRef = useRef<HTMLDialogElement>(null);

  // Modal: Inspeccionar Club y Administradores
  const [inspectOpen, setInspectOpen] = useState(false);
  const [inspection, setInspection] = useState<ClubDetailedInspection | null>(null);
  const [inspectLoading, setInspectLoading] = useState(false);
  const [inspectError, setInspectError] = useState<string | null>(null);
  const [newAdminForm, setNewAdminForm] = useState({
    nombre: '',
    apellido: '',
    correo: '',
    contrasena: '',
  });
  const [resetAdminId, setResetAdminId] = useState<number | null>(null);
  const [resetPasswordValue, setResetPasswordValue] = useState('');
  const [cascadeOnAdminDisable, setCascadeOnAdminDisable] = useState(false);
  const inspectDialogRef = useRef<HTMLDialogElement>(null);

  const syncDialog = (ref: React.RefObject<HTMLDialogElement | null>, open: boolean) => {
    const dialog = ref.current;
    if (!dialog) return;
    if (open && !dialog.open) dialog.showModal();
    else if (!open && dialog.open) dialog.close();
  };

  useEffect(() => syncDialog(createDialogRef, createOpen), [createOpen]);
  useEffect(() => syncDialog(cascadeDialogRef, cascadeClub !== null), [cascadeClub]);
  useEffect(() => syncDialog(paymentDialogRef, paymentClub !== null), [paymentClub]);
  useEffect(() => syncDialog(inspectDialogRef, inspectOpen), [inspectOpen]);

  const loadAll = useCallback(async () => {
    setLoading(true);
    setPageError(null);
    try {
      const [ov, payments] = await Promise.all([
        superAdminService.getOverview(),
        superAdminService.getLicensePayments(paymentClubFilter ? Number(paymentClubFilter) : undefined),
      ]);
      setOverview(ov);
      setLicensePayments(payments);
    } catch (err) {
      setPageError(
        serverReason(err) ?? 'No fue posible cargar el panel global de clubes y licencias SaaS.'
      );
    } finally {
      setLoading(false);
    }
  }, [paymentClubFilter]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  const handleTabKeyDown = (e: React.KeyboardEvent<HTMLDivElement>) => {
    const idx = TABS.findIndex((t) => t.id === activeTab);
    let nextIdx: number;
    if (e.key === 'ArrowRight') nextIdx = (idx + 1) % TABS.length;
    else if (e.key === 'ArrowLeft') nextIdx = (idx - 1 + TABS.length) % TABS.length;
    else if (e.key === 'Home') nextIdx = 0;
    else if (e.key === 'End') nextIdx = TABS.length - 1;
    else return;

    e.preventDefault();
    const nextTab = TABS[nextIdx].id;
    selectTab(nextTab);
    tabRefs.current[nextTab]?.focus();
  };

  const handleEnterSupportMode = (club: ClubLicenseSummary) => {
    setSupportClub({ id: club.id, nombre: club.nombre, codigo: club.codigo });
    toast.success(`Modo Soporte Operativo activado para ${club.nombre}.`);
    navigate('/admin/dashboard');
  };

  const openCreateDialog = () => {
    setCreateError(null);
    setCreateForm(initialCreateClubState());
    setCreateOpen(true);
  };

  const handleCreateClub = async (e: React.FormEvent) => {
    e.preventDefault();
    setCreateError(null);
    if (createForm.valorLicenciaCOP > 0 && createForm.valorLicenciaCOP < 1000) {
      setCreateError('El valor de licencia con costo debe ser de al menos $1.000 COP.');
      return;
    }
    if (createForm.planEscuelaPrecioCOP < 1000 || createForm.planClubPrecioCOP < 1000) {
      setCreateError('Los precios iniciales de membresía deben ser de al menos $1.000 COP.');
      return;
    }

    setCreating(true);
    try {
      const created = await superAdminService.createClub(createForm);
      toast.success(`Club '${created.nombre}' creado con sedes ESCUELA y CLUB y administrador inicial.`);
      setCreateOpen(false);
      await loadAll();
    } catch (err) {
      setCreateError(serverReason(err) ?? 'No fue posible aprovisionar el nuevo club.');
    } finally {
      setCreating(false);
    }
  };

  const openCascadeDialog = (club: ClubLicenseSummary) => {
    setCascadeError(null);
    setCascadeReason(club.estaOperativo ? 'Falta de pago de licencia mensual en la nube' : '');
    setCascadeClub(club);
  };

  const handleConfirmCascade = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!cascadeClub) return;
    setCascadeError(null);

    const activate = !cascadeClub.estaOperativo;
    if (!activate && cascadeReason.trim().length < 5) {
      setCascadeError('Ingresa un motivo claro para suspender en cascada el servicio del club.');
      return;
    }

    setCascadeLoading(true);
    try {
      const res = await superAdminService.setClubCascadeStatus(cascadeClub.id, {
        activo: activate,
        estadoLicencia: activate ? 'ACTIVO' : 'SUSPENDIDO_PAGO',
        motivo: activate ? undefined : cascadeReason.trim(),
      });
      toast.success(res.mensaje);
      setCascadeClub(null);
      await loadAll();
    } catch (err) {
      setCascadeError(serverReason(err) ?? 'No se pudo actualizar el estado del club.');
    } finally {
      setCascadeLoading(false);
    }
  };

  const openPaymentDialog = (club: ClubLicenseSummary) => {
    setPaymentError(null);
    const plan =
      club.planLicencia === 'SEMESTRAL' || club.planLicencia === 'ANUAL'
        ? club.planLicencia
        : 'MENSUAL';
    setPaymentForm({
      montoCOP: club.valorLicenciaCOP >= 1000 ? club.valorLicenciaCOP : 180000,
      planLicencia: plan,
      periodoCubierto: `Renovación ${plan.toLowerCase()} - ${club.nombre}`,
      metodoPago: 'TRANSFERENCIA',
      referencia: '',
      reactivarClubAutomaticamente: true,
      observaciones: '',
    });
    setPaymentClub(club);
  };

  const handleRegisterPayment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!paymentClub) return;
    setPaymentError(null);

    if (paymentForm.montoCOP < 1000) {
      setPaymentError('El monto del cobro de licencia debe ser de al menos $1.000 COP.');
      return;
    }

    setPaymentSaving(true);
    try {
      const saved = await superAdminService.registerLicensePayment(paymentClub.id, paymentForm);
      toast.success(
        `Pago registrado para ${saved.clubNombre}. Nueva vigencia: ${formatColombiaDate(saved.nuevaFechaVencimiento)}.`
      );
      setPaymentClub(null);
      await loadAll();
    } catch (err) {
      setPaymentError(serverReason(err) ?? 'No se pudo registrar el cobro de licencia.');
    } finally {
      setPaymentSaving(false);
    }
  };

  const openInspectDialog = async (club: ClubLicenseSummary) => {
    setInspectError(null);
    setInspection(null);
    setResetAdminId(null);
    setResetPasswordValue('');
    setCascadeOnAdminDisable(false);
    setInspectOpen(true);
    setInspectLoading(true);
    try {
      const detail = await superAdminService.getClubInspection(club.id);
      setInspection(detail);
    } catch (err) {
      setInspectError(serverReason(err) ?? 'No fue posible inspeccionar la información del club.');
    } finally {
      setInspectLoading(false);
    }
  };

  const refreshInspection = async (clubId: number) => {
    const detail = await superAdminService.getClubInspection(clubId);
    setInspection(detail);
    await loadAll();
  };

  const handleToggleAdminStatus = async (clubId: number, admin: ClubAdminAccount) => {
    setInspectError(null);
    try {
      const nextActive = !admin.activo;
      await superAdminService.setClubAdminStatus(clubId, admin.id, {
        activo: nextActive,
        suspenderTodoElClubEnCascada: !nextActive && cascadeOnAdminDisable,
        motivo: !nextActive && cascadeOnAdminDisable
          ? `Suspensión en cascada aplicada al desactivar administrador ${admin.correo}`
          : undefined,
      });
      toast.success(
        nextActive
          ? `Administrador ${admin.nombreCompleto} activado.`
          : cascadeOnAdminDisable
            ? `Administrador desactivado y club suspendido en cascada.`
            : `Administrador ${admin.nombreCompleto} desactivado individualmente.`
      );
      await refreshInspection(clubId);
    } catch (err) {
      setInspectError(serverReason(err) ?? 'No fue posible cambiar el estado del administrador.');
    }
  };

  const handleCreateAdminInInspection = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!inspection) return;
    setInspectError(null);
    try {
      await superAdminService.createClubAdmin(inspection.club.id, newAdminForm);
      toast.success('Nuevo administrador agregado al club.');
      setNewAdminForm({ nombre: '', apellido: '', correo: '', contrasena: '' });
      await refreshInspection(inspection.club.id);
    } catch (err) {
      setInspectError(serverReason(err) ?? 'No fue posible crear el administrador adicional.');
    }
  };

  const handleResetAdminPassword = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!inspection || resetAdminId === null) return;
    setInspectError(null);
    try {
      await superAdminService.resetClubAdminPassword(
        inspection.club.id,
        resetAdminId,
        resetPasswordValue
      );
      toast.success('Contraseña del administrador restablecida.');
      setResetAdminId(null);
      setResetPasswordValue('');
    } catch (err) {
      setInspectError(serverReason(err) ?? 'No se pudo restablecer la contraseña.');
    }
  };

  const clubes = overview?.clubes ?? [];

  return (
    <div className="space-y-6">
      {/* Encabezado Ejecutivo SuperAdmin */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-extrabold text-slate-100 tracking-tight">
            Consola SaaS Multi-Club y Licencias
          </h1>
          <p className="text-sm text-slate-300 mt-1">
            Aislamiento total por organización, suspensión en cascada en tiempo real, cobros de licencia y soporte operativo.
          </p>
        </div>

        <div className="flex items-center gap-2.5 flex-wrap">
          <button
            type="button"
            onClick={() => void loadAll()}
            className="btn-secondary inline-flex items-center gap-2 text-xs"
          >
            <RefreshCw size={15} aria-hidden="true" />
            Actualizar
          </button>
          <button
            type="button"
            onClick={openCreateDialog}
            className="btn-primary inline-flex items-center gap-2 text-xs"
          >
            <Plus size={16} aria-hidden="true" />
            Registrar Nuevo Club
          </button>
        </div>
      </div>

      <FormError message={pageError} />

      {/* Tarjetas de Resumen SaaS */}
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
        <div className="card space-y-1">
          <div className="flex items-center justify-between text-xs font-semibold text-slate-300">
            <span>Clubes Operativos</span>
            <Building2 size={16} className="text-emerald-400" aria-hidden="true" />
          </div>
          <p className="text-2xl font-extrabold text-slate-100">
            {overview ? `${overview.clubesActivos} / ${overview.totalClubes}` : '—'}
          </p>
          <p className="text-xs text-slate-400">
            Organizaciones con acceso activo e independiente
          </p>
        </div>

        <div className="card space-y-1">
          <div className="flex items-center justify-between text-xs font-semibold text-slate-300">
            <span>Suspendidos en Cascada</span>
            <PowerOff size={16} className="text-rose-400" aria-hidden="true" />
          </div>
          <p className="text-2xl font-extrabold text-rose-300">
            {overview ? overview.clubesSuspendidos : '—'}
          </p>
          <p className="text-xs text-slate-400">
            Por vencer / en gracia: {overview ? overview.clubesPorVencer + overview.clubesEnGracia : 0}
          </p>
        </div>

        <div className="card space-y-1">
          <div className="flex items-center justify-between text-xs font-semibold text-slate-300">
            <span>Recaudo Licencias (Mes)</span>
            <DollarSign size={16} className="text-blue-400" aria-hidden="true" />
          </div>
          <p className="text-2xl font-extrabold text-slate-100">
            {overview ? formatCop(overview.recaudoLicenciasMesActualCOP) : '—'}
          </p>
          <p className="text-xs text-slate-400">
            Histórico SaaS: {overview ? formatCop(overview.recaudoLicenciasHistoricoCOP) : '—'}
          </p>
        </div>

        <div className="card space-y-1">
          <div className="flex items-center justify-between text-xs font-semibold text-slate-300">
            <span>Población Total en Nube</span>
            <Users size={16} className="text-blue-400" aria-hidden="true" />
          </div>
          <p className="text-2xl font-extrabold text-slate-100">
            {overview ? overview.totalUsuariosPlataforma : '—'}
          </p>
          <p className="text-xs text-slate-400">
            {overview ? `${overview.totalDeportistasPlataforma} deportistas activos` : '—'}
          </p>
        </div>
      </div>

      {/* Barra de Pestañas Accesible (WAI-ARIA + Modern Web Guidance: subrayado visible, no solo color) */}
      <div
        role="tablist"
        aria-label="Secciones de gobierno SaaS"
        onKeyDown={handleTabKeyDown}
        className="flex overflow-x-auto border-b border-slate-800 gap-2"
      >
        {TABS.map((tab) => {
          const selected = activeTab === tab.id;
          return (
            <button
              key={tab.id}
              ref={(el) => {
                tabRefs.current[tab.id] = el;
              }}
              id={`${baseId}-tab-${tab.id}`}
              type="button"
              role="tab"
              aria-selected={selected}
              tabIndex={selected ? 0 : -1}
              onClick={() => selectTab(tab.id)}
              className={`flex-none px-4 py-3 text-sm font-semibold border-b-2 transition-colors ${
                selected
                  ? 'border-blue-500 text-blue-300 bg-slate-900/70'
                  : 'border-transparent text-slate-300 hover:text-slate-100 hover:bg-slate-800/60'
              }`}
            >
              {tab.label}
            </button>
          );
        })}
      </div>

      {/* PANEL 1: CLUBES Y SUSPENSIÓN EN CASCADA */}
      <div
        role="tabpanel"
        id={`${baseId}-panel-clubs`}
        aria-labelledby={`${baseId}-tab-clubs`}
        hidden={activeTab !== 'clubs'}
      >
        <div className="erp-table-container">
          <TableRegion captionId={clubsCaptionId}>
            <table className="w-full text-left border-collapse">
              <caption id={clubsCaptionId} className="sr-only">
                Directorio de clubes suscritos, estado de licencia SaaS y acciones en cascada
              </caption>
              <thead className="bg-slate-950/80 border-b border-slate-800 text-xs uppercase text-slate-300">
                <tr>
                  <th scope="col" className="px-4 py-3.5 font-bold">
                    Club / Código
                  </th>
                  <th scope="col" className="px-4 py-3.5 font-bold">
                    Licencia y Corte
                  </th>
                  <th scope="col" className="px-4 py-3.5 font-bold">
                    Estado Servicio
                  </th>
                  <th scope="col" className="px-4 py-3.5 font-bold">
                    Comunidad y Sedes
                  </th>
                  <th scope="col" className="px-4 py-3.5 font-bold">
                    Administradores
                  </th>
                  <th scope="col" className="px-4 py-3.5 font-bold text-right">
                    Acciones SaaS y Soporte
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800/80 text-sm">
                {loading ? (
                  <tr>
                    <td colSpan={6} className="px-4 py-10 text-center text-slate-400">
                      Cargando organizaciones suscritas...
                    </td>
                  </tr>
                ) : clubes.length === 0 ? (
                  <tr>
                    <td colSpan={6} className="px-4 py-10 text-center text-slate-400">
                      Aún no hay clubes registrados.
                    </td>
                  </tr>
                ) : (
                  clubes.map((club) => (
                    <tr key={club.id} className="hover:bg-slate-800/40 transition-colors">
                      <th scope="row" className="px-4 py-4 font-semibold text-slate-100 align-top">
                        <div className="font-bold text-slate-100">{club.nombre}</div>
                        <div className="text-xs text-slate-400 font-normal mt-0.5">
                          Código: <code className="text-blue-300">{club.codigo}</code> · {club.ciudad}
                        </div>
                        {club.motivoSuspension && (
                          <p className="text-xs text-rose-300 mt-1 max-w-xs">
                            Motivo: {club.motivoSuspension}
                          </p>
                        )}
                      </th>
                      <td className="px-4 py-4 align-top">
                        <div className="font-semibold text-slate-200">
                          {club.planLicencia} · {formatCop(club.valorLicenciaCOP)}
                        </div>
                        <div className="text-xs text-slate-300 mt-0.5">
                          Vence: {formatColombiaDate(club.fechaVencimientoLicencia)} (+{club.diasGracia}d gracia)
                        </div>
                      </td>
                      <td className="px-4 py-4 align-top">{renderCommercialBadge(club)}</td>
                      <td className="px-4 py-4 align-top text-xs text-slate-300 space-y-0.5">
                        <div>
                          <strong className="text-slate-100">{club.totalUsuarios}</strong> usuarios ({club.deportistasActivos} atletas activos)
                        </div>
                        <div>
                          <strong className="text-slate-100">{club.sedesCount}</strong> sedes (ESCUELA + CLUB + sedes propias)
                        </div>
                      </td>
                      <td className="px-4 py-4 align-top text-xs">
                        {club.admins.length === 0 ? (
                          <span className="text-amber-300">Sin admin asignado</span>
                        ) : (
                          <ul role="list" className="space-y-1">
                            {club.admins.map((adm) => (
                              <li key={adm.id} className="flex items-center gap-1.5 text-slate-200">
                                <span
                                  className={`w-2 h-2 rounded-full shrink-0 ${
                                    adm.activo ? 'bg-emerald-400' : 'bg-rose-400'
                                  }`}
                                  aria-hidden="true"
                                />
                                <span className="truncate max-w-[180px]">{adm.correo}</span>
                              </li>
                            ))}
                          </ul>
                        )}
                      </td>
                      <td className="px-4 py-4 align-top text-right">
                        <div className="inline-flex flex-wrap justify-end gap-1.5">
                          <button
                            type="button"
                            onClick={() => handleEnterSupportMode(club)}
                            aria-label={`Operar en ${club.nombre}`}
                            className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-blue-600 hover:bg-blue-700 text-white transition-colors"
                          >
                            <Wrench size={13} aria-hidden="true" />
                            Operar
                          </button>

                          <button
                            type="button"
                            onClick={() => void openInspectDialog(club)}
                            aria-label={`Inspeccionar ${club.nombre}`}
                            className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 transition-colors"
                          >
                            <Eye size={13} aria-hidden="true" />
                            Inspeccionar
                          </button>

                          <button
                            type="button"
                            onClick={() => openPaymentDialog(club)}
                            aria-label={`Cobrar licencia ${club.nombre}`}
                            className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-emerald-700 hover:bg-emerald-800 text-white transition-colors"
                          >
                            <CreditCard size={13} aria-hidden="true" />
                            Cobrar licencia
                          </button>

                          <button
                            type="button"
                            onClick={() => openCascadeDialog(club)}
                            aria-label={
                              club.estaOperativo
                                ? `Suspender ${club.nombre}`
                                : `Reactivar ${club.nombre}`
                            }
                            className={`inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold text-white transition-colors ${
                              club.estaOperativo
                                ? 'bg-rose-600 hover:bg-rose-700'
                                : 'bg-amber-700 hover:bg-amber-800'
                            }`}
                          >
                            {club.estaOperativo ? (
                              <>
                                <PowerOff size={13} aria-hidden="true" />
                                Suspender
                              </>
                            ) : (
                              <>
                                <Power size={13} aria-hidden="true" />
                                Reactivar
                              </>
                            )}
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </TableRegion>
        </div>
      </div>

      {/* PANEL 2: HISTORIAL DE LICENCIAS Y COBROS SAAS */}
      <div
        role="tabpanel"
        id={`${baseId}-panel-licenses`}
        aria-labelledby={`${baseId}-tab-licenses`}
        hidden={activeTab !== 'licenses'}
      >
        <div className="space-y-4">
          <div className="card flex flex-col sm:flex-row sm:items-end justify-between gap-4">
            <div className="max-w-xs w-full">
              <label
                htmlFor={`${baseId}-filter-club`}
                className="block text-xs font-semibold text-slate-300 mb-1.5"
              >
                Filtrar pagos por club
              </label>
              <select
                id={`${baseId}-filter-club`}
                value={paymentClubFilter}
                onChange={(e) => setPaymentClubFilter(e.target.value)}
                className="input-field text-sm"
              >
                <option value="">Todos los clubes</option>
                {clubes.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.nombre} ({c.codigo})
                  </option>
                ))}
              </select>
            </div>
            <p className="text-xs text-slate-300">
              Cada renovación extiende la fecha de vencimiento del club y, si estaba suspendido por pago, restaura el servicio en cascada.
            </p>
          </div>

          <div className="erp-table-container">
            <TableRegion captionId={paymentsCaptionId}>
              <table className="w-full text-left border-collapse">
                <caption id={paymentsCaptionId} className="sr-only">
                  Registro histórico de pagos de licencias SaaS por club
                </caption>
                <thead className="bg-slate-950/80 border-b border-slate-800 text-xs uppercase text-slate-300">
                  <tr>
                    <th scope="col" className="px-4 py-3.5 font-bold">
                      Fecha Registro
                    </th>
                    <th scope="col" className="px-4 py-3.5 font-bold">
                      Club
                    </th>
                    <th scope="col" className="px-4 py-3.5 font-bold">
                      Plan / Periodo
                    </th>
                    <th scope="col" className="px-4 py-3.5 font-bold">
                      Método y Referencia
                    </th>
                    <th scope="col" className="px-4 py-3.5 font-bold">
                      Nueva Vigencia
                    </th>
                    <th scope="col" className="px-4 py-3.5 font-bold text-right">
                      Monto COP
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-800/80 text-sm">
                  {licensePayments.length === 0 ? (
                    <tr>
                      <td colSpan={6} className="px-4 py-10 text-center text-slate-400">
                        No hay cobros de licencia registrados para el filtro seleccionado.
                      </td>
                    </tr>
                  ) : (
                    licensePayments.map((p) => (
                      <tr key={p.id} className="hover:bg-slate-800/40">
                        <td className="px-4 py-3.5 text-xs text-slate-300">
                          {formatColombiaDateTime(p.fechaPago)}
                        </td>
                        <th scope="row" className="px-4 py-3.5 font-semibold text-slate-100">
                          {p.clubNombre}
                        </th>
                        <td className="px-4 py-3.5 text-slate-200">
                          <span className="font-semibold">{p.planLicencia}</span> · {p.periodoCubierto}
                        </td>
                        <td className="px-4 py-3.5 text-xs text-slate-300">
                          {p.metodoPago}
                          {p.referencia ? ` · Ref: ${p.referencia}` : ''}
                        </td>
                        <td className="px-4 py-3.5 text-xs font-semibold text-emerald-300">
                          {formatColombiaDate(p.nuevaFechaVencimiento)}
                        </td>
                        <td className="px-4 py-3.5 text-right font-bold text-slate-100">
                          {formatCop(p.montoCOP)}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </TableRegion>
          </div>
        </div>
      </div>

      {/* PANEL 3: GUÍA COMERCIAL Y OPERATIVA SAAS */}
      <div
        role="tabpanel"
        id={`${baseId}-panel-guide`}
        aria-labelledby={`${baseId}-tab-guide`}
        hidden={activeTab !== 'guide'}
      >
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
          <section className="card space-y-3">
            <div className="flex items-center gap-2 text-blue-300">
              <BookOpen size={18} aria-hidden="true" />
              <h2 className="text-base font-bold text-slate-100">
                1. Modelo Comercial de Licenciamiento en la Nube
              </h2>
            </div>
            <p className="text-sm text-slate-300 leading-relaxed">
              Comercializa Sportify Club Manager como suscripción B2B por organización deportiva (SaaS Multi-Tenant). Cada cliente (por ejemplo, <strong>Hormigueros</strong> o <strong>Panteras</strong>) recibe su espacio aislado con sus propias modalidades oficiales <strong>ESCUELA</strong> y <strong>CLUB</strong>, más la libertad de registrar sedes adicionales.
            </p>
            <ul role="list" className="space-y-2 text-xs text-slate-300 list-disc pl-5">
              <li>
                <strong className="text-slate-100">Plan Mensual:</strong> ideal para escuelas en crecimiento, renovación cada 30 días con 5 días hábiles de gracia.
              </li>
              <li>
                <strong className="text-slate-100">Plan Semestral / Anual:</strong> descuento comercial (ej. 10 %–15 %) con cobro anticipado por transferencia, PSE o pasarela (Wompi / Mercado Pago).
              </li>
              <li>
                <strong className="text-slate-100">Cargo único de implementación (Onboarding):</strong> opcional al dar de alta el club, configurar planes iniciales y capacitar a su administrador.
              </li>
            </ul>
          </section>

          <section className="card space-y-3">
            <div className="flex items-center gap-2 text-amber-300">
              <ShieldAlert size={18} aria-hidden="true" />
              <h2 className="text-base font-bold text-slate-100">
                2. Corte en Cascada, Aislamiento y Carnet QR
              </h2>
            </div>
            <ul role="list" className="space-y-2 text-xs text-slate-300 list-disc pl-5">
              <li>
                <strong className="text-slate-100">Aislamiento estricto (ClubId):</strong> ningún administrador, contador, entrenador ni deportista de un club puede consultar ni modificar usuarios, sedes, membresías, pagos o entrenamientos de otro club.
              </li>
              <li>
                <strong className="text-slate-100">Suspensión inmediata en cascada:</strong> al pulsar «Suspender» sobre un club en mora, se rechazan en tiempo real los inicios de sesión, renovaciones y tokens abiertos de todos sus roles, sin afectar a los demás clubes.
              </li>
              <li>
                <strong className="text-slate-100">Carnet QR dinámico:</strong> mientras el club está suspendido, cualquier lectura pública de sus códigos QR informa <em>«Club suspendido temporalmente»</em>, impidiendo su uso operativo en pista o convenios hasta registrar el pago.
              </li>
              <li>
                <strong className="text-slate-100">Modo Soporte Operativo:</strong> el botón «Operar» te permite entrar al panel del club seleccionado para asistir a su administrador manteniendo trazabilidad como <code>SUPERADMIN</code> en la bitácora.
              </li>
            </ul>
          </section>
        </div>
      </div>

      {/* DIÁLOGO NATIVO 1: CREAR NUEVO CLUB + ADMIN INICIAL */}
      <dialog
        ref={createDialogRef}
        aria-labelledby={`${baseId}-create-title`}
        onClose={() => setCreateOpen(false)}
        className="w-full max-w-2xl rounded-2xl bg-slate-900 text-slate-100 border border-slate-800 shadow-2xl p-0 backdrop:bg-slate-950/75"
      >
        <div className="p-6 space-y-5 max-h-[88vh] overflow-y-auto">
          <div className="flex items-center justify-between border-b border-slate-800 pb-3">
            <h2 id={`${baseId}-create-title`} className="text-lg font-bold text-slate-100">
              Aprovisionar Nuevo Club y Administrador
            </h2>
            <button
              type="button"
              onClick={() => setCreateOpen(false)}
              aria-label="Cerrar formulario de nuevo club"
              className="p-1.5 rounded-lg text-slate-300 hover:text-slate-100 hover:bg-slate-800"
            >
              <X size={18} aria-hidden="true" />
            </button>
          </div>

          <FormError message={createError} />

          <form onSubmit={handleCreateClub} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div>
                <label htmlFor={`${baseId}-c-nombre`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Nombre del Club *
                </label>
                <input
                  id={`${baseId}-c-nombre`}
                  ref={markAutofocus}
                  required
                  value={createForm.nombre}
                  onChange={(e) => setCreateForm({ ...createForm, nombre: e.target.value })}
                  className="input-field text-sm"
                  placeholder="Ej. Club Hormigueros"
                />
              </div>
              <div>
                <label htmlFor={`${baseId}-c-codigo`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Código identificador (opcional)
                </label>
                <input
                  id={`${baseId}-c-codigo`}
                  value={createForm.codigo}
                  onChange={(e) => setCreateForm({ ...createForm, codigo: e.target.value })}
                  className="input-field text-sm"
                  placeholder="Ej. hormigueros"
                />
              </div>

              <div>
                <label htmlFor={`${baseId}-c-ciudad`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Ciudad *
                </label>
                <input
                  id={`${baseId}-c-ciudad`}
                  required
                  value={createForm.ciudad}
                  onChange={(e) => setCreateForm({ ...createForm, ciudad: e.target.value })}
                  className="input-field text-sm"
                />
              </div>
              <div>
                <label htmlFor={`${baseId}-c-nit`} className="block text-xs font-semibold text-slate-300 mb-1">
                  NIT / Identificación tributaria
                </label>
                <input
                  id={`${baseId}-c-nit`}
                  value={createForm.nit}
                  onChange={(e) => setCreateForm({ ...createForm, nit: e.target.value })}
                  className="input-field text-sm"
                />
              </div>

              <div>
                <label htmlFor={`${baseId}-c-plan`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Ciclo de Licencia SaaS *
                </label>
                <select
                  id={`${baseId}-c-plan`}
                  value={createForm.planLicencia}
                  onChange={(e) =>
                    setCreateForm({
                      ...createForm,
                      planLicencia: e.target.value as 'MENSUAL' | 'SEMESTRAL' | 'ANUAL',
                    })
                  }
                  className="input-field text-sm"
                >
                  <option value="MENSUAL">MENSUAL</option>
                  <option value="SEMESTRAL">SEMESTRAL</option>
                  <option value="ANUAL">ANUAL</option>
                </select>
              </div>
              <div>
                <label htmlFor={`${baseId}-c-valor`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Valor Licencia (COP) *
                </label>
                <input
                  id={`${baseId}-c-valor`}
                  type="number"
                  min={1000}
                  step={1000}
                  required
                  value={createForm.valorLicenciaCOP}
                  onChange={(e) =>
                    setCreateForm({ ...createForm, valorLicenciaCOP: Number(e.target.value) })
                  }
                  className="input-field text-sm"
                />
              </div>
            </div>

            <div className="border-t border-slate-800 pt-3">
              <p className="text-xs font-bold uppercase tracking-wider text-blue-300 mb-3">
                Administrador Inicial Asignado al Club
              </p>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                <div>
                  <label htmlFor={`${baseId}-a-nombre`} className="block text-xs font-semibold text-slate-300 mb-1">
                    Nombre del Admin *
                  </label>
                  <input
                    id={`${baseId}-a-nombre`}
                    required
                    autoComplete="given-name"
                    value={createForm.adminNombre}
                    onChange={(e) => setCreateForm({ ...createForm, adminNombre: e.target.value })}
                    className="input-field text-sm"
                  />
                </div>
                <div>
                  <label htmlFor={`${baseId}-a-apellido`} className="block text-xs font-semibold text-slate-300 mb-1">
                    Apellido del Admin *
                  </label>
                  <input
                    id={`${baseId}-a-apellido`}
                    required
                    autoComplete="family-name"
                    value={createForm.adminApellido}
                    onChange={(e) => setCreateForm({ ...createForm, adminApellido: e.target.value })}
                    className="input-field text-sm"
                  />
                </div>
                <div>
                  <label htmlFor={`${baseId}-a-correo`} className="block text-xs font-semibold text-slate-300 mb-1">
                    Correo de Acceso Admin *
                  </label>
                  <input
                    id={`${baseId}-a-correo`}
                    type="email"
                    required
                    autoComplete="email"
                    value={createForm.adminCorreo}
                    onChange={(e) => setCreateForm({ ...createForm, adminCorreo: e.target.value })}
                    className="input-field text-sm"
                  />
                </div>
                <div>
                  <label htmlFor={`${baseId}-a-clave`} className="block text-xs font-semibold text-slate-300 mb-1">
                    Contraseña Inicial (mín. 8 caracteres) *
                  </label>
                  <input
                    id={`${baseId}-a-clave`}
                    type="password"
                    required
                    minLength={8}
                    autoComplete="new-password"
                    value={createForm.adminContrasena}
                    onChange={(e) =>
                      setCreateForm({ ...createForm, adminContrasena: e.target.value })
                    }
                    className="input-field text-sm"
                  />
                </div>
              </div>
            </div>

            <div className="flex justify-end gap-2.5 pt-3 border-t border-slate-800">
              <button
                type="button"
                onClick={() => setCreateOpen(false)}
                className="btn-secondary text-xs"
              >
                Cancelar
              </button>
              <button type="submit" disabled={creating} className="btn-primary text-xs">
                {creating ? 'Aprovisionando...' : 'Crear Club y Sedes Oficiales'}
              </button>
            </div>
          </form>
        </div>
      </dialog>

      {/* DIÁLOGO NATIVO 2: CONFIRMAR SUSPENSIÓN / REACTIVACIÓN EN CASCADA */}
      <dialog
        ref={cascadeDialogRef}
        aria-labelledby={`${baseId}-cascade-title`}
        onClose={() => setCascadeClub(null)}
        className="w-full max-w-lg rounded-2xl bg-slate-900 text-slate-100 border border-slate-800 shadow-2xl p-0 backdrop:bg-slate-950/75"
      >
        {cascadeClub && (
          <form onSubmit={handleConfirmCascade} className="p-6 space-y-4">
            <div className="flex items-center justify-between border-b border-slate-800 pb-3">
              <h2 id={`${baseId}-cascade-title`} className="text-lg font-bold text-slate-100">
                {cascadeClub.estaOperativo
                  ? `Suspender en Cascada: ${cascadeClub.nombre}`
                  : `Reactivar Servicio: ${cascadeClub.nombre}`}
              </h2>
              <button
                type="button"
                onClick={() => setCascadeClub(null)}
                aria-label="Cerrar confirmación de estado del club"
                className="p-1.5 rounded-lg text-slate-300 hover:text-slate-100 hover:bg-slate-800"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>

            <FormError message={cascadeError} />

            <p className="text-sm text-slate-300 leading-relaxed">
              {cascadeClub.estaOperativo
                ? `Se bloqueará de inmediato el acceso de los ${cascadeClub.totalUsuarios} usuario(s) de '${cascadeClub.nombre}' (incluidos sus ${cascadeClub.admins.length} administrador(es), contadores, entrenadores y deportistas) y sus carnets QR mostrarán que el club está suspendido temporalmente.`
                : `Se restablecerá de inmediato el acceso operativo para los usuarios activos de '${cascadeClub.nombre}' y la validez pública de sus carnets QR.`}
            </p>

            {cascadeClub.estaOperativo && (
              <div>
                <label htmlFor={`${baseId}-cascade-reason`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Motivo de la suspensión en cascada *
                </label>
                <textarea
                  id={`${baseId}-cascade-reason`}
                  required
                  rows={2}
                  value={cascadeReason}
                  onChange={(e) => setCascadeReason(e.target.value)}
                  className="input-field text-sm"
                />
              </div>
            )}

            <div className="flex justify-end gap-2.5 pt-2 border-t border-slate-800">
              <button
                type="button"
                ref={markAutofocus}
                onClick={() => setCascadeClub(null)}
                className="btn-secondary text-xs"
              >
                Cancelar
              </button>
              <button
                type="submit"
                disabled={cascadeLoading}
                className={
                  cascadeClub.estaOperativo
                    ? 'btn-danger text-xs'
                    : 'px-4 py-2 rounded-lg text-xs font-semibold bg-emerald-700 hover:bg-emerald-800 text-white'
                }
              >
                {cascadeLoading
                  ? 'Procesando...'
                  : cascadeClub.estaOperativo
                    ? 'Confirmar Suspensión en Cascada'
                    : 'Confirmar Reactivación'}
              </button>
            </div>
          </form>
        )}
      </dialog>

      {/* DIÁLOGO NATIVO 3: REGISTRAR COBRO DE LICENCIA SAAS */}
      <dialog
        ref={paymentDialogRef}
        aria-labelledby={`${baseId}-payment-title`}
        onClose={() => setPaymentClub(null)}
        className="w-full max-w-lg rounded-2xl bg-slate-900 text-slate-100 border border-slate-800 shadow-2xl p-0 backdrop:bg-slate-950/75"
      >
        {paymentClub && (
          <form onSubmit={handleRegisterPayment} className="p-6 space-y-4">
            <div className="flex items-center justify-between border-b border-slate-800 pb-3">
              <h2 id={`${baseId}-payment-title`} className="text-lg font-bold text-slate-100">
                Registrar Pago de Licencia · {paymentClub.nombre}
              </h2>
              <button
                type="button"
                onClick={() => setPaymentClub(null)}
                aria-label="Cerrar registro de pago de licencia"
                className="p-1.5 rounded-lg text-slate-300 hover:text-slate-100 hover:bg-slate-800"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>

            <FormError message={paymentError} />

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div>
                <label htmlFor={`${baseId}-p-monto`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Monto Recibido (COP, mín. $1.000) *
                </label>
                <input
                  id={`${baseId}-p-monto`}
                  ref={markAutofocus}
                  type="number"
                  min={1000}
                  step={1000}
                  required
                  value={paymentForm.montoCOP}
                  onChange={(e) =>
                    setPaymentForm({ ...paymentForm, montoCOP: Number(e.target.value) })
                  }
                  className="input-field text-sm"
                />
              </div>

              <div>
                <label htmlFor={`${baseId}-p-plan`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Plan Renovado *
                </label>
                <select
                  id={`${baseId}-p-plan`}
                  value={paymentForm.planLicencia}
                  onChange={(e) =>
                    setPaymentForm({
                      ...paymentForm,
                      planLicencia: e.target.value as 'MENSUAL' | 'SEMESTRAL' | 'ANUAL',
                    })
                  }
                  className="input-field text-sm"
                >
                  <option value="MENSUAL">MENSUAL (+1 mes)</option>
                  <option value="SEMESTRAL">SEMESTRAL (+6 meses)</option>
                  <option value="ANUAL">ANUAL (+1 año)</option>
                </select>
              </div>

              <div className="sm:col-span-2">
                <label htmlFor={`${baseId}-p-periodo`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Periodo Cubierto *
                </label>
                <input
                  id={`${baseId}-p-periodo`}
                  required
                  value={paymentForm.periodoCubierto}
                  onChange={(e) =>
                    setPaymentForm({ ...paymentForm, periodoCubierto: e.target.value })
                  }
                  className="input-field text-sm"
                />
              </div>

              <div>
                <label htmlFor={`${baseId}-p-metodo`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Método de Pago
                </label>
                <select
                  id={`${baseId}-p-metodo`}
                  value={paymentForm.metodoPago}
                  onChange={(e) => setPaymentForm({ ...paymentForm, metodoPago: e.target.value })}
                  className="input-field text-sm"
                >
                  <option value="TRANSFERENCIA">TRANSFERENCIA</option>
                  <option value="PSE">PSE</option>
                  <option value="NEQUI">NEQUI</option>
                  <option value="TARJETA">TARJETA</option>
                  <option value="EFECTIVO">EFECTIVO</option>
                </select>
              </div>

              <div>
                <label htmlFor={`${baseId}-p-ref`} className="block text-xs font-semibold text-slate-300 mb-1">
                  Referencia / Comprobante
                </label>
                <input
                  id={`${baseId}-p-ref`}
                  value={paymentForm.referencia ?? ''}
                  onChange={(e) => setPaymentForm({ ...paymentForm, referencia: e.target.value })}
                  className="input-field text-sm"
                />
              </div>
            </div>

            <label className="flex items-center gap-2 text-xs text-slate-200 cursor-pointer">
              <input
                type="checkbox"
                checked={paymentForm.reactivarClubAutomaticamente}
                onChange={(e) =>
                  setPaymentForm({
                    ...paymentForm,
                    reactivarClubAutomaticamente: e.target.checked,
                  })
                }
                className="rounded border-slate-700"
              />
              Reactivar automáticamente el club en cascada si estaba suspendido
            </label>

            <div className="flex justify-end gap-2.5 pt-3 border-t border-slate-800">
              <button
                type="button"
                onClick={() => setPaymentClub(null)}
                className="btn-secondary text-xs"
              >
                Cancelar
              </button>
              <button
                type="submit"
                disabled={paymentSaving}
                className="px-4 py-2 rounded-lg text-xs font-semibold bg-emerald-700 hover:bg-emerald-800 text-white"
              >
                {paymentSaving ? 'Guardando...' : 'Registrar Cobro y Renovar'}
              </button>
            </div>
          </form>
        )}
      </dialog>

      {/* DIÁLOGO NATIVO 4: INSPECCIÓN DETALLADA Y GESTIÓN DE ADMINS DEL CLUB */}
      <dialog
        ref={inspectDialogRef}
        aria-labelledby={`${baseId}-inspect-title`}
        onClose={() => setInspectOpen(false)}
        className="w-full max-w-3xl rounded-2xl bg-slate-900 text-slate-100 border border-slate-800 shadow-2xl p-0 backdrop:bg-slate-950/75"
      >
        <div className="p-6 space-y-5 max-h-[88vh] overflow-y-auto">
          <div className="flex items-center justify-between border-b border-slate-800 pb-3">
            <h2 id={`${baseId}-inspect-title`} className="text-lg font-bold text-slate-100">
              {inspection ? `Inspección y Administradores · ${inspection.club.nombre}` : 'Inspección de Club'}
            </h2>
            <button
              type="button"
              ref={markAutofocus}
              onClick={() => setInspectOpen(false)}
              aria-label="Cerrar inspección de club"
              className="p-1.5 rounded-lg text-slate-300 hover:text-slate-100 hover:bg-slate-800"
            >
              <X size={18} aria-hidden="true" />
            </button>
          </div>

          <FormError message={inspectError} />

          {inspectLoading ? (
            <p className="text-sm text-slate-300 py-8 text-center">Cargando radiografía del club...</p>
          ) : (
            inspection && (
              <div className="space-y-5">
                <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
                  <div className="p-3 rounded-xl bg-slate-950/60 border border-slate-800">
                    <span className="text-slate-400 block">Membresías Activas</span>
                    <strong className="text-lg text-slate-100">{inspection.membresiasActivas}</strong>
                  </div>
                  <div className="p-3 rounded-xl bg-slate-950/60 border border-slate-800">
                    <span className="text-slate-400 block">Pagos en Revisión</span>
                    <strong className="text-lg text-slate-100">{inspection.pagosPendientesRevision}</strong>
                  </div>
                  <div className="p-3 rounded-xl bg-slate-950/60 border border-slate-800">
                    <span className="text-slate-400 block">Sedes del Club</span>
                    <strong className="text-lg text-slate-100">{inspection.sedes.length}</strong>
                  </div>
                  <div className="p-3 rounded-xl bg-slate-950/60 border border-slate-800">
                    <span className="text-slate-400 block">Recaudo Deportivo</span>
                    <strong className="text-sm text-emerald-300">
                      {formatCop(inspection.club.ingresosDeportivosAprobadosCOP)}
                    </strong>
                  </div>
                </div>

                {/* Sedes registradas en este club */}
                <div className="space-y-2">
                  <h3 className="text-sm font-bold text-slate-100">
                    Sedes Aisladas de {inspection.club.nombre}
                  </h3>
                  <ul role="list" className="grid grid-cols-1 sm:grid-cols-2 gap-2 text-xs">
                    {inspection.sedes.map((s) => (
                      <li
                        key={s.id}
                        className="p-2.5 rounded-xl bg-slate-950/60 border border-slate-800 flex items-center justify-between gap-2"
                      >
                        <div>
                          <span className="font-bold text-slate-100">{s.nombre}</span>
                          <span className="text-slate-400 block">{s.ciudad}</span>
                        </div>
                        <span className="px-2 py-0.5 rounded bg-slate-800 text-slate-200 border border-slate-700 font-semibold">
                          {s.codigoOficial ? `Oficial (${s.codigoOficial})` : 'Sede adicional'}
                        </span>
                      </li>
                    ))}
                  </ul>
                </div>

                {/* Administradores del club */}
                <div className="space-y-3 border-t border-slate-800 pt-4">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <h3 className="text-sm font-bold text-slate-100">
                      Administradores Asignados ({inspection.club.admins.length})
                    </h3>
                    <label className="flex items-center gap-2 text-xs text-slate-300 cursor-pointer">
                      <input
                        type="checkbox"
                        checked={cascadeOnAdminDisable}
                        onChange={(e) => setCascadeOnAdminDisable(e.target.checked)}
                      />
                      Al desactivar un admin, suspender también todo el club en cascada
                    </label>
                  </div>

                  <ul role="list" className="space-y-2">
                    {inspection.club.admins.map((adm) => (
                      <li
                        key={adm.id}
                        className="p-3 rounded-xl bg-slate-950/60 border border-slate-800 flex flex-wrap items-center justify-between gap-3 text-xs"
                      >
                        <div>
                          <p className="font-bold text-slate-100">{adm.nombreCompleto}</p>
                          <p className="text-slate-300">{adm.correo}</p>
                        </div>
                        <div className="flex items-center gap-2">
                          <button
                            type="button"
                            onClick={() => {
                              setResetAdminId(adm.id);
                              setResetPasswordValue('');
                            }}
                            aria-label={`Restablecer clave de ${adm.nombreCompleto}`}
                            className="btn-secondary text-xs py-1 px-2.5 inline-flex items-center gap-1"
                          >
                            <KeyRound size={12} aria-hidden="true" />
                            Restablecer clave
                          </button>
                          <button
                            type="button"
                            onClick={() => void handleToggleAdminStatus(inspection.club.id, adm)}
                            aria-label={
                              adm.activo
                                ? `Desactivar ${adm.nombreCompleto}`
                                : `Activar ${adm.nombreCompleto}`
                            }
                            className={`px-2.5 py-1 rounded-lg font-semibold text-white ${
                              adm.activo
                                ? 'bg-rose-600 hover:bg-rose-700'
                                : 'bg-emerald-700 hover:bg-emerald-800'
                            }`}
                          >
                            {adm.activo ? 'Desactivar' : 'Activar'}
                          </button>
                        </div>
                      </li>
                    ))}
                  </ul>

                  {resetAdminId !== null && (
                    <form
                      onSubmit={handleResetAdminPassword}
                      className="p-3 rounded-xl bg-slate-950/60 border border-slate-800 flex flex-wrap items-end gap-3"
                    >
                      <div className="flex-1 min-w-[200px]">
                        <label
                          htmlFor={`${baseId}-reset-pwd`}
                          className="block text-xs font-semibold text-slate-300 mb-1"
                        >
                          Nueva contraseña temporal para el administrador *
                        </label>
                        <input
                          id={`${baseId}-reset-pwd`}
                          type="password"
                          required
                          minLength={8}
                          autoComplete="new-password"
                          value={resetPasswordValue}
                          onChange={(e) => setResetPasswordValue(e.target.value)}
                          className="input-field text-xs"
                        />
                      </div>
                      <button type="submit" className="btn-primary text-xs">
                        Guardar clave
                      </button>
                    </form>
                  )}

                  {/* Agregar nuevo ADMIN de apoyo al club */}
                  <form
                    onSubmit={handleCreateAdminInInspection}
                    className="p-3.5 rounded-xl bg-slate-950/40 border border-slate-800 space-y-3"
                  >
                    <p className="text-xs font-bold text-blue-300 flex items-center gap-1.5">
                      <UserPlus size={14} aria-hidden="true" />
                      Agregar Administrador Adicional a {inspection.club.nombre}
                    </p>
                    <div className="grid grid-cols-1 sm:grid-cols-4 gap-2.5">
                      <div>
                        <label htmlFor={`${baseId}-na-nom`} className="block text-[11px] text-slate-300 mb-1">
                          Nombre *
                        </label>
                        <input
                          id={`${baseId}-na-nom`}
                          required
                          value={newAdminForm.nombre}
                          onChange={(e) => setNewAdminForm({ ...newAdminForm, nombre: e.target.value })}
                          className="input-field text-xs"
                        />
                      </div>
                      <div>
                        <label htmlFor={`${baseId}-na-ape`} className="block text-[11px] text-slate-300 mb-1">
                          Apellido *
                        </label>
                        <input
                          id={`${baseId}-na-ape`}
                          required
                          value={newAdminForm.apellido}
                          onChange={(e) =>
                            setNewAdminForm({ ...newAdminForm, apellido: e.target.value })
                          }
                          className="input-field text-xs"
                        />
                      </div>
                      <div>
                        <label htmlFor={`${baseId}-na-cor`} className="block text-[11px] text-slate-300 mb-1">
                          Correo *
                        </label>
                        <input
                          id={`${baseId}-na-cor`}
                          type="email"
                          required
                          value={newAdminForm.correo}
                          onChange={(e) => setNewAdminForm({ ...newAdminForm, correo: e.target.value })}
                          className="input-field text-xs"
                        />
                      </div>
                      <div>
                        <label htmlFor={`${baseId}-na-pwd`} className="block text-[11px] text-slate-300 mb-1">
                          Clave *
                        </label>
                        <input
                          id={`${baseId}-na-pwd`}
                          type="password"
                          required
                          minLength={8}
                          value={newAdminForm.contrasena}
                          onChange={(e) =>
                            setNewAdminForm({ ...newAdminForm, contrasena: e.target.value })
                          }
                          className="input-field text-xs"
                        />
                      </div>
                    </div>
                    <div className="flex justify-end">
                      <button type="submit" className="btn-primary text-xs">
                        Crear Admin
                      </button>
                    </div>
                  </form>
                </div>

                <div className="flex justify-between items-center pt-3 border-t border-slate-800">
                  <button
                    type="button"
                    onClick={() => {
                      setInspectOpen(false);
                      handleEnterSupportMode(inspection.club);
                    }}
                    className="btn-primary text-xs inline-flex items-center gap-1.5"
                  >
                    <Wrench size={14} aria-hidden="true" />
                    Abrir Panel Operativo de {inspection.club.nombre}
                  </button>
                  <button
                    type="button"
                    onClick={() => setInspectOpen(false)}
                    className="btn-secondary text-xs"
                  >
                    Cerrar
                  </button>
                </div>
              </div>
            )
          )}
        </div>
      </dialog>
    </div>
  );
}
