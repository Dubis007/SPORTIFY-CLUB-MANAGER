import { apiClient } from './apiClient';
import { DashboardAlertType, DashboardAlertsDetail, DashboardStats } from '../../models';

export const dashboardService = {
  getStats: async (): Promise<DashboardStats> => {
    const response = await apiClient.get<DashboardStats>('/api/dashboard/stats');
    return response.data;
  },

  getAlertsDetail: async (tipo?: DashboardAlertType): Promise<DashboardAlertsDetail> => {
    const response = await apiClient.get<DashboardAlertsDetail>('/api/dashboard/alerts', {
      params: tipo ? { tipo } : undefined,
    });
    return response.data;
  },
};
