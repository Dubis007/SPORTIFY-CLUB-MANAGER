import React, {
  createContext,
  useContext,
  useState,
  useEffect,
  useLayoutEffect,
  useCallback,
  ReactNode,
} from 'react';
import { useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { ColorScheme, ThemePreference, User } from '../models';
import { setUnauthorizedHandler } from '../services/api/apiClient';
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
import {
  clearStoredCsrfToken,
  getStoredCsrfToken,
  isJwtTokenValid,
  setStoredCsrfToken,
} from '../utils/csrfTokenManager';

interface AuthContextType {
  user: User | null;
  token: string | null;
  csrfToken: string | null;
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

const AuthContext = createContext<AuthContextType | undefined>(undefined);

// Se lee al crear el estado (no en un useEffect) para que ProtectedRoute vea la sesión
// desde el primer render y no mande a /login al recargar una página protegida.
const readStoredSession = (): {
  token: string | null;
  user: User | null;
  csrfToken: string | null;
} => {
  const storedToken = localStorage.getItem('token');
  const storedUser = localStorage.getItem('user');
  const storedCsrf = getStoredCsrfToken();

  if (storedToken && storedUser && isJwtTokenValid(storedToken)) {
    try {
      const parsedUser: User = JSON.parse(storedUser);
      return { token: storedToken, user: parsedUser, csrfToken: storedCsrf };
    } catch (e) {
      console.error('Failed to parse user from localStorage', e);
      localStorage.removeItem('token');
      localStorage.removeItem('user');
      clearStoredCsrfToken();
    }
  }
  return { token: null, user: null, csrfToken: null };
};

export const AuthProvider: React.FC<{ children: ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<User | null>(() => readStoredSession().user);
  const [token, setToken] = useState<string | null>(() => readStoredSession().token);
  const [csrfToken, setCsrfToken] = useState<string | null>(() => readStoredSession().csrfToken);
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

  const login = (newToken: string, newUser: User, newCsrfToken?: string) => {
    setToken(newToken);
    setUser(newUser);
    localStorage.setItem('token', newToken);
    localStorage.setItem('user', JSON.stringify(newUser));
    // El tema de la cuenta: las cuentas nuevas traen "system" y las existentes conservan "light" o "dark"
    applyThemePreference(normalizeThemePreference(newUser.preferenciaTema));
    if (newCsrfToken) {
      setCsrfToken(newCsrfToken);
      setStoredCsrfToken(newCsrfToken);
    }
  };

  const updateSessionUser = useCallback((partial: Partial<User>) => {
    setUser((prev) => {
      if (!prev) return prev;
      const updated = { ...prev, ...partial };
      localStorage.setItem('user', JSON.stringify(updated));
      return updated;
    });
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
    setToken(null);
    setUser(null);
    setCsrfToken(null);
    localStorage.removeItem('token');
    localStorage.removeItem('user');
    clearStoredCsrfToken();
  }, []);

  // 401 en cualquier petición autenticada: cerrar sesión y volver al login sin recargar
  useEffect(() => {
    setUnauthorizedHandler(() => {
      logout();
      navigate('/login', { replace: true });
      toast('Tu sesión expiró. Inicia sesión de nuevo.', { id: 'session-expired', icon: '🔒' });
    });
    return () => setUnauthorizedHandler(null);
  }, [logout, navigate]);

  return (
    <AuthContext.Provider
      value={{
        user,
        token,
        csrfToken,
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
