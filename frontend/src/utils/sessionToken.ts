interface JwtPayload {
  exp?: unknown;
  iat?: unknown;
  session_limit?: unknown;
}

/** Contenido de un JWT, o null si no tiene esa forma. No comprueba la firma: eso lo hace la API. */
export function decodeJwtPayload(token: string): JwtPayload | null {
  const parts = token.trim().split('.');
  if (parts.length !== 3) return null;

  try {
    const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
    const payload: unknown = JSON.parse(atob(padded));
    return typeof payload === 'object' && payload !== null ? payload : null;
  } catch {
    return null;
  }
}

/** Tiempos de la sesión en milisegundos. */
export interface SessionTimes {
  expiresAt: number;
  /** Hasta cuándo se puede alargar, o null si el token no lo trae. */
  limitAt: number | null;
  /** Cuánto dura el token desde que se emitió. */
  lifetime: number;
}

const DEFAULT_LIFETIME = 60 * 60_000;

export function readSessionTimes(token: string | null): SessionTimes | null {
  const payload = token ? decodeJwtPayload(token) : null;
  if (!payload || typeof payload.exp !== 'number') return null;

  const expiresAt = payload.exp * 1000;
  return {
    expiresAt,
    limitAt: typeof payload.session_limit === 'number' ? payload.session_limit * 1000 : null,
    lifetime: typeof payload.iat === 'number' ? expiresAt - payload.iat * 1000 : DEFAULT_LIFETIME,
  };
}
