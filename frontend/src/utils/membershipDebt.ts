import { formatColombiaDate } from './colombiaTime';

/** "1 cuota vencida" o "3 cuotas vencidas": la mora se cuenta en periodos del plan, no en meses calendario. */
export const cuotasVencidasTexto = (cuotas: number): string =>
  cuotas === 1 ? '1 cuota vencida' : `${cuotas} cuotas vencidas`;

/** "1 cuota por pagar" o "2 cuotas por pagar": periodos que ya terminaron y todavía se pagan a tiempo. */
export const cuotasPorPagarTexto = (cuotas: number): string =>
  cuotas === 1 ? '1 cuota por pagar' : `${cuotas} cuotas por pagar`;

/** Día de un periodo. La API los envía sin hora: se toma solo la fecha para que no cambie con la zona del navegador. */
export const formatPeriodDate = (iso: string): string => formatColombiaDate(iso.slice(0, 10));
