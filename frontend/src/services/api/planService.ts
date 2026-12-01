import { apiClient } from './apiClient';

export interface PlanDto {
  id: number;
  nombre: string;
  descripcion: string;
  precioCOP: number;
  duracionDias: number;
  activo: boolean;
  /** Membresías de cualquier estado que usan el plan (solo llega al administrador): con alguna no se puede eliminar */
  membresiasVinculadas?: number;
}

export const planService = {
  getAll: async (): Promise<PlanDto[]> => {
    const response = await apiClient.get('/api/plans');
    return response.data;
  },

  create: async (data: any): Promise<PlanDto> => {
    const response = await apiClient.post('/api/plans', data);
    return response.data;
  },

  update: async (id: number, data: any): Promise<PlanDto> => {
    const response = await apiClient.put(`/api/plans/${id}`, data);
    return response.data;
  },

  setStatus: async (id: number, activo: boolean): Promise<void> => {
    await apiClient.patch(`/api/plans/${id}/status`, activo, {
      headers: {
        'Content-Type': 'application/json',
      },
    });
  },

  /** Borrado definitivo: el servidor lo rechaza si alguna membresía usa el plan o si es el último activo */
  delete: async (id: number): Promise<void> => {
    await apiClient.delete(`/api/plans/${id}`);
  }
};
