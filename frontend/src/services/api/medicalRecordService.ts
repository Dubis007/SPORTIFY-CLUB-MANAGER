import { apiClient } from './apiClient';
import { MedicalRecordDto, SaveMedicalRecordDto } from '../../models';

export const BLOOD_TYPES = ['O+', 'O-', 'A+', 'A-', 'B+', 'B-', 'AB+', 'AB-'] as const;

export const medicalRecordService = {
  getMyRecord: async (): Promise<MedicalRecordDto | null> => {
    try {
      const response = await apiClient.get<MedicalRecordDto>('/api/medical-records/me');
      return response.data;
    } catch (err: any) {
      if (err?.response?.status === 404) return null;
      throw err;
    }
  },

  getByUserId: async (usuarioId: number): Promise<MedicalRecordDto | null> => {
    try {
      const response = await apiClient.get<MedicalRecordDto>(`/api/medical-records/${usuarioId}`);
      return response.data;
    } catch (err: any) {
      if (err?.response?.status === 404) return null;
      throw err;
    }
  },

  upsertMyRecord: async (dto: SaveMedicalRecordDto): Promise<MedicalRecordDto> => {
    const response = await apiClient.put<MedicalRecordDto>('/api/medical-records/me', dto);
    return response.data;
  },

  upsertByUserId: async (
    usuarioId: number,
    dto: SaveMedicalRecordDto
  ): Promise<MedicalRecordDto> => {
    const response = await apiClient.put<MedicalRecordDto>(
      `/api/medical-records/${usuarioId}`,
      dto
    );
    return response.data;
  },
};
