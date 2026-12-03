import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import SuperAdminPage from './SuperAdminPage';
import { superAdminService } from '../../services/api/superAdminService';
import { clearSupportClub, readSupportClub } from '../../utils/supportClubStore';
import type { ClubLicenseSummary, SuperAdminPlatformOverview } from '../../models';

vi.mock('react-hot-toast', () => ({
  default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock('../../services/api/superAdminService', () => ({
  superAdminService: {
    getOverview: vi.fn(),
    getClubInspection: vi.fn(),
    createClub: vi.fn(),
    updateClub: vi.fn(),
    setClubCascadeStatus: vi.fn(),
    createClubAdmin: vi.fn(),
    setClubAdminStatus: vi.fn(),
    resetClubAdminPassword: vi.fn(),
    getLicensePayments: vi.fn(),
    registerLicensePayment: vi.fn(),
  },
}));

const buildClub = (overrides: Partial<ClubLicenseSummary> = {}): ClubLicenseSummary => ({
  id: 2,
  nombre: 'Club Hormigueros',
  codigo: 'hormigueros',
  nit: '900111222-1',
  correoContacto: 'contacto.hormigueros@sportify.test',
  telefonoContacto: '3001112233',
  ciudad: 'Bogotá',
  activo: true,
  estadoLicencia: 'ACTIVO',
  estadoComercial: 'ACTIVO',
  estaOperativo: true,
  planLicencia: 'MENSUAL',
  valorLicenciaCOP: 180000,
  fechaInicioLicencia: '2026-12-01T00:00:00Z',
  fechaVencimientoLicencia: '2027-01-01T00:00:00Z',
  diasGracia: 5,
  motivoSuspension: null,
  creadoEn: '2026-12-01T00:00:00Z',
  totalUsuarios: 14,
  deportistasActivos: 11,
  adminsActivos: 1,
  sedesCount: 3,
  ingresosDeportivosAprobadosCOP: 660000,
  totalPagadoLicenciasCOP: 180000,
  admins: [
    {
      id: 21,
      clubId: 2,
      nombreCompleto: 'Andrea Hormiguero',
      correo: 'admin.hormigueros@sportify.test',
      activo: true,
      creadoEn: '2026-12-01T00:00:00Z',
    },
  ],
  ...overrides,
});

const buildOverview = (): SuperAdminPlatformOverview => ({
  totalClubes: 2,
  clubesActivos: 1,
  clubesSuspendidos: 1,
  clubesPorVencer: 0,
  clubesEnGracia: 0,
  totalUsuariosPlataforma: 22,
  totalDeportistasPlataforma: 17,
  recaudoLicenciasMesActualCOP: 180000,
  recaudoLicenciasHistoricoCOP: 360000,
  generadoEnColombia: '2026-12-03T18:00:00',
  clubes: [
    buildClub(),
    buildClub({
      id: 3,
      nombre: 'Club Panteras',
      codigo: 'panteras',
      activo: false,
      estadoLicencia: 'SUSPENDIDO_PAGO',
      estadoComercial: 'SUSPENDIDO_PAGO',
      estaOperativo: false,
      motivoSuspension: 'Falta de pago mensual',
      totalUsuarios: 8,
      deportistasActivos: 6,
      admins: [
        {
          id: 31,
          clubId: 3,
          nombreCompleto: 'Pablo Pantera',
          correo: 'admin.panteras@sportify.test',
          activo: true,
          creadoEn: '2026-12-01T00:00:00Z',
        },
      ],
    }),
  ],
});

describe('Consola SaaS de SuperAdmin (Multi-Club, Cascada, Licencias y Modo Soporte)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    clearSupportClub();
    vi.mocked(superAdminService.getOverview).mockResolvedValue(buildOverview());
    vi.mocked(superAdminService.getLicensePayments).mockResolvedValue([
      {
        id: 101,
        clubId: 2,
        clubNombre: 'Club Hormigueros',
        montoCOP: 180000,
        planLicencia: 'MENSUAL',
        periodoCubierto: 'Diciembre 2026',
        metodoPago: 'TRANSFERENCIA',
        referencia: 'TRF-9001',
        fechaPago: '2026-12-01T14:00:00Z',
        nuevaFechaVencimiento: '2027-01-01T00:00:00Z',
        observaciones: null,
        registradoPorNombre: 'SuperAdmin Sportify',
      },
    ]);
  });

  const renderConsole = (initialEntry = '/superadmin') =>
    render(
      <MemoryRouter initialEntries={[initialEntry]}>
        <Routes>
          <Route path="/superadmin" element={<SuperAdminPage />} />
          <Route path="/admin/dashboard" element={<div>Vista Operativa del Club</div>} />
        </Routes>
      </MemoryRouter>
    );

  it('muestra KPIs globales, clubes suscritos y navega entre pestañas con teclado', async () => {
    renderConsole();

    expect((await screen.findAllByText('Club Hormigueros')).length).toBeGreaterThanOrEqual(1);
    expect(screen.getAllByText('Club Panteras').length).toBeGreaterThanOrEqual(1);
    expect(screen.getByText('1 / 2')).toBeInTheDocument();
    expect(screen.getByText(/SUSPENDIDO \(SUSPENDIDO_PAGO\)/)).toBeInTheDocument();

    const clubsTab = screen.getByRole('tab', { name: 'Clubes y Cascada' });
    const licensesTab = screen.getByRole('tab', { name: 'Licencias y Cobros' });
    expect(clubsTab).toHaveAttribute('aria-selected', 'true');

    fireEvent.keyDown(screen.getByRole('tablist'), { key: 'ArrowRight' });
    expect(licensesTab).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByText(/TRF-9001/)).toBeInTheDocument();

    fireEvent.keyDown(screen.getByRole('tablist'), { key: 'ArrowRight' });
    expect(screen.getByRole('tab', { name: 'Guía Comercial SaaS' })).toHaveAttribute(
      'aria-selected',
      'true'
    );
    expect(
      screen.getByRole('heading', { name: /Modelo Comercial de Licenciamiento en la Nube/i })
    ).toBeInTheDocument();
  });

  it('abre diálogo nativo para crear un club con su administrador inicial', async () => {
    const nuevaClave = ['Inicial', 'Segura', '2026!'].join('');
    vi.mocked(superAdminService.createClub).mockResolvedValue(
      buildClub({ id: 4, nombre: 'Club Halcones', codigo: 'halcones' })
    );

    renderConsole();
    await screen.findByText('1 / 2');

    fireEvent.click(screen.getByRole('button', { name: /Registrar Nuevo Club/i }));

    fireEvent.change(screen.getByLabelText(/Nombre del Club/i), {
      target: { value: 'Club Halcones' },
    });
    fireEvent.change(screen.getByLabelText(/Nombre del Admin/i), {
      target: { value: 'Helena' },
    });
    fireEvent.change(screen.getByLabelText(/Apellido del Admin/i), {
      target: { value: 'Halcón' },
    });
    fireEvent.change(screen.getByLabelText(/Correo de Acceso Admin/i), {
      target: { value: 'admin.halcones@sportify.test' },
    });
    fireEvent.change(screen.getByLabelText(/Contraseña Inicial/i), {
      target: { value: nuevaClave },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Crear Club y Sedes Oficiales' }));

    await waitFor(() => {
      expect(superAdminService.createClub).toHaveBeenCalledWith(
        expect.objectContaining({
          nombre: 'Club Halcones',
          adminNombre: 'Helena',
          adminApellido: 'Halcón',
          adminCorreo: 'admin.halcones@sportify.test',
        })
      );
    });
  });

  it('ejecuta suspensión en cascada y registro de pago de licencia con reactivación', async () => {
    vi.mocked(superAdminService.setClubCascadeStatus).mockResolvedValue({
      clubId: 2,
      clubNombre: 'Club Hormigueros',
      activo: false,
      estadoLicencia: 'SUSPENDIDO_PAGO',
      motivoSuspension: 'Falta de pago de licencia mensual en la nube',
      usuariosAfectadosEnCascada: 14,
      adminsEnClub: 1,
      mensaje: 'Club suspendido en cascada.',
    });
    vi.mocked(superAdminService.registerLicensePayment).mockResolvedValue({
      id: 102,
      clubId: 3,
      clubNombre: 'Club Panteras',
      montoCOP: 180000,
      planLicencia: 'MENSUAL',
      periodoCubierto: 'Renovación mensual - Club Panteras',
      metodoPago: 'TRANSFERENCIA',
      referencia: 'PSE-7788',
      fechaPago: '2026-12-03T18:00:00Z',
      nuevaFechaVencimiento: '2027-01-03T00:00:00Z',
      observaciones: null,
      registradoPorNombre: 'SuperAdmin Sportify',
    });

    renderConsole();
    await screen.findByText('1 / 2');

    fireEvent.click(screen.getByRole('button', { name: 'Suspender Club Hormigueros' }));
    fireEvent.click(screen.getByRole('button', { name: 'Confirmar Suspensión en Cascada' }));

    await waitFor(() => {
      expect(superAdminService.setClubCascadeStatus).toHaveBeenCalledWith(2, {
        activo: false,
        estadoLicencia: 'SUSPENDIDO_PAGO',
        motivo: 'Falta de pago de licencia mensual en la nube',
      });
    });

    fireEvent.click(screen.getByRole('button', { name: 'Cobrar licencia Club Panteras' }));
    fireEvent.change(screen.getByLabelText(/Referencia \/ Comprobante/i), {
      target: { value: 'PSE-7788' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Registrar Cobro y Renovar' }));

    await waitFor(() => {
      expect(superAdminService.registerLicensePayment).toHaveBeenCalledWith(
        3,
        expect.objectContaining({
          montoCOP: 180000,
          planLicencia: 'MENSUAL',
          referencia: 'PSE-7788',
          reactivarClubAutomaticamente: true,
        })
      );
    });
  });

  it('activa el Modo Soporte Operativo y redirige al panel administrativo del club elegido', async () => {
    renderConsole();
    await screen.findByText('1 / 2');

    fireEvent.click(screen.getByRole('button', { name: 'Operar en Club Hormigueros' }));

    expect(readSupportClub()).toEqual({
      id: 2,
      nombre: 'Club Hormigueros',
      codigo: 'hormigueros',
    });
    expect(await screen.findByText('Vista Operativa del Club')).toBeInTheDocument();
  });
});
