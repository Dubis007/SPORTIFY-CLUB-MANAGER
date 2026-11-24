import { apiClient, API_URL } from './apiClient';
import { PublicCarnetVerification, VirtualCarnet } from '../../models';
import { validateUploadFile } from '../../utils/fileValidation';

export const carnetService = {
  getMyCarnet: async (): Promise<VirtualCarnet> => {
    const response = await apiClient.get<VirtualCarnet>('/api/carnet/me');
    return response.data;
  },

  getUserCarnet: async (usuarioId: number): Promise<VirtualCarnet> => {
    const response = await apiClient.get<VirtualCarnet>(`/api/carnet/user/${usuarioId}`);
    return response.data;
  },

  uploadMyPhoto: async (file: File): Promise<VirtualCarnet> => {
    const check = validateUploadFile(file);
    if (!check.valid) throw new Error(check.error);

    const formData = new FormData();
    formData.append('archivo', file);
    const response = await apiClient.put<VirtualCarnet>('/api/carnet/me/photo', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });
    return response.data;
  },

  uploadUserPhoto: async (usuarioId: number, file: File): Promise<VirtualCarnet> => {
    const check = validateUploadFile(file);
    if (!check.valid) throw new Error(check.error);

    const formData = new FormData();
    formData.append('archivo', file);
    const response = await apiClient.put<VirtualCarnet>(
      `/api/carnet/user/${usuarioId}/photo`,
      formData,
      {
        headers: { 'Content-Type': 'multipart/form-data' },
      }
    );
    return response.data;
  },

  verifyPublicQr: async (qrToken: string): Promise<PublicCarnetVerification> => {
    const response = await apiClient.get<PublicCarnetVerification>(
      `/api/carnet/verify/${encodeURIComponent(qrToken)}`
    );
    return response.data;
  },

  resolvePhotoUrl: (qrToken: string, tieneFoto?: boolean): string | null => {
    if (!tieneFoto || !qrToken) return null;
    const base = API_URL.replace(/\/+$/, '');
    return `${base}/api/carnet/verify/${encodeURIComponent(qrToken)}/photo`;
  },
};
