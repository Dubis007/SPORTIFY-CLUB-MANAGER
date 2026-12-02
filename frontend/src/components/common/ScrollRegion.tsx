import { useLayoutEffect, useRef, useState, type ReactNode } from 'react';

interface ScrollRegionProps {
  /** id del título de la lista: es el nombre de la región mientras se desplaza. */
  labelledBy: string;
  /** Clases del contenedor, como su alto máximo. */
  className?: string;
  children: ReactNode;
}

/**
 * Contenedor con desplazamiento vertical para una lista de solo texto, sin botones ni enlaces que reciban el foco.
 * Mientras el contenido no cabe es una región con el nombre de su título y tabIndex 0: quien usa solo el teclado llega
 * con Tab y la desplaza con las flechas, porque no todos los navegadores enfocan por sí solos un contenedor así. Si todo
 * cabe, no hay nada que desplazar: no es una región ni una parada más del Tab. A la vista solo cambia el anillo de
 * enfoque (.scroll-region en index.css).
 */
export default function ScrollRegion({ labelledBy, className = '', children }: ScrollRegionProps) {
  const boxRef = useRef<HTMLDivElement>(null);
  const [overflows, setOverflows] = useState(false);

  useLayoutEffect(() => {
    const box = boxRef.current;
    if (!box) return;
    const measure = () => setOverflows(box.scrollHeight > box.clientHeight);
    measure();
    if (typeof ResizeObserver === 'undefined') return;
    // Al llegar a su alto máximo la caja deja de crecer: también se observa lo que contiene, que sí cambia cuando llegan
    // más elementos o cuando el texto se reacomoda en otro ancho.
    const observer = new ResizeObserver(measure);
    observer.observe(box);
    for (const child of Array.from(box.children)) observer.observe(child);
    return () => observer.disconnect();
  }, []);

  return (
    <div
      ref={boxRef}
      role={overflows ? 'region' : undefined}
      aria-labelledby={overflows ? labelledBy : undefined}
      tabIndex={overflows ? 0 : undefined}
      className={`scroll-region overflow-y-auto ${className}`.trim()}
    >
      {children}
    </div>
  );
}
