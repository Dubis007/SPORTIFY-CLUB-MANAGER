import type { LoginResponse, User } from '../models';
import { clearStoredCsrfToken, isJwtTokenValid, setStoredCsrfToken } from './csrfTokenManager';
import { clearSupportClub } from './supportClubStore';

/**
 * Sesión guardada en el navegador. La comparten todas las pestañas: cuando una la renueva, la cierra o entra otra persona,
 * las demás se enteran por el evento `storage`.
 */
export interface StoredSession {
  token: string | null;
  user: User | null;
}

export type SessionChangeSource = 'this-tab' | 'other-tab';

const TOKEN_KEY = 'token';
const USER_KEY = 'user';
const NOTICE_KEY = 'session_notice';

const listeners = new Set<(source: SessionChangeSource) => void>();

const notify = (source: SessionChangeSource) => listeners.forEach((listener) => listener(source));

export const getStoredToken = (): string | null => localStorage.getItem(TOKEN_KEY);

export function readStoredSession(): StoredSession {
  const token = getStoredToken();
  const storedUser = localStorage.getItem(USER_KEY);

  if (token && storedUser && isJwtTokenValid(token)) {
    try {
      return { token, user: JSON.parse(storedUser) as User };
    } catch (e) {
      console.error('Failed to parse user from localStorage', e);
      removeSession();
    }
  }
  return { token: null, user: null };
}

export function saveSession(token: string, user: User, csrfToken?: string): void {
  localStorage.setItem(USER_KEY, JSON.stringify(user));
  if (csrfToken) setStoredCsrfToken(csrfToken);
  // El token va de último: otra pestaña que lo vea cambiar ya encuentra lo demás
  localStorage.setItem(TOKEN_KEY, token);
  saveSessionNotice(null);
  notify('this-tab');
}

/** Guarda los tokens nuevos de la sesión abierta (se renovó o cambió la contraseña) y los datos al día del usuario. */
export function replaceSession(session: LoginResponse): void {
  const current = readStoredSession().user;
  // El tema que se está viendo no cambia por renovar la sesión
  const preferenciaTema = current?.preferenciaTema ?? session.usuario.preferenciaTema;
  saveSession(session.token, { ...current, ...session.usuario, preferenciaTema }, session.csrfToken);
}

export function saveSessionUser(user: User): void {
  localStorage.setItem(USER_KEY, JSON.stringify(user));
  notify('this-tab');
}

export function clearSession(): void {
  removeSession();
  notify('this-tab');
}

function removeSession(): void {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
  clearStoredCsrfToken();
  clearSupportClub();
}

/** Avisa cuando la sesión guardada cambia, en esta pestaña o en otra. Devuelve cómo dejar de escuchar. */
export function subscribeToSession(listener: (source: SessionChangeSource) => void): () => void {
  const onStorage = (e: StorageEvent) => {
    // Sin clave: se vació todo el almacenamiento
    if (e.key === TOKEN_KEY || e.key === null) listener('other-tab');
  };
  // Al volver con «atrás» la página se recupera como estaba, sin enterarse de lo que cambió mientras tanto
  const onPageShow = (e: PageTransitionEvent) => {
    if (e.persisted) listener('other-tab');
  };
  listeners.add(listener);
  window.addEventListener('storage', onStorage);
  window.addEventListener('pageshow', onPageShow);
  return () => {
    listeners.delete(listener);
    window.removeEventListener('storage', onStorage);
    window.removeEventListener('pageshow', onPageShow);
  };
}

/** Por qué se cerró la sesión. Lo muestra la página de inicio: quien vuelve horas después no alcanza a ver un aviso flotante. */
export function saveSessionNotice(message: string | null): void {
  try {
    if (message) sessionStorage.setItem(NOTICE_KEY, message);
    else sessionStorage.removeItem(NOTICE_KEY);
  } catch {
    // Con los datos del sitio bloqueados solo se pierde la explicación
  }
}

export function readSessionNotice(): string | null {
  try {
    return sessionStorage.getItem(NOTICE_KEY);
  } catch {
    return null;
  }
}
