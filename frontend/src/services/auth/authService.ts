import { apiClient } from '../api/apiClient';
import { LoginResponse } from '../../models';
import { setStoredCsrfToken } from '../../utils/csrfTokenManager';

export const authService = {
  login: async (correo: string, contrasena: string): Promise<LoginResponse> => {
    const response = await apiClient.post<LoginResponse>('/api/auth/login', { correo, contrasena });
    if (response.data?.csrfToken) {
      setStoredCsrfToken(response.data.csrfToken);
    }
    return response.data;
  },

  /** Alarga la sesión abierta. Quien la pide decide cómo avisar si falla. */
  renew: async (): Promise<LoginResponse> => {
    const response = await apiClient.post<LoginResponse>('/api/auth/renew', undefined, {
      timeout: 15_000,
      silentErrors: true,
    });
    return response.data;
  },

  forgotPassword: async (correo: string): Promise<void> => {
    await apiClient.post('/api/auth/forgot-password', { correo });
  },

  resetPassword: async (correo: string, pin: string, nuevaContrasena: string): Promise<void> => {
    await apiClient.post('/api/auth/reset-password', { correo, pin, nuevaContrasena });
  },
};
