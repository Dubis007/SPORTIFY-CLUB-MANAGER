import { act, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthProvider, useAuth } from './AuthContext';
import { apiClient } from '../services/api/apiClient';
import { authService } from '../services/auth/authService';
import { profileService } from '../services/profile/profileService';
import { UserRole, type User } from '../models';
import { testToken } from '../test/sessionTokens';
import { mockSystemColorScheme } from '../test/systemColorScheme';
import { readSessionNotice } from '../utils/sessionStore';

vi.mock('react-hot-toast', () => ({
  default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock('../services/profile/profileService', () => ({
  profileService: { updateThemePreference: vi.fn() },
}));

vi.mock('../services/auth/authService', () => ({
  authService: { renew: vi.fn() },
}));

const validToken = () => testToken();

const member = (preferenciaTema: string): User => ({
  id: 4,
  nombre: 'Mario',
  apellido: 'Miembro',
  correo: 'mario@sportify.com',
  activo: true,
  rol: UserRole.MIEMBRO,
  preferenciaTema,
});

function ThemeProbe() {
  const { themePreference, resolvedTheme, systemTheme, setThemePreference, login } = useAuth();
  return (
    <div>
      <p>
        preferencia {themePreference} · se ve {resolvedTheme} · sistema {systemTheme}
      </p>
      <button type="button" onClick={() => void setThemePreference('light')}>
        claro
      </button>
      <button type="button" onClick={() => void setThemePreference('dark')}>
        oscuro
      </button>
      <button type="button" onClick={() => void setThemePreference('system')}>
        sistema
      </button>
      <button type="button" onClick={() => login(validToken(), member('system'))}>
        entrar con cuenta nueva
      </button>
      <button type="button" onClick={() => login(validToken(), member('light'))}>
        entrar con tema claro
      </button>
    </div>
  );
}

const renderProvider = () =>
  render(
    <MemoryRouter>
      <AuthProvider>
        <ThemeProbe />
      </AuthProvider>
    </MemoryRouter>
  );

const html = () => document.documentElement;
const meta = () => document.querySelector('meta[name="color-scheme"]');
const click = async (name: string) => {
  await act(async () => {
    fireEvent.click(screen.getByRole('button', { name }));
  });
};

describe('AuthContext — tema claro, oscuro o según el sistema', () => {
  let device: ReturnType<typeof mockSystemColorScheme>;

  beforeEach(() => {
    localStorage.clear();
    vi.mocked(profileService.updateThemePreference).mockReset();
    // La meta que trae index.html
    const tag = document.createElement('meta');
    tag.name = 'color-scheme';
    tag.content = 'light dark';
    document.head.appendChild(tag);
    device = mockSystemColorScheme('dark');
  });

  afterEach(() => {
    device.restore();
    meta()?.remove();
    html().removeAttribute('data-theme');
  });

  it('sin preferencia guardada sigue al dispositivo, también cuando el dispositivo cambia', () => {
    renderProvider();

    expect(screen.getByText('preferencia system · se ve dark · sistema dark')).toBeInTheDocument();
    expect(html()).toHaveAttribute('data-theme', 'dark');
    expect(meta()).toHaveAttribute('content', 'light dark');

    act(() => device.change('light'));

    expect(screen.getByText('preferencia system · se ve light · sistema light')).toBeInTheDocument();
    expect(html()).toHaveAttribute('data-theme', 'light');
    expect(meta()).toHaveAttribute('content', 'light dark');
  });

  it('un tema fijado no cambia con el dispositivo, aunque el dispositivo llegue a coincidir con él', async () => {
    renderProvider();
    await click('claro');

    expect(html()).toHaveAttribute('data-theme', 'light');
    expect(meta()).toHaveAttribute('content', 'light');
    expect(localStorage.getItem('sportify_theme')).toBe('light');

    // Muchos dispositivos cambian solos según la hora: el valor guardado se conserva
    act(() => device.change('light'));
    act(() => device.change('dark'));

    expect(screen.getByText('preferencia light · se ve light · sistema dark')).toBeInTheDocument();
    expect(localStorage.getItem('sportify_theme')).toBe('light');
  });

  it('volver a "según el sistema" quita el valor guardado y deja la meta en light dark', async () => {
    localStorage.setItem('sportify_theme', 'dark');
    device.change('light');
    renderProvider();
    expect(html()).toHaveAttribute('data-theme', 'dark');

    await click('sistema');

    expect(localStorage.getItem('sportify_theme')).toBeNull();
    expect(meta()).toHaveAttribute('content', 'light dark');
    expect(html()).toHaveAttribute('data-theme', 'light');
  });

  it('sigue el cambio hecho en otra pestaña, incluido volver a "según el sistema"', () => {
    renderProvider();

    act(() => {
      window.dispatchEvent(new StorageEvent('storage', { key: 'sportify_theme', newValue: 'light' }));
    });
    expect(screen.getByText(/^preferencia light/)).toBeInTheDocument();
    expect(meta()).toHaveAttribute('content', 'light');

    act(() => {
      window.dispatchEvent(new StorageEvent('storage', { key: 'sportify_theme', newValue: null }));
    });
    expect(screen.getByText('preferencia system · se ve dark · sistema dark')).toBeInTheDocument();
    expect(meta()).toHaveAttribute('content', 'light dark');
  });

  it('con sesión iniciada guarda la elección en la cuenta', async () => {
    localStorage.setItem('token', validToken());
    localStorage.setItem('user', JSON.stringify(member('system')));
    renderProvider();

    await click('oscuro');

    expect(profileService.updateThemePreference).toHaveBeenCalledWith('dark');
    expect(JSON.parse(localStorage.getItem('user') ?? '{}').preferenciaTema).toBe('dark');

    await click('sistema');
    expect(profileService.updateThemePreference).toHaveBeenLastCalledWith('system');
  });

  it('sin sesión aplica el tema en el dispositivo sin llamar a la API', async () => {
    renderProvider();

    await click('oscuro');

    expect(profileService.updateThemePreference).not.toHaveBeenCalled();
    expect(localStorage.getItem('sportify_theme')).toBe('dark');
  });

  it('si la API falla, el tema elegido se queda aplicado', async () => {
    localStorage.setItem('token', validToken());
    localStorage.setItem('user', JSON.stringify(member('system')));
    vi.mocked(profileService.updateThemePreference).mockRejectedValue(new Error('Network Error'));
    renderProvider();

    await click('claro');

    expect(html()).toHaveAttribute('data-theme', 'light');
    expect(localStorage.getItem('sportify_theme')).toBe('light');
  });

  it('al iniciar sesión aplica el tema de la cuenta: la nueva sigue al dispositivo y la existente conserva el suyo', async () => {
    localStorage.setItem('sportify_theme', 'light');
    renderProvider();

    await click('entrar con cuenta nueva');
    expect(localStorage.getItem('sportify_theme')).toBeNull();
    expect(meta()).toHaveAttribute('content', 'light dark');
    expect(html()).toHaveAttribute('data-theme', 'dark');

    await click('entrar con tema claro');
    expect(localStorage.getItem('sportify_theme')).toBe('light');
    expect(html()).toHaveAttribute('data-theme', 'light');
  });

  it('aplica el tema aunque el navegador no deje guardar en localStorage', async () => {
    renderProvider();
    const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('Datos del sitio bloqueados', 'SecurityError');
    });
    try {
      await click('claro');
      expect(html()).toHaveAttribute('data-theme', 'light');
      expect(meta()).toHaveAttribute('content', 'light');
    } finally {
      setItem.mockRestore();
    }
  });

  it('deja de escuchar al dispositivo al desmontarse', () => {
    const { unmount } = renderProvider();
    expect(device.listenerCount).toBe(1);

    unmount();

    expect(device.listenerCount).toBe(0);
  });
});

function SessionProbe() {
  const { user, isAuthenticated, login, logout, updateSessionUser } = useAuth();
  const { pathname } = useLocation();
  return (
    <div>
      <p>
        {isAuthenticated ? `${user?.nombre} (${user?.rol})` : 'sin sesión'} en {pathname}
      </p>
      <button type="button" onClick={() => login(testToken({ id: 'nuevo' }), member('system'), 'csrf-1')}>
        entrar
      </button>
      <button type="button" onClick={logout}>
        salir
      </button>
      <button type="button" onClick={() => updateSessionUser({ nombre: 'Mario Andrés' })}>
        cambiar nombre
      </button>
    </div>
  );
}

describe('AuthContext — sesión', () => {
  const renewed = (overrides: Partial<User> = {}) => ({
    token: testToken({ id: 'renovado' }),
    csrfToken: 'csrf-2',
    tokenExpira: '2026-11-25T16:50:00Z',
    usuario: { ...member('light'), ...overrides },
  });
  const status = () => screen.getByText(/ en \//).textContent;
  const advance = (milliseconds: number) =>
    act(async () => {
      await vi.advanceTimersByTimeAsync(milliseconds);
    });
  /** Lo que hace otra pestaña: cambia lo guardado y el navegador avisa a esta. */
  const inOtherTab = (change: () => void) =>
    act(() => {
      change();
      window.dispatchEvent(new StorageEvent('storage', { key: 'token' }));
    });
  const open = (token: string | null = testToken()) => {
    if (token) {
      localStorage.setItem('token', token);
      localStorage.setItem('user', JSON.stringify(member('dark')));
    }
    return render(
      <MemoryRouter initialEntries={['/member/dashboard']}>
        <AuthProvider>
          <SessionProbe />
        </AuthProvider>
      </MemoryRouter>
    );
  };

  beforeEach(() => {
    vi.useFakeTimers({ now: new Date('2026-11-25T15:00:00Z') });
    localStorage.clear();
    sessionStorage.clear();
    vi.mocked(authService.renew).mockReset();
  });

  afterEach(() => vi.useRealTimers());

  it('al renovarla guarda los tokens nuevos y pone al día el rol sin tocar el tema', async () => {
    vi.mocked(authService.renew).mockResolvedValue(renewed({ rol: UserRole.ENTRENADOR }));
    open(testToken({ minutes: 9 }));
    await advance(0);

    expect(status()).toBe('Mario (ENTRENADOR) en /member/dashboard');
    expect(localStorage.getItem('token')).toBe(renewed().token);
    expect(localStorage.getItem('csrf_token')).toBe('csrf-2');
    expect(JSON.parse(localStorage.getItem('user') ?? '{}').preferenciaTema).toBe('dark');
  });

  it('avisa a quien no la usa y con «Seguir conectado» continúa', async () => {
    vi.mocked(authService.renew).mockImplementation(async () => renewed());
    open();
    await advance(55 * 60_000);

    expect(screen.getByRole('dialog', { name: 'Tu sesión está por terminar' })).toBeInTheDocument();
    await click('Seguir conectado');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(localStorage.getItem('token')).toBe(renewed().token);
    expect(status()).toContain('Mario');
  });

  it('al vencer la cierra y deja escrito el motivo para la página de inicio', async () => {
    open();
    await advance(60 * 60_000);

    expect(status()).toContain('sin sesión');
    expect(localStorage.getItem('token')).toBeNull();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(readSessionNotice()).toBe('Tu sesión expiró. Inicia sesión de nuevo.');
  });

  it('cerrarla a propósito no deja ningún motivo, ni siquiera si luego llega un 401 pendiente', async () => {
    open();
    await click('salir');
    expect(status()).toContain('sin sesión');

    const originalAdapter = apiClient.defaults.adapter;
    apiClient.defaults.adapter = async (config) => {
      throw Object.assign(new Error('401'), { config, response: { status: 401, data: {}, headers: {}, config } });
    };
    try {
      await act(async () => {
        await apiClient.get('/api/plans').catch(() => undefined);
      });
    } finally {
      apiClient.defaults.adapter = originalAdapter;
    }
    expect(readSessionNotice()).toBeNull();
  });

  it('si la API no la renueva, explica por qué en la página de inicio', async () => {
    const originalAdapter = apiClient.defaults.adapter;
    vi.mocked(authService.renew).mockImplementation(() => apiClient.post('/api/auth/renew'));
    apiClient.defaults.adapter = async (config) => {
      throw Object.assign(new Error('401'), {
        config,
        response: {
          status: 401,
          data: { detail: 'La contraseña de la cuenta cambió. Inicia sesión de nuevo.' },
          headers: {},
          config,
        },
      });
    };
    try {
      open(testToken({ minutes: 9 }));
      await advance(0);
    } finally {
      apiClient.defaults.adapter = originalAdapter;
    }

    expect(status()).toBe('sin sesión en /login');
    expect(readSessionNotice()).toBe('La contraseña de la cuenta cambió. Inicia sesión de nuevo.');
  });

  it('si otra pestaña cierra la sesión, esta también y dice por qué', () => {
    open();
    inOtherTab(() => localStorage.clear());

    expect(status()).toContain('sin sesión');
    expect(readSessionNotice()).toBe('La sesión se cerró en otra pestaña.');
  });

  it('si otra pestaña la cerró porque venció, el motivo es ese', () => {
    open(testToken({ minutes: 1 }));
    vi.setSystemTime(Date.now() + 2 * 60_000);
    inOtherTab(() => localStorage.clear());

    expect(readSessionNotice()).toBe('Tu sesión expiró. Inicia sesión de nuevo.');
  });

  it('usa la sesión que renovó otra pestaña, sin salir de la página', () => {
    open(testToken({ minutes: 20 }));
    const token = testToken({ id: 'otra-pestaña' });
    inOtherTab(() => localStorage.setItem('token', token));

    expect(status()).toBe('Mario (MIEMBRO) en /member/dashboard');
  });

  it('si en otra pestaña entra otra persona, deja de mostrar lo de la anterior', () => {
    open();
    inOtherTab(() => {
      localStorage.setItem('user', JSON.stringify({ ...member('dark'), id: 9, nombre: 'Carla', rol: UserRole.ADMIN }));
      localStorage.setItem('token', testToken({ id: 'carla' }));
    });

    expect(status()).toBe('Carla (ADMIN) en /');
  });

  it('una renovación que llega tarde no revive la sesión cerrada', async () => {
    let finish: (value: ReturnType<typeof renewed>) => void = () => undefined;
    vi.mocked(authService.renew).mockImplementation(() => new Promise((resolve) => (finish = resolve)));
    open(testToken({ minutes: 9 }));
    await advance(0);
    expect(authService.renew).toHaveBeenCalledTimes(1);

    await click('salir');
    await act(async () => finish(renewed()));

    expect(localStorage.getItem('token')).toBeNull();
    expect(status()).toContain('sin sesión');
  });

  it('entrar borra el motivo anterior y los cambios del usuario quedan guardados', async () => {
    sessionStorage.setItem('session_notice', 'Tu sesión expiró. Inicia sesión de nuevo.');
    open(null);
    expect(status()).toContain('sin sesión');

    await click('entrar');
    await click('cambiar nombre');

    expect(status()).toContain('Mario Andrés (MIEMBRO)');
    expect(JSON.parse(localStorage.getItem('user') ?? '{}').nombre).toBe('Mario Andrés');
    expect(localStorage.getItem('csrf_token')).toBe('csrf-1');
    expect(readSessionNotice()).toBeNull();
  });
});
