import { describe, expect, it } from 'vitest';
import { saldoFavorGeneradoTexto } from './membershipDebt';

describe('saldoFavorGeneradoTexto', () => {
  it('solo avisa cuando sobró dinero', () => {
    expect(saldoFavorGeneradoTexto(30000)).toMatch(/^ Sobraron \$\s?30\.000: quedan como saldo a favor del deportista\.$/);
    expect(saldoFavorGeneradoTexto(0)).toBe('');
    expect(saldoFavorGeneradoTexto(undefined)).toBe('');
  });
});
