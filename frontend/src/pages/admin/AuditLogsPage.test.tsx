import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import AuditLogsPage from './AuditLogsPage';
import { auditLogService } from '../../services/api/auditLogService';

vi.mock('../../services/api/auditLogService', () => ({
  auditLogService: {
    getPaged: vi.fn(),
  },
}));

describe('AuditLogsPage — Log Global de Acciones por Rol (Exclusivo ADMIN)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(auditLogService.getPaged).mockResolvedValue({
      items: [
        {
          id: 1,
          usuarioId: 1,
          usuarioNombre: 'Ana Admin',
          usuarioCorreo: 'admin@sportify.com',
          rol: 'ADMIN',
          accion: 'HARD_DELETE_MEMBERSHIP',
          entidad: 'Memberships',
          entidadId: '14',
          metodoHttp: 'DELETE',
          ruta: '/api/memberships/14',
          codigoEstado: 204,
          detalle: 'Eliminación física definitiva de membresía #14',
          ipAddress: '127.0.0.1',
          fechaHoraColombia: '2026-11-23T14:00:00',
        },
        {
          id: 2,
          usuarioId: 3,
          usuarioNombre: 'Elena Coach',
          usuarioCorreo: 'coach@sportify.com',
          rol: 'ENTRENADOR',
          accion: 'SENSITIVE_READ',
          entidad: 'MedicalRecords',
          entidadId: '4',
          metodoHttp: 'GET',
          ruta: '/api/medical-records/4',
          codigoEstado: 200,
          detalle: 'Consulta de ficha médica cifrada AES-256-GCM',
          ipAddress: '127.0.0.1',
          fechaHoraColombia: '2026-11-23T14:15:00',
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 2,
      totalPages: 1,
    });
  });

  it('muestra los eventos auditados de escrituras, eliminaciones físicas y lecturas sensibles y permite filtrar por rol', async () => {
    render(<AuditLogsPage />);

    expect(await screen.findByText('HARD_DELETE_MEMBERSHIP')).toBeInTheDocument();
    expect(screen.getByText('SENSITIVE_READ')).toBeInTheDocument();
    expect(screen.getByText('Eliminación física definitiva de membresía #14')).toBeInTheDocument();

    // La tabla tiene nombre (caption) y encabezados de columna declarados
    const table = screen.getByRole('table', { name: 'Bitácora de auditoría' });
    const headers = within(table).getAllByRole('columnheader');
    expect(headers).toHaveLength(6);
    headers.forEach((th) => expect(th).toHaveAttribute('scope', 'col'));

    fireEvent.change(screen.getByLabelText('Filtrar bitácora por rol'), {
      target: { value: 'ENTRENADOR' },
    });

    await waitFor(() => {
      expect(auditLogService.getPaged).toHaveBeenCalledWith(
        expect.objectContaining({ rol: 'ENTRENADOR', page: 1 })
      );
    });
  });

  it('una respuesta atrasada no reemplaza la del último filtro', async () => {
    render(<AuditLogsPage />);
    await screen.findByText('HARD_DELETE_MEMBERSHIP');

    const pagina = (accion: string) => ({
      items: [{ id: 9, rol: 'ADMIN', accion, entidad: 'users', metodoHttp: 'PATCH', ruta: '/api/users/9/status', codigoEstado: 204, detalle: '', usuarioNombre: '', usuarioCorreo: '', fechaHoraColombia: '2026-11-25T08:00:00' }],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    });
    let responderPrimera: (value: ReturnType<typeof pagina>) => void = () => {};
    vi.mocked(auditLogService.getPaged)
      .mockImplementationOnce(() => new Promise((resolve) => { responderPrimera = resolve; }))
      .mockResolvedValueOnce(pagina('DEACTIVATE'));

    const accion = screen.getByLabelText('Acción');
    fireEvent.change(accion, { target: { value: 'D' } });
    fireEvent.change(accion, { target: { value: 'DE' } });
    expect(await screen.findByText('DEACTIVATE')).toBeInTheDocument();

    await act(async () => responderPrimera(pagina('DELETE_VIEJO')));
    expect(screen.queryByText('DELETE_VIEJO')).not.toBeInTheDocument();
    expect(screen.getByText('DEACTIVATE')).toBeInTheDocument();
  });
});
