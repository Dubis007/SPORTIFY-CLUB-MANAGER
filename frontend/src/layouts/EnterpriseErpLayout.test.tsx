import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import AdminLayout from './AdminLayout';
import AccountantLayout from './AccountantLayout';
import CoachLayout from './CoachLayout';
import MemberLayout from './MemberLayout';
import { UserRole } from '../models';
import { microserviceClient } from '../services/api/microserviceClient';

let mockCurrentUser: {
  id: number;
  nombre: string;
  apellido: string;
  correo: string;
  rol: UserRole;
  activo: boolean;
} | null = null;

const mockLogout = vi.fn();

vi.mock('../context/AuthContext', () => ({
  useAuth: () => ({
    user: mockCurrentUser,
    token: 'mock-jwt-token',
    isAuthenticated: !!mockCurrentUser,
    login: vi.fn(),
    logout: mockLogout,
    themePreference: 'system',
    resolvedTheme: 'dark',
    systemTheme: 'dark',
    setThemePreference: vi.fn(),
  }),
}));

vi.mock('../services/api/microserviceClient', () => ({
  microserviceClient: {
    checkEcosystemHealth: vi.fn(),
    auditSession: vi.fn(),
  },
}));

describe('EnterpriseErpLayout — Interfaces Independientes Centradas por Rol', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(microserviceClient.checkEcosystemHealth).mockResolvedValue({
      coreApi: { online: true, status: 'Healthy', latencyMs: 12 },
      ms1Auth: { online: true, status: 'Healthy', activeSessions: 1, port: 5101 },
      ms2Reports: { online: true, status: 'Healthy', engine: 'Zod', port: 5102 },
      checkedAt: '2026-11-07T10:00:00Z',
    });
    vi.mocked(microserviceClient.auditSession).mockResolvedValue({
      userId: '1',
      email: 'admin@sportify.com',
      role: 'ADMIN',
      activeSessionCount: 1,
      revokedSessionsCount: 0,
      revokedSessionIds: [],
      coreApiReachable: true,
      auditedAt: '2026-11-07T10:00:00Z',
    });
  });

  it('muestra telemetría de servicios y sesiones únicamente para el rol ADMIN sin selector de suplantación', async () => {
    mockCurrentUser = {
      id: 1,
      nombre: 'Ana',
      apellido: 'Admin',
      correo: 'admin@sportify.com',
      rol: UserRole.ADMIN,
      activo: true,
    };

    render(
      <MemoryRouter initialEntries={['/admin/dashboard']}>
        <Routes>
          <Route element={<AdminLayout />}>
            <Route path="/admin/dashboard" element={<div>Contenido Admin</div>} />
          </Route>
        </Routes>
      </MemoryRouter>
    );

    await waitFor(() => {
      expect(microserviceClient.checkEcosystemHealth).toHaveBeenCalledTimes(1);
    });

    expect(screen.getByTestId('admin-nodes-health')).toBeInTheDocument();
    expect(screen.getByTestId('admin-session-telemetry')).toBeInTheDocument();
    // La telemetría de la sesión queda dentro de la región de la barra lateral, como la navegación
    expect(screen.getByRole('complementary')).toContainElement(screen.getByTestId('admin-session-telemetry'));
    expect(screen.getByText('Dashboard Ejecutivo')).toBeInTheDocument();
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument();

    // Accesibilidad (A11y): Verifica Skip Link y atributo alt en el logotipo institucional
    expect(screen.getByRole('link', { name: /Saltar al contenido principal/i })).toBeInTheDocument();
    // El logotipo sale de un recurso del proyecto (no del antiguo /vite.svg) y reserva su espacio con dimensiones fijas
    const logo = screen.getByAltText('Logotipo institucional de Sportify Club');
    expect(logo).toBeInTheDocument();
    expect(logo.getAttribute('src') ?? '').toMatch(/^data:image\/svg\+xml|sportify-logo/);
    expect(logo).toHaveAttribute('width', '20');
    expect(logo).toHaveAttribute('height', '20');

    // El tema se elige en un panel de la barra superior con claro, oscuro y según el sistema
    expect(screen.getByRole('button', { name: 'Tema de la pantalla: según el sistema (ahora oscuro)' })).toBeInTheDocument();
  });

  it('oculta telemetría técnica y expone solo herramientas contables con pestañas activas para CONTADOR', () => {
    mockCurrentUser = {
      id: 2,
      nombre: 'Carlos',
      apellido: 'Contador',
      correo: 'contador@sportify.com',
      rol: UserRole.CONTADOR,
      activo: true,
    };

    render(
      <MemoryRouter initialEntries={['/accountant/dashboard?tab=manual']}>
        <Routes>
          <Route element={<AccountantLayout />}>
            <Route path="/accountant/dashboard" element={<div>Vista Contable</div>} />
          </Route>
        </Routes>
      </MemoryRouter>
    );

    expect(microserviceClient.checkEcosystemHealth).not.toHaveBeenCalled();
    expect(screen.queryByTestId('admin-nodes-health')).not.toBeInTheDocument();
    expect(screen.queryByTestId('admin-session-telemetry')).not.toBeInTheDocument();

    expect(screen.getByText('Sesión activa')).toBeInTheDocument();
    expect(screen.getByText('Auditoría de Pagos')).toBeInTheDocument();
    expect(screen.queryByText('Sedes e Instalaciones')).not.toBeInTheDocument();

    const manualLink = screen.getByRole('link', { name: /Registrar Pago Manual/i });
    const pagosLink = screen.getByRole('link', { name: /Auditoría de Pagos/i });
    expect(manualLink.className).toContain('border-blue-500');
    expect(pagosLink.className).toContain('border-transparent');
  });

  it('aísla las vistas de ENTRENADOR y MIEMBRO mostrando exclusivamente sus opciones necesarias', () => {
    mockCurrentUser = {
      id: 3,
      nombre: 'Elena',
      apellido: 'Coach',
      correo: 'entrenador@sportify.com',
      rol: UserRole.ENTRENADOR,
      activo: true,
    };

    const { unmount } = render(
      <MemoryRouter initialEntries={['/coach/dashboard']}>
        <Routes>
          <Route element={<CoachLayout />}>
            <Route path="/coach/dashboard" element={<div>Vista Coach</div>} />
          </Route>
        </Routes>
      </MemoryRouter>
    );

    expect(screen.getByText('Entrenamientos y Asistencia')).toBeInTheDocument();
    expect(screen.queryByText('Pagos Financieros')).not.toBeInTheDocument();
    expect(screen.queryByTestId('admin-nodes-health')).not.toBeInTheDocument();
    unmount();

    mockCurrentUser = {
      id: 4,
      nombre: 'Mario',
      apellido: 'Miembro',
      correo: 'miembro@sportify.com',
      rol: UserRole.MIEMBRO,
      activo: true,
    };

    render(
      <MemoryRouter initialEntries={['/member/dashboard?tab=membresias']}>
        <Routes>
          <Route element={<MemberLayout />}>
            <Route path="/member/dashboard" element={<div>Vista Miembro</div>} />
          </Route>
        </Routes>
      </MemoryRouter>
    );

    expect(screen.getByText('Membresías y Pagos')).toBeInTheDocument();
    expect(screen.getByText('Mis Actividades y Torneos')).toBeInTheDocument();
    expect(screen.queryByText('Gestión Usuarios')).not.toBeInTheDocument();
    expect(screen.queryByTestId('admin-session-telemetry')).not.toBeInTheDocument();
  });
});

/**
 * jsdom no implementa matchMedia. Simula el ancho de la pantalla para la consulta con la que el menú pasa de panel del
 * teléfono a barra lateral, y permite cambiarlo como al girar una tableta.
 */
const mockScreenWidth = (initial: number) => {
  type Listener = (event: MediaQueryListEvent) => void;
  let width = initial;
  const listeners = new Set<Listener>();
  const sidebar = {
    media: '(min-width: 768px)',
    get matches() {
      return width >= 768;
    },
    addEventListener: (_type: 'change', listener: Listener) => listeners.add(listener),
    removeEventListener: (_type: 'change', listener: Listener) => listeners.delete(listener),
  };

  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: (media: string) => {
      if (media !== sidebar.media) throw new Error(`Consulta no simulada: ${media}`);
      return sidebar;
    },
  });

  return {
    resize(next: number) {
      width = next;
      act(() => listeners.forEach((listener) => listener({ matches: sidebar.matches } as MediaQueryListEvent)));
    },
    get listenerCount() {
      return listeners.size;
    },
    restore() {
      Reflect.deleteProperty(window, 'matchMedia');
    },
  };
};

describe('EnterpriseErpLayout — menú lateral en el teléfono', () => {
  let screenWidth: ReturnType<typeof mockScreenWidth>;

  const renderCoach = () =>
    render(
      <MemoryRouter initialEntries={['/coach/dashboard']}>
        <Routes>
          <Route element={<CoachLayout />}>
            <Route path="/coach/dashboard" element={<div>Vista Coach</div>} />
            <Route path="/coach/athletes" element={<div>Vista Deportistas</div>} />
          </Route>
        </Routes>
      </MemoryRouter>
    );

  const menuButton = () => screen.getByRole('button', { name: 'Abrir menú de navegación', hidden: true });
  /** El panel, también cuando está cerrado e inerte: el contenedor del <aside> con la marca, la navegación y la sesión */
  const drawer = () => screen.getByRole('complementary', { hidden: true }).parentElement as HTMLElement;
  const isInert = (element: HTMLElement) => element.closest('[inert]') !== null;
  const openMenu = () => fireEvent.click(menuButton());

  const expectClosed = () => {
    expect(drawer()).toHaveAttribute('inert');
    expect(drawer()).not.toHaveAttribute('aria-modal');
    expect(menuButton()).toHaveAttribute('aria-expanded', 'false');
    expect(isInert(screen.getByRole('main', { hidden: true }))).toBe(false);
    expect(screen.queryByTestId('mobile-menu-backdrop')).not.toBeInTheDocument();
  };

  beforeEach(() => {
    mockCurrentUser = {
      id: 3,
      nombre: 'Elena',
      apellido: 'Coach',
      correo: 'entrenador@sportify.com',
      rol: UserRole.ENTRENADOR,
      activo: true,
    };
    screenWidth = mockScreenWidth(390);
  });

  afterEach(() => screenWidth.restore());

  it('cerrado queda inerte (fuera del Tab y de los lectores) y el botón dice qué controla', () => {
    renderCoach();

    expect(drawer()).toHaveAttribute('role', 'dialog');
    expectClosed();
    expect(menuButton()).toHaveAttribute('aria-controls', drawer().id);
    expect(drawer().id).not.toBe('');
  });

  it('abierto es un diálogo modal con nombre: el foco entra y lo de atrás queda inerte', () => {
    renderCoach();
    openMenu();

    const dialog = screen.getByRole('dialog', { name: 'Menú de navegación' });
    expect(dialog).toBe(drawer());
    expect(dialog).toHaveAttribute('aria-modal', 'true');
    expect(dialog).not.toHaveAttribute('inert');
    expect(menuButton()).toHaveAttribute('aria-expanded', 'true');
    expect(screen.getByRole('button', { name: 'Cerrar menú lateral' })).toHaveFocus();

    expect(isInert(screen.getByRole('main', { hidden: true }))).toBe(true);
    expect(isInert(screen.getByRole('banner', { hidden: true }))).toBe(true);
    expect(isInert(screen.getByRole('link', { name: 'Saltar al contenido principal', hidden: true }))).toBe(true);
    expect(screen.getByTestId('mobile-menu-backdrop')).toHaveAttribute('aria-hidden', 'true');
  });

  it('Esc lo cierra y devuelve el foco al botón que lo abrió', () => {
    renderCoach();
    openMenu();

    fireEvent.keyDown(screen.getByRole('button', { name: 'Cerrar menú lateral' }), { key: 'Escape' });

    expectClosed();
    expect(menuButton()).toHaveFocus();
  });

  it('Esc dentro de un <dialog> abierto encima (como el aviso de fin de sesión) no cierra el menú', () => {
    renderCoach();
    openMenu();
    const dialog = document.createElement('dialog');
    dialog.setAttribute('open', '');
    const button = document.createElement('button');
    dialog.append(button);
    document.body.append(dialog);

    fireEvent.keyDown(button, { key: 'Escape' });

    expect(drawer()).toHaveAttribute('aria-modal', 'true');
    dialog.remove();
  });

  it('la X y tocar el fondo también lo cierran y el foco vuelve al botón', () => {
    renderCoach();

    openMenu();
    fireEvent.click(screen.getByRole('button', { name: 'Cerrar menú lateral' }));
    expectClosed();
    expect(menuButton()).toHaveFocus();

    openMenu();
    fireEvent.click(screen.getByTestId('mobile-menu-backdrop'));
    expectClosed();
    expect(menuButton()).toHaveFocus();
  });

  it('elegir una página navega, cierra el menú y deja el foco en el botón', () => {
    renderCoach();
    openMenu();

    fireEvent.click(screen.getByRole('link', { name: /Deportistas y Categorías/ }));

    expect(screen.getByText('Vista Deportistas')).toBeInTheDocument();
    expectClosed();
    expect(menuButton()).toHaveFocus();
  });

  it('si la pantalla pasa a escritorio con el menú abierto, queda como barra lateral y la página responde', () => {
    renderCoach();
    openMenu();

    screenWidth.resize(1024);

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(drawer()).not.toHaveAttribute('role');
    expect(drawer()).not.toHaveAttribute('aria-modal');
    expect(drawer()).not.toHaveAttribute('aria-label');
    expect(drawer()).not.toHaveAttribute('inert');
    expect(isInert(screen.getByRole('main', { hidden: true }))).toBe(false);
    // El botón de cerrar se oculta en escritorio: el foco pasa al enlace de la página actual
    expect(screen.getByRole('link', { name: /Panel Principal/ })).toHaveFocus();

    screenWidth.resize(390);
    expect(drawer()).toHaveAttribute('role', 'dialog');
    expectClosed();
  });

  it('en escritorio es la barra lateral de siempre y deja de escuchar el ancho al desmontarse', () => {
    screenWidth.resize(1440);
    const { unmount } = renderCoach();

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(drawer()).not.toHaveAttribute('inert');
    expect(screen.getByRole('link', { name: /Panel Principal/ })).toHaveAttribute('aria-current', 'page');
    expect(screenWidth.listenerCount).toBe(1);

    unmount();
    expect(screenWidth.listenerCount).toBe(0);
  });

  it('en escritorio la marca, la navegación y el estado de la sesión quedan dentro de una región de la página', () => {
    screenWidth.resize(1440);
    renderCoach();

    // Sin rol el contenedor no es una región: la da el <aside> de adentro, para saltar a ella con el lector de pantalla
    const lateral = screen.getByRole('complementary');
    expect(drawer()).not.toHaveAttribute('role');
    expect(lateral).toContainElement(screen.getByAltText('Logotipo institucional de Sportify Club'));
    expect(lateral).toContainElement(screen.getByRole('navigation', { name: 'Navegación principal del módulo' }));
    expect(lateral).toContainElement(screen.getByText('Sesión activa'));
  });
});
