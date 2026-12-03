import { ZodError } from 'zod';
import { verifyJwtToken, resolveJwtSecret } from '../microservicio1/microservicio.js';
import type { JwtClaims } from '../microservicio1/validator.js';
import {
  BadRequestError,
  ForbiddenError,
  UnauthorizedError,
  UpstreamServiceError,
} from '../microservicio1/httpSecurity.js';
import {
  ReportAggregateRequestSchema,
  KpiQuerySchema,
  type ReportAggregateRequest,
  type KpiQueryInput,
} from './validator.js';

// Verifica el secreto JWT al arrancar el microservicio (en producción exige JWT_SECRET propio).
resolveJwtSecret();

const CORE_API_URL = (process.env.CORE_API_URL || 'http://localhost:5000').replace(/\/+$/, '');
const ALLOWED_REPORT_ROLES: Array<'SUPERADMIN' | 'ADMIN' | 'CONTADOR'> = ['SUPERADMIN', 'ADMIN', 'CONTADOR'];
const COLOMBIA_UTC_OFFSET_MS = 5 * 60 * 60 * 1000;

interface CoreMonthlyRevenueItem {
  anio: number;
  mes: number;
  totalCOP: number;
}

interface CoreMetricsSnapshot {
  miembrosActivos: number;
  membresiasVencidas: number;
  membresiasPendientes: number;
  ingresosTotalesAprobados: number;
  pagosPendientesRevision: number;
  montoPendienteRevision: number;
  pagosRechazados: number;
  entrenamientosProgramados: number;
  competenciasActivas: number;
  tasaAsistenciaPromedio: number;
  ingresosPorMes: CoreMonthlyRevenueItem[];
}

export interface ResolvedDateBounds {
  startDate?: string;
  endDate?: string;
}

function formatDateYmd(date: Date): string {
  const year = date.getUTCFullYear();
  const month = String(date.getUTCMonth() + 1).padStart(2, '0');
  const day = String(date.getUTCDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

/**
 * Resuelve la fecha actual en Colombia (UTC-5) como objeto Date cuyas componentes UTC corresponden al calendario local.
 */
function getColombiaNowCalendar(referenceNow: Date = new Date()): Date {
  return new Date(referenceNow.getTime() - COLOMBIA_UTC_OFFSET_MS);
}

/**
 * Traduce dateRange (startDate, endDate y periodPreset) a límites concretos YYYY-MM-DD en hora de Colombia.
 */
export function resolveDateRangeBounds(
  dateRange: ReportAggregateRequest['dateRange'],
  referenceNow: Date = new Date()
): ResolvedDateBounds {
  if (dateRange.startDate || dateRange.endDate) {
    return {
      startDate: dateRange.startDate?.slice(0, 10),
      endDate: dateRange.endDate?.slice(0, 10),
    };
  }

  const todayCol = getColombiaNowCalendar(referenceNow);
  const year = todayCol.getUTCFullYear();
  const month = todayCol.getUTCMonth(); // 0-11
  const todayStr = formatDateYmd(todayCol);

  switch (dateRange.periodPreset) {
    case 'CURRENT_MONTH':
      return {
        startDate: formatDateYmd(new Date(Date.UTC(year, month, 1))),
        endDate: todayStr,
      };
    case 'LAST_QUARTER':
      return {
        startDate: formatDateYmd(new Date(Date.UTC(year, month - 2, 1))),
        endDate: todayStr,
      };
    case 'YEAR_TO_DATE':
      return {
        startDate: `${year}-01-01`,
        endDate: todayStr,
      };
    case 'ALL_TIME':
    default:
      return {};
  }
}

/**
 * Valida que la petición incluya un JWT firmado con HS256, vigente y con rol ADMIN o CONTADOR.
 */
export function requireAuthorizedSession(authToken?: string): { token: string; claims: JwtClaims } {
  const raw = authToken?.trim() ?? '';
  const token = raw.toLowerCase().startsWith('bearer ') ? raw.slice(7).trim() : raw;
  if (!token) {
    throw new UnauthorizedError('Se requiere una sesión autenticada (Bearer token) para consultar reportes.');
  }

  let verification;
  try {
    verification = verifyJwtToken({
      token,
      requiredRoles: ALLOWED_REPORT_ROLES,
      validateSignature: true,
    });
  } catch (error) {
    if (error instanceof ZodError) {
      throw new UnauthorizedError('El token JWT de sesión no tiene un formato válido.');
    }
    throw error;
  }

  if (!verification.signatureVerified || verification.expired || !verification.claims) {
    throw new UnauthorizedError(verification.reason || 'Token de sesión inválido o expirado.');
  }

  if (!verification.roleAuthorized) {
    throw new ForbiddenError(
      verification.reason || 'Solo los roles ADMIN y CONTADOR pueden consultar reportes analíticos.'
    );
  }

  return { token, claims: verification.claims };
}

async function fetchCoreMetrics(
  token: string,
  bounds: ResolvedDateBounds = {},
  supportClubId?: number
): Promise<CoreMetricsSnapshot> {
  const url = new URL(`${CORE_API_URL}/api/dashboard/metrics`);
  if (bounds.startDate) url.searchParams.set('startDate', bounds.startDate);
  if (bounds.endDate) url.searchParams.set('endDate', bounds.endDate);

  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), 2000);

  const headers: Record<string, string> = {
    Accept: 'application/json',
    Authorization: `Bearer ${token}`,
  };
  if (supportClubId !== undefined && Number.isInteger(supportClubId) && supportClubId > 0) {
    headers['X-Sportify-Club-Id'] = String(supportClubId);
  }

  let res: Response;
  try {
    res = await fetch(url.toString(), {
      headers,
      signal: controller.signal,
    });
  } catch {
    clearTimeout(timeout);
    throw new UpstreamServiceError(
      'No fue posible conectar con la API principal de Sportify para obtener datos reales.',
      503
    );
  } finally {
    clearTimeout(timeout);
  }

  if (res.status === 401) {
    throw new UnauthorizedError('La sesión fue rechazada por la API principal de Sportify.');
  }
  if (res.status === 403) {
    throw new ForbiddenError('La sesión no tiene permisos para consultar métricas financieras en la API principal.');
  }
  if (res.status === 400) {
    throw new BadRequestError('La API principal rechazó los parámetros de fecha enviados.');
  }
  if (!res.ok) {
    throw new UpstreamServiceError(
      `La API principal devolvió HTTP ${res.status} al consultar métricas reales.`,
      502
    );
  }

  let data: Partial<CoreMetricsSnapshot>;
  try {
    data = (await res.json()) as Partial<CoreMetricsSnapshot>;
  } catch {
    throw new UpstreamServiceError(
      'La API principal devolvió una respuesta ilegible al consultar métricas reales.',
      502
    );
  }

  const ingresosPorMes: CoreMonthlyRevenueItem[] = Array.isArray(data.ingresosPorMes)
    ? data.ingresosPorMes
        .filter((item) => item && typeof item.anio === 'number' && typeof item.mes === 'number')
        .map((item) => ({
          anio: Number(item.anio),
          mes: Number(item.mes),
          totalCOP: Number(item.totalCOP ?? 0),
        }))
    : [];

  return {
    miembrosActivos: Number(data.miembrosActivos ?? 0),
    membresiasVencidas: Number(data.membresiasVencidas ?? 0),
    membresiasPendientes: Number(data.membresiasPendientes ?? 0),
    ingresosTotalesAprobados: Number(data.ingresosTotalesAprobados ?? 0),
    pagosPendientesRevision: Number(data.pagosPendientesRevision ?? 0),
    montoPendienteRevision: Number(data.montoPendienteRevision ?? 0),
    pagosRechazados: Number(data.pagosRechazados ?? 0),
    entrenamientosProgramados: Number(data.entrenamientosProgramados ?? 0),
    competenciasActivas: Number(data.competenciasActivas ?? 0),
    tasaAsistenciaPromedio: Number(data.tasaAsistenciaPromedio ?? 0),
    ingresosPorMes,
  };
}

function formatYearMonth(anio: number, mes: number): string {
  return `${anio}-${String(mes).padStart(2, '0')}`;
}

function matchesDateBounds(fechaPago: string | undefined, bounds: ResolvedDateBounds): boolean {
  if (!bounds.startDate && !bounds.endDate) return true;
  if (!fechaPago) return false;
  const ymd = fechaPago.trim().slice(0, 10);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(ymd)) return false;
  if (bounds.startDate && ymd < bounds.startDate) return false;
  if (bounds.endDate && ymd > bounds.endDate) return false;
  return true;
}

/**
 * Procesa y agrega métricas financieras, de membresías y asistencias reales desde la API Core.
 */
export async function processAnalyticalAggregation(
  rawInput: unknown,
  authToken?: string,
  referenceNow: Date = new Date(),
  supportClubId?: number
) {
  const { token, claims } = requireAuthorizedSession(authToken);
  const effectiveSupportClubId = claims.role === 'SUPERADMIN' ? supportClubId : undefined;
  const input: ReportAggregateRequest = ReportAggregateRequestSchema.parse(rawInput ?? {});
  const effectiveBounds = resolveDateRangeBounds(input.dateRange, referenceNow);
  const snapshot = await fetchCoreMetrics(token, effectiveBounds, effectiveSupportClubId);

  let approvedTotal = snapshot.ingresosTotalesAprobados;
  let pendingCount = snapshot.pagosPendientesRevision;
  let pendingAmount = snapshot.montoPendienteRevision;
  let rejectedCount = snapshot.pagosRechazados;
  const averageAttendance = Number((snapshot.tasaAsistenciaPromedio ?? 0).toFixed(1));

  let monthlySeries = snapshot.ingresosPorMes.map((item) => ({
    mes: formatYearMonth(item.anio, item.mes),
    recaudado: item.totalCOP,
    proyectado: item.totalCOP,
    asistencia: Math.round(averageAttendance),
  }));

  if (input.rawPayments && input.rawPayments.length > 0) {
    const filteredPayments = input.rawPayments.filter((p) => {
      const aboveMin = p.monto >= input.financialRange.minAmount;
      const belowMax =
        input.financialRange.maxAmount === undefined ||
        p.monto <= input.financialRange.maxAmount;
      const matchesStatus =
        input.financialRange.paymentStatus === 'ALL' ||
        p.estado.toUpperCase() === input.financialRange.paymentStatus;
      const matchesMembership =
        !input.membershipFilter.membershipIds ||
        input.membershipFilter.membershipIds.length === 0 ||
        input.membershipFilter.membershipIds.includes(p.membresiaId);
      const matchesDate = matchesDateBounds(p.fechaPago, effectiveBounds);

      return aboveMin && belowMax && matchesStatus && matchesMembership && matchesDate;
    });

    const approvedPayments = filteredPayments.filter((p) => p.estado.toUpperCase() === 'APROBADO');
    const pendingPayments = filteredPayments.filter((p) => p.estado.toUpperCase() === 'PENDIENTE');
    const rejectedPayments = filteredPayments.filter((p) => p.estado.toUpperCase() === 'RECHAZADO');

    approvedTotal = approvedPayments.reduce((acc, cur) => acc + cur.monto, 0);
    pendingCount = pendingPayments.length;
    pendingAmount = pendingPayments.reduce((acc, cur) => acc + cur.monto, 0);
    rejectedCount = rejectedPayments.length;

    const groupedByMonth = new Map<string, number>();
    for (const p of approvedPayments) {
      if (p.fechaPago && /^\d{4}-\d{2}/.test(p.fechaPago.trim())) {
        const ym = p.fechaPago.trim().slice(0, 7);
        groupedByMonth.set(ym, (groupedByMonth.get(ym) ?? 0) + p.monto);
      }
    }
    if (groupedByMonth.size > 0) {
      monthlySeries = [...groupedByMonth.entries()]
        .sort(([a], [b]) => a.localeCompare(b))
        .map(([mes, total]) => ({
          mes,
          recaudado: total,
          proyectado: total,
          asistencia: Math.round(averageAttendance),
        }));
    } else if (effectiveBounds.startDate || effectiveBounds.endDate) {
      monthlySeries = [];
    }
  }

  const totalMemberships =
    snapshot.miembrosActivos +
    snapshot.membresiasVencidas +
    snapshot.membresiasPendientes;

  // Protección contra división 0/0 (VID2-RNF-005): retorna 0 cuando no existen registros
  const retentionRate =
    totalMemberships > 0
      ? Number(((snapshot.miembrosActivos / totalMemberships) * 100).toFixed(1))
      : 0;

  const projectedMonthlyRevenue = Math.round(approvedTotal + pendingAmount);
  const totalEvaluatedRevenue = approvedTotal + pendingAmount;

  return {
    reportId: `RPT-${Date.now()}`,
    generatedAt: new Date().toISOString(),
    dataSource: 'CORE_API_LIVE' as const,
    requestedByRole: claims.role,
    clubIdScope: claims.role === 'SUPERADMIN' ? (effectiveSupportClubId ?? null) : (claims.clubId ?? null),
    filtersApplied: {
      dateRange: {
        ...input.dateRange,
        ...(effectiveBounds.startDate ? { startDate: effectiveBounds.startDate } : {}),
        ...(effectiveBounds.endDate ? { endDate: effectiveBounds.endDate } : {}),
      },
      financialRange: input.financialRange,
      membershipFilter: input.membershipFilter,
      format: input.exportParams.format,
    },
    financialSummary: {
      currency: input.financialRange.currency,
      approvedRevenue: approvedTotal,
      pendingPaymentsCount: pendingCount,
      rejectedPaymentsCount: rejectedCount,
      estimatedPendingRevenue: pendingAmount,
      projectedMonthlyRevenue,
      collectionEfficiencyPct:
        totalEvaluatedRevenue > 0
          ? Number(((approvedTotal / totalEvaluatedRevenue) * 100).toFixed(1))
          : 0,
    },
    membershipSummary: {
      totalMemberships,
      activeCount: snapshot.miembrosActivos,
      expiredCount: snapshot.membresiasVencidas,
      pendingCount: snapshot.membresiasPendientes,
      retentionRatePct: retentionRate,
    },
    sportsOperations: {
      scheduledTrainings: snapshot.entrenamientosProgramados,
      activeCompetitions: snapshot.competenciasActivas,
      averageAttendancePct: averageAttendance,
    },
    monthlySeries: input.exportParams.includeBreakdown ? monthlySeries : [],
    questPdfMetadata: {
      documentTitle: 'Informe Ejecutivo Analítico - Sportify Club Manager ERP',
      issuer: 'Microservicio 2 (Async Reporting Processor)',
      readyForQuestPdf: true,
    },
  };
}

function computeRealIncomeMoM(series: CoreMonthlyRevenueItem[]): string {
  if (series.length < 2) return 'N/A';
  const previous = series[series.length - 2].totalCOP;
  const current = series[series.length - 1].totalCOP;
  if (previous <= 0) return 'N/A';
  const pct = ((current - previous) / previous) * 100;
  const sign = pct > 0 ? '+' : '';
  return `${sign}${pct.toFixed(1)}%`;
}

/**
 * Calcula los indicadores clave de rendimiento (KPIs) ejecutivos en tiempo real desde la API Core.
 */
export async function computeExecutiveKpis(
  rawQuery: unknown,
  authToken?: string,
  supportClubId?: number
) {
  const { token, claims } = requireAuthorizedSession(authToken);
  const effectiveSupportClubId = claims.role === 'SUPERADMIN' ? supportClubId : undefined;
  const query: KpiQueryInput = KpiQuerySchema.parse(rawQuery ?? {});
  const snapshot = await fetchCoreMetrics(token, {}, effectiveSupportClubId);

  const totalMembers =
    snapshot.miembrosActivos +
    snapshot.membresiasVencidas +
    snapshot.membresiasPendientes;
  const retentionRate =
    totalMembers > 0
      ? Number(((snapshot.miembrosActivos / totalMembers) * 100).toFixed(1))
      : 0;

  const arpu =
    snapshot.miembrosActivos > 0
      ? Math.round(snapshot.ingresosTotalesAprobados / snapshot.miembrosActivos)
      : 0;

  return {
    service: 'microservicio2-analytical-reports',
    source: 'CORE_API_LIVE' as const,
    roleContext: claims.role,
    clubIdScope: claims.role === 'SUPERADMIN' ? (effectiveSupportClubId ?? null) : (claims.clubId ?? null),
    currency: query.currency,
    generatedAt: new Date().toISOString(),
    kpis: {
      ingresosAprobados: snapshot.ingresosTotalesAprobados,
      ingresoPromedioPorMiembro: arpu,
      tasaRetencionMiembros: retentionRate,
      tasaAsistenciaDeportiva: Number((snapshot.tasaAsistenciaPromedio ?? 0).toFixed(1)),
      pagosEnColaAuditoria: snapshot.pagosPendientesRevision,
      indiceSaludFinanciera:
        snapshot.pagosPendientesRevision <= 3 ? 'OPTIMO' : 'ATENCION_REQUERIDA',
    },
    trends: query.includeTrends
      ? {
          ingresosMoM: computeRealIncomeMoM(snapshot.ingresosPorMes),
          retencionMoM: 'N/A',
          asistenciaMoM: 'N/A',
        }
      : undefined,
  };
}

export function getReportingHealth() {
  return {
    service: 'microservicio2-analytical-reporting',
    status: 'Healthy',
    port: Number(process.env.MS2_PORT || 5102),
    uptimeSeconds: Math.floor(process.uptime()),
    engine: 'Zod + Async Aggregator v2.0',
    timestamp: new Date().toISOString(),
  };
}
