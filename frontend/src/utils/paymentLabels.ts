import type { TipoPago } from '../models';

const LABELS: Record<TipoPago, string> = {
  MENSUALIDAD_TOTAL: 'Mensualidad',
  ABONO_PARCIAL: 'Abono',
  COMPETENCIA: 'Competencia',
  OTRO: 'Otro concepto',
};

/** Qué se paga: el tipo y, si se conoce, el plan, la competencia o el concepto. */
export function describePayment(tipoPago?: string, detalle?: string | null): string {
  const tipo = LABELS[tipoPago as TipoPago] ?? tipoPago;
  return [tipo, detalle].filter(Boolean).join(' · ');
}
