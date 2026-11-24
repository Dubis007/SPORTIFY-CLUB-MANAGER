/** Página pública que abre la cámara del teléfono al escanear el QR del carnet. */
export function buildCarnetVerifyUrl(qrToken: string, origin: string = window.location.origin): string {
  return `${origin}/carnet/verify/${encodeURIComponent(qrToken)}`;
}

/** Un solo trazado SVG con un cuadrado de 1×1 por cada módulo oscuro del código. */
export function qrModulesToPath(modules: boolean[][]): string {
  let d = '';
  modules.forEach((row, y) => {
    row.forEach((dark, x) => {
      if (dark) d += `M${x} ${y}h1v1h-1z`;
    });
  });
  return d;
}
