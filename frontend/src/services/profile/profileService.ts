import { apiClient } from '../api/apiClient';
import { DocumentType, ThemePreference } from '../../models';
import { replaceSession } from '../../utils/sessionStore';

export const profileService = {
  getProfile: async () => {
    const response = await apiClient.get('/api/profile/me');
    return response.data;
  },

  changePassword: async (data: { currentPassword: string; newPassword: string }) => {
    const response = await apiClient.post('/api/profile/change-password', data);
    // Con la contraseña nueva la sesión anterior ya no se renueva: se sigue con la que llega
    if (response.data?.sesion) replaceSession(response.data.sesion);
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
