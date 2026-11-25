import { describe, expect, it } from 'vitest';
import { describePayment } from './paymentLabels';

describe('describePayment', () => {
  it('nombra el tipo de pago y su detalle', () => {
    expect(describePayment('ABONO_PARCIAL', 'Plan Básico')).toBe('Abono · Plan Básico');
    expect(describePayment('COMPETENCIA', 'Torneo Relámpago')).toBe('Competencia · Torneo Relámpago');
    expect(describePayment('MENSUALIDAD_TOTAL', null)).toBe('Mensualidad');
  });

  it('un tipo que no conoce lo muestra como llegó, y sin tipo queda el detalle', () => {
    expect(describePayment('NUEVO', 'x')).toBe('NUEVO · x');
    expect(describePayment(undefined, 'Plan Premium')).toBe('Plan Premium');
    expect(describePayment()).toBe('');
  });
});
