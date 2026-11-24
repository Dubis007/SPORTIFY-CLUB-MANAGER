import React, { createContext, useContext, useState, useEffect, useCallback, ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { ThemePreference, User } from '../models';
import { setUnauthorizedHandler } from '../services/api/apiClient';
import { profileService } from '../services/profile/profileService';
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
  theme: ThemePreference;
  login: (token: string, user: User, csrfToken?: string) => void;
  logout: () => void;
  toggleTheme: () => Promise<void>;
  updateSessionUser: (partial: Partial<User>) => void;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

const THEME_STORAGE_KEY = 'sportify_theme';

// index.html aplica este mismo valor con un script en línea antes del primer pintado; aquí se mantienen
// sincronizados data-theme, color-scheme y la meta color-scheme (barras, controles nativos y lienzo).
const applyDocumentTheme = (theme: ThemePreference) => {
  if (typeof document !== 'undefined') {
    document.documentElement.setAttribute('data-theme', theme);
    document.documentElement.style.colorScheme = theme;
    document.querySelector('meta[name="color-scheme"]')?.setAttribute('content', theme);
  }
};

// localStorage puede fallar (datos del sitio bloqueados): el tema se aplica igual aunque no se guarde
const readStoredTheme = (): string | null => {
  try {
    return localStorage.getItem(THEME_STORAGE_KEY);
  } catch {
    return null;
  }
};

const storeTheme = (theme: ThemePreference) => {
  try {
    localStorage.setItem(THEME_STORAGE_KEY, theme);
  } catch {
    // Sin almacenamiento la preferencia dura lo que dure la pestaña
  }
};

// Se lee al crear el estado (no en un useEffect) para que ProtectedRoute vea la sesión
// desde el primer render y no mande a /login al recargar una página protegida.
const readStoredSession = (): {
  token: string | null;
  user: User | null;
  csrfToken: string | null;
  theme: ThemePreference;
} => {
  const storedToken = localStorage.getItem('token');
  const storedUser = localStorage.getItem('user');
  const storedCsrf = getStoredCsrfToken();
  const storedTheme = readStoredTheme();

  if (storedToken && storedUser && isJwtTokenValid(storedToken)) {
    try {
      const parsedUser: User = JSON.parse(storedUser);
      const userTheme: ThemePreference =
        parsedUser.preferenciaTema === 'light' || storedTheme === 'light' ? 'light' : 'dark';
      return { token: storedToken, user: parsedUser, csrfToken: storedCsrf, theme: userTheme };
    } catch (e) {
      console.error('Failed to parse user from localStorage', e);
      localStorage.removeItem('token');
      localStorage.removeItem('user');
      clearStoredCsrfToken();
    }
  }
  return {
    token: null,
    user: null,
    csrfToken: null,
    theme: storedTheme === 'light' ? 'light' : 'dark',
  };
};

export const AuthProvider: React.FC<{ children: ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<User | null>(() => readStoredSession().user);
  const [token, setToken] = useState<string | null>(() => readStoredSession().token);
  const [csrfToken, setCsrfToken] = useState<string | null>(() => readStoredSession().csrfToken);
  const [theme, setTheme] = useState<ThemePreference>(() => readStoredSession().theme);
  const navigate = useNavigate();

  useEffect(() => {
    applyDocumentTheme(theme);
  }, [theme]);

  // El cambio de tema hecho en otra pestaña llega por el evento storage: esta pestaña lo sigue
  useEffect(() => {
    const onStorage = (e: StorageEvent) => {
      if (e.key !== THEME_STORAGE_KEY) return;
      if (e.newValue === 'light' || e.newValue === 'dark') setTheme(e.newValue);
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, []);

  const login = (newToken: string, newUser: User, newCsrfToken?: string) => {
    const resolvedTheme: ThemePreference =
      newUser.preferenciaTema === 'light' ? 'light' : 'dark';
    setToken(newToken);
    setUser(newUser);
    setTheme(resolvedTheme);
    localStorage.setItem('token', newToken);
    localStorage.setItem('user', JSON.stringify(newUser));
    storeTheme(resolvedTheme);
    applyDocumentTheme(resolvedTheme);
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
      if (partial.preferenciaTema === 'light' || partial.preferenciaTema === 'dark') {
        setTheme(partial.preferenciaTema);
        storeTheme(partial.preferenciaTema);
        applyDocumentTheme(partial.preferenciaTema);
      }
      return updated;
    });
  }, []);

  const toggleTheme = useCallback(async () => {
    const nextTheme: ThemePreference = theme === 'dark' ? 'light' : 'dark';
    setTheme(nextTheme);
    storeTheme(nextTheme);
    applyDocumentTheme(nextTheme);
    updateSessionUser({ preferenciaTema: nextTheme });

    if (token && isJwtTokenValid(token)) {
      try {
        await profileService.updateThemePreference(nextTheme);
      } catch {
        // Si falla la red se conserva la preferencia aplicada localmente
      }
    }
  }, [theme, token, updateSessionUser]);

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
        theme,
        login,
        logout,
        toggleTheme,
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
