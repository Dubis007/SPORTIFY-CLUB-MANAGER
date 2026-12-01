import { useState } from 'react';
import { useAgentsViewModel } from '../../viewmodels/useAgentsViewModel';
import { PasoTraza, Propuesta } from '../../services/api/agentService';

const dateTime = new Intl.DateTimeFormat('es-CO', { dateStyle: 'short', timeStyle: 'short' });

const PASO_ESTILO: Record<PasoTraza['tipo'], { label: string; icon: string; className: string }> = {
  razonamiento: { label: 'Razona', icon: 'bi-lightbulb', className: 'border-amber-300 bg-amber-50' },
  herramienta: { label: 'Actúa', icon: 'bi-tools', className: 'border-blue-300 bg-blue-50' },
  observacion: { label: 'Observa', icon: 'bi-eye', className: 'border-gray-300 bg-gray-50' },
  respuesta: { label: 'Responde', icon: 'bi-flag', className: 'border-green-300 bg-green-50' },
};

const PRIORIDAD_ESTILO: Record<Propuesta['prioridad'], string> = {
  ALTA: 'bg-red-100 text-red-800',
  MEDIA: 'bg-amber-100 text-amber-800',
  BAJA: 'bg-gray-100 text-gray-700',
};

const ESTADO_ESTILO: Record<Propuesta['estado'], string> = {
  PENDIENTE_APROBACION: 'bg-blue-100 text-blue-800',
  APROBADA: 'bg-green-100 text-green-800',
  RECHAZADA: 'bg-gray-200 text-gray-700',
};

const ACCION_LABEL: Record<string, string> = {
  CONTACTAR: 'Contactar',
  EXTENDER_GRACIA_7_DIAS: 'Extender 7 días de gracia',
  OFRECER_CAMBIO_PLAN: 'Ofrecer cambio de plan',
};

export default function AgentsPage() {
  const vm = useAgentsViewModel();
  const [meta, setMeta] = useState('');

  const eventosVigilante = vm.events.filter((e) => e.agente === 'VIGILANTE_MEMBRESIAS');
  const eventosAsesor = vm.events.filter((e) => e.agente === 'ASESOR_RETENCION');

  return (
    <div className="space-y-8">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="flex-1 min-w-[16rem]">
          <h1 className="text-2xl font-bold text-sportify-dark">Agentes inteligentes</h1>
          <p className="text-gray-500 mt-1">
            Dos agentes independientes: uno <strong>reactivo</strong> que vigila membresías y pagos automáticamente,
            y uno <strong>deliberativo</strong> que analiza el riesgo de abandono y propone acciones que tú apruebas.
          </p>
        </div>
        <button
          onClick={vm.loadDemoData}
          disabled={vm.loadingDemo}
          title="Crea o reinicia 12 miembros ficticios con casos variados (contraseña Demo123!)"
          className="px-4 py-2 rounded-lg border border-sportify-primary text-sportify-primary font-semibold hover:bg-gray-50 disabled:opacity-50"
        >
          <i className="bi bi-database-add mr-2"></i>
          {vm.loadingDemo ? 'Cargando…' : 'Cargar datos de demostración'}
        </button>
      </div>

      {/* ─── Agente 1: reactivo ─────────────────────────────────────────── */}
      <section className="border border-gray-200 rounded-xl p-6">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <h2 className="text-lg font-bold text-sportify-dark">
              <i className="bi bi-shield-check mr-2"></i>Vigilante de membresías
            </h2>
            <p className="text-sm text-gray-500">
              {vm.status?.vigilante.tipo ?? 'Reactivo simple'} · automático cada {vm.status?.vigilante.intervaloMinutos ?? 60} min ·
              reglas: R1 vencida → VENCIDA, R2 vence en ≤ 3 días → aviso, R3 pago pendiente &gt; 5 días → aviso
            </p>
          </div>
          <button
            onClick={vm.runWatcher}
            disabled={vm.runningWatcher}
            className="px-4 py-2 rounded-lg bg-sportify-primary text-white font-semibold hover:opacity-90 disabled:opacity-50"
          >
            {vm.runningWatcher ? 'Ejecutando…' : 'Ejecutar ciclo ahora'}
          </button>
        </div>

        {vm.watcherResult && (
          <p className="mt-4 text-sm text-gray-700">
            Último ciclo: {vm.watcherResult.membresiasRevisadas} membresías y {vm.watcherResult.pagosRevisados} pagos revisados,{' '}
            <strong>{vm.watcherResult.acciones.length} acción(es)</strong>.
          </p>
        )}

        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-gray-500 border-b">
                <th className="py-2 pr-4">Fecha</th>
                <th className="py-2 pr-4">Tipo</th>
                <th className="py-2">Mensaje</th>
              </tr>
            </thead>
            <tbody>
              {eventosVigilante.length === 0 && (
                <tr><td colSpan={3} className="py-4 text-gray-400">Sin eventos todavía.</td></tr>
              )}
              {eventosVigilante.map((e) => (
                <tr key={e.id} className="border-b last:border-0">
                  <td className="py-2 pr-4 whitespace-nowrap">{dateTime.format(new Date(e.creadoEn))}</td>
                  <td className="py-2 pr-4 whitespace-nowrap font-mono text-xs">{e.tipo}</td>
                  <td className="py-2">{e.mensaje}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      {/* ─── Agente 2: deliberativo ─────────────────────────────────────── */}
      <section className="border border-gray-200 rounded-xl p-6">
        <div>
          <h2 className="text-lg font-bold text-sportify-dark">
            <i className="bi bi-cpu mr-2"></i>Asesor de retención
          </h2>
          <p className="text-sm text-gray-500">
            {vm.status?.asesor.tipo ?? 'Deliberativo (ReAct)'} · modo{' '}
            <strong>{vm.status?.asesor.modo === 'llm' ? `LLM (${vm.status.asesor.modelo})` : 'simulado (reglas de utilidad)'}</strong>{' '}
            · semiautomático: nada se ejecuta sin tu aprobación
          </p>
        </div>

        <div className="mt-4 flex flex-col sm:flex-row gap-3">
          <input
            value={meta}
            onChange={(e) => setMeta(e.target.value)}
            placeholder="Meta (opcional): p. ej. Reducir el abandono del próximo mes"
            className="flex-1 border border-gray-300 rounded-lg px-3 py-2 text-sm"
            maxLength={500}
          />
          <button
            onClick={() => vm.analyze(meta)}
            disabled={vm.analyzing}
            className="px-4 py-2 rounded-lg bg-sportify-primary text-white font-semibold hover:opacity-90 disabled:opacity-50"
          >
            {vm.analyzing ? 'Analizando…' : 'Analizar riesgo'}
          </button>
        </div>

        {vm.analysis && (
          <div className="mt-6">
            <h3 className="font-semibold text-sportify-dark">
              Traza del ciclo ReAct ({vm.analysis.modo}) · {vm.analysis.traza.length} pasos
            </h3>
            {vm.analysis.nota && <p className="text-xs text-gray-500 mt-1">{vm.analysis.nota}</p>}
            <ol className="mt-3 space-y-2 max-h-96 overflow-y-auto pr-2">
              {vm.analysis.traza.map((p) => {
                const estilo = PASO_ESTILO[p.tipo] ?? PASO_ESTILO.observacion;
                return (
                  <li key={p.paso} className={`border-l-4 rounded px-3 py-2 text-sm ${estilo.className}`}>
                    <span className="font-semibold mr-2">
                      <i className={`bi ${estilo.icon} mr-1`}></i>{p.paso}. {estilo.label}
                    </span>
                    <span className={`whitespace-pre-wrap ${p.tipo === 'herramienta' ? 'font-mono text-xs' : ''}`}>{p.contenido}</span>
                  </li>
                );
              })}
            </ol>
          </div>
        )}

        <h3 className="mt-6 font-semibold text-sportify-dark">Propuestas</h3>
        <div className="mt-2 overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-gray-500 border-b">
                <th className="py-2 pr-4">Miembro</th>
                <th className="py-2 pr-4">Acción</th>
                <th className="py-2 pr-4">Prioridad</th>
                <th className="py-2 pr-4">Justificación</th>
                <th className="py-2 pr-4">Estado</th>
                <th className="py-2"></th>
              </tr>
            </thead>
            <tbody>
              {vm.proposals.length === 0 && (
                <tr><td colSpan={6} className="py-4 text-gray-400">Sin propuestas. Ejecuta un análisis.</td></tr>
              )}
              {vm.proposals.map((p) => (
                <tr key={p.id} className="border-b last:border-0 align-top">
                  <td className="py-2 pr-4 whitespace-nowrap">{p.usuario}</td>
                  <td className="py-2 pr-4">{ACCION_LABEL[p.accion] ?? p.accion}</td>
                  <td className="py-2 pr-4">
                    <span className={`px-2 py-0.5 rounded-full text-xs font-semibold ${PRIORIDAD_ESTILO[p.prioridad]}`}>{p.prioridad}</span>
                  </td>
                  <td className="py-2 pr-4">{p.justificacion} <span className="text-xs text-gray-400">({p.modo})</span></td>
                  <td className="py-2 pr-4">
                    <span className={`px-2 py-0.5 rounded-full text-xs font-semibold whitespace-nowrap ${ESTADO_ESTILO[p.estado]}`}>
                      {p.estado.replace('_', ' ')}
                    </span>
                  </td>
                  <td className="py-2 whitespace-nowrap">
                    {p.estado === 'PENDIENTE_APROBACION' && (
                      <>
                        <button
                          onClick={() => vm.decide(p.id, true)}
                          disabled={vm.deciding === p.id}
                          className="px-3 py-1 mr-2 rounded bg-green-600 text-white text-xs font-semibold disabled:opacity-50"
                        >Aprobar</button>
                        <button
                          onClick={() => vm.decide(p.id, false)}
                          disabled={vm.deciding === p.id}
                          className="px-3 py-1 rounded bg-gray-200 text-gray-800 text-xs font-semibold disabled:opacity-50"
                        >Rechazar</button>
                      </>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        {eventosAsesor.length > 0 && (
          <details className="mt-4 text-sm">
            <summary className="cursor-pointer text-gray-500">Historial del asesor ({eventosAsesor.length})</summary>
            <ul className="mt-2 space-y-1">
              {eventosAsesor.map((e) => (
                <li key={e.id}><span className="text-gray-400">{dateTime.format(new Date(e.creadoEn))}</span> · {e.mensaje}</li>
              ))}
            </ul>
          </details>
        )}
      </section>
    </div>
  );
}
