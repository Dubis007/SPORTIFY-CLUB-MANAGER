import http from 'node:http';
import { ZodError } from 'zod';
import {
  verifyJwtToken,
  auditAndSanitizeSession,
  getAuthServiceTelemetry,
  revokeClubSessions,
} from './microservicio.js';
import { RevokeClubSessionsSchema, type SportifyRole } from './validator.js';
import {
  applyCorsHeaders,
  BadRequestError,
  extractBearerToken,
  ForbiddenError,
  parseUrl,
  PayloadTooLargeError,
  readJsonBody,
  resolveAllowedOrigins,
  resolveMaxBodyBytes,
  sendJson,
  UnauthorizedError,
} from './httpSecurity.js';

function requireSignedSession(
  token: string | undefined,
  requiredRoles?: Array<SportifyRole>
) {
  if (!token) {
    throw new UnauthorizedError('Se requiere una sesión autenticada (Bearer token).');
  }

  let verification;
  try {
    verification = verifyJwtToken({
      token,
      requiredRoles,
      validateSignature: true,
    });
  } catch (error) {
    if (error instanceof ZodError) {
      throw new UnauthorizedError('El token JWT proporcionado no tiene un formato válido.');
    }
    throw error;
  }

  if (!verification.signatureVerified || verification.expired || !verification.claims) {
    throw new UnauthorizedError(verification.reason || 'Token de sesión inválido o expirado.');
  }

  if (!verification.roleAuthorized) {
    throw new ForbiddenError(verification.reason || 'Rol no autorizado para acceder a este recurso.');
  }

  return verification.claims;
}

async function handleRequest(req: http.IncomingMessage, res: http.ServerResponse): Promise<void> {
  const allowedOrigins = resolveAllowedOrigins();
  const maxBodyBytes = resolveMaxBodyBytes('MS1_MAX_BODY_BYTES');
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

  try {
    const url = parseUrl(req);
    const { pathname } = url;

    // 1. Endpoint GET /health (público para CI y despliegue)
    if (req.method === 'GET' && pathname === '/health') {
      sendJson(req, res, 200, getAuthServiceTelemetry(), allowedOrigins);
      return;
    }

    // 2. Endpoint POST /auth/verify (siempre valida firma HMAC-SHA256)
    if (req.method === 'POST' && pathname === '/auth/verify') {
      const body = await readJsonBody(req, maxBodyBytes);
      const bearer = extractBearerToken(req);
      if (!body.token && bearer) {
        body.token = bearer;
      }
      const verification = verifyJwtToken(body);
      sendJson(req, res, verification.valid ? 200 : 401, verification, allowedOrigins);
      return;
    }

    // 3. Endpoint GET/POST /auth/audit-session (exige sesión firmada)
    if (pathname === '/auth/audit-session') {
      if (req.method === 'GET') {
        const claims = requireSignedSession(extractBearerToken(req), ['SUPERADMIN', 'ADMIN']);
        const rawQueryClub = url.searchParams.get('clubId');
        const queryClubId =
          claims.role === 'SUPERADMIN' && rawQueryClub && Number.isInteger(Number(rawQueryClub)) && Number(rawQueryClub) > 0
            ? Number(rawQueryClub)
            : claims.role === 'SUPERADMIN'
              ? undefined
              : claims.clubId;
        sendJson(req, res, 200, getAuthServiceTelemetry(queryClubId), allowedOrigins);
        return;
      }
      if (req.method === 'POST') {
        const body = await readJsonBody(req, maxBodyBytes);
        const bearer = extractBearerToken(req);
        const rawToken =
          bearer ?? (typeof body.token === 'string' && body.token.trim().length > 0 ? body.token.trim() : undefined);
        const claims = requireSignedSession(rawToken);
        if (!body.token && rawToken) {
          body.token = rawToken;
        }
        if (
          typeof body.userId === 'string' &&
          body.userId.length > 0 &&
          claims.role !== 'SUPERADMIN' &&
          claims.role !== 'ADMIN' &&
          body.userId !== claims.sub
        ) {
          throw new ForbiddenError('Solo puedes auditar tus propias sesiones activas.');
        }

        const auditResult = await auditAndSanitizeSession(body);
        sendJson(req, res, 200, auditResult, allowedOrigins);
        return;
      }
    }

    // 4. Endpoint POST /auth/revoke-club-sessions (exclusivo SUPERADMIN al suspender un club)
    if (req.method === 'POST' && pathname === '/auth/revoke-club-sessions') {
      requireSignedSession(extractBearerToken(req), ['SUPERADMIN']);
      const body = await readJsonBody(req, maxBodyBytes);
      const parsed = RevokeClubSessionsSchema.parse(body);
      sendJson(req, res, 200, revokeClubSessions(parsed.clubId), allowedOrigins);
      return;
    }

    sendJson(
      req,
      res,
      404,
      {
        error: 'Ruta no encontrada en microservicio1 (Auth & Session Control)',
        availableEndpoints: ['GET /health', 'POST /auth/verify', 'POST /auth/audit-session'],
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
          error: 'Error de validación Zod en microservicio1',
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

    console.error('[MS1-AUTH] Error no controlado', error);
    sendJson(req, res, 500, { error: 'Error interno en microservicio1' }, allowedOrigins);
  }
}

/** Servidor HTTP sin escuchar todavía: endpoint.ts lo pone en su puerto y las pruebas en uno libre */
export function createAuthServer(): http.Server {
  return http.createServer(handleRequest);
}
