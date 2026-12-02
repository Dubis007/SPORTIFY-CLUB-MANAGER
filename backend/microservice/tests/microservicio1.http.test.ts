import { describe, it, before, after, beforeEach, afterEach, mock } from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import { createAuthServer } from '../microservicio1/server.js';
import { resolveJwtSecret } from '../microservicio1/microservicio.js';
import { sendAndAbort, startTestServer, type TestServer } from './testServer.js';

const SECRET = resolveJwtSecret();
const ROLE_CLAIM = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const inAnHour = () => Math.floor(Date.now() / 1000) + 3600;

/** Los mismos datos que lleva el token de la API (JwtTokenService) */
function apiClaims(overrides: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    sub: '4',
    'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': '4',
    email: 'miembro@sportify.com',
    [ROLE_CLAIM]: 'MIEMBRO',
    jti: 'prueba',
    iat: inAnHour() - 3600,
    session_limit: inAnHour() + 39600,
    cred: 'huella',
    exp: inAnHour(),
    iss: 'SportifyApi',
    aud: 'SportifyClients',
    ...overrides,
  };
}

function sign(claims: Record<string, unknown>, { secret = SECRET, alg = 'HS256' } = {}): string {
  const segment = (value: unknown) => Buffer.from(JSON.stringify(value), 'utf8').toString('base64url');
  const signingInput = `${segment({ alg, typ: 'JWT' })}.${segment(claims)}`;
  return `${signingInput}.${crypto.createHmac('sha256', secret).update(signingInput).digest('base64url')}`;
}

function authHeaderFor(sub: string, role: 'ADMIN' | 'CONTADOR' | 'ENTRENADOR' | 'MIEMBRO', exp = inAnHour()) {
  const token = sign(
    apiClaims({
      sub,
      'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': sub,
      [ROLE_CLAIM]: role,
      exp,
    })
  );
  return { Authorization: `Bearer ${token}` };
}

describe('Microservicio 1 — Rutas HTTP', () => {
  const originalFetch = globalThis.fetch;
  let server: TestServer;

  before(async () => {
    server = await startTestServer(createAuthServer());
  });

  after(() => server.close());

  beforeEach(() => {
    globalThis.fetch = (async () => new Response('{}', { status: 200 })) as typeof fetch;
  });

  afterEach(() => {
    globalThis.fetch = originalFetch;
    mock.restoreAll();
  });

  const verify = (json: unknown, headers?: Record<string, string>) =>
    server.call('POST', '/auth/verify', { json, headers });
  const audit = (json: Record<string, unknown>, headers?: Record<string, string>) =>
    server.call('POST', '/auth/audit-session', { json, headers });

  it('informa su estado en JSON sin exigir sesión', async () => {
    const res = await server.call('GET', '/health');

    assert.equal(res.status, 200);
    assert.match(res.headers['content-type'] ?? '', /application\/json/);
    assert.equal(res.body.service, 'microservicio1-auth-session-control');
    assert.equal(res.body.status, 'Healthy');
  });

  it('limita CORS al origen del frontend y bloquea orígenes ajenos', async () => {
    const permitido = await server.call('OPTIONS', '/auth/verify', {
      headers: { Origin: 'http://localhost:5173' },
    });
    const ajeno = await server.call('OPTIONS', '/auth/verify', {
      headers: { Origin: 'https://sitio-ajeno.example' },
    });

    assert.equal(permitido.status, 204);
    assert.equal(permitido.headers['access-control-allow-origin'], 'http://localhost:5173');
    assert.notEqual(permitido.headers['access-control-allow-origin'], '*');
    assert.match(String(permitido.headers['access-control-allow-methods']), /POST/);
    assert.match(String(permitido.headers['access-control-allow-headers']), /Authorization/);

    assert.equal(ajeno.status, 403);
    assert.equal(ajeno.headers['access-control-allow-origin'], undefined);
  });

  it('acepta el token que emite la API, en el cuerpo o en la cabecera', async () => {
    const token = sign(apiClaims());

    const enCuerpo = await verify({ token });
    const enCabecera = await verify({}, { Authorization: `Bearer ${token}` });
    const sinCuerpo = await server.call('POST', '/auth/verify', { headers: { Authorization: `Bearer ${token}` } });

    for (const res of [enCuerpo, enCabecera, sinCuerpo]) {
      assert.equal(res.status, 200);
      assert.equal(res.body.valid, true);
      assert.equal(res.body.claims.sub, '4');
      assert.equal(res.body.claims.role, 'MIEMBRO');
      assert.ok(res.body.ttlSeconds > 3500 && res.body.ttlSeconds <= 3600);
    }
  });

  it('rechaza con 400 intentar desactivar validateSignature', async () => {
    const token = sign(apiClaims());
    const res = await verify({ token, validateSignature: false });

    assert.equal(res.status, 400);
    assert.equal(res.body.issues[0].path, 'validateSignature');
  });

  it('responde 401 con el motivo si el token venció, no es de la API o el rol no alcanza', async () => {
    const vencido = await verify({ token: sign(apiClaims({ exp: inAnHour() - 3660 })) });
    const ajeno = await verify({ token: sign(apiClaims(), { secret: crypto.randomUUID() }) });
    const otroRol = await verify({ token: sign(apiClaims()), requiredRoles: ['ADMIN'] });
    const rolInventado = await verify({ token: sign(apiClaims({ [ROLE_CLAIM]: 'SUPERUSUARIO' })) });

    assert.deepEqual([vencido.status, ajeno.status, otroRol.status, rolInventado.status], [401, 401, 401, 401]);
    assert.match(vencido.body.reason, /ha expirado/);
    assert.match(ajeno.body.reason, /Firma HMAC-SHA256 inválida/);
    assert.match(otroRol.body.reason, /Rol MIEMBRO no autorizado/);
    assert.match(rolInventado.body.reason, /Claims inválidos/);
  });

  it('rechaza con 401 una firma recortada, alargada o de otro contenido', async () => {
    const [header, payload, signature] = sign(apiClaims()).split('.');
    const [, payloadAdmin] = sign(apiClaims({ [ROLE_CLAIM]: 'ADMIN' })).split('.');
    const [headerNone] = sign(apiClaims(), { alg: 'none' }).split('.');

    const casos = {
      'diez letras': `${header}.${payload}.${signature.slice(0, 10)}`,
      'una letra menos': `${header}.${payload}.${signature.slice(0, -1)}`,
      'cuatro letras de más': `${header}.${payload}.${signature}AAAA`,
      'otro rol con la misma firma': `${header}.${payloadAdmin}.${signature}`,
      'algoritmo none': `${headerNone}.${payload}.A`,
    };
    for (const [caso, token] of Object.entries(casos)) {
      const res = await verify({ token });
      assert.equal(res.status, 401, caso);
      assert.equal(res.body.valid, false, caso);
      assert.equal(res.body.signatureVerified, false, caso);
    }
  });

  it('responde 400 si falta el token o no tiene la forma de un JWT', async () => {
    for (const caso of [{}, { token: 'corto' }, { token: 'a'.repeat(40) }, { token: 12345 }]) {
      const res = await verify(caso);
      assert.equal(res.status, 400, JSON.stringify(caso));
      assert.equal(res.body.issues[0].path, 'token');
    }

    const rol = await verify({ token: sign(apiClaims()), requiredRoles: ['SUPERUSUARIO'] });
    assert.equal(rol.status, 400);
    assert.match(rol.body.issues[0].path, /requiredRoles/);
  });

  it('responde 413 si el cuerpo supera el límite máximo permitido', async () => {
    const enorme = JSON.stringify({ token: 'a'.repeat(70_000) });
    const res = await server.call('POST', '/auth/verify', { raw: enorme });

    assert.equal(res.status, 413);
    assert.match(res.body.error, /límite máximo/);
  });

  it('responde 400 si el cuerpo no es un objeto JSON', async () => {
    for (const raw of ['{"token":', 'null', '[]', '"texto"', '5']) {
      for (const path of ['/auth/verify', '/auth/audit-session']) {
        const res = await server.call('POST', path, { raw });
        assert.equal(res.status, 400, `${path} ${raw}`);
        assert.match(res.body.error, /JSON/);
      }
    }
  });

  it('responde 404 en una ruta o un método que no existe', async () => {
    const casos = [
      ['GET', '/'],
      ['GET', '/auth/verify'],
      ['DELETE', '/auth/audit-session'],
      ['POST', '/health'],
    ];
    for (const [method, path] of casos) {
      const res = await server.call(method, path);
      assert.equal(res.status, 404, `${method} ${path}`);
      assert.ok(res.body.availableEndpoints.includes('POST /auth/verify'));
    }
  });

  it('una dirección que no se puede interpretar no detiene el servicio', async () => {
    const res = await server.call('GET', '//');

    assert.equal(res.status, 400);
    assert.equal((await server.call('GET', '/health')).status, 200);
  });

  it('una petición cortada a la mitad no detiene el servicio ni se registra como error interno', async () => {
    const errores = mock.method(console, 'error', () => {});

    await sendAndAbort(server.port, '/auth/verify');
    await new Promise((resolve) => setTimeout(resolve, 100));

    assert.equal((await server.call('GET', '/health')).status, 200);
    assert.equal(errores.mock.callCount(), 0);
  });

  it('ante un error inesperado responde 500 sin dar detalles', async () => {
    const errores = mock.method(console, 'error', () => {});
    mock.method(process, 'uptime', () => {
      throw new Error('detalle interno');
    });

    const res = await server.call('GET', '/health');

    assert.equal(res.status, 500);
    assert.deepEqual(res.body, { error: 'Error interno en microservicio1' });
    assert.equal(errores.mock.callCount(), 1);
  });

  it('exige sesión firmada en /auth/audit-session y restringe la telemetría global a ADMIN', async () => {
    const sinSesionGet = await server.call('GET', '/auth/audit-session');
    const miembroGet = await server.call('GET', '/auth/audit-session', {
      headers: authHeaderFor('4', 'MIEMBRO'),
    });
    const adminGet = await server.call('GET', '/auth/audit-session', {
      headers: authHeaderFor('1', 'ADMIN'),
    });
    const sinSesionPost = await audit({ userId: '4', email: 'miembro@sportify.com', role: 'MIEMBRO' });
    const otroUsuarioPost = await audit(
      { userId: '99', email: 'otro@sportify.com', role: 'MIEMBRO' },
      authHeaderFor('4', 'MIEMBRO')
    );

    assert.equal(sinSesionGet.status, 401);
    assert.equal(miembroGet.status, 403);
    assert.equal(adminGet.status, 200);
    assert.equal(sinSesionPost.status, 401);
    assert.equal(otroUsuarioPost.status, 403);
  });

  it('registra la sesión una sola vez y toma el vencimiento del token', async () => {
    const exp = inAnHour();
    const headers = authHeaderFor('http-4', 'MIEMBRO', exp);
    const datos = { userId: 'http-4', email: 'miembro@sportify.com', role: 'MIEMBRO', sessionId: 'sess_http_1' };

    const primera = await audit(datos, headers);
    const otraVez = await audit(datos, headers);

    assert.equal(primera.status, 200);
    assert.equal(primera.body.currentSession.expiresAt, new Date(exp * 1000).toISOString());
    assert.equal(primera.body.coreApiReachable, true);
    assert.equal(otraVez.body.activeSessionCount, 1);
    assert.equal(otraVez.body.revokedSessionsCount, 0);

    const telemetria = await server.call('GET', '/auth/audit-session', {
      headers: authHeaderFor('1', 'ADMIN'),
    });
    assert.ok(telemetria.body.rolesDistribution.MIEMBRO >= 1);
  });

  it('deja las sesiones más recientes cuando se pasa del límite, salvo que se pida no cerrarlas', async () => {
    const headers = authHeaderFor('http-limite', 'ENTRENADOR');
    const datos = { userId: 'http-limite', email: 'coach@sportify.com', role: 'ENTRENADOR', maxConcurrentSessions: 1 };
    const unMomento = () => new Promise((resolve) => setTimeout(resolve, 10));
    await audit({ ...datos, sessionId: 'sess_a' }, headers);
    await unMomento();

    const sinCerrar = await audit({ ...datos, sessionId: 'sess_b', revokeStaleSessions: false }, headers);
    assert.equal(sinCerrar.body.activeSessionCount, 2);
    await unMomento();

    const cerrando = await audit({ ...datos, sessionId: 'sess_c' }, headers);
    assert.equal(cerrando.body.activeSessionCount, 1);
    assert.deepEqual(cerrando.body.revokedSessionIds.sort(), ['sess_a', 'sess_b']);
    assert.equal(cerrando.body.activeSessions[0].sessionId, 'sess_c');
  });

  it('valida los datos de la sesión cuando llega con sesión firmada', async () => {
    const headers = authHeaderFor('1', 'ADMIN');
    const datos = { userId: '9', email: 'coach@sportify.com', role: 'ENTRENADOR', sessionId: 'sess_datos' };
    const casos: Array<[string, Record<string, unknown>]> = [
      ['userId', { ...datos, userId: '' }],
      ['email', { ...datos, email: 'sin-arroba' }],
      ['role', { ...datos, role: 'OTRO' }],
      ['maxConcurrentSessions', { ...datos, maxConcurrentSessions: 0 }],
      ['userAgent', { ...datos, userAgent: 'x'.repeat(513) }],
    ];
    for (const [campo, caso] of casos) {
      const res = await audit(caso, headers);
      assert.equal(res.status, 400, campo);
      assert.equal(res.body.issues[0].path, campo);
    }
  });

  it('sigue funcionando si la API principal no responde', async () => {
    globalThis.fetch = (async () => {
      throw new Error('sin conexión');
    }) as typeof fetch;

    const res = await audit(
      {
        userId: 'http-sin-api',
        email: 'coach@sportify.com',
        role: 'ENTRENADOR',
        sessionId: 'sess_sin_api',
      },
      authHeaderFor('http-sin-api', 'ENTRENADOR')
    );

    assert.equal(res.status, 200);
    assert.equal(res.body.coreApiReachable, false);
  });
});
