type DurationFormatter = { format: (duration: { minutes: number; seconds: number }) => string };

// Los tipos de TypeScript de este proyecto todavía no lo incluyen
const DurationFormat = (
  Intl as unknown as { DurationFormat?: new (locale: string, options: { style: string }) => DurationFormatter }
).DurationFormat;

const formatter = DurationFormat ? new DurationFormat('es-CO', { style: 'long' }) : null;

/** Tiempo que falta, en minutos y segundos: «4 minutos y 32 segundos». */
export function formatRemaining(milliseconds: number): string {
  const total = Math.max(0, Math.ceil(milliseconds / 1000));
  const minutes = Math.floor(total / 60);
  const seconds = total % 60;

  if (total === 0) return '0 segundos';
  if (formatter) return formatter.format({ minutes, seconds });
  return minutes > 0 ? `${minutes} min ${seconds} s` : `${seconds} s`;
}
