import http from 'node:http';
import { ZodError } from 'zod';
import {
  verifyJwtToken,
  auditAndSanitizeSession,
  getAuthServiceTelemetry,
} from './microservicio.js';

function setCorsHeaders(res: http.ServerResponse) {
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Methods', 'GET, POST, OPTIONS');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type, Authorization, X-Client-Role');
  res.setHeader('Content-Type', 'application/json; charset=utf-8');
}

function sendJson(res: http.ServerResponse, statusCode: number, payload: unknown) {
  setCorsHeaders(res);
  res.writeHead(statusCode);
  res.end(JSON.stringify(payload));
}

/** Petición que no se puede interpretar: responde 400, no 500 */
class BadRequestError extends Error {}

async function readJsonBody(req: http.IncomingMessage): Promise<Record<string, unknown>> {
  const chunks: Buffer[] = [];
  try {
    for await (const chunk of req) chunks.push(chunk as Buffer);
  } catch {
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

/** Una dirección como "//" no se puede interpretar: sin capturarla, la promesa rechazada detendría el proceso */
function parseUrl(req: http.IncomingMessage): URL {
  try {
    return new URL(req.url || '/', 'http://localhost');
  } catch {
    throw new BadRequestError('La dirección de la petición no es válida');
  }
}

async function handleRequest(req: http.IncomingMessage, res: http.ServerResponse): Promise<void> {
  setCorsHeaders(res);

  if (req.method === 'OPTIONS') {
    res.writeHead(204);
    res.end();
    return;
  }

  try {
    const { pathname } = parseUrl(req);

    // 1. Endpoint GET /health
    if (req.method === 'GET' && pathname === '/health') {
      sendJson(res, 200, getAuthServiceTelemetry());
      return;
    }

    // 2. Endpoint POST /auth/verify
    if (req.method === 'POST' && pathname === '/auth/verify') {
      const body = await readJsonBody(req);
      const authHeader = req.headers.authorization;
      if (!body.token && authHeader?.startsWith('Bearer ')) {
        body.token = authHeader.slice(7).trim();
      }
      const verification = verifyJwtToken(body);
      sendJson(res, verification.valid ? 200 : 401, verification);
      return;
    }

    // 3. Endpoint POST /auth/audit-session y GET /auth/audit-session
    if (pathname === '/auth/audit-session') {
      if (req.method === 'GET') {
        sendJson(res, 200, getAuthServiceTelemetry());
        return;
      }
      if (req.method === 'POST') {
        const body = await readJsonBody(req);
        const authHeader = req.headers.authorization;
        if (!body.token && authHeader?.startsWith('Bearer ')) {
          body.token = authHeader.slice(7).trim();
        }
        const auditResult = await auditAndSanitizeSession(body);
        sendJson(res, 200, auditResult);
        return;
      }
    }

    sendJson(res, 404, {
      error: 'Ruta no encontrada en microservicio1 (Auth & Session Control)',
      availableEndpoints: ['GET /health', 'POST /auth/verify', 'POST /auth/audit-session'],
    });
  } catch (error) {
    if (error instanceof ZodError) {
      sendJson(res, 400, {
        error: 'Error de validación Zod en microservicio1',
        issues: error.issues.map((issue) => ({
          path: issue.path.join('.'),
          message: issue.message,
        })),
      });
      return;
    }

    if (error instanceof BadRequestError) {
      sendJson(res, 400, { error: error.message });
      return;
    }

    console.error('[MS1-AUTH] Error no controlado', error);
    sendJson(res, 500, { error: 'Error interno en microservicio1' });
  }
}

/** Servidor HTTP sin escuchar todavía: endpoint.ts lo pone en su puerto y las pruebas en uno libre */
export function createAuthServer(): http.Server {
  return http.createServer(handleRequest);
}
