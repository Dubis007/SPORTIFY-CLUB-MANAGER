import { describe, it, before, after, beforeEach, afterEach, mock } from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import { createReportsServer } from '../microservicio2/server.js';
import { resolveJwtSecret } from '../microservicio1/microservicio.js';
import { sendAndAbort, startTestServer, type TestServer } from './testServer.js';

const SECRET = resolveJwtSecret();

function signJwt(
  role: 'ADMIN' | 'CONTADOR' | 'ENTRENADOR' | 'MIEMBRO' = 'ADMIN',
  { secret = SECRET, expOffsetSeconds = 3600 } = {}
): string {
  const segment = (value: unknown) => Buffer.from(JSON.stringify(value), 'utf8').toString('base64url');
  const signingInput = `${segment({ alg: 'HS256', typ: 'JWT' })}.${segment({
    sub: '1',
    email: `${role.toLowerCase()}@sportify.com`,
    role,
    exp: Math.floor(Date.now() / 1000) + expOffsetSeconds,
    iss: 'SportifyApi',
    aud: 'SportifyClients',
  })}`;
  return `${signingInput}.${crypto.createHmac('sha256', secret).update(signingInput).digest('base64url')}`;
}

/** Lo que devuelve GET /api/dashboard/metrics */
const METRICS = {
  miembrosActivos: 8,
  membresiasVencidas: 1,
  membresiasPendientes: 1,
  ingresosTotalesAprobados: 960000,
  pagosPendientesRevision: 4,
  montoPendienteRevision: 320000,
  pagosRechazados: 1,
  entrenamientosProgramados: 5,
  competenciasActivas: 2,
  tasaAsistenciaPromedio: 87.46,
  ingresosPorMes: [
    { anio: 2026, mes: 11, totalCOP: 400000 },
    { anio: 2026, mes: 12, totalCOP: 560000 },
  ],
};

describe('Microservicio 2 — Rutas HTTP', () => {
  const originalFetch = globalThis.fetch;
  let server: TestServer;
  let llamadas: Array<{ url: string; headers: Record<string, string> }>;
  let adminHeaders: Record<string, string>;

  before(async () => {
    server = await startTestServer(createReportsServer());
  });

  after(() => server.close());

  beforeEach(() => {
    llamadas = [];
    adminHeaders = { Authorization: `Bearer ${signJwt('ADMIN')}` };
    globalThis.fetch = (async (url: string, init: RequestInit) => {
      llamadas.push({ url, headers: init.headers as Record<string, string> });
      return new Response(JSON.stringify(METRICS), { status: 200 });
    }) as typeof fetch;
  });

  afterEach(() => {
    globalThis.fetch = originalFetch;
    mock.restoreAll();
    mock.timers.reset();
  });

  it('informa su estado sin sesión y restringe CORS al origen del frontend', async () => {
    const salud = await server.call('GET', '/health');
    const previa = await server.call('OPTIONS', '/reports/aggregate', {
      headers: { Origin: 'http://localhost:5173' },
    });
    const origenAjeno = await server.call('OPTIONS', '/reports/aggregate', {
      headers: { Origin: 'https://otro-origen.example' },
    });

    assert.equal(salud.status, 200);
    assert.equal(salud.body.service, 'microservicio2-analytical-reporting');
    assert.equal(previa.status, 204);
    assert.equal(previa.headers['access-control-allow-origin'], 'http://localhost:5173');
    assert.notEqual(previa.headers['access-control-allow-origin'], '*');
    assert.match(String(previa.headers['access-control-allow-headers']), /Authorization/);
    assert.equal(origenAjeno.status, 403);
    assert.equal(origenAjeno.headers['access-control-allow-origin'], undefined);
  });

  it('exige sesión firmada y rechaza roles no financieros sin consultar la API', async () => {
    const sinToken = await server.call('POST', '/reports/aggregate', { json: {} });
    const kpisSinToken = await server.call('GET', '/reports/kpis');
    const firmaInvalida = await server.call('GET', '/reports/kpis', {
      headers: { Authorization: `Bearer ${signJwt('ADMIN', { secret: crypto.randomUUID() })}` },
    });
    const expirado = await server.call('GET', '/reports/kpis', {
      headers: { Authorization: `Bearer ${signJwt('ADMIN', { expOffsetSeconds: -60 })}` },
    });
    const miembro = await server.call('GET', '/reports/kpis', {
      headers: { Authorization: `Bearer ${signJwt('MIEMBRO')}` },
    });
    const entrenador = await server.call('POST', '/reports/aggregate', {
      json: {},
      headers: { Authorization: `Bearer ${signJwt('ENTRENADOR')}` },
    });

    assert.equal(sinToken.status, 401);
    assert.equal(kpisSinToken.status, 401);
    assert.equal(firmaInvalida.status, 401);
    assert.equal(expirado.status, 401);
    assert.equal(miembro.status, 403);
    assert.equal(entrenador.status, 403);
    assert.equal(llamadas.length, 0);
  });

  it('resume los datos reales de la API con la sesión del usuario', async () => {
    const res = await server.call('POST', '/reports/aggregate', {
      json: { dateRange: { periodPreset: 'ALL_TIME' } },
      headers: adminHeaders,
    });

    assert.equal(res.status, 200);
    assert.equal(res.body.dataSource, 'CORE_API_LIVE');
    assert.equal(llamadas.length, 1);
    assert.match(llamadas[0].url, /\/api\/dashboard\/metrics$/);
    assert.equal(llamadas[0].headers.Authorization, adminHeaders.Authorization);
    assert.equal(res.body.financialSummary.approvedRevenue, 960000);
    assert.equal(res.body.financialSummary.estimatedPendingRevenue, 320000);
    assert.equal(res.body.financialSummary.projectedMonthlyRevenue, 1280000);
    assert.equal(res.body.financialSummary.collectionEfficiencyPct, 75);
    assert.equal(res.body.membershipSummary.retentionRatePct, 80);
    assert.equal(res.body.sportsOperations.averageAttendancePct, 87.5);
    assert.equal(res.body.monthlySeries.length, 2);
  });

  it('devuelve error claro si la API rechaza, responde mal o está caída (sin cifras inventadas)', async () => {
    const casos: Array<[number, () => Promise<Response>]> = [
      [401, async () => new Response('{}', { status: 401 })],
      [403, async () => new Response('{}', { status: 403 })],
      [502, async () => new Response('{}', { status: 500 })],
      [502, async () => new Response('no es JSON', { status: 200 })],
      [
        503,
        async () => {
          throw new Error('sin conexión');
        },
      ],
    ];
    for (const [statusEsperado, respuesta] of casos) {
      globalThis.fetch = respuesta as typeof fetch;
      const res = await server.call('GET', '/reports/aggregate', { headers: adminHeaders });
      assert.equal(res.status, statusEsperado);
      assert.ok(typeof res.body.error === 'string' && res.body.error.length > 0);
      assert.equal(res.body.dataSource, undefined);
    }
  });

  it('no espera a la API más de 2 segundos y responde 503', async () => {
    let avisar = () => {};
    const llamada = new Promise<void>((resolve) => {
      avisar = resolve;
    });
    globalThis.fetch = ((_url: string, init: RequestInit) =>
      new Promise((_resolve, reject) => {
        init.signal?.addEventListener('abort', () => reject(new Error('cancelada')));
        avisar();
      })) as typeof fetch;
    mock.timers.enable({ apis: ['setTimeout'] });

    const respuesta = server.call('GET', '/reports/kpis', { headers: adminHeaders });
    await llamada;
    mock.timers.tick(2000);

    const res = await respuesta;
    assert.equal(res.status, 503);
    assert.match(res.body.error, /API principal/);
  });

  it('reenvía dateRange a la API principal y refleja los filtros aplicados', async () => {
    const res = await server.call(
      'GET',
      '/reports/aggregate?startDate=2026-01-01&endDate=2026-06-30&periodPreset=LAST_QUARTER&minAmount=50000&maxAmount=120000&paymentStatus=APROBADO',
      { headers: adminHeaders }
    );

    assert.equal(res.status, 200);
    assert.match(llamadas[0].url, /startDate=2026-01-01/);
    assert.match(llamadas[0].url, /endDate=2026-06-30/);
    assert.deepEqual(res.body.filtersApplied.dateRange, {
      startDate: '2026-01-01',
      endDate: '2026-06-30',
      periodPreset: 'LAST_QUARTER',
    });
    assert.deepEqual(res.body.filtersApplied.financialRange, {
      minAmount: 50000,
      maxAmount: 120000,
      currency: 'COP',
      paymentStatus: 'APROBADO',
    });
  });

  it('suma los pagos que recibe según fecha, monto, estado y membresía', async () => {
    const rawPayments = [
      { id: 1, membresiaId: 1, monto: 50000, estado: 'Aprobado', fechaPago: '2026-11-10' },
      { id: 2, membresiaId: 2, monto: 120000, estado: 'APROBADO', fechaPago: '2026-11-15' },
      { id: 3, membresiaId: 2, monto: 120000, estado: 'PENDIENTE', fechaPago: '2026-11-16' },
      { id: 4, membresiaId: 2, monto: 120000, estado: 'RECHAZADO', fechaPago: '2026-11-17' },
    ];
    const resumen = async (filtros: Record<string, unknown>) =>
      (await server.call('POST', '/reports/aggregate', { json: { rawPayments, ...filtros }, headers: adminHeaders }))
        .body.financialSummary;

    const todos = await resumen({});
    assert.equal(todos.approvedRevenue, 170000);
    assert.equal(todos.pendingPaymentsCount, 1);
    assert.equal(todos.rejectedPaymentsCount, 1);
    assert.equal((await resumen({ financialRange: { minAmount: 60000 } })).approvedRevenue, 120000);
    assert.equal((await resumen({ financialRange: { paymentStatus: 'PENDIENTE' } })).approvedRevenue, 0);
    assert.equal((await resumen({ membershipFilter: { membershipIds: [1] } })).approvedRevenue, 50000);
    assert.equal(
      (await resumen({ dateRange: { startDate: '2026-11-12', endDate: '2026-11-30' } })).approvedRevenue,
      120000
    );
  });

  it('sin el detalle no incluye la serie mensual', async () => {
    const res = await server.call('POST', '/reports/aggregate', {
      json: { exportParams: { includeBreakdown: false } },
      headers: adminHeaders,
    });

    assert.deepEqual(res.body.monthlySeries, []);
  });

  it('calcula los indicadores reales y tendencias MoM desde los meses reales', async () => {
    const kpis = async (query: string) =>
      (await server.call('GET', `/reports/kpis${query}`, { headers: adminHeaders })).body;

    const porDefecto = await kpis('');
    assert.equal(porDefecto.source, 'CORE_API_LIVE');
    assert.equal(porDefecto.kpis.ingresoPromedioPorMiembro, 120000);
    assert.equal(porDefecto.kpis.tasaRetencionMiembros, 80);
    assert.equal(porDefecto.kpis.indiceSaludFinanciera, 'ATENCION_REQUERIDA');
    // 400.000 -> 560.000 = +40.0% real
    assert.equal(porDefecto.trends.ingresosMoM, '+40.0%');
    assert.equal((await kpis('?includeTrends=false')).trends, undefined);
    assert.equal((await kpis('?includeTrends=0')).trends, undefined);

    const porCuerpo = await server.call('POST', '/reports/kpis', {
      json: { includeTrends: false, role: 'CONTADOR' },
      headers: { Authorization: `Bearer ${signJwt('CONTADOR')}` },
    });
    assert.equal(porCuerpo.status, 200);
    assert.equal(porCuerpo.body.trends, undefined);
    assert.equal(porCuerpo.body.roleContext, 'CONTADOR');
  });

  it('responde 413 si el cuerpo supera el límite máximo permitido', async () => {
    const enorme = JSON.stringify({
      rawPayments: [{ id: 1, membresiaId: 1, monto: 1000, estado: 'APROBADO', concepto: 'x'.repeat(70_000) }],
    });
    const res = await server.call('POST', '/reports/aggregate', { raw: enorme, headers: adminHeaders });

    assert.equal(res.status, 413);
    assert.match(res.body.error, /límite máximo/);
  });

  it('responde 400 con el campo que no es válido y no consulta la API', async () => {
    const casos = [
      ['dateRange.startDate', '/reports/aggregate?startDate=01/02/2026'],
      ['dateRange.startDate', '/reports/aggregate?startDate=2026-06-30&endDate=2026-01-01'],
      ['dateRange.periodPreset', '/reports/aggregate?periodPreset=SIEMPRE'],
      ['financialRange.minAmount', '/reports/aggregate?minAmount=-1'],
      ['financialRange.minAmount', '/reports/aggregate?minAmount=abc'],
      ['financialRange.maxAmount', '/reports/aggregate?minAmount=500&maxAmount=100'],
      ['financialRange.paymentStatus', '/reports/aggregate?paymentStatus=OTRO'],
      ['role', '/reports/kpis?role=SUPERUSUARIO'],
      ['currency', '/reports/kpis?currency=EUR'],
      ['includeTrends', '/reports/kpis?includeTrends=quizas'],
    ];
    for (const [campo, path] of casos) {
      const res = await server.call('GET', path, { headers: adminHeaders });
      assert.equal(res.status, 400, path);
      assert.equal(res.body.issues[0].path, campo, path);
    }

    const pagos = await server.call('POST', '/reports/aggregate', {
      json: { rawPayments: [{ id: 1, membresiaId: 1, monto: '50000', estado: 'APROBADO' }] },
      headers: adminHeaders,
    });
    assert.equal(pagos.status, 400);
    assert.equal(pagos.body.issues[0].path, 'rawPayments.0.monto');
    assert.equal(llamadas.length, 0);
  });

  it('responde 400 si el cuerpo no es un objeto JSON', async () => {
    for (const raw of ['{"dateRange":', 'null', '[]', '"texto"', '5']) {
      for (const path of ['/reports/aggregate', '/reports/kpis']) {
        const res = await server.call('POST', path, { raw, headers: adminHeaders });
        assert.equal(res.status, 400, `${path} ${raw}`);
        assert.match(res.body.error, /JSON/);
      }
    }
  });

  it('responde 404 en una ruta o un método que no existe', async () => {
    const casos = [
      ['GET', '/'],
      ['DELETE', '/reports/aggregate'],
      ['POST', '/health'],
    ];
    for (const [method, path] of casos) {
      const res = await server.call(method, path);
      assert.equal(res.status, 404, `${method} ${path}`);
      assert.ok(res.body.availableEndpoints.includes('GET /reports/kpis'));
    }
  });

  it('ni una dirección ilegible ni una petición cortada detienen el servicio', async () => {
    const errores = mock.method(console, 'error', () => {});

    assert.equal((await server.call('GET', '//')).status, 400);
    await sendAndAbort(server.port, '/reports/aggregate');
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
    assert.deepEqual(res.body, { error: 'Error interno en microservicio2' });
    assert.equal(errores.mock.callCount(), 1);
  });
});
