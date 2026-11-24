/**
 * Utilidades de zona horaria oficial de Colombia (America/Bogota, UTC-5 permanente)
 * alineadas con `ColombiaClock.cs` del backend.
 */
export const COLOMBIA_TIMEZONE = 'America/Bogota';

/**
 * Devuelve la fecha actual en Colombia en formato `YYYY-MM-DD`, evitando el desfase
 * de `new Date().toISOString().slice(0, 10)` que cambia de día a partir de las 7:00 p. m. (UTC-5).
 */
export function getColombiaTodayIsoDate(referenceDate: Date = new Date()): string {
  try {
    const formatter = new Intl.DateTimeFormat('en-CA', {
      timeZone: COLOMBIA_TIMEZONE,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    });
    return formatter.format(referenceDate);
  } catch {
    const colTime = new Date(referenceDate.getTime() - 5 * 60 * 60 * 1000);
    return colTime.toISOString().slice(0, 10);
  }
}

/**
 * Formatea una fecha u hora en horario oficial de Colombia (es-CO, America/Bogota).
 */
export function formatColombiaDate(
  dateInput: string | Date | null | undefined,
  options: Intl.DateTimeFormatOptions = {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }
): string {
  if (!dateInput) return '-';
  const d = typeof dateInput === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(dateInput)
    ? new Date(`${dateInput}T12:00:00-05:00`)
    : new Date(dateInput);
  if (Number.isNaN(d.getTime())) return String(dateInput);
  try {
    return new Intl.DateTimeFormat('es-CO', {
      timeZone: COLOMBIA_TIMEZONE,
      ...options,
    }).format(d);
  } catch {
    return d.toLocaleDateString('es-CO', options);
  }
}

/**
 * Formatea fecha y hora completa en horario oficial de Colombia (UTC-5).
 */
export function formatColombiaDateTime(dateInput: string | Date | null | undefined): string {
  return formatColombiaDate(dateInput, {
    year: 'numeric',
    month: 'short',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

/**
 * Obtiene el año, mes (1-12) y día actual en Colombia (UTC-5).
 */
export function getColombiaDateParts(referenceDate: Date = new Date()): {
  year: number;
  month: number;
  day: number;
} {
  const iso = getColombiaTodayIsoDate(referenceDate);
  const [y, m, d] = iso.split('-').map(Number);
  return {
    year: y || referenceDate.getFullYear(),
    month: m || referenceDate.getMonth() + 1,
    day: d || referenceDate.getDate(),
  };
}

/**
 * Reglas de calendario financiero mensual en ColombiaClock:
 * - Ventana de pago oportuno: días 1 al 15
 * - Ventana de alerta temprana (1 semana antes): días 8 al 15
 * - Entrada en mora del mes: a partir del día 16
 */
export function getColombiaPaymentWindowStatus(referenceDate: Date = new Date()): {
  dayOfMonth: number;
  isWithinPaymentWindow: boolean;
  isWithinEarlyAlertWindow: boolean;
  isPastCutoff: boolean;
} {
  const { day } = getColombiaDateParts(referenceDate);
  return {
    dayOfMonth: day,
    isWithinPaymentWindow: day >= 1 && day <= 15,
    isWithinEarlyAlertWindow: day >= 8 && day <= 15,
    isPastCutoff: day >= 16,
  };
}
