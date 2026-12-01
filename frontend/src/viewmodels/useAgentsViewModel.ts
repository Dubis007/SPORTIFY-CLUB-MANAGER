import { useCallback, useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import {
  agentService, AgentStatus, AgenteEvento, Propuesta, ResultadoAsesor, ResultadoVigilante,
} from '../services/api/agentService';

const errorMessage = (err: any, fallback: string) => err?.response?.data?.message || fallback;

export const useAgentsViewModel = () => {
  const [status, setStatus] = useState<AgentStatus | null>(null);
  const [events, setEvents] = useState<AgenteEvento[]>([]);
  const [proposals, setProposals] = useState<Propuesta[]>([]);
  const [watcherResult, setWatcherResult] = useState<ResultadoVigilante | null>(null);
  const [analysis, setAnalysis] = useState<ResultadoAsesor | null>(null);
  const [runningWatcher, setRunningWatcher] = useState(false);
  const [analyzing, setAnalyzing] = useState(false);
  const [deciding, setDeciding] = useState<number | null>(null);
  const [loadingDemo, setLoadingDemo] = useState(false);

  const reload = useCallback(async () => {
    try {
      const [s, e, p] = await Promise.all([
        agentService.getStatus(), agentService.getEvents(), agentService.getProposals(),
      ]);
      setStatus(s);
      setEvents(e);
      setProposals(p);
    } catch (err) {
      toast.error(errorMessage(err, 'No se pudo cargar el estado de los agentes'));
    }
  }, []);

  useEffect(() => { reload(); }, [reload]);

  const runWatcher = async () => {
    setRunningWatcher(true);
    try {
      const r = await agentService.runWatcher();
      setWatcherResult(r);
      toast.success(`Vigilante: ${r.acciones.length} acción(es) en este ciclo`);
      await reload();
    } catch (err) {
      toast.error(errorMessage(err, 'El vigilante no pudo ejecutarse'));
    } finally {
      setRunningWatcher(false);
    }
  };

  const analyze = async (meta: string) => {
    setAnalyzing(true);
    try {
      const r = await agentService.analyze(meta);
      setAnalysis(r);
      toast.success(`Asesor (${r.modo}): ${r.propuestas.length} propuesta(s)`);
      await reload();
    } catch (err) {
      toast.error(errorMessage(err, 'El asesor no pudo completar el análisis'));
    } finally {
      setAnalyzing(false);
    }
  };

  const loadDemoData = async () => {
    if (!window.confirm('Se crearán o reiniciarán 12 miembros ficticios (demo.*@sportify.com) con sus membresías, pagos y asistencias. ¿Continuar?')) return;
    setLoadingDemo(true);
    try {
      const r = await agentService.loadDemoData();
      setWatcherResult(null);
      setAnalysis(null);
      toast.success(`Datos de demostración listos: ${r.membresias} miembros, ${r.pagos} pagos, ${r.asistencias} asistencias`);
      await reload();
    } catch (err) {
      toast.error(errorMessage(err, 'No se pudieron cargar los datos de demostración'));
    } finally {
      setLoadingDemo(false);
    }
  };

  const decide = async (id: number, approve: boolean) => {
    setDeciding(id);
    try {
      await (approve ? agentService.approve(id) : agentService.reject(id));
      toast.success(approve ? 'Propuesta aprobada' : 'Propuesta rechazada');
      await reload();
    } catch (err) {
      toast.error(errorMessage(err, 'No se pudo registrar la decisión'));
    } finally {
      setDeciding(null);
    }
  };

  return {
    status, events, proposals, watcherResult, analysis,
    runningWatcher, analyzing, deciding, loadingDemo,
    runWatcher, analyze, decide, reload, loadDemoData,
  };
};
