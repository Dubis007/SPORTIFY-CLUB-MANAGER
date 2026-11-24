import type { ColorScheme } from '../models';

type Listener = (e: MediaQueryListEvent) => void;

/**
 * jsdom no implementa matchMedia. Simula el claro u oscuro del dispositivo para las pruebas del tema y permite
 * cambiarlo como lo haría el sistema operativo (por ejemplo, al anochecer).
 */
export const mockSystemColorScheme = (initial: ColorScheme) => {
  let dark = initial === 'dark';
  const listeners = new Set<Listener>();
  const query = {
    get matches() {
      return dark;
    },
    media: '(prefers-color-scheme: dark)',
    addEventListener: (_type: 'change', listener: Listener) => listeners.add(listener),
    removeEventListener: (_type: 'change', listener: Listener) => listeners.delete(listener),
  };

  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: (media: string) => {
      if (media !== query.media) throw new Error(`Consulta no simulada: ${media}`);
      return query;
    },
  });

  return {
    change(next: ColorScheme) {
      dark = next === 'dark';
      listeners.forEach((listener) => listener({ matches: dark } as MediaQueryListEvent));
    },
    get listenerCount() {
      return listeners.size;
    },
    restore() {
      Reflect.deleteProperty(window, 'matchMedia');
    },
  };
};
