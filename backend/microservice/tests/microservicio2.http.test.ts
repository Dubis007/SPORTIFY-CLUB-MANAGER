import { describe, it, before, after, beforeEach, afterEach, mock } from 'node:test';
import assert from 'node:assert/strict';
import { createReportsServer } from '../microservicio2/server.js';
import { sendAndAbort, startTestServer, type TestServer } from './testServer.js';

/** Lo que devuelve GET /api/dashboard/metrics */
const METRICS = {
  miembrosActivos: 8,
  membresiasVencidas: 1,
  membresiasPendientes: 1,
  ingresosTotalesAprobados: 960000,
  pagosPendientesRevision: 4,
  entrenamientosProgramados: 5,
  competenciasActivas: 2,
  tasaAsistenciaPromedio: 87.46,
};

describe('Microservicio 2 — Rutas HTTP', () => {
  const originalFetch = globalThis.fetch;
  let server: TestServer;
  let llamadas: Array<{ url: string; headers: Record<string, string> }>;

  before(async () => {
    server = await startTestServer(createReportsServer());
  });

  after(() => server.close());

  beforeEach(() => {
    llamadas = [];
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

  it('informa su estado y responde la consulta previa del navegador', async () => {
    const salud = await server.call('GET', '/health');
    const previa = await server.call('OPTIONS', '/reports/aggregate');

    assert.equal(salud.status, 200);
    assert.equal(salud.body.service, 'microservicio2-analytical-reporting');
    assert.equal(previa.status, 204);
    assert.match(String(previa.headers['access-control-allow-headers']), /Authorization/);
  });

  it('resume los datos de la API con la sesión de quien consulta', async () => {
    const res = await server.call('POST', '/reports/aggregate', {
      json: { dateRange: { periodPreset: 'ALL_TIME' } },
      headers: { Authorization: 'Bearer sesion-del-usuario' },
    });

    assert.equal(res.status, 200);
    assert.equal(res.body.dataSource, 'CORE_API_LIVE');
    assert.equal(llamadas.length, 1);
    assert.match(llamadas[0].url, /\/api\/dashboard\/metrics$/);
    assert.equal(llamadas[0].headers.Authorization, 'Bearer sesion-del-usuario');
    assert.equal(res.body.financialSummary.approvedRevenue, 960000);
    assert.equal(res.body.financialSummary.estimatedPendingRevenue, 480000);
    assert.equal(res.body.financialSummary.projectedMonthlyRevenue, 1368000);
    assert.equal(res.body.financialSummary.collectionEfficiencyPct, 66.7);
    assert.equal(res.body.membershipSummary.retentionRatePct, 80);
    assert.equal(res.body.sportsOperations.averageAttendancePct, 87.5);
  });

  it('sin sesión no inventa una cabecera de autorización', async () => {
    await server.call('POST', '/reports/aggregate');
    await server.call('GET', '/reports/kpis');

    assert.equal(llamadas.length, 2);
    assert.ok(llamadas.every((llamada) => !('Authorization' in llamada.headers)));
  });

  it('marca como caché lo que no viene de la API: sin permiso, respuesta ilegible o API caída', async () => {
    const respuestas: Array<() => Promise<Response>> = [
      async () => new Response('{}', { status: 401 }),
      async () => new Response('no es JSON', { status: 200 }),
      async () => {
        throw new Error('sin conexión');
      },
    ];
    for (const respuesta of respuestas) {
      globalThis.fetch = respuesta as typeof fetch;
      const res = await server.call('GET', '/reports/aggregate');
      assert.equal(res.status, 200);
      assert.equal(res.body.dataSource, 'ANALYTICAL_CACHE');
    }
  });

  it('no espera a la API más de 2 segundos', async () => {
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

    const respuesta = server.call('GET', '/reports/kpis');
    await llamada;
    mock.timers.tick(2000);

    assert.equal((await respuesta).body.source, 'ANALYTICAL_CACHE');
  });

  it('aplica los filtros de la dirección y los informa', async () => {
    const res = await server.call(
      'GET',
      '/reports/aggregate?startDate=2026-01-01&endDate=2026-06-30&periodPreset=LAST_QUARTER&minAmount=50000&maxAmount=120000&paymentStatus=APROBADO'
    );

    assert.equal(res.status, 200);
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

  it('suma los pagos que recibe según el monto, el estado y la membresía', async () => {
    const rawPayments = [
      { id: 1, membresiaId: 1, monto: 50000, estado: 'Aprobado' },
      { id: 2, membresiaId: 2, monto: 120000, estado: 'APROBADO' },
      { id: 3, membresiaId: 2, monto: 120000, estado: 'PENDIENTE' },
      { id: 4, membresiaId: 2, monto: 120000, estado: 'RECHAZADO' },
    ];
    const resumen = async (filtros: Record<string, unknown>) =>
      (await server.call('POST', '/reports/aggregate', { json: { rawPayments, ...filtros } })).body.financialSummary;

    const todos = await resumen({});
    assert.equal(todos.approvedRevenue, 170000);
    assert.equal(todos.pendingPaymentsCount, 1);
    assert.equal(todos.rejectedPaymentsCount, 1);
    assert.equal((await resumen({ financialRange: { minAmount: 60000 } })).approvedRevenue, 120000);
    assert.equal((await resumen({ financialRange: { paymentStatus: 'PENDIENTE' } })).approvedRevenue, 0);
    assert.equal((await resumen({ membershipFilter: { membershipIds: [1] } })).approvedRevenue, 50000);
  });

  it('sin el detalle no incluye la serie mensual', async () => {
    const res = await server.call('POST', '/reports/aggregate', { json: { exportParams: { includeBreakdown: false } } });

    assert.deepEqual(res.body.monthlySeries, []);
  });

  it('calcula los indicadores y solo trae las tendencias si se piden', async () => {
    const kpis = async (query: string) => (await server.call('GET', `/reports/kpis${query}`)).body;

    const porDefecto = await kpis('');
    assert.equal(porDefecto.source, 'CORE_API_LIVE');
    assert.equal(porDefecto.kpis.ingresoPromedioPorMiembro, 120000);
    assert.equal(porDefecto.kpis.tasaRetencionMiembros, 80);
    assert.equal(porDefecto.kpis.indiceSaludFinanciera, 'ATENCION_REQUERIDA');
    assert.ok(porDefecto.trends);
    assert.ok((await kpis('?includeTrends=true')).trends);
    assert.ok((await kpis('?includeTrends=')).trends);
    assert.equal((await kpis('?includeTrends=false')).trends, undefined);
    assert.equal((await kpis('?includeTrends=0')).trends, undefined);

    const porCuerpo = await server.call('POST', '/reports/kpis', { json: { includeTrends: false, role: 'CONTADOR' } });
    assert.equal(porCuerpo.body.trends, undefined);
    assert.equal(porCuerpo.body.roleContext, 'CONTADOR');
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
      const res = await server.call('GET', path);
      assert.equal(res.status, 400, path);
      assert.equal(res.body.issues[0].path, campo, path);
    }

    const pagos = await server.call('POST', '/reports/aggregate', {
      json: { rawPayments: [{ id: 1, membresiaId: 1, monto: '50000', estado: 'APROBADO' }] },
    });
    assert.equal(pagos.status, 400);
    assert.equal(pagos.body.issues[0].path, 'rawPayments.0.monto');
    assert.equal(llamadas.length, 0);
  });

  it('responde 400 si el cuerpo no es un objeto JSON', async () => {
    for (const raw of ['{"dateRange":', 'null', '[]', '"texto"', '5']) {
      for (const path of ['/reports/aggregate', '/reports/kpis']) {
        const res = await server.call('POST', path, { raw });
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
