const copFormatter = new Intl.NumberFormat('es-CO', {
  style: 'currency',
  currency: 'COP',
  maximumFractionDigits: 0,
});

/** Pesos colombianos sin decimales: 50000 → "$ 50.000". */
export const formatCOP = (value: number): string => copFormatter.format(value);

/**
 * Lee un valor en pesos escrito por el usuario. Acepta "50000", "50.000" o "$ 50.000", porque en es-CO el punto
 * separa los miles. Devuelve null si no es un entero (por ejemplo "50,5" o "cincuenta").
 */
export const parseCOP = (text: string): number | null => {
  const digits = text.replace(/[\s.$]/g, '');
  return /^\d+$/.test(digits) ? Number(digits) : null;
};
