import { apiClient } from './apiClient';
import { AttendanceBillingAuditItem, SettleMonthlyAttendanceDto } from '../../models';

export const attendanceBillingService = {
  getMonthlyAudit: async (params?: {
    year?: number;
    month?: number;
    search?: string;
    categoria?: string;
    usuarioId?: number;
  }): Promise<AttendanceBillingAuditItem[]> => {
    const query: Record<string, string | number> = {};
    if (params?.year) query.year = params.year;
    if (params?.month) query.month = params.month;
    if (params?.search?.trim()) query.search = params.search.trim();
    if (params?.categoria && params.categoria !== 'ALL') query.categoria = params.categoria;
    if (params?.usuarioId) query.usuarioId = params.usuarioId;

    const response = await apiClient.get<AttendanceBillingAuditItem[]>('/api/attendance-billing', {
      params: query,
    });
    return response.data;
  },

  settleMonthlyBilling: async (
    dto: SettleMonthlyAttendanceDto
  ): Promise<AttendanceBillingAuditItem> => {
    const response = await apiClient.post<AttendanceBillingAuditItem>(
      '/api/attendance-billing/settle',
      dto
    );
    return response.data;
  },
};
