import { useRef, useState } from 'react';
import { trainingService } from '../services/trainings/trainingService';
import { AttendanceMember, AttendanceStatus } from '../models';
import { serverReason } from '../utils/apiError';

export interface AttendanceSheetFilter {
  categorias: string[];
  edad: string;
}

const NO_FILTER: AttendanceSheetFilter = { categorias: [], edad: '' };

/** Lista de asistencia de una sesión. Las marcas se ven al instante y vuelven atrás si la API no las guarda. */
export const useAttendanceSheet = () => {
  const [members, setMembers] = useState<AttendanceMember[]>([]);
  const [ages, setAges] = useState<number[]>([]);
  const [filter, setFilter] = useState<AttendanceSheetFilter>(NO_FILTER);
  const [loading, setLoading] = useState<boolean>(false);
  const [failed, setFailed] = useState<boolean>(false);
  const [savingIds, setSavingIds] = useState<Record<number, boolean>>({});
  // Lo último que la API confirmó de cada deportista de la sesión abierta: a eso vuelve su fila si una marca falla
  const sheet = useRef({ trainingId: 0, saved: new Map<number, AttendanceMember>() });
  // Las marcas de un mismo deportista van una tras otra: sin orden podía quedar guardada la que se acababa de corregir
  const sending = useRef(new Map<number, Promise<string | null>>());
  const lastLoad = useRef(0);

  const load = async (
    trainingId: number,
    next: AttendanceSheetFilter = NO_FILTER
  ): Promise<AttendanceMember[] | null> => {
    const request = ++lastLoad.current;
    sheet.current = { trainingId, saved: new Map() };
    // Vacía desde ya: si esta lista no carga, no queda a la vista la de otra sesión
    setMembers([]);
    setFilter(next);
    setFailed(false);
    setLoading(true);
    try {
      const categorias = next.categorias.join(',') || undefined;
      const edad = next.edad ? Number(next.edad) : undefined;
      const filtered = Boolean(categorias || edad);
      const list = filtered
        ? await trainingService.getAttendance(trainingId, { categorias, edad })
        : await trainingService.getAttendance(trainingId);
      if (request !== lastLoad.current) return null;

      const rows = list.map((m) => ({ ...m, estado: m.estado ?? (m.asistio ? ('PRESENTE' as const) : null) }));
      sheet.current.saved = new Map(rows.map((m) => [m.id, m]));
      setMembers(rows);
      if (!filtered) {
        const known = rows.map((m) => m.edad).filter((age): age is number => typeof age === 'number');
        setAges([...new Set(known)].sort((a, b) => a - b));
      }
      return rows;
    } catch {
      if (request === lastLoad.current) setFailed(true);
      return null;
    } finally {
      if (request === lastLoad.current) setLoading(false);
    }
  };

  /** Devuelve null si quedó guardada o el motivo por el que no. */
  const mark = async (member: AttendanceMember, estado: AttendanceStatus, nota: string): Promise<string | null> => {
    const { trainingId } = sheet.current;
    const isOpen = () => sheet.current.trainingId === trainingId;
    const show = (row: AttendanceMember) => {
      if (isOpen()) setMembers((prev) => prev.map((m) => (m.id === row.id ? row : m)));
    };
    const next: AttendanceMember = {
      ...member,
      estado,
      asistio: estado === 'PRESENTE' || estado === 'TARDE',
      observaciones: nota.trim() || null,
    };

    show(next);
    setSavingIds((prev) => ({ ...prev, [member.id]: true }));
    const attempt = (sending.current.get(member.id) ?? Promise.resolve(null)).then(async () => {
      try {
        await trainingService.markAttendance(trainingId, member.id, estado, nota);
        if (isOpen()) sheet.current.saved.set(member.id, next);
        return null;
      } catch (err: unknown) {
        return serverReason(err) ?? 'No se pudo guardar la asistencia. Revisa tu conexión e intenta de nuevo.';
      }
    });
    sending.current.set(member.id, attempt);

    const reason = await attempt;
    if (sending.current.get(member.id) === attempt) {
      sending.current.delete(member.id);
      const saved = isOpen() ? sheet.current.saved.get(member.id) : undefined;
      if (saved) show(saved);
      setSavingIds((prev) => ({ ...prev, [member.id]: false }));
    }
    return reason;
  };

  return { members, ages, filter, loading, failed, savingIds, load, mark };
};
