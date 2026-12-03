import http from 'node:http';
import { ZodError } from 'zod';
import {
  processAnalyticalAggregation,
  computeExecutiveKpis,
  getReportingHealth,
} from './microservicio.js';
import {
  applyCorsHeaders,
  BadRequestError,
  ForbiddenError,
  parseUrl,
  PayloadTooLargeError,
  readJsonBody,
  resolveAllowedOrigins,
  resolveMaxBodyBytes,
  sendJson,
  UnauthorizedError,
  UpstreamServiceError,
} from '../microservicio1/httpSecurity.js';

async function handleRequest(req: http.IncomingMessage, res: http.ServerResponse): Promise<void> {
  const allowedOrigins = resolveAllowedOrigins();
  const maxBodyBytes = resolveMaxBodyBytes('MS2_MAX_BODY_BYTES');
  const originAllowed = applyCorsHeaders(req, res, allowedOrigins);

  if (req.method === 'OPTIONS') {
    if (!originAllowed) {
      sendJson(req, res, 403, { error: 'Origen no permitido por la política CORS.' }, allowedOrigins);
      return;
    }
    res.writeHead(204);
    res.end();
    return;
  }

  if (!originAllowed) {
    sendJson(req, res, 403, { error: 'Origen no permitido por la política CORS.' }, allowedOrigins);
    return;
  }

  const authHeader = req.headers.authorization;
  const rawSupportHeader = req.headers['x-sportify-club-id'];
  const rawSupportStr = Array.isArray(rawSupportHeader) ? rawSupportHeader[0] : rawSupportHeader;
  const supportClubId =
    rawSupportStr && Number.isInteger(Number(rawSupportStr)) && Number(rawSupportStr) > 0
      ? Number(rawSupportStr)
      : undefined;

  try {
    const url = parseUrl(req);
    const pathname = url.pathname;

    // 1. Endpoint GET /health (público para CI y despliegue)
    if (req.method === 'GET' && pathname === '/health') {
      sendJson(req, res, 200, getReportingHealth(), allowedOrigins);
      return;
    }

    // 2. Endpoint POST/GET /reports/aggregate (exige sesión firmada SUPERADMIN/ADMIN/CONTADOR)
    if (pathname === '/reports/aggregate') {
      if (req.method === 'POST') {
        const body = await readJsonBody(req, maxBodyBytes);
        const report = await processAnalyticalAggregation(body, authHeader, new Date(), supportClubId);
        sendJson(req, res, 200, report, allowedOrigins);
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
        const report = await processAnalyticalAggregation(queryPayload, authHeader, new Date(), supportClubId);
        sendJson(req, res, 200, report, allowedOrigins);
        return;
      }
    }

    // 3. Endpoint GET/POST /reports/kpis (exige sesión firmada SUPERADMIN/ADMIN/CONTADOR)
    if (pathname === '/reports/kpis') {
      if (req.method === 'GET') {
        const queryObj = {
          role: url.searchParams.get('role') || 'ADMIN',
          currency: url.searchParams.get('currency') || 'COP',
          includeTrends: url.searchParams.get('includeTrends') || 'true',
        };
        const kpis = await computeExecutiveKpis(queryObj, authHeader, supportClubId);
        sendJson(req, res, 200, kpis, allowedOrigins);
        return;
      }
      if (req.method === 'POST') {
        const body = await readJsonBody(req, maxBodyBytes);
        const kpis = await computeExecutiveKpis(body, authHeader, supportClubId);
        sendJson(req, res, 200, kpis, allowedOrigins);
        return;
      }
    }

    sendJson(
      req,
      res,
      404,
      {
        error: 'Ruta no encontrada en microservicio2 (Analytical Reporting Processor)',
        availableEndpoints: ['GET /health', 'POST /reports/aggregate', 'GET /reports/kpis'],
      },
      allowedOrigins
    );
  } catch (error) {
    if (error instanceof ZodError) {
      sendJson(
        req,
        res,
        400,
        {
          error: 'Error de validación Zod en microservicio2',
          issues: error.issues.map((issue) => ({
            path: issue.path.join('.'),
            message: issue.message,
          })),
        },
        allowedOrigins
      );
      return;
    }

    if (error instanceof BadRequestError) {
      sendJson(req, res, 400, { error: error.message }, allowedOrigins);
      return;
    }

    if (error instanceof UnauthorizedError) {
      sendJson(req, res, 401, { error: error.message }, allowedOrigins);
      return;
    }

    if (error instanceof ForbiddenError) {
      sendJson(req, res, 403, { error: error.message }, allowedOrigins);
      return;
    }

    if (error instanceof PayloadTooLargeError) {
      sendJson(req, res, 413, { error: error.message }, allowedOrigins);
      return;
    }

    if (error instanceof UpstreamServiceError) {
      sendJson(req, res, error.statusCode, { error: error.message }, allowedOrigins);
      return;
    }

    console.error('[MS2-REPORTS] Error no controlado', error);
    sendJson(req, res, 500, { error: 'Error interno en microservicio2' }, allowedOrigins);
  }
}

/** Servidor HTTP sin escuchar todavía: endpoint.ts lo pone en su puerto y las pruebas en uno libre */
export function createReportsServer(): http.Server {
  return http.createServer(handleRequest);
}
