import { describe, expect, it } from 'vitest';
import {
  getColombiaDateParts,
  getColombiaPaymentWindowStatus,
  getColombiaTodayIsoDate,
} from './colombiaTime';

describe('colombiaTime — Zona horaria oficial America/Bogota (UTC-5)', () => {
  it('mantiene la misma fecha en Colombia después de las 7:00 p. m. (01:00 UTC del día siguiente)', () => {
    // 2026-11-11 21:30:00 en Bogotá equivale a 2026-11-12T02:30:00Z
    const bogotaNightUtc = new Date('2026-11-12T02:30:00Z');
    expect(getColombiaTodayIsoDate(bogotaNightUtc)).toBe('2026-11-11');

    const parts = getColombiaDateParts(bogotaNightUtc);
    expect(parts).toEqual({ year: 2026, month: 11, day: 11 });
  });

  it('calcula correctamente las ventanas mensuales de pago (días 1-15), alerta temprana (8-15) y mora (16+)', () => {
    const day5 = getColombiaPaymentWindowStatus(new Date('2026-11-05T15:00:00Z'));
    expect(day5.isWithinPaymentWindow).toBe(true);
    expect(day5.isWithinEarlyAlertWindow).toBe(false);
    expect(day5.isPastCutoff).toBe(false);

    const day10 = getColombiaPaymentWindowStatus(new Date('2026-11-10T15:00:00Z'));
    expect(day10.isWithinPaymentWindow).toBe(true);
    expect(day10.isWithinEarlyAlertWindow).toBe(true);
    expect(day10.isPastCutoff).toBe(false);

    const day16 = getColombiaPaymentWindowStatus(new Date('2026-11-16T15:00:00Z'));
    expect(day16.isWithinPaymentWindow).toBe(false);
    expect(day16.isWithinEarlyAlertWindow).toBe(false);
    expect(day16.isPastCutoff).toBe(true);
  });
});
