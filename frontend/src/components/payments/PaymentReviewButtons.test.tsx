import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import PaymentReviewButtons from './PaymentReviewButtons';
import type { Payment } from '../../models';

const setup = (tieneComprobante: boolean) => {
  const payment: Payment = {
    id: 41,
    usuarioId: 5,
    nombreUsuario: 'Ana Alarcón',
    tipoPago: 'ABONO_PARCIAL',
    montoCOP: 20000,
    estado: 'PENDIENTE',
    fechaPago: '2026-11-20T08:00:00',
    tieneComprobante,
  };
  const onApprove = vi.fn();
  const onReject = vi.fn();
  render(<PaymentReviewButtons payment={payment} saving={false} onApprove={onApprove} onReject={onReject} />);
  return { payment, onApprove, onReject, aprobar: screen.getByRole('button', { name: 'Aprobar pago #41 de Ana Alarcón' }) };
};

describe('PaymentReviewButtons', () => {
  it('con comprobante aprueba el pago', () => {
    const { aprobar, onApprove } = setup(true);

    expect(aprobar).toHaveAttribute('aria-disabled', 'false');
    expect(aprobar).not.toHaveAccessibleDescription();
    fireEvent.click(aprobar);
    expect(onApprove).toHaveBeenCalledExactlyOnceWith(41);
  });

  it('sin comprobante no lo aprueba y dice por qué, pero deja rechazarlo', () => {
    const { aprobar, payment, onApprove, onReject } = setup(false);

    expect(aprobar).toHaveAttribute('aria-disabled', 'true');
    expect(aprobar).toHaveAccessibleDescription('Sin comprobante: no se puede aprobar');
    aprobar.focus();
    expect(aprobar).toHaveFocus();
    fireEvent.click(aprobar);
    expect(onApprove).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Rechazar pago #41 de Ana Alarcón' }));
    expect(onReject).toHaveBeenCalledExactlyOnceWith(payment);
  });
});
