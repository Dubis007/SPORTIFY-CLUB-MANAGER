import { apiClient } from './apiClient';

export interface AgentStatus {
  vigilante: { nombre: string; tipo: string; intervaloMinutos: number; habilitado: boolean };
  asesor: { nombre: string; tipo: string; modo: 'llm' | 'simulado'; modelo: string | null };
}

export interface AccionReactiva {
  regla: string;
  tipo: string;
  entidad: string;
  entidadId: number;
  mensaje: string;
  marcarVencida: boolean;
}

export interface ResultadoVigilante {
  ejecutadoEn: string;
  membresiasRevisadas: number;
  pagosRevisados: number;
  acciones: AccionReactiva[];
}

export interface AgenteEvento {
  id: number;
  agente: string;
  tipo: string;
  entidad: string;
  entidadId: number | null;
  mensaje: string;
  creadoEn: string;
}

export interface PasoTraza {
  paso: number;
  tipo: 'razonamiento' | 'herramienta' | 'observacion' | 'respuesta';
  contenido: string;
}

export interface Propuesta {
  id: number;
  usuarioId: number;
  usuario: string;
  membresiaId: number | null;
  accion: string;
  prioridad: 'ALTA' | 'MEDIA' | 'BAJA';
  justificacion: string;
  modo: string;
  estado: 'PENDIENTE_APROBACION' | 'APROBADA' | 'RECHAZADA';
  creadoEn: string;
  decididoEn: string | null;
}

export interface ResultadoAsesor {
  modo: 'llm' | 'simulado';
  meta: string;
  traza: PasoTraza[];
  resumen: string;
  propuestas: Propuesta[];
  nota: string | null;
}

export interface ResultadoDatosDemo {
  miembrosCreados: number;
  miembrosReiniciados: number;
  membresias: number;
  pagos: number;
  asistencias: number;
  contrasena: string;
}

export const agentService = {
  loadDemoData: async (): Promise<ResultadoDatosDemo> =>
    (await apiClient.post<ResultadoDatosDemo>('/api/agents/demo-data', null, { timeout: 120_000 })).data,

  getStatus: async (): Promise<AgentStatus> => (await apiClient.get<AgentStatus>('/api/agents/status')).data,

  runWatcher: async (): Promise<ResultadoVigilante> =>
    (await apiClient.post<ResultadoVigilante>('/api/agents/membership-watcher/run')).data,

  getEvents: async (agente?: string): Promise<AgenteEvento[]> =>
    (await apiClient.get<AgenteEvento[]>('/api/agents/events', { params: { agente, limite: 50 } })).data,

  analyze: async (meta?: string): Promise<ResultadoAsesor> =>
    (await apiClient.post<ResultadoAsesor>('/api/agents/retention/analyze', { meta: meta || null }, { timeout: 180_000 })).data,

  getProposals: async (): Promise<Propuesta[]> => (await apiClient.get<Propuesta[]>('/api/agents/proposals')).data,

  approve: async (id: number): Promise<Propuesta> =>
    (await apiClient.post<Propuesta>(`/api/agents/proposals/${id}/approve`)).data,

  reject: async (id: number): Promise<Propuesta> =>
    (await apiClient.post<Propuesta>(`/api/agents/proposals/${id}/reject`)).data,
};
