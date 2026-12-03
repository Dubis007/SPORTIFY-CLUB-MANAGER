import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios';
import toast from 'react-hot-toast';
import { sanitizePayloadObject } from '../../utils/xssSanitizer';
import { normalizeApiErrorData } from '../../utils/apiError';
import { clearSession, getStoredToken, readStoredSession } from '../../utils/sessionStore';
import { readSupportClub } from '../../utils/supportClubStore';
import {
  getStoredCsrfToken,
  isCsrfRejection,
  isStateChangingMethod,
  setStoredCsrfToken,
} from '../../utils/csrfTokenManager';

declare module 'axios' {
  interface AxiosRequestConfig {
    /** La petición ya se repitió con un token anti-CSRF nuevo. */
    csrfRetried?: boolean;
    /** Quien hace la petición informa el fallo: sin aviso flotante. */
    silentErrors?: boolean;
  }
}

// En Docker/nube se define al compilar con VITE_API_URL; en desarrollo se usa .env.development o la API local
const rawApiUrl = (import.meta.env.VITE_API_URL ?? 'http://localhost:5000').replace(/\/+$/, '');
export const API_URL = rawApiUrl.endsWith('/api') ? rawApiUrl.slice(0, -4) : rawApiUrl;

export const apiClient = axios.create({
  baseURL: API_URL,
  headers: {
    'Content-Type': 'application/json',
  },
});

const RENEW_URL = '/api/auth/renew';

// En estas rutas el 401 significa credenciales inválidas: lo muestra la propia pantalla
const CREDENTIAL_URLS = ['/api/auth/login', '/api/auth/forgot-password', '/api/auth/reset-password'];

// Varias peticiones pueden encontrar el token vencido a la vez: se pide uno solo para todas
let pendingCsrfToken: Promise<boolean> | null = null;

const requestCsrfToken = () => {
  pendingCsrfToken ??= apiClient
    .get('/api/auth/csrf-token') // El interceptor de respuesta lo guarda
    .then(
      () => true,
      () => false
    )
    .finally(() => {
      pendingCsrfToken = null;
    });
  return pendingCsrfToken;
};

// AuthContext registra aquí cómo cerrar sesión y navegar a /login sin recargar la página
let onUnauthorized: ((reason?: string) => void) | null = null;
let handlingUnauthorized = false;

export const setUnauthorizedHandler = (handler: ((reason?: string) => void) | null) => {
  onUnauthorized = handler;
  handlingUnauthorized = false;
};

apiClient.interceptors.request.use((config) => {
  const token = getStoredToken();
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }

  const currentUser = readStoredSession().user;
  if (currentUser && String(currentUser.rol).toUpperCase() === 'SUPERADMIN') {
    const supportClub = readSupportClub();
    if (supportClub && !String(config.url ?? '').startsWith('/api/superadmin')) {
      config.headers['X-Sportify-Club-Id'] = String(supportClub.id);
    }
  }

  // La API lo exige en las peticiones mutadoras (POST, PUT, PATCH, DELETE)
  if (isStateChangingMethod(config.method)) {
    const csrfToken = getStoredCsrfToken();
    if (csrfToken) {
      config.headers['X-CSRF-TOKEN'] = csrfToken;
    }
  }

  if (config.data && typeof config.data === 'object') {
    try {
      config.data = sanitizePayloadObject(config.data);
    } catch (err) {
      // Con la forma de un rechazo de la API, que es donde las pantallas leen el motivo
      const message = (err as Error).message;
      throw new AxiosError(message, AxiosError.ERR_BAD_REQUEST, config, undefined, {
        status: 400,
        statusText: 'Bad Request',
        data: { message },
        headers: {},
        config,
      });
    }
  }
  return config;
});

apiClient.interceptors.response.use(
  (response) => {
    // Una respuesta exitosa (p. ej. el login) habilita de nuevo la redirección por 401
    handlingUnauthorized = false;

    const headerCsrf =
      response.headers?.['x-csrf-token'] ??
      (response.data && typeof response.data === 'object' ? response.data.csrfToken : undefined);
    if (typeof headerCsrf === 'string' && headerCsrf.trim().length > 0) {
      setStoredCsrfToken(headerCsrf);
    }

    return response;
  },
  async (error) => {
    // El backend informa los errores de negocio como ProblemDetails ({ detail }); las pantallas leen `message`
    if (error.response) {
      error.response.data = normalizeApiErrorData(error.response.data);
    }

    const status: number | undefined = error.response?.status;
    const config: InternalAxiosRequestConfig | undefined = error.config;

    // La API lo rechaza antes de ejecutar nada, así que repetir la petición no la duplica
    if (config && !config.csrfRetried && isCsrfRejection(status, error.response?.data) && (await requestCsrfToken())) {
      return apiClient.request({ ...config, csrfRetried: true });
    }

    const isClubSuspended =
      status === 403 &&
      !CREDENTIAL_URLS.includes(config?.url ?? '') &&
      error.response?.data?.code === 'CLUB_SUSPENDED' &&
      String(readStoredSession().user?.rol ?? '').toUpperCase() !== 'SUPERADMIN';

    if ((status === 401 || isClubSuspended) && !CREDENTIAL_URLS.includes(config?.url ?? '')) {
      // Varias peticiones pueden fallar a la vez con el token vencido o club suspendido: redirigir una sola vez
      if (!handlingUnauthorized) {
        handlingUnauthorized = true;
        if (onUnauthorized) {
          // Al no renovarla o suspender el club, la API dice por qué
          onUnauthorized(
            isClubSuspended || config?.url === RENEW_URL ? error.response?.data?.message : undefined
          );
        } else {
          clearSession();
          window.location.href = '/login';
        }
      }
    } else if (status !== undefined && status >= 500 && !config?.silentErrors) {
      // id fijo: errores repetidos (p. ej. el refresco del dashboard) no apilan toasts
      toast.error(error.response?.data?.message || 'Error del servidor. Intenta de nuevo más tarde.', {
        id: 'server-error',
      });
    }

    return Promise.reject(error);
  }
);
