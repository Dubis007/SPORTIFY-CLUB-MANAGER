import { apiClient } from './apiClient';
import { AuditLogFilter, AuditLogItem, PagedResult } from '../../models';

export const auditLogService = {
  getPaged: async (filter: AuditLogFilter = {}): Promise<PagedResult<AuditLogItem>> => {
    const params: Record<string, string | number> = {
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? 20,
    };
    if (filter.rol && filter.rol !== 'ALL') params.rol = filter.rol;
    if (filter.usuarioId) params.usuarioId = filter.usuarioId;
    if (filter.accion?.trim()) params.accion = filter.accion.trim();
    if (filter.entidad?.trim()) params.entidad = filter.entidad.trim();
    if (filter.desde) params.desde = filter.desde;
    if (filter.hasta) params.hasta = filter.hasta;

    const response = await apiClient.get<PagedResult<AuditLogItem>>('/api/audit-logs', {
      params,
    });
    return response.data;
  },
};
