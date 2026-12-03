import { useEffect, useId, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  LabelList,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  Users,
  CreditCard,
  DollarSign,
  Clock,
  RefreshCw,
  FileDown,
  Server,
  TrendingUp,
  CheckCircle2,
  AlertTriangle,
  BellRing,
  UserX,
  CalendarClock,
  ShieldAlert,
  ArrowRight,
  Cake,
  ChevronDown,
  ChevronUp,
  X,
} from 'lucide-react';
import { apiClient } from '../../services/api/apiClient';
import { dashboardService } from '../../services/api/dashboardService';
import { userService } from '../../services/users/userService';
import type {
  DashboardAlertType,
  DashboardAlertsDetail,
  UpcomingBirthday,
} from '../../models';
import { serverReason } from '../../utils/apiError';
import {
  microserviceClient,
  type AnalyticalAggregateResponse,
} from '../../services/api/microserviceClient';
import {
  useAdminDashboardViewModel,
  REFRESH_INTERVAL_MS,
} from '../../viewmodels/useAdminDashboardViewModel';

const SERIES_COLOR = '#3b82f6';
const GRID_COLOR = '#1e293b';
const AXIS_TEXT = '#94a3b8';

const ESTADO_MEMBRESIA: Record<string, { label: string; color: string }> = {
  ACTIVA: { label: 'Activas', color: '#10b981' },
  PENDIENTE: { label: 'Pendientes', color: '#f59e0b' },
  SUSPENDIDA: { label: 'Suspendidas', color: '#f97316' },
  VENCIDA: { label: 'Vencidas', color: '#f43f5e' },
};

const copFormatter = new Intl.NumberFormat('es-CO', {
  style: 'currency',
  currency: 'COP',
  maximumFractionDigits: 0,
});
const copCompact = new Intl.NumberFormat('es-CO', {
  notation: 'compact',
  maximumFractionDigits: 1,
});
const monthFormatter = new Intl.DateTimeFormat('es-CO', {
  month: 'short',
  year: '2-digit',
});

const monthLabel = (anio: number, mes: number) =>
  monthFormatter.format(new Date(anio, mes - 1, 1));

const timeAgo = (date: Date, now: number) => {
  const seconds = Math.max(0, Math.round((now - date.getTime()) / 1000));
  if (seconds < 5) return 'justo ahora';
  if (seconds < 60) return `hace ${seconds} s`;
  return `hace ${Math.floor(seconds / 60)} min`;
};

const tooltipStyle = {
  contentStyle: {
    backgroundColor: '#0f172a',
    borderRadius: 10,
    borderColor: '#334155',
    fontSize: 12,
    color: '#f8fafc',
  },
  labelStyle: { color: '#f8fafc', fontWeight: 600 },
  itemStyle: { color: '#93c5fd' },
  cursor: { fill: 'rgba(59, 130, 246, 0.08)' },
};

export default function DashboardPage() {
  const alertDetailPanelId = useId();
  const { stats, loading, refreshing, lastUpdated, error, refresh } =
    useAdminDashboardViewModel();

  const [ms2Report, setMs2Report] = useState<AnalyticalAggregateResponse | null>(null);
  const [ms2Loading, setMs2Loading] = useState(false);
  const [upcomingBirthdays, setUpcomingBirthdays] = useState<UpcomingBirthday[]>([]);
  const [revenueWindow, setRevenueWindow] = useState<'12M' | '6M'>('12M');
  const [selectedAlertType, setSelectedAlertType] = useState<DashboardAlertType | null>(null);
  const [alertDetail, setAlertDetail] = useState<DashboardAlertsDetail | null>(null);
  const [alertDetailLoading, setAlertDetailLoading] = useState(false);
  const [alertDetailError, setAlertDetailError] = useState<string | null>(null);
  const alertRequestSeq = useRef(0);

  const handleToggleAlertDetail = async (tipo: DashboardAlertType) => {
    if (selectedAlertType === tipo) {
      setSelectedAlertType(null);
      setAlertDetailError(null);
      return;
    }

    const requestId = ++alertRequestSeq.current;
    setSelectedAlertType(tipo);
    setAlertDetailLoading(true);
    setAlertDetailError(null);
    try {
      const detail = await dashboardService.getAlertsDetail(tipo);
      if (requestId === alertRequestSeq.current) {
        setAlertDetail(detail);
      }
    } catch (err: unknown) {
      if (requestId === alertRequestSeq.current) {
        setAlertDetail(null);
        setAlertDetailError(
          serverReason(err) ?? 'No fue posible cargar el detalle de esta alerta.'
        );
      }
    } finally {
      if (requestId === alertRequestSeq.current) {
        setAlertDetailLoading(false);
      }
    }
  };

  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const t = setInterval(() => setNow(Date.now()), 5000);
    return () => clearInterval(t);
  }, []);

  useEffect(() => {
    let active = true;
    const loadMs2Aggregation = async () => {
      setMs2Loading(true);
      const data = await microserviceClient.getAnalyticalAggregation({
        periodPreset: 'ALL_TIME',
        requestedByRole: 'ADMIN',
      });
      if (active) {
        setMs2Report(data);
        setMs2Loading(false);
      }
    };
    loadMs2Aggregation();
    userService
      .getUpcomingBirthdays(30)
      .then((list) => {
        if (active) setUpcomingBirthdays(list.slice(0, 4));
      })
      .catch(() => {});
    return () => {
      active = false;
    };
  }, [lastUpdated]);

  const handleDownloadReport = async (type: 'members' | 'payments') => {
    try {
      const response = await apiClient.get(`/api/reports/${type}/pdf`, {
        responseType: 'blob',
      });
      const url = window.URL.createObjectURL(new Blob([response.data]));
      const link = document.createElement('a');
      link.href = url;
      link.setAttribute('download', `reporte_${type}_${new Date().getTime()}.pdf`);
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      window.URL.revokeObjectURL(url);
      toast.success(`Reporte PDF (${type === 'members' ? 'Miembros' : 'Pagos'}) descargado.`);
    } catch (err: any) {
      if (!(err.response?.status >= 500)) {
        toast.error('Hubo un error al generar el reporte PDF.');
      }
    }
  };

  const revenueSeries12M = stats?.ingresosUltimos12Meses ?? stats?.ingresosPorMes ?? [];
  const revenueSeries6M =
    stats?.ingresosPorMes && stats.ingresosPorMes.length > 0
      ? stats.ingresosPorMes
      : revenueSeries12M.slice(-6);
  const activeRevenueSeries = revenueWindow === '12M' ? revenueSeries12M : revenueSeries6M;

  const ingresosData = activeRevenueSeries.map((m) => ({
    key: `${m.anio}-${String(m.mes).padStart(2, '0')}`,
    mes: monthLabel(m.anio, m.mes),
    total: Number(m.totalCOP ?? 0),
  }));
  const hasApprovedRevenue = ingresosData.some((m) => m.total > 0);
  const usuariosData = (stats?.nuevosUsuariosPorMes ?? []).map((m) => ({
    mes: monthLabel(m.anio, m.mes),
    cantidad: m.cantidad,
  }));
  const membresiasData = (stats?.membresiasPorEstado ?? []).map((m) => ({
    estado: ESTADO_MEMBRESIA[m.estado]?.label ?? m.estado,
    cantidad: m.cantidad,
    color: ESTADO_MEMBRESIA[m.estado]?.color ?? AXIS_TEXT,
  }));

  // Protección explícita contra división 0/0 en cliente (VID2-RNF-005)
  const totalMiembrosDeportivos = stats?.totalMiembrosDeportivos ?? 0;
  const membresiasAlDiaCount = stats?.miembrosAlDia ?? 0;
  const tasaAlDiaPct =
    stats?.tasaMembresiasAlDiaPct ??
    (totalMiembrosDeportivos > 0
      ? Number(((membresiasAlDiaCount / totalMiembrosDeportivos) * 100).toFixed(1))
      : 0);

  const alertas = stats?.alertasAccionables ?? {
    miembrosSinAsistencia21Dias: 0,
    membresiasPorVencer7Dias: 0,
    deportistasEnMora: 0,
    pagosPendientesRevision: stats?.pagosPendientes ?? 0,
  };
  const totalAlertas =
    alertas.totalAlertas ??
    alertas.miembrosSinAsistencia21Dias +
      alertas.membresiasPorVencer7Dias +
      alertas.deportistasEnMora +
      alertas.pagosPendientesRevision;

  // El total anual siempre cuadra con la suma real de la serie de 12 meses
  const ingresosAnualesCOP =
    revenueSeries12M.length > 0
      ? revenueSeries12M.reduce((acc, cur) => acc + Number(cur.totalCOP ?? 0), 0)
      : stats?.ingresosAnualesCOP ?? 0;
  const ingresosPeriodoCOP = ingresosData.reduce((acc, cur) => acc + cur.total, 0);

  return (
    <div className="space-y-6">
      {/* Encabezado Ejecutivo */}
      <div className="border-b border-slate-800 pb-5 flex flex-wrap items-end justify-between gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Centro de Comando ERP
          </span>
          <h1 className="text-2xl sm:text-3xl font-bold text-slate-100 mt-0.5">
            Dashboard Ejecutivo
          </h1>
          <p className="text-slate-400 text-sm mt-1">
            Ingresos mensuales, alertas accionables y analítica financiera y operativa del club
          </p>
        </div>
        <div className="flex items-center gap-3 text-xs">
          <span className="flex items-center text-slate-300 bg-slate-900 border border-slate-800 px-3 py-1.5 rounded-lg">
            <span
              className={`inline-block w-2 h-2 rounded-full mr-2 ${
                error ? 'bg-amber-400' : 'bg-emerald-400 animate-pulse'
              }`}
            />
            {/* Solo el estado: el "hace N s" cambia cada 5 segundos y el lector de pantalla lo repetía siempre */}
            <span role="status">{error ? 'Modo Caché' : 'Telemetría en vivo'}</span>
            {lastUpdated && (
              <span className="text-slate-500 ml-1.5">
                · {timeAgo(lastUpdated, now)}
              </span>
            )}
          </span>
          <button
            onClick={refresh}
            disabled={refreshing}
            title={`Actualización automática cada ${REFRESH_INTERVAL_MS / 1000} s`}
            className="bg-slate-900 border border-slate-700 hover:bg-slate-800 disabled:opacity-50 text-slate-200 px-3.5 py-1.5 rounded-lg font-semibold transition-colors flex items-center gap-1.5"
          >
            <RefreshCw size={14} className={refreshing ? 'animate-spin text-blue-400' : ''} />
            <span>Actualizar</span>
          </button>
        </div>
      </div>

      {error && stats && (
        <div role="alert" className="bg-amber-500/10 border border-amber-500/30 text-amber-300 text-xs rounded-xl px-4 py-3 flex items-center gap-2">
          <AlertTriangle size={16} className="shrink-0 text-amber-400" />
          <span>{error}. Se muestran los últimos indicadores sincronizados.</span>
        </div>
      )}

      {loading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-5">
          {[1, 2, 3, 4].map((idx) => (
            <div
              key={idx}
              className="bg-slate-900/90 border border-slate-800 rounded-xl p-6 animate-pulse h-28"
            >
              <div className="h-3 w-24 bg-slate-800 rounded mb-4" />
              <div className="h-7 w-32 bg-slate-800 rounded" />
            </div>
          ))}
        </div>
      ) : !stats ? (
        <div className="bg-slate-900 rounded-xl border border-slate-800 p-8 text-center">
          <p role="alert" className="text-slate-400 mb-4">
            {error ?? 'No se pudieron cargar las métricas.'}
          </p>
          <button
            onClick={refresh}
            className="bg-blue-600 hover:bg-blue-700 text-white px-5 py-2 rounded-lg font-semibold text-sm"
          >
            Reintentar sincronización
          </button>
        </div>
      ) : (
        <>
          {/* Tarjetas KPI Primarias */}
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-5">
            <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-5 flex items-center justify-between">
              <div>
                <p className="text-xs font-semibold text-slate-400 uppercase tracking-wider">
                  Usuarios Activos
                </p>
                <p className="text-3xl font-bold text-slate-100 mt-1">{stats.usuariosActivos}</p>
                <span className="inline-block mt-2 text-[11px] text-emerald-400 font-medium">
                  {totalMiembrosDeportivos} deportistas activos
                </span>
              </div>
              <div className="w-12 h-12 rounded-xl bg-blue-500/15 border border-blue-500/25 flex items-center justify-center text-blue-400">
                <Users size={22} />
              </div>
            </div>

            <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-5 flex items-center justify-between">
              <div>
                <p className="text-xs font-semibold text-slate-400 uppercase tracking-wider">
                  Membresías al Día
                </p>
                <p className="text-3xl font-bold text-slate-100 mt-1">{tasaAlDiaPct}%</p>
                <span className="inline-block mt-2 text-[11px] text-emerald-400 font-medium">
                  {totalMiembrosDeportivos > 0
                    ? `${membresiasAlDiaCount} de ${totalMiembrosDeportivos} miembros activos`
                    : '0 de 0 miembros registrados'}
                </span>
              </div>
              <div className="w-12 h-12 rounded-xl bg-emerald-500/15 border border-emerald-500/25 flex items-center justify-center text-emerald-400">
                <CreditCard size={22} />
              </div>
            </div>

            <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-5 flex items-center justify-between min-w-0">
              <div className="min-w-0 pr-2">
                <p className="text-xs font-semibold text-slate-400 uppercase tracking-wider">
                  Ingresos del Mes
                </p>
                <p
                  className="text-2xl sm:text-3xl font-bold text-slate-100 mt-1 truncate"
                  title={copFormatter.format(stats.ingresosMesCOP)}
                >
                  {copFormatter.format(stats.ingresosMesCOP)}
                </p>
                <span className="inline-block mt-2 text-[11px] text-blue-400 font-medium truncate">
                  12M: {copFormatter.format(ingresosAnualesCOP)}
                </span>
              </div>
              <div className="w-12 h-12 shrink-0 rounded-xl bg-blue-500/15 border border-blue-500/25 flex items-center justify-center text-blue-400">
                <DollarSign size={22} />
              </div>
            </div>

            <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-5 flex items-center justify-between">
              <div>
                <p className="text-xs font-semibold text-slate-400 uppercase tracking-wider">
                  Pagos en Auditoría
                </p>
                <p className="text-3xl font-bold text-slate-100 mt-1">{stats.pagosPendientes}</p>
                <span className="inline-block mt-2 text-[11px] text-amber-400 font-medium">
                  Pendientes por conciliación
                </span>
              </div>
              <div className="w-12 h-12 rounded-xl bg-amber-500/15 border border-amber-500/25 flex items-center justify-center text-amber-400">
                <Clock size={22} />
              </div>
            </div>
          </div>

          {/* Panel de Alertas Accionables (VID1-RF-008 / VID2-RF-010 / VID2-RNF-005) */}
          <div className="bg-slate-900/95 rounded-xl border border-slate-800 p-5">
            <div className="flex flex-wrap items-center justify-between gap-3 pb-4 mb-4 border-b border-slate-800">
              <div className="flex items-center gap-2.5">
                <div className="p-2 rounded-lg bg-amber-500/15 border border-amber-500/30 text-amber-400">
                  <BellRing size={18} />
                </div>
                <div>
                  <div className="flex items-center gap-2">
                    <h2 className="text-sm font-bold text-slate-100">
                      Alertas Operativas Accionables
                    </h2>
                    <span
                      className={`px-2 py-0.5 text-[10px] font-bold rounded border ${
                        totalAlertas > 0
                          ? 'bg-amber-500/15 text-amber-300 border-amber-500/30'
                          : 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30'
                      }`}
                    >
                      {totalAlertas > 0 ? `${totalAlertas} ACTIVAS` : 'SIN NOVEDADES'}
                    </span>
                  </div>
                  <p className="text-xs text-slate-400">
                    Monitoreo preventivo de ausentismo (&gt; 3 semanas sin asistir), cuotas por pagar y cartera
                  </p>
                </div>
              </div>
            </div>

            {totalAlertas === 0 && (
              <div className="mb-4 p-4 rounded-xl bg-emerald-500/5 border border-emerald-500/20 flex items-center gap-3 text-xs text-emerald-300">
                <CheckCircle2 size={18} aria-hidden="true" className="text-emerald-400 shrink-0" />
                <span>
                  Operación al día: no existen deportistas con más de 21 días de inasistencia, cuotas por vencer, cartera en mora ni pagos pendientes de revisión.
                </span>
              </div>
            )}

            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
              <div className="p-4 rounded-xl bg-slate-950/80 border border-slate-800/90 flex flex-col justify-between gap-3">
                <div>
                  <div className="flex items-center justify-between text-xs text-slate-400">
                    <span className="flex items-center gap-1.5 font-medium">
                      <UserX size={14} aria-hidden="true" className="text-rose-400" /> &gt; 3 Semanas sin Asistir
                    </span>
                    <span className="text-lg font-bold text-slate-100">
                      {alertas.miembrosSinAsistencia21Dias}
                    </span>
                  </div>
                  <p className="text-[11px] text-slate-400 mt-1.5">
                    Deportistas activos sin asistencia registrada en los últimos 21 días.
                  </p>
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
                  <button
                    type="button"
                    aria-expanded={selectedAlertType === 'sin-asistencia'}
                    aria-controls={alertDetailPanelId}
                    onClick={() => void handleToggleAlertDetail('sin-asistencia')}
                    className="inline-flex items-center gap-1 text-xs font-semibold text-slate-200 hover:text-blue-300"
                  >
                    {selectedAlertType === 'sin-asistencia' ? (
                      <>Ocultar detalle <ChevronUp size={13} aria-hidden="true" /></>
                    ) : (
                      <>Ver detalle <ChevronDown size={13} aria-hidden="true" /></>
                    )}
                    <span className="sr-only"> de deportistas sin asistencia</span>
                  </button>
                  <Link
                    to="/admin/trainings"
                    className="inline-flex items-center gap-1 text-xs font-semibold text-blue-400 hover:text-blue-300"
                  >
                    Revisar asistencias <ArrowRight size={12} aria-hidden="true" />
                  </Link>
                </div>
              </div>

              <div className="p-4 rounded-xl bg-slate-950/80 border border-slate-800/90 flex flex-col justify-between gap-3">
                <div>
                  <div className="flex items-center justify-between text-xs text-slate-400">
                    <span className="flex items-center gap-1.5 font-medium">
                      <CalendarClock size={14} aria-hidden="true" className="text-amber-400" /> Cuotas por Vencer (7 días)
                    </span>
                    <span className="text-lg font-bold text-slate-100">
                      {alertas.membresiasPorVencer7Dias}
                    </span>
                  </div>
                  <p className="text-[11px] text-slate-400 mt-1.5">
                    Membresías con una cuota cuya fecha límite llega en los próximos 7 días.
                  </p>
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
                  <button
                    type="button"
                    aria-expanded={selectedAlertType === 'por-vencer'}
                    aria-controls={alertDetailPanelId}
                    onClick={() => void handleToggleAlertDetail('por-vencer')}
                    className="inline-flex items-center gap-1 text-xs font-semibold text-slate-200 hover:text-blue-300"
                  >
                    {selectedAlertType === 'por-vencer' ? (
                      <>Ocultar detalle <ChevronUp size={13} aria-hidden="true" /></>
                    ) : (
                      <>Ver detalle <ChevronDown size={13} aria-hidden="true" /></>
                    )}
                    <span className="sr-only"> de cuotas por vencer</span>
                  </button>
                  <Link
                    to="/admin/payments?tab=mora&vista=por-vencer"
                    className="inline-flex items-center gap-1 text-xs font-semibold text-blue-400 hover:text-blue-300"
                  >
                    Ver cuotas por vencer <ArrowRight size={12} aria-hidden="true" />
                  </Link>
                </div>
              </div>

              <div className="p-4 rounded-xl bg-slate-950/80 border border-slate-800/90 flex flex-col justify-between gap-3">
                <div>
                  <div className="flex items-center justify-between text-xs text-slate-400">
                    <span className="flex items-center gap-1.5 font-medium">
                      <ShieldAlert size={14} aria-hidden="true" className="text-rose-400" /> Cartera en Mora
                    </span>
                    <span className="text-lg font-bold text-slate-100">
                      {alertas.deportistasEnMora}
                    </span>
                  </div>
                  <p className="text-[11px] text-slate-400 mt-1.5">
                    Deportistas con cuotas vencidas sin pagar.
                  </p>
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
                  <button
                    type="button"
                    aria-expanded={selectedAlertType === 'en-mora'}
                    aria-controls={alertDetailPanelId}
                    onClick={() => void handleToggleAlertDetail('en-mora')}
                    className="inline-flex items-center gap-1 text-xs font-semibold text-slate-200 hover:text-blue-300"
                  >
                    {selectedAlertType === 'en-mora' ? (
                      <>Ocultar detalle <ChevronUp size={13} aria-hidden="true" /></>
                    ) : (
                      <>Ver detalle <ChevronDown size={13} aria-hidden="true" /></>
                    )}
                    <span className="sr-only"> de cartera en mora</span>
                  </button>
                  <Link
                    to="/admin/payments?tab=mora&vista=en-mora"
                    className="inline-flex items-center gap-1 text-xs font-semibold text-blue-400 hover:text-blue-300"
                  >
                    Gestionar cartera <ArrowRight size={12} aria-hidden="true" />
                  </Link>
                </div>
              </div>

              <div className="p-4 rounded-xl bg-slate-950/80 border border-slate-800/90 flex flex-col justify-between gap-3">
                <div>
                  <div className="flex items-center justify-between text-xs text-slate-400">
                    <span className="flex items-center gap-1.5 font-medium">
                      <Clock size={14} aria-hidden="true" className="text-amber-400" /> Pagos Pendientes de Revisión
                    </span>
                    <span className="text-lg font-bold text-slate-100">
                      {alertas.pagosPendientesRevision}
                    </span>
                  </div>
                  <p className="text-[11px] text-slate-400 mt-1.5">
                    Soportes recibidos pendientes de aprobación o rechazo.
                  </p>
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
                  <button
                    type="button"
                    aria-expanded={selectedAlertType === 'pagos-pendientes'}
                    aria-controls={alertDetailPanelId}
                    onClick={() => void handleToggleAlertDetail('pagos-pendientes')}
                    className="inline-flex items-center gap-1 text-xs font-semibold text-slate-200 hover:text-blue-300"
                  >
                    {selectedAlertType === 'pagos-pendientes' ? (
                      <>Ocultar detalle <ChevronUp size={13} aria-hidden="true" /></>
                    ) : (
                      <>Ver detalle <ChevronDown size={13} aria-hidden="true" /></>
                    )}
                    <span className="sr-only"> de pagos pendientes de revisión</span>
                  </button>
                  <Link
                    to="/admin/payments?tab=pagos&estado=PENDIENTE"
                    className="inline-flex items-center gap-1 text-xs font-semibold text-blue-400 hover:text-blue-300"
                  >
                    Auditar pagos <ArrowRight size={12} aria-hidden="true" />
                  </Link>
                </div>
              </div>
            </div>

            {selectedAlertType && (
              <div
                id={alertDetailPanelId}
                data-testid="dashboard-alert-detail-panel"
                className="mt-4 rounded-xl border border-slate-800 bg-slate-950/80 p-4"
              >
                <div className="flex items-center justify-between gap-3 border-b border-slate-800 pb-3 mb-3">
                  <h3 className="text-xs font-bold uppercase tracking-wider text-slate-200">
                    {selectedAlertType === 'sin-asistencia' && 'Detalle: Deportistas sin asistencia (> 21 días)'}
                    {selectedAlertType === 'por-vencer' && 'Detalle: Cuotas por vencer en los próximos 7 días'}
                    {selectedAlertType === 'en-mora' && 'Detalle: Cartera en mora'}
                    {selectedAlertType === 'pagos-pendientes' && 'Detalle: Pagos pendientes de revisión'}
                  </h3>
                  <button
                    type="button"
                    onClick={() => setSelectedAlertType(null)}
                    aria-label="Cerrar panel de detalle de alerta"
                    className="text-slate-400 hover:text-slate-200 p-1 rounded-lg"
                  >
                    <X size={15} aria-hidden="true" />
                  </button>
                </div>

                {alertDetailLoading ? (
                  <p className="text-xs text-slate-400 py-3" aria-busy="true">
                    Cargando detalle desde el servidor...
                  </p>
                ) : alertDetailError ? (
                  <p role="alert" className="text-xs text-rose-300 py-2">
                    {alertDetailError}
                  </p>
                ) : selectedAlertType === 'sin-asistencia' ? (
                  (alertDetail?.sinAsistencia21Dias ?? []).length === 0 ? (
                    <p className="text-xs text-slate-400 py-2">
                      No hay deportistas activos con más de 21 días sin asistir.
                    </p>
                  ) : (
                    <ul role="list" className="divide-y divide-slate-800/80 text-xs">
                      {alertDetail!.sinAsistencia21Dias.map((item) => (
                        <li
                          key={item.usuarioId}
                          className="py-2.5 flex flex-wrap items-center justify-between gap-2"
                        >
                          <div>
                            <span className="font-semibold text-slate-100">{item.nombreCompleto}</span>
                            <span className="text-slate-400 ml-2">
                              {item.modalidad}
                              {item.categoria ? ` · ${item.categoria}` : ''} · Doc. {item.numeroDocumento}
                            </span>
                          </div>
                          <span className="text-rose-300 font-semibold">
                            {item.diasSinAsistir != null
                              ? `${item.diasSinAsistir} días sin asistir`
                              : 'Sin asistencias registradas'}
                          </span>
                        </li>
                      ))}
                    </ul>
                  )
                ) : selectedAlertType === 'por-vencer' ? (
                  (alertDetail?.cuotasPorVencer7Dias ?? []).length === 0 ? (
                    <p className="text-xs text-slate-400 py-2">
                      No hay cuotas por vencer en los próximos 7 días.
                    </p>
                  ) : (
                    <ul role="list" className="divide-y divide-slate-800/80 text-xs">
                      {alertDetail!.cuotasPorVencer7Dias.map((item) => (
                        <li
                          key={`${item.usuarioId}-${item.membresiaId}`}
                          className="py-2.5 flex flex-wrap items-center justify-between gap-2"
                        >
                          <div>
                            <span className="font-semibold text-slate-100">{item.nombreCompleto}</span>
                            <span className="text-slate-400 ml-2">
                              {item.plan} · Límite {new Date(item.fechaLimitePago).toLocaleDateString('es-CO')}
                            </span>
                          </div>
                          <div className="flex items-center gap-3">
                            <span className="font-semibold text-amber-300">
                              {copFormatter.format(item.porPagarCOP)}
                            </span>
                            <span className="text-slate-300">
                              {item.diasRestantes === 0
                                ? 'Vence hoy'
                                : `En ${item.diasRestantes} ${item.diasRestantes === 1 ? 'día' : 'días'}`}
                            </span>
                          </div>
                        </li>
                      ))}
                    </ul>
                  )
                ) : selectedAlertType === 'en-mora' ? (
                  (alertDetail?.deportistasEnMora ?? []).length === 0 ? (
                    <p className="text-xs text-slate-400 py-2">
                      No hay deportistas con cartera en mora en este momento.
                    </p>
                  ) : (
                    <ul role="list" className="divide-y divide-slate-800/80 text-xs">
                      {alertDetail!.deportistasEnMora.map((item) => (
                        <li
                          key={item.usuarioId}
                          className="py-2.5 flex flex-wrap items-center justify-between gap-2"
                        >
                          <div>
                            <span className="font-semibold text-slate-100">{item.nombreCompleto}</span>
                            <span className="text-slate-400 ml-2">
                              {item.cuotasVencidas} {item.cuotasVencidas === 1 ? 'cuota vencida' : 'cuotas vencidas'}
                              {item.autorizadoEntrenarEnMora ? ' · Autorizado para entrenar' : ''}
                            </span>
                          </div>
                          <span className="font-semibold text-rose-300">
                            {copFormatter.format(item.deudaAcumuladaCOP)}
                          </span>
                        </li>
                      ))}
                    </ul>
                  )
                ) : (alertDetail?.pagosPendientesRevision ?? []).length === 0 ? (
                  <p className="text-xs text-slate-400 py-2">
                    No hay pagos pendientes de revisión en este momento.
                  </p>
                ) : (
                  <ul role="list" className="divide-y divide-slate-800/80 text-xs">
                    {alertDetail!.pagosPendientesRevision.map((item) => (
                      <li
                        key={item.pagoId}
                        className="py-2.5 flex flex-wrap items-center justify-between gap-2"
                      >
                        <div>
                          <span className="font-semibold text-slate-100">
                            Pago #{item.pagoId} · {item.nombreUsuario}
                          </span>
                          <span className="text-slate-400 ml-2">
                            {item.tipoPago} · {new Date(item.fechaPago).toLocaleDateString('es-CO')} ·{' '}
                            {item.tieneComprobante ? 'Con comprobante' : 'Sin comprobante'}
                          </span>
                        </div>
                        <span className="font-semibold text-amber-300">
                          {copFormatter.format(item.montoCOP)}
                        </span>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            )}
          </div>

          {/* Widget de Próximos Cumpleaños con Enlace al Calendario (TAREA-P2-06C) */}
          <div className="bg-slate-900/95 rounded-xl border border-slate-800 p-5 flex flex-col md:flex-row md:items-center justify-between gap-4">
            <div className="flex items-center gap-3">
              <div className="p-2.5 rounded-xl bg-amber-500/15 border border-amber-500/30 text-amber-300">
                <Cake size={18} />
              </div>
              <div>
                <h2 className="text-sm font-bold text-slate-100">
                  Próximos Cumpleaños del Club (30 días)
                </h2>
                <p className="text-xs text-slate-400">
                  {upcomingBirthdays.length === 0
                    ? 'No hay cumpleaños registrados para los próximos 30 días.'
                    : `${upcomingBirthdays.length} celebración(es) próxima(s) agendada(s) en el calendario.`}
                </p>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              {upcomingBirthdays.map((b) => (
                <Link
                  key={b.usuarioId}
                  to="/admin/calendar"
                  className="inline-flex items-center gap-2 px-3 py-1.5 rounded-xl bg-slate-950 border border-slate-800 hover:border-amber-500/40 text-xs transition-colors"
                >
                  <span className="font-semibold text-slate-100">{b.nombreCompleto}</span>
                  <span className="px-2 py-0.5 rounded-full bg-amber-500/15 text-amber-300 font-bold text-[10px]">
                    {b.diasFaltantes === 0
                      ? '¡HOY!'
                      : b.diasFaltantes === 1
                        ? 'MAÑANA'
                        : `${b.diasFaltantes} DÍAS`}
                  </span>
                </Link>
              ))}
              <Link
                to="/admin/calendar"
                className="inline-flex items-center gap-1 px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 text-xs font-semibold text-blue-300 transition-colors"
              >
                Ver calendario <ArrowRight size={12} />
              </Link>
            </div>
          </div>

          {/* Banda de Analítica Financiera y Operativa (Microservicio 2 :5102) */}
          <div className="bg-slate-900/95 rounded-xl border border-slate-800 p-5">
            <div className="flex flex-wrap items-center justify-between gap-3 pb-4 mb-4 border-b border-slate-800">
              <div className="flex items-center gap-2.5">
                <div className="p-2 rounded-lg bg-emerald-500/15 border border-emerald-500/30 text-emerald-400">
                  <Server size={18} aria-hidden="true" />
                </div>
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="text-sm font-bold text-slate-100">
                      Analítica Financiera y Operativa
                    </h2>
                    <span
                      className={`px-2 py-0.5 text-[10px] font-bold rounded border ${
                        ms2Report
                          ? 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30'
                          : 'bg-amber-500/15 text-amber-300 border-amber-500/30'
                      }`}
                    >
                      {ms2Report
                        ? 'Sincronizado'
                        : ms2Loading
                          ? 'Consultando analítica...'
                          : 'Sin conexión con la analítica'}
                    </span>
                  </div>
                  <p className="text-xs text-slate-400">
                    Proyección de cierre mensual, eficiencia de cobranza y asistencia deportiva calculadas con datos reales del club
                  </p>
                </div>
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
              <div className="p-4 rounded-xl bg-slate-950/80 border border-slate-800/90">
                <span className="text-xs text-slate-400 flex items-center gap-1.5">
                  <TrendingUp size={14} aria-hidden="true" className="text-blue-400" /> Proyección Cierre Mensual
                </span>
                <p className="text-xl font-bold text-slate-100 mt-1">
                  {ms2Report
                    ? copFormatter.format(ms2Report.financialSummary.projectedMonthlyRevenue)
                    : 'Sin datos'}
                </p>
              </div>
              <div className="p-4 rounded-xl bg-slate-950/80 border border-slate-800/90">
                <span className="text-xs text-slate-400 flex items-center gap-1.5">
                  <CheckCircle2 size={14} aria-hidden="true" className="text-emerald-400" /> Eficiencia de Cobranza
                </span>
                <p className="text-xl font-bold text-emerald-400 mt-1">
                  {ms2Report ? `${ms2Report.financialSummary.collectionEfficiencyPct}%` : 'Sin datos'}
                </p>
              </div>
              <div className="p-4 rounded-xl bg-slate-950/80 border border-slate-800/90">
                <span className="text-xs text-slate-400 flex items-center gap-1.5">
                  <Users size={14} aria-hidden="true" className="text-blue-400" /> Asistencia Deportiva Promedio
                </span>
                <p className="text-xl font-bold text-slate-100 mt-1">
                  {ms2Report ? `${ms2Report.sportsOperations.averageAttendancePct}%` : 'Sin datos'}
                </p>
              </div>
            </div>
          </div>

          {/* Gráficas Recharts Sobrias */}
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
            <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-6 lg:col-span-2">
              <div className="flex flex-wrap items-center justify-between gap-3 mb-4">
                <div>
                  <h2 className="text-base font-bold text-slate-100">
                    Ingresos por mes
                  </h2>
                  <p className="text-xs text-slate-400">
                    {revenueWindow === '12M'
                      ? `Últimos 12 meses en Pesos Colombianos (COP) · Total anual: ${copFormatter.format(ingresosAnualesCOP)}`
                      : `Últimos 6 meses en Pesos Colombianos (COP) · Total 6M: ${copFormatter.format(ingresosPeriodoCOP)} · Total anual (12M): ${copFormatter.format(ingresosAnualesCOP)}`}
                  </p>
                </div>
                <div className="inline-flex rounded-lg bg-slate-950 border border-slate-800 p-1 text-xs">
                  <button
                    type="button"
                    aria-pressed={revenueWindow === '12M'}
                    onClick={() => setRevenueWindow('12M')}
                    className={`px-3 py-1 rounded-md font-semibold transition-colors ${
                      revenueWindow === '12M'
                        ? 'bg-blue-600 text-white'
                        : 'text-slate-400 hover:text-slate-200'
                    }`}
                  >
                    12 Meses
                  </button>
                  <button
                    type="button"
                    aria-pressed={revenueWindow === '6M'}
                    onClick={() => setRevenueWindow('6M')}
                    className={`px-3 py-1 rounded-md font-semibold transition-colors ${
                      revenueWindow === '6M'
                        ? 'bg-blue-600 text-white'
                        : 'text-slate-400 hover:text-slate-200'
                    }`}
                  >
                    6 Meses
                  </button>
                </div>
              </div>
              {!hasApprovedRevenue ? (
                <div
                  data-testid="revenue-empty-state"
                  className="rounded-xl border border-slate-800 bg-slate-950/80 px-5 py-8 text-center"
                >
                  <DollarSign size={24} aria-hidden="true" className="mx-auto text-slate-500 mb-2" />
                  <p className="text-sm font-semibold text-slate-100">
                    No hay pagos aprobados en este periodo
                  </p>
                  <p className="text-xs text-slate-400 mt-1">
                    Los últimos {revenueWindow === '12M' ? '12' : '6'} meses registran{' '}
                    {copFormatter.format(0)} en pagos aprobados.
                  </p>
                  {ingresosData.length > 0 && (
                    <ul
                      role="list"
                      aria-label="Meses sin ingresos aprobados"
                      className="mt-4 flex flex-wrap justify-center gap-2 text-[11px] text-slate-400"
                    >
                      {ingresosData.map((item) => (
                        <li
                          key={item.key}
                          className="rounded-lg border border-slate-800 bg-slate-900 px-2.5 py-1"
                        >
                          <span className="font-semibold text-slate-300">{item.mes}</span>:{' '}
                          {copFormatter.format(item.total)}
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
              ) : (
                <>
                  <div className="h-72">
                    <ResponsiveContainer width="100%" height="100%">
                      <BarChart
                        data={ingresosData}
                        margin={{ top: 8, right: 8, left: 8, bottom: 0 }}
                        barCategoryGap="24%"
                      >
                        <CartesianGrid vertical={false} stroke={GRID_COLOR} />
                        <XAxis
                          dataKey="mes"
                          interval={0}
                          tickLine={false}
                          axisLine={{ stroke: GRID_COLOR }}
                          tick={{ fill: AXIS_TEXT, fontSize: 12 }}
                        />
                        <YAxis
                          domain={[0, 'auto']}
                          tickLine={false}
                          axisLine={false}
                          width={60}
                          tick={{ fill: AXIS_TEXT, fontSize: 12 }}
                          tickFormatter={(v) => `$${copCompact.format(Number(v))}`}
                        />
                        <Tooltip
                          {...tooltipStyle}
                          formatter={(v) => [copFormatter.format(Number(v)), 'Ingresos']}
                        />
                        <Bar dataKey="total" fill={SERIES_COLOR} radius={[6, 6, 0, 0]} maxBarSize={48} />
                      </BarChart>
                    </ResponsiveContainer>
                  </div>
                  <ul
                    role="list"
                    aria-label="Detalle mensual de ingresos aprobados"
                    className="sr-only"
                  >
                    {ingresosData.map((item) => (
                      <li key={item.key}>
                        {item.mes}: {copFormatter.format(item.total)}
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </div>

            <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-6">
              <h2 className="text-base font-bold text-slate-100">Distribución de Membresías</h2>
              <p className="text-xs text-slate-400 mb-4">Estado actual del padrón de socios</p>
              <div className="h-64">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart
                    data={membresiasData}
                    layout="vertical"
                    margin={{ top: 0, right: 40, left: 8, bottom: 0 }}
                    barCategoryGap="25%"
                  >
                    <CartesianGrid horizontal={false} stroke={GRID_COLOR} />
                    <XAxis
                      type="number"
                      allowDecimals={false}
                      tickLine={false}
                      axisLine={false}
                      tick={{ fill: AXIS_TEXT, fontSize: 12 }}
                    />
                    <YAxis
                      type="category"
                      dataKey="estado"
                      tickLine={false}
                      axisLine={false}
                      width={96}
                      tick={{ fill: '#cbd5e1', fontSize: 12 }}
                    />
                    <Tooltip {...tooltipStyle} formatter={(v) => [v, 'Membresías']} />
                    <Bar dataKey="cantidad" radius={[0, 6, 6, 0]} maxBarSize={26}>
                      {membresiasData.map((d) => (
                        <Cell key={d.estado} fill={d.color} />
                      ))}
                      <LabelList
                        dataKey="cantidad"
                        position="right"
                        fill="#e2e8f0"
                        fontSize={12}
                        fontWeight={600}
                      />
                    </Bar>
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>

            <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-6">
              <h2 className="text-base font-bold text-slate-100">Altas de Usuarios por Mes</h2>
              <p className="text-xs text-slate-400 mb-4">Crecimiento orgánico en los últimos 6 meses</p>
              <div className="h-64">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart
                    data={usuariosData}
                    margin={{ top: 8, right: 8, left: 0, bottom: 0 }}
                    barCategoryGap="30%"
                  >
                    <CartesianGrid vertical={false} stroke={GRID_COLOR} />
                    <XAxis
                      dataKey="mes"
                      tickLine={false}
                      axisLine={{ stroke: GRID_COLOR }}
                      tick={{ fill: AXIS_TEXT, fontSize: 12 }}
                    />
                    <YAxis
                      allowDecimals={false}
                      tickLine={false}
                      axisLine={false}
                      width={32}
                      tick={{ fill: AXIS_TEXT, fontSize: 12 }}
                    />
                    <Tooltip {...tooltipStyle} formatter={(v) => [v, 'Usuarios nuevos']} />
                    <Bar dataKey="cantidad" fill={SERIES_COLOR} radius={[6, 6, 0, 0]} maxBarSize={40} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>

          {/* Exportación Consolidada QuestPDF */}
          <div className="bg-slate-900/90 rounded-xl border border-slate-800 p-6 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
            <div>
              <h2 className="text-base font-bold text-slate-100">
                Exportación Oficial de Reportes (QuestPDF)
              </h2>
              <p className="text-xs text-slate-400 mt-1">
                Genera documentos ejecutivos auditables en formato PDF directamente desde el motor .NET Core.
              </p>
            </div>

            <div className="flex flex-wrap gap-3">
              <button
                onClick={() => handleDownloadReport('members')}
                className="bg-slate-800 hover:bg-slate-700 text-slate-100 border border-slate-700 px-4 py-2.5 rounded-xl text-xs font-semibold transition-colors flex items-center gap-2"
              >
                <FileDown size={16} className="text-blue-400" /> Reporte de Miembros (PDF)
              </button>

              <button
                onClick={() => handleDownloadReport('payments')}
                className="bg-blue-600 hover:bg-blue-700 text-white px-4 py-2.5 rounded-xl text-xs font-semibold transition-colors flex items-center gap-2 shadow-sm"
              >
                <FileDown size={16} /> Reporte Financiero (PDF)
              </button>
            </div>
          </div>
        </>
      )}
    </div>
  );
}
