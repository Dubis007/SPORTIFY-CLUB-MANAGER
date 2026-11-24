import { apiClient } from '../api/apiClient';
import { DocumentType, ThemePreference } from '../../models';

export const profileService = {
  getProfile: async () => {
    const response = await apiClient.get('/api/profile/me');
    return response.data;
  },

  changePassword: async (data: { currentPassword: string; newPassword: string }) => {
    const response = await apiClient.post('/api/profile/change-password', data);
    return response.data;
  },

  updateBirthDate: async (fechaNacimiento: string | null) => {
    const response = await apiClient.patch('/api/profile/birth-date', { fechaNacimiento });
    return response.data;
  },

  // "system" sigue el claro u oscuro del dispositivo
  updateThemePreference: async (preferenciaTema: ThemePreference) => {
    const response = await apiClient.patch('/api/profile/preferences', { preferenciaTema });
    return response.data;
  },

  updateDocument: async (tipoDocumento: DocumentType | string, numeroDocumento: string) => {
    const response = await apiClient.patch('/api/profile/document', {
      tipoDocumento,
      numeroDocumento,
    });
    return response.data;
  },
};
