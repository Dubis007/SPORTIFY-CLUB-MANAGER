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
});
