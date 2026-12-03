import { AxiosError, type AxiosAdapter, type InternalAxiosRequestConfig } from 'axios';
import toast from 'react-hot-toast';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { apiClient, setUnauthorizedHandler } from './apiClient';
import { getStoredCsrfToken, setStoredCsrfToken } from '../../utils/csrfTokenManager';
import { UserRole } from '../../models';
import { saveSession } from '../../utils/sessionStore';
import { clearSupportClub, setSupportClub } from '../../utils/supportClubStore';
import { testToken } from '../../test/sessionTokens';

vi.mock('react-hot-toast', () => ({ default: { error: vi.fn() } }));

type Reply = { status: number; data?: unknown; headers?: Record<string, string> };

const csrfRejected: Reply = { status: 403, data: { code: 'CSRF_TOKEN_INVALID', message: 'Intenta de nuevo.' } };

describe('apiClient — token anti-CSRF obligatorio', () => {
  const originalAdapter = apiClient.defaults.adapter;
  let requests: Array<{ method: string; url: string; csrf: unknown; data: unknown }>;
  let server: (config: InternalAxiosRequestConfig) => Reply | Promise<Reply>;

  beforeEach(() => {
    localStorage.clear();
    requests = [];
    const adapter: AxiosAdapter = async (config) => {
      requests.push({
        method: config.method ?? '',
        url: config.url ?? '',
        csrf: config.headers['X-CSRF-TOKEN'],
        data: config.data,
      });
      const reply = await server(config);
      const response = {
        status: reply.status,
        statusText: '',
        data: reply.data ?? {},
        headers: reply.headers ?? {},
        config,
      };
      if (reply.status >= 400) {
        throw new AxiosError('rechazada', undefined, config, undefined, response);
      }
      return response;
    };
    apiClient.defaults.adapter = adapter;
  });

  afterEach(() => {
    apiClient.defaults.adapter = originalAdapter;
    setUnauthorizedHandler(null);
  });

  it('un texto con código no se envía, y las pantallas reciben el motivo como si lo rechazara la API', async () => {
    server = () => ({ status: 200 });

    const error = await apiClient
      .post('/api/users', { nombre: '<script>alert(1)</script>', contrasena: '<script>1</script>' })
      .catch((err: AxiosError<{ message: string }>) => err);

    expect((error as AxiosError<{ message: string }>).response?.data.message).toMatch(/etiquetas HTML o código/);
    expect(requests).toEqual([]);
    expect(toast.error).not.toHaveBeenCalled();
  });

  it('con el token vencido pide otro y repite la petición una sola vez, con los mismos datos', async () => {
    setStoredCsrfToken('viejo');
    server = (config) => {
      if (config.url === '/api/auth/csrf-token') return { status: 200, headers: { 'x-csrf-token': 'nuevo' } };
      return config.headers['X-CSRF-TOKEN'] === 'nuevo' ? { status: 200, data: { id: 7 } } : csrfRejected;
    };

    const response = await apiClient.post('/api/payments', { montoCOP: 50000, nota: 'abono' });

    expect(response.data).toEqual({ id: 7 });
    expect(requests.map((r) => [r.method, r.url, r.csrf])).toEqual([
      ['post', '/api/payments', 'viejo'],
      ['get', '/api/auth/csrf-token', undefined],
      ['post', '/api/payments', 'nuevo'],
    ]);
    expect(JSON.parse(String(requests[2].data))).toEqual({ montoCOP: 50000, nota: 'abono' });
    expect(getStoredCsrfToken()).toBe('nuevo');
  });

  it('repite los formularios con archivo sin convertirlos', async () => {
    server = (config) => {
      if (config.url === '/api/auth/csrf-token') return { status: 200, data: { csrfToken: 'nuevo' } };
      return config.headers['X-CSRF-TOKEN'] === 'nuevo' ? { status: 200 } : csrfRejected;
    };
    const form = new FormData();
    form.append('montoCOP', '120000');

    await apiClient.post('/api/payments/manual-with-receipt', form, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });

    expect(requests).toHaveLength(3);
    expect(requests[2].data).toBe(form);
  });

  it('si también rechazan el token nuevo, muestra el motivo sin seguir intentando', async () => {
    server = (config) =>
      config.url === '/api/auth/csrf-token' ? { status: 200, data: { csrfToken: 'nuevo' } } : csrfRejected;

    await expect(apiClient.delete('/api/users/9')).rejects.toMatchObject({
      response: { status: 403, data: { message: 'Intenta de nuevo.' } },
    });
    expect(requests).toHaveLength(3);
  });

  it('varias peticiones a la vez piden un solo token', async () => {
    server = async (config) => {
      if (config.url === '/api/auth/csrf-token') return { status: 200, data: { csrfToken: 'nuevo' } };
      return config.headers['X-CSRF-TOKEN'] === 'nuevo' ? { status: 200 } : csrfRejected;
    };

    await Promise.all(['/api/a', '/api/b', '/api/c'].map((url) => apiClient.patch(url, {})));

    expect(requests.filter((r) => r.url === '/api/auth/csrf-token')).toHaveLength(1);
    expect(requests).toHaveLength(7);
  });

  it('un 403 por permisos no pide otro token', async () => {
    server = () => ({ status: 403, data: { message: 'Sin permiso.' } });

    await expect(apiClient.post('/api/users', {})).rejects.toMatchObject({ response: { status: 403 } });
    expect(requests).toHaveLength(1);
  });

  it('si la sesión venció al pedir el token, cierra la sesión', async () => {
    const onUnauthorized = vi.fn();
    setUnauthorizedHandler(onUnauthorized);
    server = (config) => (config.url === '/api/auth/csrf-token' ? { status: 401 } : csrfRejected);

    await expect(apiClient.put('/api/plans/1', {})).rejects.toMatchObject({ response: { status: 403 } });
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });

  it('si la sesión no se pudo renovar, pasa el motivo de la API; en las demás peticiones no', async () => {
    const onUnauthorized = vi.fn();
    server = () => ({ status: 401, data: { detail: 'La contraseña de la cuenta cambió.' } });

    setUnauthorizedHandler(onUnauthorized);
    await expect(apiClient.post('/api/auth/renew')).rejects.toBeDefined();
    expect(onUnauthorized).toHaveBeenLastCalledWith('La contraseña de la cuenta cambió.');

    setUnauthorizedHandler(onUnauthorized);
    await expect(apiClient.get('/api/plans')).rejects.toBeDefined();
    expect(onUnauthorized).toHaveBeenLastCalledWith(undefined);
  });

  it('quien avisa por su cuenta puede pedir que el fallo no abra un aviso flotante', async () => {
    server = () => ({ status: 503 });

    await expect(apiClient.post('/api/auth/renew', undefined, { silentErrors: true })).rejects.toBeDefined();
    expect(toast.error).not.toHaveBeenCalled();

    await expect(apiClient.get('/api/plans')).rejects.toBeDefined();
    expect(toast.error).toHaveBeenCalledTimes(1);
  });

  it('las credenciales inválidas del login no cierran la sesión', async () => {
    const onUnauthorized = vi.fn();
    setUnauthorizedHandler(onUnauthorized);
    server = () => ({ status: 401, data: { detail: 'Credenciales inválidas' } });

    await expect(apiClient.post('/api/auth/login', { correo: 'miembro@sportify.com' })).rejects.toMatchObject({
      response: { data: { message: 'Credenciales inválidas' } },
    });
    expect(onUnauthorized).not.toHaveBeenCalled();
  });

  it('envía X-Sportify-Club-Id solo cuando SUPERADMIN opera en un club y no hacia /api/superadmin', async () => {
    const clubHeaders: Array<string | undefined> = [];
    server = (config) => {
      clubHeaders.push(config.headers['X-Sportify-Club-Id'] as string | undefined);
      return { status: 200, data: [] };
    };

    saveSession(testToken(), {
      id: 99,
      nombre: 'Super',
      apellido: 'Admin',
      correo: 'superadmin@sportify.com',
      rol: UserRole.SUPERADMIN,
      activo: true,
    });
    setSupportClub({ id: 2, nombre: 'Club Hormigueros', codigo: 'hormigueros' });

    await apiClient.get('/api/users');
    await apiClient.get('/api/superadmin/overview');

    saveSession(testToken(), {
      id: 1,
      nombre: 'Admin',
      apellido: 'Local',
      correo: 'admin@sportify.com',
      rol: UserRole.ADMIN,
      activo: true,
    });
    await apiClient.get('/api/users');
    clearSupportClub();

    expect(clubHeaders).toEqual(['2', undefined, undefined]);
  });

  it('cierra la sesión pasando el motivo en español cuando la API responde 403 CLUB_SUSPENDED a un rol de club', async () => {
    const onUnauthorized = vi.fn();
    setUnauthorizedHandler(onUnauthorized);
    saveSession(testToken(), {
      id: 4,
      nombre: 'Andrea',
      apellido: 'Admin',
      correo: 'admin.panteras@sportify.test',
      rol: UserRole.ADMIN,
      activo: true,
    });
    server = () => ({
      status: 403,
      data: {
        code: 'CLUB_SUSPENDED',
        detail: 'El servicio del club Club Panteras se encuentra suspendido temporalmente.',
      },
    });

    await expect(apiClient.get('/api/dashboard/metrics')).rejects.toMatchObject({
      response: { status: 403 },
    });
    expect(onUnauthorized).toHaveBeenCalledWith(
      'El servicio del club Club Panteras se encuentra suspendido temporalmente.'
    );
  });
});
