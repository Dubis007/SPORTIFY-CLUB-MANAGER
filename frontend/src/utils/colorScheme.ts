import type { ColorScheme, ThemePreference } from '../models';

/**
 * Tema de la pantalla: claro, oscuro o según el sistema.
 *
 * - La preferencia se guarda en localStorage solo cuando fija un tema ("light" o "dark"). "Según el sistema" es la
 *   ausencia de valor, como espera el script en línea de index.html, que la aplica antes del primer pintado.
 * - La meta color-scheme lleva la preferencia ("light dark" para seguir al sistema). index.css la traslada a la
 *   propiedad color-scheme, de la que dependen las barras de desplazamiento, los controles nativos y el lienzo.
 * - data-theme lleva el tema resuelto, que es el que usan las reglas del tema claro de index.css.
 */
export const THEME_STORAGE_KEY = 'sportify_theme';

const DARK_QUERY = '(prefers-color-scheme: dark)';

export const normalizeThemePreference = (value: unknown): ThemePreference =>
  value === 'light' || value === 'dark' ? value : 'system';

/** El valor guardado, o "system" si no hay o el navegador no deja leer localStorage. */
export const readStoredThemePreference = (): ThemePreference => {
  try {
    return normalizeThemePreference(localStorage.getItem(THEME_STORAGE_KEY));
  } catch {
    return 'system';
  }
};

export const storeThemePreference = (preference: ThemePreference): void => {
  try {
    if (preference === 'system') {
      localStorage.removeItem(THEME_STORAGE_KEY);
    } else {
      localStorage.setItem(THEME_STORAGE_KEY, preference);
    }
  } catch {
    // Con los datos del sitio bloqueados el tema se aplica igual; solo dura lo que dure la pestaña
  }
};

const darkQuery = (): MediaQueryList | null =>
  typeof window !== 'undefined' && typeof window.matchMedia === 'function' ? window.matchMedia(DARK_QUERY) : null;

/** Tema del dispositivo. Sin matchMedia (pruebas en jsdom) se queda el oscuro de siempre. */
export const getSystemColorScheme = (): ColorScheme => {
  const query = darkQuery();
  if (!query) return 'dark';
  return query.matches ? 'dark' : 'light';
};

/** Avisa cada vez que el dispositivo pasa de claro a oscuro o al revés. Devuelve cómo dejar de escuchar. */
export const subscribeToSystemColorScheme = (onChange: (scheme: ColorScheme) => void): (() => void) => {
  const query = darkQuery();
  if (!query) return () => undefined;
  const listener = (e: MediaQueryListEvent) => onChange(e.matches ? 'dark' : 'light');
  query.addEventListener('change', listener);
  return () => query.removeEventListener('change', listener);
};

export const resolveColorScheme = (preference: ThemePreference, system: ColorScheme): ColorScheme =>
  preference === 'system' ? system : preference;

/** Lleva la preferencia a la meta color-scheme y el tema resuelto a data-theme. */
export const applyColorScheme = (preference: ThemePreference, resolved: ColorScheme): void => {
  if (typeof document === 'undefined') return;
  document.documentElement.setAttribute('data-theme', resolved);
  document
    .querySelector('meta[name="color-scheme"]')
    ?.setAttribute('content', preference === 'system' ? 'light dark' : preference);
};
