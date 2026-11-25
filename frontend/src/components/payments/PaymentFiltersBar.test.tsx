import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import PaymentFiltersBar from './PaymentFiltersBar';

const setup = (filters = {}, totalCount = 21) => {
  const onApply = vi.fn();
  const view = render(<PaymentFiltersBar filters={filters} totalCount={totalCount} loading={false} onApply={onApply} />);
  return { onApply, ...view };
};

describe('PaymentFiltersBar', () => {
  it('busca al enviar el formulario, no con cada letra', () => {
    const { onApply } = setup({ estado: 'PENDIENTE' });

    fireEvent.change(screen.getByLabelText('Deportista, documento o número de pago'), { target: { value: '  Ana ' } });
    fireEvent.change(screen.getByLabelText('Desde'), { target: { value: '2026-11-01' } });
    expect(onApply).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pagos' }));

    expect(onApply).toHaveBeenCalledExactlyOnceWith({
      estado: 'PENDIENTE',
      buscar: 'Ana',
      desde: '2026-11-01',
      hasta: undefined,
    });
  });

  it('el estado elegido no se distingue solo por el color', () => {
    const { onApply } = setup({ estado: 'APROBADO' });

    expect(screen.getByRole('button', { name: 'Aprobados' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'Todos' })).toHaveAttribute('aria-pressed', 'false');
    fireEvent.click(screen.getByRole('button', { name: 'Todos' }));
    expect(onApply.mock.lastCall?.[0].estado).toBeUndefined();
  });

  it('quita todos los filtros y dice cuántos pagos hay', () => {
    const { onApply } = setup({ buscar: 'Ana', desde: '2026-11-01' }, 1);

    expect(screen.getByRole('status')).toHaveTextContent('1 pago con estos filtros');
    fireEvent.click(screen.getByRole('button', { name: 'Quitar filtros' }));

    expect(onApply).toHaveBeenCalledExactlyOnceWith({});
    expect(screen.getByLabelText('Deportista, documento o número de pago')).toHaveValue('');
    expect(screen.getByLabelText('Desde')).toHaveValue('');
  });

  it('no deja elegir un final anterior al inicio', () => {
    setup({ desde: '2026-11-10', hasta: '2026-11-20' });

    expect(screen.getByLabelText('Desde')).toHaveAttribute('max', '2026-11-20');
    expect(screen.getByLabelText('Hasta')).toHaveAttribute('min', '2026-11-10');
  });
});
