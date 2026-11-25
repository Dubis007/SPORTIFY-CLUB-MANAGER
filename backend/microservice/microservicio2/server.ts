import http from 'node:http';
import { ZodError } from 'zod';
import {
  processAnalyticalAggregation,
  computeExecutiveKpis,
  getReportingHealth,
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

  const authHeader = req.headers.authorization;

  try {
    const url = parseUrl(req);
    const pathname = url.pathname;

    // 1. Endpoint GET /health
    if (req.method === 'GET' && pathname === '/health') {
      sendJson(res, 200, getReportingHealth());
      return;
    }

    // 2. Endpoint POST/GET /reports/aggregate
    if (pathname === '/reports/aggregate') {
      if (req.method === 'POST') {
        const body = await readJsonBody(req);
        const report = await processAnalyticalAggregation(body, authHeader);
        sendJson(res, 200, report);
        return;
      }
      if (req.method === 'GET') {
        const queryPayload = {
          dateRange: {
            startDate: url.searchParams.get('startDate') || undefined,
            endDate: url.searchParams.get('endDate') || undefined,
            periodPreset: url.searchParams.get('periodPreset') || 'ALL_TIME',
          },
          financialRange: {
            minAmount: url.searchParams.get('minAmount')
              ? Number(url.searchParams.get('minAmount'))
              : 0,
            maxAmount: url.searchParams.get('maxAmount')
              ? Number(url.searchParams.get('maxAmount'))
              : undefined,
            paymentStatus: url.searchParams.get('paymentStatus') || 'ALL',
          },
        };
        const report = await processAnalyticalAggregation(queryPayload, authHeader);
        sendJson(res, 200, report);
        return;
      }
    }

    // 3. Endpoint GET/POST /reports/kpis
    if (pathname === '/reports/kpis') {
      if (req.method === 'GET') {
        const queryObj = {
          role: url.searchParams.get('role') || 'ADMIN',
          currency: url.searchParams.get('currency') || 'COP',
          includeTrends: url.searchParams.get('includeTrends') || 'true',
        };
        const kpis = await computeExecutiveKpis(queryObj, authHeader);
        sendJson(res, 200, kpis);
        return;
      }
      if (req.method === 'POST') {
        const body = await readJsonBody(req);
        const kpis = await computeExecutiveKpis(body, authHeader);
        sendJson(res, 200, kpis);
        return;
      }
    }

    sendJson(res, 404, {
      error: 'Ruta no encontrada en microservicio2 (Analytical Reporting Processor)',
      availableEndpoints: ['GET /health', 'POST /reports/aggregate', 'GET /reports/kpis'],
    });
  } catch (error) {
    if (error instanceof ZodError) {
      sendJson(res, 400, {
        error: 'Error de validación Zod en microservicio2',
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

    console.error('[MS2-REPORTS] Error no controlado', error);
    sendJson(res, 500, { error: 'Error interno en microservicio2' });
  }
}

/** Servidor HTTP sin escuchar todavía: endpoint.ts lo pone en su puerto y las pruebas en uno libre */
export function createReportsServer(): http.Server {
  return http.createServer(handleRequest);
}
