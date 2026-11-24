import { describe, expect, it } from 'vitest';
import { formatCOP, parseCOP } from './currency';

describe('currency — pesos colombianos', () => {
  it('formatea sin decimales con el punto como separador de miles', () => {
    expect(formatCOP(50000)).toMatch(/^\$\s?50\.000$/);
    expect(formatCOP(1234567.6)).toMatch(/1\.234\.568$/);
  });

  it('lee el valor con o sin puntos de miles y con el signo de pesos', () => {
    expect(parseCOP('50000')).toBe(50000);
    expect(parseCOP('50.000')).toBe(50000);
    expect(parseCOP(' $ 1.250.000 ')).toBe(1250000);
  });

  it('rechaza decimales, texto y valores vacíos', () => {
    expect(parseCOP('50,5')).toBeNull();
    expect(parseCOP('cincuenta')).toBeNull();
    expect(parseCOP('-5000')).toBeNull();
    expect(parseCOP('')).toBeNull();
  });
});
