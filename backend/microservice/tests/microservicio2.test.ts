import { describe, it, afterEach } from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import {
  processAnalyticalAggregation,
  computeExecutiveKpis,
  getReportingHealth,
  resolveDateRangeBounds,
} from '../microservicio2/microservicio.js';
import { resolveJwtSecret } from '../microservicio1/microservicio.js';
import {
  UnauthorizedError,
  ForbiddenError,
  UpstreamServiceError,
} from '../microservicio1/httpSecurity.js';
import {
  DateRangeFilterSchema,
  FinancialRangeSchema,
} from '../microservicio2/validator.js';

const SECRET = resolveJwtSecret();

function signJwt(role: 'SUPERADMIN' | 'ADMIN' | 'CONTADOR' | 'ENTRENADOR' | 'MIEMBRO' = 'ADMIN', expOffsetSeconds = 3600): string {
  const segment = (value: unknown) => Buffer.from(JSON.stringify(value), 'utf8').toString('base64url');
  const signingInput = `${segment({ alg: 'HS256', typ: 'JWT' })}.${segment({
    sub: '1',
    email: `${role.toLowerCase()}@sportify.com`,
    role,
    exp: Math.floor(Date.now() / 1000) + expOffsetSeconds,
    iss: 'SportifyApi',
    aud: 'SportifyClients',
  })}`;
  return `${signingInput}.${crypto.createHmac('sha256', SECRET).update(signingInput).digest('base64url')}`;
}

describe('Microservicio 2 — Agregación Analítica Real, KPIs Ejecutivos y Validación Zod', () => {
  const originalFetch = globalThis.fetch;

  afterEach(() => {
    globalThis.fetch = originalFetch;
  });

  it('sincroniza métricas reales desde GET /api/dashboard/metrics con dateRange aplicado (CORE_API_LIVE)', async () => {
    let calledUrl = '';
    globalThis.fetch = (async (url: string) => {
      calledUrl = url;
      return new Response(
        JSON.stringify({
          miembrosActivos: 10,
          membresiasVencidas: 2,
          membresiasPendientes: 0,
          ingresosTotalesAprobados: 1200000,
          pagosPendientesRevision: 1,
          montoPendienteRevision: 80000,
          pagosRechazados: 1,
          entrenamientosProgramados: 8,
          competenciasActivas: 2,
          tasaAsistenciaPromedio: 91.4,
          ingresosPorMes: [
            { anio: 2026, mes: 11, totalCOP: 500000 },
            { anio: 2026, mes: 12, totalCOP: 700000 },
          ],
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      );
    }) as typeof fetch;

    const report = await processAnalyticalAggregation(
      {
        dateRange: { periodPreset: 'CURRENT_MONTH' },
        exportParams: { format: 'QUESTPDF_PAYLOAD', includeBreakdown: true, requestedByRole: 'ADMIN' },
      },
      `Bearer ${signJwt('ADMIN')}`,
      new Date('2026-12-02T17:00:00Z')
    );

    assert.equal(report.dataSource, 'CORE_API_LIVE');
    assert.match(calledUrl, /startDate=2026-12-01/);
    assert.match(calledUrl, /endDate=2026-12-02/);
    assert.equal(report.financialSummary.approvedRevenue, 1200000);
    assert.equal(report.financialSummary.estimatedPendingRevenue, 80000);
    assert.equal(report.financialSummary.projectedMonthlyRevenue, 1280000);
    assert.equal(report.financialSummary.rejectedPaymentsCount, 1);
    assert.equal(report.membershipSummary.totalMemberships, 12);
    assert.equal(report.membershipSummary.retentionRatePct, 83.3);
    assert.equal(report.sportsOperations.averageAttendancePct, 91.4);
    assert.deepEqual(
      report.monthlySeries.map((m) => [m.mes, m.recaudado]),
      [
        ['2026-11', 500000],
        ['2026-12', 700000],
      ]
    );
    assert.equal(report.questPdfMetadata.readyForQuestPdf, true);
  });

  it('protege cálculos de KPIs y retención contra división 0/0 y calcula tendencias reales (VID2-RNF-005)', async () => {
    globalThis.fetch = (async () =>
      new Response(
        JSON.stringify({
          miembrosActivos: 0,
          membresiasVencidas: 0,
          membresiasPendientes: 0,
          ingresosTotalesAprobados: 0,
          pagosPendientesRevision: 0,
          montoPendienteRevision: 0,
          pagosRechazados: 0,
          entrenamientosProgramados: 0,
          competenciasActivas: 0,
          tasaAsistenciaPromedio: 0,
          ingresosPorMes: [
            { anio: 2026, mes: 11, totalCOP: 0 },
            { anio: 2026, mes: 12, totalCOP: 0 },
          ],
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      )) as typeof fetch;

    const kpis = await computeExecutiveKpis(
      { role: 'ADMIN', currency: 'COP', includeTrends: true },
      `Bearer ${signJwt('ADMIN')}`
    );

    assert.equal(kpis.source, 'CORE_API_LIVE');
    assert.equal(kpis.kpis.tasaRetencionMiembros, 0);
    assert.equal(kpis.kpis.ingresoPromedioPorMiembro, 0);
    assert.equal(kpis.kpis.tasaAsistenciaDeportiva, 0);
    assert.equal(kpis.trends?.ingresosMoM, 'N/A');
  });

  it('cuando la API principal no responde lanza UpstreamServiceError y no inventa cifras', async () => {
    globalThis.fetch = (async () => {
      throw new Error('Core API offline');
    }) as typeof fetch;

    await assert.rejects(
      () =>
        processAnalyticalAggregation(
          { dateRange: { periodPreset: 'ALL_TIME' } },
          `Bearer ${signJwt('CONTADOR')}`
        ),
      (err: unknown) => err instanceof UpstreamServiceError && err.statusCode === 503
    );
  });

  it('exige sesión firmada con rol ADMIN o CONTADOR antes de consultar la API', async () => {
    await assert.rejects(
      () => processAnalyticalAggregation({}),
      (err: unknown) => err instanceof UnauthorizedError
    );
    await assert.rejects(
      () => processAnalyticalAggregation({}, `Bearer ${signJwt('MIEMBRO')}`),
      (err: unknown) => err instanceof ForbiddenError
    );
  });

  it('filtra rawPayments por dateRange, rango financiero, estado y membresías', async () => {
    globalThis.fetch = (async () =>
      new Response(
        JSON.stringify({
          miembrosActivos: 4,
          membresiasVencidas: 0,
          membresiasPendientes: 0,
          ingresosTotalesAprobados: 0,
          pagosPendientesRevision: 0,
          montoPendienteRevision: 0,
          pagosRechazados: 0,
          entrenamientosProgramados: 2,
          competenciasActivas: 1,
          tasaAsistenciaPromedio: 90,
          ingresosPorMes: [],
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      )) as typeof fetch;

    const report = await processAnalyticalAggregation(
      {
        dateRange: { startDate: '2026-11-01', endDate: '2026-11-30', periodPreset: 'ALL_TIME' },
        financialRange: { minAmount: 100000, maxAmount: 200000, paymentStatus: 'ALL', currency: 'COP' },
        membershipFilter: { membershipIds: [10, 20], membershipStatus: 'ALL' },
        rawPayments: [
          { id: 1, membresiaId: 10, monto: 120000, estado: 'APROBADO', fechaPago: '2026-11-10' },
          { id: 2, membresiaId: 20, monto: 150000, estado: 'PENDIENTE', fechaPago: '2026-11-15' },
          { id: 3, membresiaId: 10, monto: 180000, estado: 'APROBADO', fechaPago: '2026-10-05' }, // Fuera de dateRange
          { id: 4, membresiaId: 99, monto: 180000, estado: 'APROBADO', fechaPago: '2026-11-12' }, // Excluido por membershipIds
          { id: 5, membresiaId: 10, monto: 50000, estado: 'APROBADO', fechaPago: '2026-11-12' }, // Excluido por minAmount
        ],
      },
      `Bearer ${signJwt('ADMIN')}`
    );

    assert.equal(report.dataSource, 'CORE_API_LIVE');
    assert.equal(report.financialSummary.approvedRevenue, 120000);
    assert.equal(report.financialSummary.pendingPaymentsCount, 1);
    assert.equal(report.financialSummary.estimatedPendingRevenue, 150000);
    assert.equal(report.financialSummary.projectedMonthlyRevenue, 270000);
  });

  it('resuelve los presets de dateRange en calendario de Colombia (UTC-5)', () => {
    // 2026-12-01T02:00:00Z corresponde al 2026-11-30 21:00 en Colombia
    const refUtc = new Date('2026-12-01T02:00:00Z');
    assert.deepEqual(resolveDateRangeBounds({ periodPreset: 'CURRENT_MONTH' }, refUtc), {
      startDate: '2026-11-01',
      endDate: '2026-11-30',
    });
    assert.deepEqual(resolveDateRangeBounds({ periodPreset: 'LAST_QUARTER' }, refUtc), {
      startDate: '2026-09-01',
      endDate: '2026-11-30',
    });
    assert.deepEqual(resolveDateRangeBounds({ periodPreset: 'YEAR_TO_DATE' }, refUtc), {
      startDate: '2026-01-01',
      endDate: '2026-11-30',
    });
    assert.deepEqual(resolveDateRangeBounds({ periodPreset: 'ALL_TIME' }, refUtc), {});
  });

  it('rechaza rangos de fecha o montos inconsistentes mediante refinamientos Zod', () => {
    assert.throws(() =>
      DateRangeFilterSchema.parse({
        startDate: '2026-12-31',
        endDate: '2026-01-01',
      })
    );
    assert.throws(() =>
      FinancialRangeSchema.parse({
        minAmount: 500000,
        maxAmount: 100000,
      })
    );

    const health = getReportingHealth();
    assert.equal(health.status, 'Healthy');
  });

  it('permite rol SUPERADMIN y reenvía X-Sportify-Club-Id a la API principal en modo soporte', async () => {
    let capturedSupportHeader: string | null = null;
    globalThis.fetch = (async (_input, init) => {
      const hdrs = new Headers(init?.headers as HeadersInit | undefined);
      capturedSupportHeader = hdrs.get('X-Sportify-Club-Id');
      return new Response(
        JSON.stringify({
          miembrosActivos: 7,
          membresiasVencidas: 1,
          membresiasPendientes: 0,
          ingresosTotalesAprobados: 490000,
          pagosPendientesRevision: 0,
          montoPendienteRevision: 0,
          pagosRechazados: 0,
          entrenamientosProgramados: 3,
          competenciasActivas: 1,
          tasaAsistenciaPromedio: 92,
          ingresosPorMes: [{ anio: 2026, mes: 12, totalCOP: 490000 }],
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      );
    }) as typeof fetch;

    const report = await processAnalyticalAggregation(
      {},
      `Bearer ${signJwt('SUPERADMIN')}`,
      new Date(),
      3
    );

    assert.equal(capturedSupportHeader, '3');
    assert.equal(report.requestedByRole, 'SUPERADMIN');
    assert.equal(report.clubIdScope, 3);
    assert.equal(report.financialSummary.approvedRevenue, 490000);
  });
});
