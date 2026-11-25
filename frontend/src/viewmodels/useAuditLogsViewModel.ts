import { useState, useEffect, useCallback, useRef } from 'react';
import { auditLogService } from '../services/api/auditLogService';
import { AuditLogItem } from '../models';

export const useAuditLogsViewModel = () => {
  const [logs, setLogs] = useState<AuditLogItem[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const [rolFilter, setRolFilter] = useState<string>('ALL');
  const [accionFilter, setAccionFilter] = useState<string>('');
  const [entidadFilter, setEntidadFilter] = useState<string>('');
  const [desdeFilter, setDesdeFilter] = useState<string>('');
  const [hastaFilter, setHastaFilter] = useState<string>('');

  const [page, setPage] = useState<number>(1);
  const [pageSize, setPageSize] = useState<number>(20);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [totalPages, setTotalPages] = useState<number>(0);

  const lastRequest = useRef(0);

  const fetchLogs = useCallback(async () => {
    const request = ++lastRequest.current;
    setLoading(true);
    setError(null);
    try {
      const result = await auditLogService.getPaged({
        rol: rolFilter !== 'ALL' ? rolFilter : undefined,
        accion: accionFilter || undefined,
        entidad: entidadFilter || undefined,
        desde: desdeFilter || undefined,
        hasta: hastaFilter || undefined,
        page,
        pageSize,
      });
      // Al escribir un filtro, la respuesta de una letra puede llegar después que la de la siguiente
      if (request !== lastRequest.current) return;
      setLogs(result.items ?? []);
      setTotalCount(result.totalCount ?? 0);
      setTotalPages(result.totalPages ?? 1);
    } catch (err: any) {
      if (request !== lastRequest.current) return;
      setError(err.response?.data?.message || 'No fue posible cargar el log global de auditoría.');
    } finally {
      if (request === lastRequest.current) setLoading(false);
    }
  }, [rolFilter, accionFilter, entidadFilter, desdeFilter, hastaFilter, page, pageSize]);

  useEffect(() => {
    fetchLogs();
  }, [fetchLogs]);

  const clearFilters = () => {
    setRolFilter('ALL');
    setAccionFilter('');
    setEntidadFilter('');
    setDesdeFilter('');
    setHastaFilter('');
    setPage(1);
  };

  const changePageSize = (size: number) => {
    setPageSize(size);
    setPage(1);
  };

  return {
    logs,
    loading,
    error,
    rolFilter,
    setRolFilter: (val: string) => {
      setRolFilter(val);
      setPage(1);
    },
    accionFilter,
    setAccionFilter: (val: string) => {
      setAccionFilter(val);
      setPage(1);
    },
    entidadFilter,
    setEntidadFilter: (val: string) => {
      setEntidadFilter(val);
      setPage(1);
    },
    desdeFilter,
    setDesdeFilter: (val: string) => {
      setDesdeFilter(val);
      setPage(1);
    },
    hastaFilter,
    setHastaFilter: (val: string) => {
      setHastaFilter(val);
      setPage(1);
    },
    page,
    pageSize,
    totalCount,
    totalPages,
    setPage,
    changePageSize,
    clearFilters,
    refresh: fetchLogs,
  };
};
