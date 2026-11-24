import { act, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthProvider, useAuth } from './AuthContext';
import { profileService } from '../services/profile/profileService';
import { UserRole, type User } from '../models';
import { mockSystemColorScheme } from '../test/systemColorScheme';

vi.mock('react-hot-toast', () => ({
  default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock('../services/profile/profileService', () => ({
  profileService: { updateThemePreference: vi.fn() },
}));

const base64Url = (value: object) =>
  btoa(JSON.stringify(value)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');
// Token con la forma de un JWT y vencimiento dentro de una hora: AuthContext solo revisa su estructura y `exp`
const validToken = () =>
  `${base64Url({ alg: 'HS256', typ: 'JWT' })}.${base64Url({ exp: Math.floor(Date.now() / 1000) + 3600 })}.firma`;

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
