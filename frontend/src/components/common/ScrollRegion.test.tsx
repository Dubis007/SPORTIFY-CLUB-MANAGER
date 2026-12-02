import { act, render, screen } from '@testing-library/react';
import { useId } from 'react';
import { afterEach, describe, expect, it } from 'vitest';
import ScrollRegion from './ScrollRegion';
import { mockScrollRegionOverflow } from '../../test/scrollRegionOverflow';

function UpcomingTrainings() {
  const titleId = useId();
  return (
    <section>
      <h2 id={titleId}>Próximos Entrenamientos</h2>
      <ScrollRegion labelledBy={titleId} className="max-h-80">
        <ul>
          <li>Técnica de salida</li>
          <li>Fondo aeróbico</li>
        </ul>
      </ScrollRegion>
    </section>
  );
}

describe('ScrollRegion — lista de solo texto que se desplaza con el teclado', () => {
  let overflow: ReturnType<typeof mockScrollRegionOverflow> | undefined;

  afterEach(() => {
    overflow?.restore();
    overflow = undefined;
  });

  it('mientras la lista no cabe es una región enfocable con el nombre de su título', () => {
    overflow = mockScrollRegionOverflow(480);
    render(<UpcomingTrainings />);

    const region = screen.getByRole('region', { name: 'Próximos Entrenamientos' });
    expect(region).toHaveAttribute('tabindex', '0');
    expect(region).toHaveClass('scroll-region', 'overflow-y-auto', 'max-h-80');
    expect(region).toContainElement(screen.getByRole('list'));

    region.focus();
    expect(region).toHaveFocus();
  });

  it('si todo cabe no es una región ni una parada más del Tab', () => {
    overflow = mockScrollRegionOverflow(200);
    render(<UpcomingTrainings />);

    expect(screen.queryByRole('region')).not.toBeInTheDocument();
    const box = screen.getByRole('list').parentElement;
    expect(box).toHaveClass('scroll-region');
    expect(box).not.toHaveAttribute('tabindex');
    expect(box).not.toHaveAttribute('aria-labelledby');
  });

  it('cuando llegan más elementos y ya no caben pasa a ser una región, y al volver a caber deja de serlo', () => {
    overflow = mockScrollRegionOverflow(200);
    render(<UpcomingTrainings />);
    expect(screen.queryByRole('region')).not.toBeInTheDocument();

    act(() => overflow?.resize(480));
    expect(screen.getByRole('region', { name: 'Próximos Entrenamientos' })).toHaveAttribute('tabindex', '0');

    act(() => overflow?.resize(320));
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
  });

  it('deja de observar el tamaño al desmontarse', () => {
    overflow = mockScrollRegionOverflow(200);
    const { unmount } = render(<UpcomingTrainings />);
    expect(overflow.observerCount).toBe(1);

    unmount();
    expect(overflow.observerCount).toBe(0);
  });
});
