import { useCallback, useEffect, useId, useRef, useState } from 'react';
import { Outlet, Link, useLocation, useNavigate } from 'react-router-dom';
import {
  LogOut,
  User as UserIcon,
  Menu,
  X,
  CheckCircle2,
  ShieldAlert,
  ArrowLeft,
  type LucideIcon,
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import AlertsPopoverButton from '../components/alerts/AlertsPopoverButton';
import ThemePopoverButton from '../components/theme/ThemePopoverButton';
import { clearSupportClub, readSupportClub, subscribeToSupportClub } from '../utils/supportClubStore';
// Se importa como recurso del código: si el archivo falta, la compilación falla en lugar de mostrar un logo roto
import sportifyLogo from '../assets/sportify-logo.svg';

export interface ErpNavItem {
  label: string;
  to: string;
  icon: LucideIcon;
  section?: string;
  badge?: string;
}

interface EnterpriseErpLayoutProps {
  roleTitle: string;
  roleSubtitle: string;
  roleAccentLabel: string;
  navItems: ErpNavItem[];
  hideClubAlerts?: boolean;
}

/** Desde md (768 px) el menú es la barra lateral fija; con menos ancho es un panel que se abre encima de la página. */
const SIDEBAR_QUERY = '(min-width: 768px)';

const sidebarQuery = (): MediaQueryList | null =>
  typeof window !== 'undefined' && typeof window.matchMedia === 'function' ? window.matchMedia(SIDEBAR_QUERY) : null;

export default function EnterpriseErpLayout({
  roleTitle,
  roleSubtitle,
  roleAccentLabel,
  navItems,
  hideClubAlerts = false,
}: EnterpriseErpLayoutProps) {
  const { user, logout } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();

  const [supportClub, setSupportClubState] = useState(readSupportClub);
  useEffect(() => subscribeToSupportClub(() => setSupportClubState(readSupportClub())), []);
  const isSuperAdmin = String(user?.rol ?? '').toUpperCase() === 'SUPERADMIN';
  const isOperatingInSupportMode = isSuperAdmin && supportClub !== null && !location.pathname.startsWith('/superadmin');

  const handleExitSupportMode = () => {
    clearSupportClub();
    navigate('/superadmin');
  };

  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  // Sin matchMedia (pruebas en jsdom) se queda la barra lateral de escritorio
  const [isSidebar, setIsSidebar] = useState(() => sidebarQuery()?.matches ?? true);
  const drawerOpen = mobileMenuOpen && !isSidebar;
  const drawerId = useId();
  const drawerRef = useRef<HTMLDivElement>(null);
  const menuButtonRef = useRef<HTMLButtonElement>(null);
  const closeButtonRef = useRef<HTMLButtonElement>(null);
  const returnFocus = useRef(false);

  const closeDrawer = useCallback(() => {
    returnFocus.current = true;
    setMobileMenuOpen(false);
  }, []);

  // El panel del teléfono es un diálogo modal hecho a mano (el mismo elemento es la barra lateral en escritorio):
  // al abrir, el foco entra; al cerrar, vuelve al botón. Va después de pintar, cuando ya no hay nada inerte en medio.
  useEffect(() => {
    if (drawerOpen) {
      closeButtonRef.current?.focus({ preventScroll: true });
    } else if (returnFocus.current) {
      menuButtonRef.current?.focus({ preventScroll: true });
    }
    returnFocus.current = false;
  }, [drawerOpen]);

  // Esc cierra el panel. Se escucha en el documento porque un elemento común no recibe el `cancel` de <dialog>.
  useEffect(() => {
    if (!drawerOpen) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== 'Escape' || event.defaultPrevented) return;
      // Un <dialog> abierto encima, como el aviso de fin de sesión, maneja su propio Esc
      if (event.target instanceof Element && event.target.closest('dialog[open]')) return;
      closeDrawer();
    };
    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  }, [drawerOpen, closeDrawer]);

  // Al pasar al ancho de escritorio (p. ej. girando una tableta) el panel abierto queda como barra lateral, sin nada
  // inerte. Si el foco estaba en el botón de cerrar, que ahí se oculta, pasa al enlace de la página actual.
  useEffect(() => {
    const query = sidebarQuery();
    if (!query) return;
    const onChange = (event: MediaQueryListEvent) => {
      setIsSidebar(event.matches);
      if (!event.matches) return;
      const drawer = drawerRef.current;
      const wasOpen = drawer?.getAttribute('aria-modal') === 'true';
      setMobileMenuOpen(false);
      const focused = document.activeElement;
      if (drawer && wasOpen && (!focused || focused === document.body || focused === closeButtonRef.current)) {
        const link = drawer.querySelector<HTMLElement>('a[aria-current="page"]') ?? drawer.querySelector<HTMLElement>('a');
        link?.focus({ preventScroll: true });
      }
    };
    query.addEventListener('change', onChange);
    return () => query.removeEventListener('change', onChange);
  }, []);

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  const isNavItemActive = (itemTo: string) => {
    const [targetPath, targetSearch] = itemTo.split('?');
    if (location.pathname !== targetPath) return false;

    if (targetSearch) {
      const currentTab = new URLSearchParams(location.search).get('tab');
      const targetTab = new URLSearchParams(targetSearch).get('tab');
      if (!currentTab) {
        return navItems[0]?.to === itemTo;
      }
      return currentTab === targetTab;
    }

    return true;
  };

  const sections = Array.from(new Set(navItems.map((i) => i.section || 'MENÚ PRINCIPAL')));

  return (
    <div className="min-h-screen bg-slate-950 text-slate-100 flex">
      {/* Enlace de salto al contenido principal para teclado y lectores de pantalla (WCAG 2.4.1) */}
      <a
        href="#main-content"
        inert={drawerOpen}
        className="sr-only focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50 focus:px-4 focus:py-2 focus:rounded-xl focus:bg-blue-600 focus:text-white focus:text-xs focus:font-semibold focus:shadow-lg"
      >
        Saltar al contenido principal
      </a>

      {/* Fondo del panel del teléfono: tocarlo lo cierra. No es un botón: con el teclado se cierra con Esc o con la X. */}
      {drawerOpen && (
        <div
          aria-hidden="true"
          data-testid="mobile-menu-backdrop"
          onClick={closeDrawer}
          className="fixed inset-0 z-30 bg-slate-950/70 backdrop-blur-xs md:hidden"
        />
      )}

      {/* Barra lateral en escritorio. En el teléfono es un diálogo modal: cerrado queda inerte (fuera del Tab y de los
          lectores de pantalla) y abierto deja inerte el resto de la página. */}
      <div
        ref={drawerRef}
        id={drawerId}
        role={isSidebar ? undefined : 'dialog'}
        aria-modal={drawerOpen ? true : undefined}
        aria-label={isSidebar ? undefined : 'Menú de navegación'}
        inert={!isSidebar && !drawerOpen}
        className={`fixed inset-y-0 left-0 z-40 w-64 bg-slate-900 border-r border-slate-800/90 flex flex-col transition-transform duration-200 motion-reduce:transition-none md:translate-x-0 ${
          drawerOpen ? 'translate-x-0' : '-translate-x-full'
        }`}
      >
        {/* En escritorio el contenedor no tiene rol (no es un diálogo) y por eso no es una región: el <aside> deja la
            marca, la navegación y el estado de la sesión dentro de una, para que el lector de pantalla salte a ellas. */}
        <aside className="flex-1 min-h-0 flex flex-col">
          {/* Cabecera Institucional del Sidebar */}
          <div className="h-16 px-5 flex items-center justify-between border-b border-slate-800/90 bg-slate-950/40">
            <div className="flex items-center gap-3 min-w-0">
              <div className="w-9 h-9 rounded-lg bg-blue-600/20 border border-blue-500/30 flex items-center justify-center text-blue-400 shadow-inner shrink-0">
                <img
                  src={sportifyLogo}
                  alt="Logotipo institucional de Sportify Club"
                  width={20}
                  height={20}
                  className="w-5 h-5"
                />
              </div>
              <div className="min-w-0">
                <span className="font-bold text-sm tracking-wider text-slate-100 block truncate">
                  {isOperatingInSupportMode && supportClub
                    ? supportClub.nombre.toUpperCase()
                    : user?.clubNombre
                      ? user.clubNombre.toUpperCase()
                      : 'SPORTIFY CLUB'}
                </span>
                <p className="text-[11px] text-slate-300 font-medium truncate">
                  {isOperatingInSupportMode ? 'Soporte SuperAdmin' : roleTitle}
                </p>
              </div>
            </div>
            <button
              ref={closeButtonRef}
              type="button"
              onClick={closeDrawer}
              className="md:hidden text-slate-300 hover:text-slate-100 p-1 rounded-lg"
              aria-label="Cerrar menú lateral"
            >
              <X size={18} aria-hidden="true" />
            </button>
          </div>

          {/* Navegación independiente centrada en el rol */}
          <nav
            className="flex-1 overflow-y-auto py-5 px-3 space-y-6"
            aria-label="Navegación principal del módulo"
          >
            {sections.map((section) => (
              <div key={section}>
                <p className="px-3 mb-2 text-[11px] font-bold uppercase tracking-wider text-slate-400">
                  {section}
                </p>
                <div className="space-y-1">
                  {navItems
                    .filter((item) => (item.section || 'MENÚ PRINCIPAL') === section)
                    .map((item) => {
                      const Icon = item.icon;
                      const active = isNavItemActive(item.to);
                      return (
                        <Link
                          key={item.to}
                          to={item.to}
                          aria-current={active ? 'page' : undefined}
                          onClick={drawerOpen ? closeDrawer : undefined}
                          className={`group flex items-center justify-between px-3 py-2.5 rounded-lg text-sm font-medium transition-all ${
                            active
                              ? 'bg-blue-600/15 text-blue-300 border-l-2 border-blue-500 shadow-sm'
                              : 'text-slate-300 hover:text-slate-100 hover:bg-slate-800/60 border-l-2 border-transparent'
                          }`}
                        >
                          <div className="flex items-center gap-3 min-w-0">
                            <Icon
                              size={18}
                              aria-hidden="true"
                              className={
                                active
                                  ? 'text-blue-400 shrink-0'
                                  : 'text-slate-400 group-hover:text-slate-200 shrink-0 transition-colors'
                              }
                            />
                            <span className="truncate">{item.label}</span>
                          </div>
                          {item.badge && (
                            <span className="ml-2 px-1.5 py-0.5 text-[10px] font-bold rounded bg-slate-800 text-slate-200 border border-slate-700">
                              {item.badge}
                            </span>
                          )}
                        </Link>
                      );
                    })}
                </div>
              </div>
            ))}
          </nav>

          {/* Pie del Sidebar: estado limpio de sesión para todos los roles */}
          <div className="p-3.5 m-3 rounded-xl bg-slate-950/60 border border-slate-800/80 flex items-center justify-between text-xs">
            <span className="flex items-center gap-1.5 text-slate-200 font-medium truncate">
              <CheckCircle2 size={14} className="text-emerald-400 shrink-0" aria-hidden="true" />
              Sesión activa
            </span>
            <span className="px-2 py-0.5 rounded-md bg-blue-500/10 text-blue-300 border border-blue-500/20 text-[10px] font-bold uppercase">
              {roleAccentLabel}
            </span>
          </div>
        </aside>
      </div>

      {/* Contenedor derecho (Top Bar + Área Principal) */}
      <div inert={drawerOpen} className="flex-1 flex flex-col md:pl-64 min-w-0">
        {/* Barra Superior Limpia y Centrada en el Usuario */}
        <header className="sticky top-0 z-20 h-16 bg-slate-900/90 backdrop-blur-md border-b border-slate-800/90 px-4 sm:px-6 lg:px-8 flex items-center justify-between gap-4">
          <div className="flex items-center gap-3 min-w-0">
            <button
              ref={menuButtonRef}
              type="button"
              onClick={() => setMobileMenuOpen(true)}
              aria-expanded={drawerOpen}
              aria-controls={drawerId}
              className="md:hidden p-2 rounded-lg text-slate-300 hover:text-slate-100 hover:bg-slate-800"
              aria-label="Abrir menú de navegación"
            >
              <Menu size={20} aria-hidden="true" />
            </button>
            <div className="hidden sm:block min-w-0">
              <p className="text-xs font-semibold uppercase tracking-wider text-slate-300 truncate">
                {roleSubtitle}
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2 sm:gap-3 flex-wrap justify-end">
            {/* Tema de la pantalla (claro, oscuro o según el sistema) + Panel de Alertas In-App + Identidad del Usuario */}
            <div className="flex items-center gap-2 pl-2">
              <ThemePopoverButton />

              {!hideClubAlerts && <AlertsPopoverButton />}

              <div className="w-8 h-8 rounded-lg bg-slate-800 border border-slate-700 flex items-center justify-center text-slate-200">
                <UserIcon size={15} aria-hidden="true" />
              </div>
              <div className="hidden sm:block text-left">
                <p className="text-xs font-semibold text-slate-100 leading-tight">
                  {user?.nombre} {user?.apellido}
                </p>
                <p className="text-[11px] text-slate-300 leading-tight">{user?.correo}</p>
              </div>
              <button
                type="button"
                onClick={handleLogout}
                aria-label="Cerrar sesión"
                className="ml-1 inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-semibold bg-slate-800/90 hover:bg-rose-950/60 text-slate-200 hover:text-rose-300 border border-slate-700/80 hover:border-rose-800/60 transition-colors"
                title="Cerrar sesión"
              >
                <LogOut size={14} aria-hidden="true" />
                <span className="hidden sm:inline">Salir</span>
              </button>
            </div>
          </div>
        </header>

        {isOperatingInSupportMode && supportClub && (
          <div
            role="status"
            data-testid="superadmin-support-banner"
            className="bg-amber-500/15 border-b border-amber-500/40 px-4 sm:px-6 lg:px-8 py-2.5 flex flex-wrap items-center justify-between gap-3"
          >
            <div className="flex items-center gap-2 text-xs font-semibold text-amber-200">
              <ShieldAlert size={16} className="text-amber-400 shrink-0" aria-hidden="true" />
              <span>
                Modo Soporte Operativo SuperAdmin · Operando en el club:{' '}
                <strong className="font-bold text-slate-100">{supportClub.nombre}</strong> ({supportClub.codigo})
              </span>
            </div>
            <button
              type="button"
              onClick={handleExitSupportMode}
              className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-semibold bg-blue-600 hover:bg-blue-700 text-white transition-colors"
            >
              <ArrowLeft size={14} aria-hidden="true" />
              Volver a Consola SuperAdmin
            </button>
          </div>
        )}

        {/* Área de Contenido Principal */}
        <main
          id="main-content"
          tabIndex={-1}
          className="erp-main-canvas flex-1 p-4 sm:p-6 lg:p-8 max-w-[1600px] w-full mx-auto focus:outline-none"
        >
          <Outlet />
        </main>
      </div>
    </div>
  );
}
