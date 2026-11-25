import React, {
  createContext,
  useContext,
  useState,
  useEffect,
  useLayoutEffect,
  useCallback,
  useRef,
  ReactNode,
} from 'react';
import { useNavigate } from 'react-router-dom';
import SessionExpiryDialog from '../components/session/SessionExpiryDialog';
import { ColorScheme, ThemePreference, User } from '../models';
import { setUnauthorizedHandler } from '../services/api/apiClient';
import { authService } from '../services/auth/authService';
import { profileService } from '../services/profile/profileService';
import {
  applyColorScheme,
  getSystemColorScheme,
  normalizeThemePreference,
  readStoredThemePreference,
  resolveColorScheme,
  storeThemePreference,
  subscribeToSystemColorScheme,
  THEME_STORAGE_KEY,
} from '../utils/colorScheme';
import { isJwtTokenValid } from '../utils/csrfTokenManager';
import {
  clearSession,
  getStoredToken,
  readStoredSession,
  replaceSession,
  saveSession,
  saveSessionNotice,
  saveSessionUser,
  subscribeToSession,
  type StoredSession,
} from '../utils/sessionStore';
import { useSessionKeeper } from './useSessionKeeper';

interface AuthContextType {
  user: User | null;
  token: string | null;
  isAuthenticated: boolean;
  /** Tema elegido: claro, oscuro o según el sistema. */
  themePreference: ThemePreference;
  /** Tema con el que se ve la pantalla ahora. */
  resolvedTheme: ColorScheme;
  /** Tema del dispositivo, para mostrar "Según el sistema (ahora oscuro)". */
  systemTheme: ColorScheme;
  login: (token: string, user: User, csrfToken?: string) => void;
  logout: () => void;
  /** Aplica el tema en este dispositivo y lo guarda en la cuenta. */
  setThemePreference: (preference: ThemePreference) => Promise<void>;
  updateSessionUser: (partial: Partial<User>) => void;
}

const SESSION_EXPIRED = 'Tu sesión expiró. Inicia sesión de nuevo.';

const AuthContext = createContext<AuthContextType | undefined>(undefined);

export const AuthProvider: React.FC<{ children: ReactNode }> = ({ children }) => {
  // Se lee al crear el estado (no en un useEffect) para que ProtectedRoute vea la sesión desde el primer render y no
  // mande a /login al recargar una página protegida
  const [session, setSession] = useState<StoredSession>(readStoredSession);
  const { user, token } = session;
  const sessionRef = useRef(session);
  // El mismo valor que el script en línea de index.html aplicó antes del primer pintado
  const [themePreference, setThemePreferenceState] = useState<ThemePreference>(readStoredThemePreference);
  const [systemTheme, setSystemTheme] = useState<ColorScheme>(getSystemColorScheme);
  const resolvedTheme = resolveColorScheme(themePreference, systemTheme);
  const navigate = useNavigate();

  // Antes de pintar, para que no se vea un instante el tema anterior
  useLayoutEffect(() => {
    applyColorScheme(themePreference, resolvedTheme);
  }, [themePreference, resolvedTheme]);

  // El dispositivo puede pasar de claro a oscuro en cualquier momento (muchos lo hacen según la hora). Se escucha
  // también con un tema fijo: así "Según el sistema (ahora …)" dice lo que el dispositivo usa de verdad.
  useEffect(() => subscribeToSystemColorScheme(setSystemTheme), []);

  // El cambio hecho en otra pestaña llega por el evento storage. Quitar el valor es volver a "según el sistema".
  useEffect(() => {
    const onStorage = (e: StorageEvent) => {
      if (e.key !== THEME_STORAGE_KEY) return;
      setThemePreferenceState(normalizeThemePreference(e.newValue));
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, []);

  const applyThemePreference = (preference: ThemePreference) => {
    setThemePreferenceState(preference);
    storeThemePreference(preference);
  };

  // Lo guardado en el navegador manda: aquí se refleja lo que cambie en esta pestaña o en otra
  useEffect(
    () =>
      subscribeToSession((source) => {
        const previous = sessionRef.current;
        const next = readStoredSession();
        sessionRef.current = next;

        if (source === 'other-tab' && previous.user && !next.user) {
          saveSessionNotice(isJwtTokenValid(previous.token) ? 'La sesión se cerró en otra pestaña.' : SESSION_EXPIRED);
        }
        setSession(next);
        // Entró otra persona en otra pestaña: lo que hay en pantalla es de la anterior
        if (previous.user && next.user && previous.user.id !== next.user.id) {
          navigate('/', { replace: true });
        }
      }),
    [navigate]
  );

  const login = (newToken: string, newUser: User, newCsrfToken?: string) => {
    saveSession(newToken, newUser, newCsrfToken);
    // El tema de la cuenta: las cuentas nuevas traen "system" y las existentes conservan "light" o "dark"
    applyThemePreference(normalizeThemePreference(newUser.preferenciaTema));
  };

  const updateSessionUser = useCallback((partial: Partial<User>) => {
    const current = sessionRef.current.user;
    if (current) saveSessionUser({ ...current, ...partial });
    if (partial.preferenciaTema !== undefined) {
      const preference = normalizeThemePreference(partial.preferenciaTema);
      setThemePreferenceState(preference);
      storeThemePreference(preference);
    }
  }, []);

  const setThemePreference = useCallback(
    async (preference: ThemePreference) => {
      updateSessionUser({ preferenciaTema: preference });

      if (token && isJwtTokenValid(token)) {
        try {
          await profileService.updateThemePreference(preference);
        } catch {
          // Si falla la red se conserva la preferencia aplicada en este dispositivo
        }
      }
    },
    [token, updateSessionUser]
  );

  const logout = useCallback(() => {
    saveSessionNotice(null);
    clearSession();
  }, []);

  // La sesión terminó sin que la persona la cerrara: la página de inicio le dice por qué
  const endSession = useCallback((reason = SESSION_EXPIRED) => {
    if (sessionRef.current.user) saveSessionNotice(reason);
    clearSession();
  }, []);

  // 401 en cualquier petición autenticada: cerrar sesión y volver al login sin recargar
  useEffect(() => {
    setUnauthorizedHandler((reason) => {
      endSession(reason);
      navigate('/login', { replace: true });
    });
    return () => setUnauthorizedHandler(null);
  }, [endSession, navigate]);

  const renewSession = useCallback(async () => {
    const tokenBefore = getStoredToken();
    const renewed = await authService.renew();
    // Mientras respondía pudo cerrarse la sesión o entrar otra persona en otra pestaña
    if (tokenBefore !== null && getStoredToken() === tokenBefore) replaceSession(renewed);
  }, []);

  const onExpired = useCallback(() => endSession(), [endSession]);
  const { warning, extend, dismiss } = useSessionKeeper({ token, renew: renewSession, onExpired });

  return (
    <AuthContext.Provider
      value={{
        user,
        token,
        isAuthenticated: !!token && isJwtTokenValid(token),
        themePreference,
        resolvedTheme,
        systemTheme,
        login,
        logout,
        setThemePreference,
        updateSessionUser,
      }}
    >
      {children}
      <SessionExpiryDialog warning={warning} onExtend={extend} onDismiss={dismiss} onLogout={logout} />
    </AuthContext.Provider>
  );
};

export const useAuth = () => {
  const context = useContext(AuthContext);
  if (context === undefined) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
};
