import { act, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import ThemePopoverButton, { THEME_PANEL_ID } from './ThemePopoverButton';
import { AuthProvider } from '../../context/AuthContext';
import { mockSystemColorScheme } from '../../test/systemColorScheme';

vi.mock('react-hot-toast', () => ({
  default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock('../../services/profile/profileService', () => ({
  profileService: { updateThemePreference: vi.fn() },
}));

const renderButton = () =>
  render(
    <MemoryRouter>
      <AuthProvider>
        <ThemePopoverButton />
      </AuthProvider>
    </MemoryRouter>
  );

// El panel es un popover cerrado mientras no se abra: sus controles se buscan con hidden: true
const option = (name: string | RegExp) => screen.getByRole('radio', { name, hidden: true });

describe('ThemePopoverButton — tema claro, oscuro o según el sistema', () => {
  let device: ReturnType<typeof mockSystemColorScheme>;

  beforeEach(() => {
    localStorage.clear();
    device = mockSystemColorScheme('dark');
  });

  afterEach(() => {
    device.restore();
    document.documentElement.removeAttribute('data-theme');
  });

  it('abre un popover nativo con las tres opciones y "según el sistema" dice qué usa el dispositivo', () => {
    renderButton();

    const trigger = screen.getByRole('button', { name: 'Tema de la pantalla: según el sistema (ahora oscuro)' });
    expect(trigger).toHaveAttribute('popovertarget', THEME_PANEL_ID);

    const panel = document.getElementById(THEME_PANEL_ID)!;
    expect(panel.tagName).toBe('DIALOG');
    expect(panel).toHaveAttribute('popover', 'auto');
    // jsdom no expone el rol de un <dialog> cerrado: se verifica que su nombre sea el título del panel
    const titleId = panel.getAttribute('aria-labelledby') ?? '';
    expect(document.getElementById(titleId)).toHaveTextContent('Tema de la pantalla');
    expect(screen.getByRole('group', { name: '¿Cómo quieres ver Sportify?', hidden: true })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Cerrar el panel de tema', hidden: true })).toHaveAttribute(
      'popovertargetaction',
      'hide'
    );

    expect(option('Claro')).not.toBeChecked();
    expect(option('Oscuro')).not.toBeChecked();
    const sistema = option('Según el sistema (ahora oscuro)');
    expect(sistema).toBeChecked();
    // Al abrirse, el navegador enfoca la opción elegida
    expect(sistema).toHaveAttribute('autofocus');
  });

  it('elegir una opción la aplica en el momento y la marca como elegida', async () => {
    renderButton();

    await act(async () => {
      fireEvent.click(option('Claro'));
    });

    expect(option('Claro')).toBeChecked();
    expect(option('Claro')).toHaveAttribute('autofocus');
    expect(option(/Según el sistema/)).not.toHaveAttribute('autofocus');
    expect(screen.getByRole('button', { name: 'Tema de la pantalla: claro' })).toBeInTheDocument();
    expect(document.documentElement).toHaveAttribute('data-theme', 'light');
  });

  it('con un tema fijado siempre se puede volver a "según el sistema"', async () => {
    localStorage.setItem('sportify_theme', 'light');
    renderButton();
    expect(screen.getByRole('button', { name: 'Tema de la pantalla: claro' })).toBeInTheDocument();

    await act(async () => {
      fireEvent.click(option(/Según el sistema/));
    });

    expect(localStorage.getItem('sportify_theme')).toBeNull();
    expect(document.documentElement).toHaveAttribute('data-theme', 'dark');
  });

  it('la opción del sistema se actualiza cuando el dispositivo cambia de tema', () => {
    renderButton();

    act(() => device.change('light'));

    expect(option('Según el sistema (ahora claro)')).toBeChecked();
    expect(screen.getByRole('button', { name: 'Tema de la pantalla: según el sistema (ahora claro)' })).toBeInTheDocument();
  });
});
