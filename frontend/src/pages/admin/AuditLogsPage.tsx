import { useId } from 'react';
import TableRegion from '../../components/common/TableRegion';
import {
  ShieldCheck,
  RefreshCw,
  FilterX,
  AlertTriangle,
  Clock,
  Lock,
  Eye,
  Trash2,
  Edit3,
} from 'lucide-react';
import { useAuditLogsViewModel } from '../../viewmodels/useAuditLogsViewModel';
import Pagination from '../../components/Pagination';
import { formatColombiaDateTime } from '../../utils/colombiaTime';

export default function AuditLogsPage() {
  const captionId = useId();
  const {
    logs,
    loading,
    error,
    rolFilter,
    setRolFilter,
    accionFilter,
    setAccionFilter,
    entidadFilter,
    setEntidadFilter,
    desdeFilter,
    setDesdeFilter,
    hastaFilter,
    setHastaFilter,
    page,
    pageSize,
    totalCount,
    totalPages,
    setPage,
    changePageSize,
    clearFilters,
    refresh,
  } = useAuditLogsViewModel();

  const getMethodBadge = (method: string, action: string) => {
    if (action.includes('HARD_DELETE') || method === 'DELETE') {
      return (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-rose-500/15 text-rose-300 border border-rose-500/30">
          <Trash2 size={11} /> {method || 'DELETE'}
        </span>
      );
    }
    if (action.includes('READ') || method === 'GET') {
      return (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-sky-500/15 text-sky-300 border border-sky-500/30">
          <Eye size={11} /> {method || 'GET'}
        </span>
      );
    }
    if (method === 'POST') {
      return (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-emerald-500/15 text-emerald-300 border border-emerald-500/30">
          <Lock size={11} /> POST
        </span>
      );
    }
    return (
      <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-bold bg-amber-500/15 text-amber-300 border border-amber-500/30">
        <Edit3 size={11} /> {method || 'MUTACIÓN'}
      </span>
    );
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between border-b border-slate-800 pb-4 gap-4">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-widest text-blue-400">
            Seguridad y Trazabilidad Exclusiva ADMIN
          </span>
          <h1 className="text-2xl font-bold text-slate-100 mt-0.5 flex items-center gap-2">
            <ShieldCheck size={24} className="text-emerald-400" /> Log Global de Acciones por Rol
          </h1>
          <p className="text-slate-400 text-xs mt-1">
            Registro inmutable de escrituras, inicios de sesión, eliminaciones físicas y lecturas sensibles (Ficha Médica, Comprobantes, Liquidación y Reportes) en hora Colombia (UTC-5).
          </p>
        </div>
        <button
          type="button"
          onClick={refresh}
          disabled={loading}
          className="inline-flex items-center gap-2 px-4 py-2 bg-slate-800 hover:bg-slate-700 text-slate-100 border border-slate-700 rounded-xl text-xs font-semibold transition-colors"
        >
          <RefreshCw size={14} className={loading ? 'animate-spin text-blue-400' : ''} />
          Actualizar Bitácora
        </button>
      </div>

      {/* Filtros de Auditoría */}
      <search className="block bg-slate-900/90 rounded-2xl border border-slate-800 p-4">
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3">
          <div>
            <label htmlFor="audit-rol-filter" className="block text-[11px] font-semibold text-slate-400 uppercase mb-1">
              Rol Ejecutor
            </label>
            <select
              id="audit-rol-filter"
              aria-label="Filtrar bitácora por rol"
              value={rolFilter}
              onChange={(e) => setRolFilter(e.target.value)}
              className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500"
            >
              <option value="ALL">Todos los roles</option>
              <option value="ADMIN">ADMIN</option>
              <option value="CONTADOR">CONTADOR</option>
              <option value="ENTRENADOR">ENTRENADOR</option>
              <option value="MIEMBRO">MIEMBRO</option>
              <option value="ANONIMO">ANÓNIMO</option>
            </select>
          </div>

          <div>
            <label htmlFor="audit-accion-filter" className="block text-[11px] font-semibold text-slate-400 uppercase mb-1">
              Acción
            </label>
            <input
              id="audit-accion-filter"
              type="text"
              placeholder="Ej. LOGIN, DEACTIVATE, HARD_DELETE..."
              value={accionFilter}
              onChange={(e) => setAccionFilter(e.target.value)}
              className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500"
            />
          </div>

          <div>
            <label htmlFor="audit-entidad-filter" className="block text-[11px] font-semibold text-slate-400 uppercase mb-1">
              Entidad / Recurso
            </label>
            <input
              id="audit-entidad-filter"
              type="text"
              placeholder="Ej. MedicalRecords, Memberships..."
              value={entidadFilter}
              onChange={(e) => setEntidadFilter(e.target.value)}
              className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500"
            />
          </div>

          <div>
            <label htmlFor="audit-desde-filter" className="block text-[11px] font-semibold text-slate-400 uppercase mb-1">
              Desde (UTC-5)
            </label>
            <input
              id="audit-desde-filter"
              type="date"
              value={desdeFilter}
              onChange={(e) => setDesdeFilter(e.target.value)}
              className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500"
            />
          </div>

          <div className="flex items-end gap-2">
            <div className="flex-1">
              <label htmlFor="audit-hasta-filter" className="block text-[11px] font-semibold text-slate-400 uppercase mb-1">
                Hasta (UTC-5)
              </label>
              <input
                id="audit-hasta-filter"
                type="date"
                value={hastaFilter}
                onChange={(e) => setHastaFilter(e.target.value)}
                className="w-full px-3 py-2 bg-slate-950 border border-slate-800 rounded-xl text-xs text-slate-100 outline-none focus:border-blue-500"
              />
            </div>
            <button
              type="button"
              onClick={clearFilters}
              aria-label="Limpiar filtros de auditoría"
              title="Limpiar filtros de auditoría"
              className="p-2 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-300 border border-slate-700"
            >
              <FilterX size={16} />
            </button>
          </div>
        </div>
      </search>

      {error && (
        <div role="alert" className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl text-xs flex items-center gap-2">
          <AlertTriangle size={16} className="shrink-0" /> {error}
        </div>
      )}

      {/* Tabla de Eventos Auditados */}
      <div className="bg-slate-900/90 rounded-2xl border border-slate-800 overflow-hidden">
        <TableRegion captionId={captionId}>
          <table className="w-full text-left border-collapse">
            <caption id={captionId} className="sr-only">Bitácora de auditoría</caption>
            <thead>
              <tr className="bg-slate-950/70 border-b border-slate-800 text-xs uppercase tracking-wider text-slate-400">
                <th scope="col" className="p-4 font-semibold">Fecha/Hora (UTC-5)</th>
                <th scope="col" className="p-4 font-semibold">Actor y Rol</th>
                <th scope="col" className="p-4 font-semibold">Método / Acción</th>
                <th scope="col" className="p-4 font-semibold">Entidad y Ruta</th>
                <th scope="col" className="p-4 font-semibold">Detalle</th>
                <th scope="col" className="p-4 font-semibold text-center">HTTP</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-800/80 text-xs">
              {loading && logs.length === 0 ? (
                [1, 2, 3, 4].map((row) => (
                  <tr key={row} className="animate-pulse">
                    <td colSpan={6} className="p-4">
                      <div className="h-6 bg-slate-800 rounded-lg" />
                    </td>
                  </tr>
                ))
              ) : logs.length === 0 ? (
                <tr>
                  <td colSpan={6} className="p-10 text-center text-slate-400">
                    No se encontraron registros en la bitácora global para los criterios indicados.
                  </td>
                </tr>
              ) : (
                logs.map((log) => (
                  <tr key={log.id} className="hover:bg-slate-800/40 transition-colors">
                    <td className="p-4 whitespace-nowrap text-slate-300 font-mono">
                      <div className="flex items-center gap-1.5">
                        <Clock size={12} className="text-blue-400" />
                        {formatColombiaDateTime(log.fechaHoraColombia)}
                      </div>
                      {log.ipAddress && (
                        <span className="text-[10px] text-slate-400 block mt-0.5">
                          IP: {log.ipAddress}
                        </span>
                      )}
                    </td>
                    <td className="p-4">
                      <div className="font-semibold text-slate-100">
                        {log.usuarioNombre || log.usuarioCorreo || 'Sistema'}
                      </div>
                      <div className="flex items-center gap-1.5 mt-1">
                        <span className="px-2 py-0.5 rounded bg-slate-800 text-blue-300 border border-slate-700 text-[10px] font-bold">
                          {log.rol}
                        </span>
                        {log.usuarioCorreo && (
                          <span className="text-slate-400 text-[11px]">{log.usuarioCorreo}</span>
                        )}
                      </div>
                    </td>
                    <td className="p-4">
                      {getMethodBadge(log.metodoHttp, log.accion)}
                      <div className="font-semibold text-slate-200 mt-1">{log.accion}</div>
                    </td>
                    <td className="p-4">
                      <span className="font-semibold text-slate-100">
                        {log.entidad}
                        {log.entidadId ? ` #${log.entidadId}` : ''}
                      </span>
                      <div className="font-mono text-[11px] text-slate-400 mt-0.5">{log.ruta}</div>
                    </td>
                    <td className="p-4 text-slate-300 max-w-sm">{log.detalle}</td>
                    <td className="p-4 text-center">
                      <span
                        className={`px-2 py-0.5 rounded-full text-[11px] font-bold ${
                          log.codigoEstado >= 400
                            ? 'bg-rose-500/15 text-rose-300 border border-rose-500/30'
                            : 'bg-emerald-500/15 text-emerald-300 border border-emerald-500/30'
                        }`}
                      >
                        {log.codigoEstado}
                      </span>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </TableRegion>
        <Pagination
          page={page}
          pageSize={pageSize}
          totalCount={totalCount}
          totalPages={totalPages}
          loading={loading}
          onPageChange={setPage}
          onPageSizeChange={changePageSize}
        />
      </div>
    </div>
  );
}
