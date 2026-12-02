import { render, screen } from '@testing-library/react';
import { useId } from 'react';
import { describe, expect, it } from 'vitest';
import TableRegion from './TableRegion';

function UsersTable() {
  const captionId = useId();
  return (
    <TableRegion captionId={captionId}>
      <table>
        <caption id={captionId}>Usuarios del club</caption>
        <tbody>
          <tr>
            <td>Mario</td>
          </tr>
        </tbody>
      </table>
    </TableRegion>
  );
}

describe('TableRegion — contenedor de tabla que se desplaza con el teclado', () => {
  it('es una región enfocable con el nombre del caption de su tabla', () => {
    render(<UsersTable />);

    const region = screen.getByRole('region', { name: 'Usuarios del club' });
    expect(region).toHaveAttribute('tabindex', '0');
    expect(region).toHaveClass('table-region', 'overflow-x-auto');
    expect(region).toContainElement(screen.getByRole('table', { name: 'Usuarios del club' }));

    region.focus();
    expect(region).toHaveFocus();
  });

  it('es el bloque contenedor de lo que la tabla posiciona en absoluto, como las etiquetas sr-only de cada fila', () => {
    render(<UsersTable />);

    // Sin un ancestro posicionado esas etiquetas se ubican respecto a la página, el desplazamiento no las recorta y en
    // el teléfono la estiran a lo ancho. jsdom no calcula el diseño: el recorrido 54 del navegador lo mide.
    expect(screen.getByRole('region', { name: 'Usuarios del club' })).toHaveClass('relative');
  });
});
