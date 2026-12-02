import { vi } from 'vitest';

/** Alto de la caja de un ScrollRegion en las pruebas: el de max-h-80. */
export const SCROLL_REGION_BOX_HEIGHT = 320;

/**
 * jsdom no calcula el diseño ni implementa ResizeObserver. Simula el alto del contenido de los contenedores
 * `.scroll-region` frente al de su caja y permite avisar de un cambio de tamaño como lo haría el navegador, por ejemplo
 * cuando llegan más elementos a la lista. Las demás cajas miden 0, como en jsdom.
 */
export const mockScrollRegionOverflow = (initialContentHeight: number) => {
  let contentHeight = initialContentHeight;
  const measures = new Set<() => void>();

  class FakeResizeObserver {
    private readonly measure: () => void;

    constructor(callback: ResizeObserverCallback) {
      this.measure = () => callback([], this as unknown as ResizeObserver);
    }

    observe() {
      measures.add(this.measure);
    }

    unobserve() {}

    disconnect() {
      measures.delete(this.measure);
    }
  }

  const isScrollRegion = (element: HTMLElement) => element.classList.contains('scroll-region');
  const originals = (['scrollHeight', 'clientHeight'] as const).map(
    (name) => [name, Object.getOwnPropertyDescriptor(HTMLElement.prototype, name)] as const
  );
  vi.stubGlobal('ResizeObserver', FakeResizeObserver);
  Object.defineProperty(HTMLElement.prototype, 'scrollHeight', {
    configurable: true,
    get(this: HTMLElement) {
      return isScrollRegion(this) ? contentHeight : 0;
    },
  });
  Object.defineProperty(HTMLElement.prototype, 'clientHeight', {
    configurable: true,
    get(this: HTMLElement) {
      return isScrollRegion(this) ? SCROLL_REGION_BOX_HEIGHT : 0;
    },
  });

  return {
    /** El contenido pasa a medir `nextContentHeight` y el navegador avisa a quienes lo observan. */
    resize(nextContentHeight: number) {
      contentHeight = nextContentHeight;
      measures.forEach((measure) => measure());
    },
    get observerCount() {
      return measures.size;
    },
    restore() {
      vi.unstubAllGlobals();
      for (const [name, descriptor] of originals) {
        if (descriptor) Object.defineProperty(HTMLElement.prototype, name, descriptor);
        else Reflect.deleteProperty(HTMLElement.prototype, name);
      }
    },
  };
};
