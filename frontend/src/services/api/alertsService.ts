import { apiClient } from './apiClient';
import { AlertsPanelResponse } from '../../models';

export const alertsService = {
  getMyAlertsPanel: async (): Promise<AlertsPanelResponse> => {
    const response = await apiClient.get<AlertsPanelResponse>('/api/alerts');
    return response.data;
  },
};
