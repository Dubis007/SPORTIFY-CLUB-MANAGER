import { apiClient } from '../api/apiClient';
import { Evaluation, PagedResult, PresetObservation } from '../../models';

export const DEFAULT_PRESET_OBSERVATIONS: PresetObservation[] = [
  { id: 1, texto: 'Practicar salida y reacción (explosividad en los primeros metros).' },
  { id: 2, texto: 'Mejorar técnica en recta (empuje lateral y recuperación).' },
  {
    id: 3,
    texto: 'Perfeccionar trenzado en curva (inclinación y cruce de pies sin perder velocidad).',
  },
  { id: 4, texto: 'Trabajar más fondo (resistencia aeróbica para pruebas largas).' },
  { id: 5, texto: 'Potenciar remate final (sprint y cierre en los últimos metros).' },
  {
    id: 6,
    texto: 'Mejorar ubicación en pelotón (táctica, adelantamientos y evitar encerrarse).',
  },
  {
    id: 7,
    texto: 'Mantener postura básica (flexión de rodillas y centro de gravedad bajo).',
  },
  { id: 8, texto: 'Aumentar velocidad de punta (frecuencia de paso y cadencia).' },
  {
    id: 9,
    texto: 'Controlar ritmos de carrera (dosificar energía y no desgastarse antes de tiempo).',
  },
  {
    id: 10,
    texto:
      'Fortalecer potencia y estabilidad (trabajo físico fuera de pista y control de tobillo).',
  },
];

export const evaluationService = {
  getAll: async (page: number, pageSize: number): Promise<PagedResult<Evaluation>> => {
    const response = await apiClient.get<PagedResult<Evaluation>>('/api/evaluations', {
      params: { page, pageSize },
    });
    return response.data;
  },

  getOptions: async (): Promise<any[]> => {
    const response = await apiClient.get('/api/evaluations/options');
    return response.data;
  },

  getPresetObservations: async (): Promise<PresetObservation[]> => {
    try {
      const response = await apiClient.get<PresetObservation[]>(
        '/api/evaluations/preset-observations'
      );
      return response.data?.length ? response.data : DEFAULT_PRESET_OBSERVATIONS;
    } catch {
      return DEFAULT_PRESET_OBSERVATIONS;
    }
  },

  create: async (data: Partial<Evaluation>): Promise<Evaluation> => {
    const response = await apiClient.post('/api/evaluations', data);
    return response.data;
  },

  update: async (id: number, data: Partial<Evaluation>): Promise<Evaluation> => {
    const response = await apiClient.put(`/api/evaluations/${id}`, data);
    return response.data;
  },

  delete: async (id: number): Promise<void> => {
    await apiClient.delete(`/api/evaluations/${id}`);
  },
};
