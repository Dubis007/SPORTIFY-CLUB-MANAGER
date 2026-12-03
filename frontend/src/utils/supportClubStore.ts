import type { SupportClubSession } from '../models';

const SUPPORT_CLUB_KEY = 'sportify_superadmin_support_club';
const listeners = new Set<() => void>();

export function readSupportClub(): SupportClubSession | null {
  if (typeof sessionStorage === 'undefined') return null;
  try {
    const raw = sessionStorage.getItem(SUPPORT_CLUB_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<SupportClubSession>;
    if (typeof parsed.id === 'number' && parsed.id > 0 && typeof parsed.nombre === 'string') {
      return {
        id: parsed.id,
        nombre: parsed.nombre,
        codigo: typeof parsed.codigo === 'string' ? parsed.codigo : '',
      };
    }
    return null;
  } catch {
    return null;
  }
}

export function setSupportClub(club: SupportClubSession | null): void {
  if (typeof sessionStorage === 'undefined') return;
  try {
    if (!club) {
      sessionStorage.removeItem(SUPPORT_CLUB_KEY);
    } else {
      sessionStorage.setItem(SUPPORT_CLUB_KEY, JSON.stringify(club));
    }
  } catch {
    // Ignorar en entornos de prueba sin almacenamiento
  }
  for (const listener of listeners) {
    listener();
  }
}

export function clearSupportClub(): void {
  setSupportClub(null);
}

export function subscribeToSupportClub(listener: () => void): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}
