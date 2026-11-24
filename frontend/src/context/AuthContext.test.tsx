import { act, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthProvider, useAuth } from './AuthContext';

vi.mock('react-hot-toast', () => ({
  default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock('../services/profile/profileService', () => ({
  profileService: { updateThemePreference: vi.fn() },
}));

function ThemeProbe() {
  const { theme, toggleTheme } = useAuth();
  return (
    <button type="button" onClick={() => void toggleTheme()}>
      tema {theme}
    </button>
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

describe('AuthContext — preferencia de tema', () => {
  beforeEach(() => {
    localStorage.clear();
    // La meta que trae index.html
    const meta = document.createElement('meta');
    meta.name = 'color-scheme';
    meta.content = 'dark';
    document.head.appendChild(meta);
  });

  afterEach(() => {
    document.head.querySelector('meta[name="color-scheme"]')?.remove();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.style.colorScheme = '';
  });

  it('al alternar actualiza data-theme, la meta color-scheme y la preferencia guardada', async () => {
    renderProvider();
    expect(document.documentElement).toHaveAttribute('data-theme', 'dark');

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'tema dark' }));
    });

    expect(document.documentElement).toHaveAttribute('data-theme', 'light');
    expect(document.querySelector('meta[name="color-scheme"]')).toHaveAttribute('content', 'light');
    expect(localStorage.getItem('sportify_theme')).toBe('light');
  });

  it('sigue el cambio de tema hecho en otra pestaña (evento storage)', () => {
    renderProvider();

    act(() => {
      window.dispatchEvent(new StorageEvent('storage', { key: 'sportify_theme', newValue: 'light' }));
    });

    expect(screen.getByRole('button', { name: 'tema light' })).toBeInTheDocument();
    expect(document.documentElement).toHaveAttribute('data-theme', 'light');
    expect(document.querySelector('meta[name="color-scheme"]')).toHaveAttribute('content', 'light');
  });

  it('aplica el tema aunque el navegador no deje guardar en localStorage', async () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('Datos del sitio bloqueados', 'SecurityError');
    });
    try {
      renderProvider();
      await act(async () => {
        fireEvent.click(screen.getByRole('button', { name: 'tema dark' }));
      });
      expect(document.documentElement).toHaveAttribute('data-theme', 'light');
    } finally {
      setItem.mockRestore();
    }
  });
});
