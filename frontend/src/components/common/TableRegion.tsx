import type { ReactNode } from 'react';

interface TableRegionProps {
  /** id del <caption> de la tabla: es el nombre de la región. */
  captionId: string;
  children: ReactNode;
}

/**
 * Contenedor con desplazamiento horizontal de una tabla. Con tabIndex 0 quien usa solo el teclado llega con Tab y la
 * desplaza con las flechas, aunque no tenga botones ni enlaces. role="region", con el caption como nombre, le dice al
 * lector de pantalla qué tabla es. A la vista solo cambia el anillo de enfoque (.table-region en index.css).
 * `relative` lo vuelve el bloque contenedor de lo que la tabla posiciona en absoluto, como las etiquetas sr-only de
 * los formularios de cada fila: sin él se ubican respecto a la página, el desplazamiento no las recorta y en el
 * teléfono estiran la página a lo ancho.
 */
export default function TableRegion({ captionId, children }: TableRegionProps) {
  return (
    <div role="region" aria-labelledby={captionId} tabIndex={0} className="table-region relative overflow-x-auto">
      {children}
    </div>
  );
}
