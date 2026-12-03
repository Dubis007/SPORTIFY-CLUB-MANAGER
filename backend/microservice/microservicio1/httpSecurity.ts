import http from 'node:http';

const DEFAULT_DEV_ORIGINS = ['http://localhost:5173', 'http://127.0.0.1:5173'];
export const DEFAULT_MAX_BODY_BYTES = 64 * 1024; // 64 KB

/** Petición que no se puede interpretar: responde 400, no 500. */
export class BadRequestError extends Error {}

/** Petición sin sesión válida: responde 401. */
export class UnauthorizedError extends Error {}

/** Sesión válida sin permisos o CORS bloqueado: responde 403. */
export class ForbiddenError extends Error {}

/** Cuerpo demasiado grande: responde 413. */
export class PayloadTooLargeError extends Error {}

/** La API principal no respondió o devolvió un fallo de infraestructura: responde 502 o 503. */
export class UpstreamServiceError extends Error {
  readonly statusCode: number;

  constructor(message: string, statusCode = 502) {
    super(message);
    this.statusCode = statusCode;
  }
}

function normalizeOrigin(origin: string): string {
  return origin.trim().replace(/\/+$/, '').toLowerCase();
}

/**
 * Resuelve los orígenes permitidos por CORS para los microservicios.
 * Usa CORS_ALLOWED_ORIGINS (lista separada por comas) o FRONTEND_URL; en desarrollo permite Vite local.
 * Nunca devuelve comodín '*'.
 */
export function resolveAllowedOrigins(env: NodeJS.ProcessEnv = process.env): string[] {
  const raw = env.CORS_ALLOWED_ORIGINS?.trim() || env.FRONTEND_URL?.trim();
  if (raw) {
    return raw
      .split(',')
      .map((item) => normalizeOrigin(item))
      .filter((item) => item.length > 0 && item !== '*');
  }

  return env.NODE_ENV === 'production' ? [] : [...DEFAULT_DEV_ORIGINS];
}

/**
 * Resuelve el límite de tamaño del cuerpo JSON en bytes (por defecto 64 KB).
 */
export function resolveMaxBodyBytes(
  envVarName: 'MS1_MAX_BODY_BYTES' | 'MS2_MAX_BODY_BYTES',
  env: NodeJS.ProcessEnv = process.env
): number {
  const raw = env[envVarName]?.trim() || env.MAX_BODY_BYTES?.trim();
  if (!raw) return DEFAULT_MAX_BODY_BYTES;
  const parsed = Number(raw);
  if (!Number.isFinite(parsed) || parsed < 1024) {
    return DEFAULT_MAX_BODY_BYTES;
  }
  return Math.floor(parsed);
}

/**
 * Aplica cabeceras CORS estrictas al origen permitido.
 * Devuelve false si la petición trae una cabecera Origin fuera de la lista blanca.
 */
export function applyCorsHeaders(
  req: http.IncomingMessage,
  res: http.ServerResponse,
  allowedOrigins: string[] = resolveAllowedOrigins()
): boolean {
  res.setHeader('Vary', 'Origin');
  res.setHeader('Access-Control-Allow-Methods', 'GET, POST, OPTIONS');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type, Authorization, X-Client-Role, X-Sportify-Club-Id');
  res.setHeader('Content-Type', 'application/json; charset=utf-8');

  const rawOrigin = req.headers.origin;
  if (!rawOrigin) {
    return true;
  }

  const normalized = normalizeOrigin(rawOrigin);
  if (allowedOrigins.includes(normalized)) {
    res.setHeader('Access-Control-Allow-Origin', rawOrigin);
    return true;
  }

  return false;
}

export function sendJson(
  req: http.IncomingMessage,
  res: http.ServerResponse,
  statusCode: number,
  payload: unknown,
  allowedOrigins: string[] = resolveAllowedOrigins()
): void {
  applyCorsHeaders(req, res, allowedOrigins);
  res.writeHead(statusCode);
  res.end(JSON.stringify(payload));
}

export function parseUrl(req: http.IncomingMessage): URL {
  try {
    return new URL(req.url || '/', 'http://localhost');
  } catch {
    throw new BadRequestError('La dirección de la petición no es válida');
  }
}

export function extractBearerToken(req: http.IncomingMessage): string | undefined {
  const header = req.headers.authorization;
  if (!header) return undefined;
  const trimmed = header.trim();
  if (!trimmed.toLowerCase().startsWith('bearer ')) return undefined;
  const token = trimmed.slice(7).trim();
  return token.length > 0 ? token : undefined;
}

/**
 * Lee y valida un cuerpo JSON imponiendo un tamaño máximo en bytes (responde 413 si se excede).
 */
export async function readJsonBody(
  req: http.IncomingMessage,
  maxBytes: number = DEFAULT_MAX_BODY_BYTES
): Promise<Record<string, unknown>> {
  const contentLengthHeader = req.headers['content-length'];
  if (contentLengthHeader) {
    const declaredLength = Number(contentLengthHeader);
    if (Number.isFinite(declaredLength) && declaredLength > maxBytes) {
      req.resume();
      throw new PayloadTooLargeError(
        `El cuerpo de la petición supera el límite máximo permitido (${maxBytes} bytes).`
      );
    }
  }

  const chunks: Buffer[] = [];
  let totalBytes = 0;
  try {
    for await (const chunk of req) {
      const buf = Buffer.isBuffer(chunk) ? chunk : Buffer.from(chunk);
      totalBytes += buf.length;
      if (totalBytes > maxBytes) {
        req.resume();
        throw new PayloadTooLargeError(
          `El cuerpo de la petición supera el límite máximo permitido (${maxBytes} bytes).`
        );
      }
      chunks.push(buf);
    }
  } catch (error) {
    if (error instanceof PayloadTooLargeError) {
      throw error;
    }
    throw new BadRequestError('La petición llegó incompleta');
  }

  const raw = Buffer.concat(chunks).toString('utf8').trim();
  if (!raw) return {};

  let body: unknown;
  try {
    body = JSON.parse(raw);
  } catch {
    throw new BadRequestError('JSON malformado en el cuerpo de la petición');
  }
  if (typeof body !== 'object' || body === null || Array.isArray(body)) {
    throw new BadRequestError('El cuerpo de la petición debe ser un objeto JSON');
  }
  return body as Record<string, unknown>;
}
