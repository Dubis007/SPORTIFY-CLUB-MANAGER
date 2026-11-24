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
 */
export default function TableRegion({ captionId, children }: TableRegionProps) {
  return (
    <div role="region" aria-labelledby={captionId} tabIndex={0} className="table-region overflow-x-auto">
      {children}
    </div>
  );
}
