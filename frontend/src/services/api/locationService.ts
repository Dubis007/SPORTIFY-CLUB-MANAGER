import { apiClient } from './apiClient';

export interface LocationDto {
  id: number;
  clubId?: number;
  codigoOficial?: string | null;
  nombre: string;
  direccion: string;
  ciudad: string;
  telefono?: string;
  activo: boolean;
  usuariosActivos?: number;
  /** Total de deportistas (rol MIEMBRO, activos e inactivos) asignados a la sede */
  deportistasVinculados?: number;
  empleados?: number;
  /** Usuarios de cualquier rol o estado con la sede asignada */
  usuariosVinculados?: number;
  /** Entrenamientos de la sede, incluidos los borrados */
  entrenamientosVinculados?: number;
  /** ESCUELA y CLUB: no se eliminan; se desactivan con doble confirmación trasladando deportistas */
  esModalidadOficial?: boolean;
  deportistasTrasladados?: number | null;
  sedeDestinoId?: number | null;
  sedeDestinoNombre?: string | null;
}

export interface LocationStatusResultDto {
  id: number;
  nombre: string;
  activo: boolean;
  deportistasTrasladados: number;
  sedeDestinoId?: number | null;
  sedeDestinoNombre?: string | null;
}

export const locationService = {
  getAll: async (): Promise<LocationDto[]> => {
    const response = await apiClient.get('/api/locations');
    return response.data;
  },

  create: async (data: any): Promise<LocationDto> => {
    const response = await apiClient.post('/api/locations', data);
    return response.data;
  },

  update: async (id: number, data: any): Promise<LocationDto> => {
    const response = await apiClient.put(`/api/locations/${id}`, data);
    return response.data;
  },

  setStatus: async (id: number, activo: boolean): Promise<LocationStatusResultDto | undefined> => {
    const response = await apiClient.patch<LocationStatusResultDto>(`/api/locations/${id}/status`, activo, {
      headers: {
        'Content-Type': 'application/json',
      },
    });
    return response.data;
  },

  /** Borrado definitivo: el servidor lo rechaza si la sede tiene usuarios o entrenamientos */
  delete: async (id: number): Promise<void> => {
    await apiClient.delete(`/api/locations/${id}`);
  },

  downloadReport: async (): Promise<void> => {
    const response = await apiClient.get('/api/reports/locations/pdf', {
      responseType: 'blob'
    });
    const url = window.URL.createObjectURL(new Blob([response.data]));
    const link = document.createElement('a');
    link.href = url;
    link.setAttribute('download', `Reporte_Sedes_${new Date().toISOString().split('T')[0]}.pdf`);
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.URL.revokeObjectURL(url);
  }
};
