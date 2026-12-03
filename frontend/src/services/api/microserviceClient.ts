import axios from 'axios';
import { getStoredToken, readStoredSession } from '../../utils/sessionStore';
import { readSupportClub } from '../../utils/supportClubStore';

const metaEnv = (import.meta as unknown as { env?: Record<string, string> }).env;
const MS2_BASE_URL = (metaEnv?.VITE_MS2_REPORTS_URL || 'http://localhost:5102').replace(/\/+$/, '');

const getAuthHeaders = (): Record<string, string> | undefined => {
  const token = getStoredToken();
  if (!token) return undefined;
  const headers: Record<string, string> = { Authorization: `Bearer ${token}` };
  const currentUser = readStoredSession().user;
  if (currentUser && String(currentUser.rol).toUpperCase() === 'SUPERADMIN') {
    const supportClub = readSupportClub();
    if (supportClub) {
      headers['X-Sportify-Club-Id'] = String(supportClub.id);
    }
  }
  return headers;
};

export interface AnalyticalAggregateResponse {
  reportId: string;
  generatedAt: string;
  dataSource: 'CORE_API_LIVE' | 'ANALYTICAL_CACHE';
  financialSummary: {
    currency: string;
    approvedRevenue: number;
    pendingPaymentsCount: number;
    rejectedPaymentsCount: number;
    estimatedPendingRevenue: number;
    projectedMonthlyRevenue: number;
    collectionEfficiencyPct: number;
  };
  membershipSummary: {
    totalMemberships: number;
    activeCount: number;
    expiredCount: number;
    pendingCount: number;
    retentionRatePct: number;
  };
  sportsOperations: {
    scheduledTrainings: number;
    activeCompetitions: number;
    averageAttendancePct: number;
  };
  monthlySeries: Array<{
    mes: string;
    recaudado: number;
    proyectado: number;
    asistencia: number;
  }>;
  questPdfMetadata: {
    documentTitle: string;
    issuer: string;
    readyForQuestPdf: boolean;
  };
}

export interface ExecutiveKpiResponse {
  service: string;
  source: string;
  roleContext: string;
  currency: string;
  generatedAt: string;
  kpis: {
    ingresosAprobados: number;
    ingresoPromedioPorMiembro: number;
    tasaRetencionMiembros: number;
    tasaAsistenciaDeportiva: number;
    pagosEnColaAuditoria: number;
    indiceSaludFinanciera: 'OPTIMO' | 'ATENCION_REQUERIDA';
  };
  trends?: {
    ingresosMoM: string;
    retencionMoM: string;
    asistenciaMoM: string;
  };
}

export const microserviceClient = {
  /**
   * MS2 (:5102) - Obtiene agregación analítica financiera y operativa real usando la sesión JWT vigente.
   * Si MS2 no responde, rechaza la sesión o no entrega datos en vivo (`CORE_API_LIVE`), devuelve `null`.
   */
  async getAnalyticalAggregation(params?: {
    periodPreset?: 'CURRENT_MONTH' | 'LAST_QUARTER' | 'YEAR_TO_DATE' | 'ALL_TIME';
    paymentStatus?: 'ALL' | 'APROBADO' | 'PENDIENTE' | 'RECHAZADO';
    requestedByRole?: 'SUPERADMIN' | 'ADMIN' | 'CONTADOR' | 'ENTRENADOR' | 'MIEMBRO';
    rawPayments?: Array<{
      id: number;
      membresiaId: number;
      monto: number;
      estado: string;
      fechaPago?: string;
      concepto?: string;
    }>;
  }): Promise<AnalyticalAggregateResponse | null> {
    try {
      const response = await axios.post<AnalyticalAggregateResponse>(
        `${MS2_BASE_URL}/reports/aggregate`,
        {
          dateRange: { periodPreset: params?.periodPreset || 'ALL_TIME' },
          financialRange: {
            minAmount: 0,
            currency: 'COP',
            paymentStatus: params?.paymentStatus || 'ALL',
          },
          exportParams: {
            format: 'JSON',
            includeBreakdown: true,
            includeProjections: true,
            requestedByRole: params?.requestedByRole || 'ADMIN',
          },
          rawPayments: params?.rawPayments,
        },
        {
          headers: getAuthHeaders(),
          timeout: 3000,
        }
      );
      return response.data?.dataSource === 'CORE_API_LIVE' ? response.data : null;
    } catch {
      return null;
    }
  },

  /**
   * MS2 (:5102) - Obtiene KPIs ejecutivos reales usando la sesión JWT vigente.
   */
  async getExecutiveKpis(
    role: 'SUPERADMIN' | 'ADMIN' | 'CONTADOR' | 'ENTRENADOR' | 'MIEMBRO' = 'ADMIN'
  ): Promise<ExecutiveKpiResponse | null> {
    try {
      const response = await axios.get<ExecutiveKpiResponse>(`${MS2_BASE_URL}/reports/kpis`, {
        params: { role, currency: 'COP', includeTrends: true },
        headers: getAuthHeaders(),
        timeout: 2500,
      });
      return response.data;
    } catch {
      return null;
    }
  },
};
