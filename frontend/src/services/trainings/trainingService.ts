import { apiClient } from '../api/apiClient';
import {
  Training,
  TrainingFormOptions,
  AttendanceMember,
  AttendanceStatus,
  MemberMonthlyAttendanceSummary,
} from '../../models';

export interface AttendanceFilterParams {
  categorias?: string;
  edad?: number;
}

export interface MonthlyAttendanceSearchParams {
  year?: number;
  month?: number;
  search?: string;
  categoria?: string;
  usuarioId?: number;
}

export const trainingService = {
  getAll: async (params?: {
    year?: number;
    month?: number;
    categoria?: string;
  }): Promise<Training[]> => {
    const cleanParams: Record<string, string | number> = {};
    if (params?.year) cleanParams.year = params.year;
    if (params?.month) cleanParams.month = params.month;
    if (params?.categoria && params.categoria !== 'ALL') cleanParams.categoria = params.categoria;

    const response = await apiClient.get(
      '/api/trainings',
      Object.keys(cleanParams).length > 0 ? { params: cleanParams } : undefined
    );
    return response.data;
  },

  /** Sedes activas, entrenadores y categorías que se pueden elegir en el formulario (solo ADMIN y ENTRENADOR). */
  getFormOptions: async (): Promise<TrainingFormOptions> => {
    const response = await apiClient.get('/api/trainings/form-options');
    return response.data;
  },

  create: async (data: Partial<Training>): Promise<Training> => {
    const response = await apiClient.post('/api/trainings', data);
    return response.data;
  },

  update: async (id: number, data: Partial<Training>): Promise<Training> => {
    const response = await apiClient.put(`/api/trainings/${id}`, data);
    return response.data;
  },

  delete: async (id: number): Promise<void> => {
    await apiClient.delete(`/api/trainings/${id}`);
  },

  closeTraining: async (id: number): Promise<Training> => {
    const response = await apiClient.patch(`/api/trainings/${id}/close`);
    return response.data;
  },

  getAttendance: async (
    id: number,
    filters?: AttendanceFilterParams
  ): Promise<AttendanceMember[]> => {
    const params: Record<string, string | number> = {};
    if (filters?.categorias?.trim()) params.categorias = filters.categorias.trim();
    if (filters?.edad && filters.edad > 0) params.edad = filters.edad;

    const response = await apiClient.get(
      `/api/trainings/${id}/attendance`,
      Object.keys(params).length > 0 ? { params } : undefined
    );
    return response.data;
  },

  downloadAttendancePdf: async (
    id: number,
    filters?: AttendanceFilterParams
  ): Promise<void> => {
    const params: Record<string, string | number> = {};
    if (filters?.categorias?.trim()) params.categorias = filters.categorias.trim();
    if (filters?.edad && filters.edad > 0) params.edad = filters.edad;

    const response = await apiClient.get(`/api/trainings/${id}/attendance/pdf`, {
      params: Object.keys(params).length > 0 ? params : undefined,
      responseType: 'blob',
    });

    const suffix = filters?.categorias?.trim()
      ? filters.categorias.trim().replace(/,/g, '_').toLowerCase()
      : 'completa';
    const url = window.URL.createObjectURL(
      new Blob([response.data], { type: 'application/pdf' })
    );
    const link = document.createElement('a');
    link.href = url;
    link.setAttribute('download', `planilla_asistencia_${id}_${suffix}.pdf`);
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.URL.revokeObjectURL(url);
  },

  searchMonthlyAttendanceSummary: async (
    params: MonthlyAttendanceSearchParams
  ): Promise<MemberMonthlyAttendanceSummary[]> => {
    const query: Record<string, string | number> = {};
    if (params.year) query.year = params.year;
    if (params.month) query.month = params.month;
    if (params.search?.trim()) query.search = params.search.trim();
    if (params.categoria && params.categoria !== 'ALL') query.categoria = params.categoria;
    if (params.usuarioId) query.usuarioId = params.usuarioId;

    const response = await apiClient.get<MemberMonthlyAttendanceSummary[]>(
      '/api/trainings/attendance-summary',
      { params: query }
    );
    return response.data;
  },

  markAttendance: async (
    id: number,
    usuarioId: number,
    estado: AttendanceStatus = 'PRESENTE',
    observaciones?: string
  ): Promise<void> => {
    await apiClient.post(`/api/trainings/${id}/attendance`, {
      usuarioId,
      estado,
      observaciones: observaciones?.trim() ? observaciones.trim() : null,
    });
  },
};
