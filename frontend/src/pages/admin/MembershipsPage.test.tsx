import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/react';
import toast from 'react-hot-toast';
import MembershipsPage from './MembershipsPage';
import { membershipService, MembershipDto } from '../../services/api/membershipService';
import { userService } from '../../services/users/userService';
import { UserRole } from '../../models';

vi.mock('react-hot-toast', () => ({
  default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }),
}));

vi.mock('../../context/AuthContext', () => ({
  useAuth: () => ({
    user: { id: 1, nombre: 'Ana', apellido: 'Admin', correo: 'admin@sportify.com', activo: true, rol: 'ADMIN' },
  }),
}));

vi.mock('../../services/api/membershipService', () => ({
  membershipService: {
    getAllMemberships: vi.fn(),
    getPlans: vi.fn(),
    createMembership: vi.fn(),
    updateMembershipStatus: vi.fn(),
    getDeleteCheck: vi.fn(),
    deleteMembershipHard: vi.fn(),
  },
}));

vi.mock('../../services/users/userService', () => ({
  userService: { getAllUsers: vi.fn() },
}));

vi.mock('../../services/api/locationService', () => ({
  locationService: { getAll: vi.fn().mockResolvedValue([]) },
}));

const membership = (overrides: Partial<MembershipDto> = {}): MembershipDto => ({
  id: 1,
  usuarioId: 4,
  usuarioNombre: 'Mario Gómez',
  planMembresiaId: 2,
  planNombre: 'Plan Premium',
  fechaInicio: '2026-11-01T00:00:00',
  fechaFin: '2026-12-01T00:00:00',
  estado: 'ACTIVA',
  creadoEn: '2026-11-01T00:00:00',
  ...overrides,
});

const renderWith = async (...rows: MembershipDto[]) => {
  vi.mocked(membershipService.getAllMemberships).mockResolvedValue(rows);
  render(<MembershipsPage />);
  return screen.findByRole('row', { name: new RegExp(rows[0].usuarioNombre) });
};

const statusSelect = (row: HTMLElement) =>
  within(row).getByRole('combobox', { name: /Estado de la membresía de/ });

describe('MembershipsPage: estado de la membresía', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(membershipService.getPlans).mockResolvedValue([
      { id: 2, nombre: 'Plan Premium', descripcion: '', precioCOP: 120000, duracionDias: 30, activo: true },
    ]);
    vi.mocked(userService.getAllUsers).mockResolvedValue([
      {
        id: 4,
        nombre: 'Mario',
        apellido: 'Gómez',
        correo: 'miembro@sportify.com',
        activo: true,
        roles: ['MIEMBRO'],
        rol: UserRole.MIEMBRO,
        creadoEn: '2026-09-04T10:00:00Z',
      },
    ] as never);
  });

  it('una membresía cancelada no ofrece cambiar su estado y explica cómo regresa el deportista', async () => {
    const row = await renderWith(membership({ estado: 'SUSPENDIDA' }));

    expect(within(row).queryByRole('combobox')).not.toBeInTheDocument();
    expect(within(row).getByText(/No se reactiva\. Si regresa, asígnale una membresía nueva/)).toBeInTheDocument();
  });

  it('elegir otro estado no lo guarda: se guarda con el botón', async () => {
    vi.mocked(membershipService.updateMembershipStatus).mockResolvedValue(membership({ estado: 'VENCIDA' }));
    const row = await renderWith(membership());

    fireEvent.change(statusSelect(row), { target: { value: 'VENCIDA' } });
    expect(membershipService.updateMembershipStatus).not.toHaveBeenCalled();

    fireEvent.click(within(row).getByRole('button', { name: 'Guardar el estado de Mario Gómez' }));

    await waitFor(() => expect(membershipService.updateMembershipStatus).toHaveBeenCalledWith(1, 'VENCIDA'));
    await waitFor(() => expect(toast.success).toHaveBeenCalledWith('Membresía de Mario Gómez: Vencida.'));
  });

  it('cancelar pide confirmación y deja el foco en la fila', async () => {
    vi.mocked(membershipService.updateMembershipStatus).mockResolvedValue(membership({ estado: 'SUSPENDIDA' }));
    const row = await renderWith(membership());
    const save = within(row).getByRole('button', { name: 'Guardar el estado de Mario Gómez' });

    fireEvent.change(statusSelect(row), { target: { value: 'SUSPENDIDA' } });
    save.focus();
    fireEvent.click(save);

    const dialog = screen.getByRole('alertdialog', { name: 'Cancelar la membresía de Mario Gómez' });
    expect(dialog).toHaveAccessibleDescription(/no se puede reactivar/);
    expect(membershipService.updateMembershipStatus).not.toHaveBeenCalled();

    // Sin confirmar no cambia nada y el foco vuelve al botón
    fireEvent.click(within(dialog).getByRole('button', { name: 'Volver sin cancelar' }));
    expect(membershipService.updateMembershipStatus).not.toHaveBeenCalled();
    expect(save).toHaveFocus();

    fireEvent.click(save);
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar la membresía' }));

    await waitFor(() => expect(membershipService.updateMembershipStatus).toHaveBeenCalledWith(1, 'SUSPENDIDA'));
    await waitFor(() => expect(within(row).queryByRole('combobox')).not.toBeInTheDocument());
    expect(within(row).getByRole('rowheader', { name: 'Mario Gómez' })).toHaveFocus();
  });

  it('si el servidor lo rechaza muestra el motivo en la fila y no anuncia que se guardó', async () => {
    vi.mocked(membershipService.updateMembershipStatus).mockRejectedValue({
      response: { data: { message: 'La membresía está cancelada y no se puede reactivar.' } },
    });
    const row = await renderWith(membership());

    fireEvent.change(statusSelect(row), { target: { value: 'VENCIDA' } });
    fireEvent.click(within(row).getByRole('button', { name: 'Guardar el estado de Mario Gómez' }));

    expect(await within(row).findByRole('alert')).toHaveTextContent('no se puede reactivar');
    expect(statusSelect(row)).toHaveAccessibleDescription(/no se puede reactivar/);
    expect(toast.success).not.toHaveBeenCalled();
  });

  it('una membresía pendiente muestra su estado real en el selector', async () => {
    const row = await renderWith(membership({ estado: 'PENDIENTE' }));

    expect(statusSelect(row)).toHaveDisplayValue('Pendiente');
  });

  it('asigna la membresía con la fecha elegida, sin cambiarla por la zona horaria', async () => {
    vi.mocked(membershipService.createMembership).mockResolvedValue(membership({ id: 2 }));
    await renderWith(membership());

    fireEvent.click(screen.getByRole('button', { name: 'Asignar Membresía' }));
    const dialogo = screen.getByRole('dialog', { name: 'Asignar Nueva Membresía' });
    expect(dialogo.tagName).toBe('DIALOG');
    await screen.findByRole('option', { name: /Mario Gómez \(miembro@sportify\.com\)/ });
    expect(screen.getByLabelText('Deportista')).toHaveAttribute('autofocus');
    fireEvent.change(screen.getByLabelText('Deportista'), { target: { value: '4' } });
    fireEvent.change(screen.getByLabelText('Plan de Membresía'), { target: { value: '2' } });
    const inicio = screen.getByLabelText('Fecha de Inicio');
    expect(inicio).toHaveAccessibleDescription(/la primera cuota se cobra cuando termina el primer periodo/);
    fireEvent.change(inicio, { target: { value: '2026-12-01' } });
    fireEvent.submit(inicio.closest('form')!);

    await waitFor(() =>
      expect(membershipService.createMembership).toHaveBeenCalledWith({
        usuarioId: 4,
        planMembresiaId: 2,
        fechaInicio: '2026-12-01',
      })
    );
  });

  it('si no se puede asignar la membresía, el motivo queda dentro del formulario', async () => {
    vi.mocked(membershipService.createMembership).mockRejectedValue({
      response: { data: { message: 'El usuario ya tiene una membresía Activa o Pendiente.' } },
    });
    await renderWith(membership());

    fireEvent.click(screen.getByRole('button', { name: 'Asignar Membresía' }));
    const dialogo = screen.getByRole('dialog', { name: 'Asignar Nueva Membresía' });
    expect(dialogo.tagName).toBe('DIALOG');
    await screen.findByRole('option', { name: /Mario Gómez \(miembro@sportify\.com\)/ });
    expect(screen.getByLabelText('Deportista')).toHaveAttribute('autofocus');
    fireEvent.change(screen.getByLabelText('Deportista'), { target: { value: '4' } });
    fireEvent.change(screen.getByLabelText('Plan de Membresía'), { target: { value: '2' } });
    fireEvent.submit(screen.getByLabelText('Deportista').closest('form')!);

    expect(await screen.findByRole('alert')).toHaveTextContent('ya tiene una membresía Activa o Pendiente');
    expect(screen.getByLabelText('Deportista')).toBeInTheDocument();
  });

  it('si la membresía no está al día deshabilita eliminar con motivo y monto pendiente en COP y ofrece desactivar', async () => {
    vi.mocked(membershipService.updateMembershipStatus).mockResolvedValue(membership({ estado: 'SUSPENDIDA' }));
    const row = await renderWith(
      membership({
        puedeEliminarse: false,
        montoPendienteCOP: 120000,
        pagosEnRevision: 0,
        motivoNoEliminable:
          'No se puede eliminar la membresía porque tiene un saldo pendiente de $120.000 COP (1 cuota(s) vencida(s)).',
      })
    );

    const eliminar = within(row).getByRole('button', { name: 'Eliminar físicamente membresía de Mario Gómez' });
    expect(eliminar).toHaveAttribute('aria-disabled', 'true');
    expect(eliminar).toHaveAccessibleDescription(/120\.000 COP/);

    fireEvent.click(eliminar);
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(membershipService.deleteMembershipHard).not.toHaveBeenCalled();

    // Ofrece Desactivar (cancelar -> SUSPENDIDA)
    fireEvent.click(within(row).getByRole('button', { name: 'Desactivar membresía de Mario Gómez' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'Cancelar la membresía de Mario Gómez' });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancelar la membresía' }));
    await waitFor(() => expect(membershipService.updateMembershipStatus).toHaveBeenCalledWith(1, 'SUSPENDIDA'));
  });

  it('si la membresía está al día valida con delete-check y permite eliminar físicamente', async () => {
    vi.mocked(membershipService.getDeleteCheck).mockResolvedValue({
      membresiaId: 1,
      puedeEliminarse: true,
      montoPendienteCOP: 0,
      deudaVencidaCOP: 0,
      porPagarCOP: 0,
      cuotasVencidas: 0,
      cuotasPorPagar: 0,
      pagosEnRevision: 0,
      saldoFavorComprometido: false,
      motivo: null,
    });
    vi.mocked(membershipService.deleteMembershipHard).mockResolvedValue(undefined);

    const row = await renderWith(membership({ puedeEliminarse: true, montoPendienteCOP: 0 }));
    const eliminar = within(row).getByRole('button', { name: 'Eliminar físicamente membresía de Mario Gómez' });
    expect(eliminar).not.toHaveAttribute('aria-disabled');

    fireEvent.click(eliminar);
    const dialog = await screen.findByRole('alertdialog', { name: /Eliminar membresía físicamente/ });
    expect(membershipService.getDeleteCheck).toHaveBeenCalledWith(1);
    fireEvent.click(within(dialog).getByRole('button', { name: 'Eliminar definitivamente' }));

    await waitFor(() => expect(membershipService.deleteMembershipHard).toHaveBeenCalledWith(1));
  });
});

describe('MembershipsPage: título', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(membershipService.getAllMemberships).mockResolvedValue([]);
    vi.mocked(membershipService.getPlans).mockResolvedValue([]);
    vi.mocked(userService.getAllUsers).mockResolvedValue([]);
  });

  it('como página propia del administrador, su título es el h1', async () => {
    render(<MembershipsPage />);

    expect(await screen.findByRole('heading', { level: 1, name: /Gestión de Membresías/ })).toBeInTheDocument();
  });

  it('dentro del panel del contador no agrega otro h1: su título es un h2', async () => {
    render(<MembershipsPage embedded />);

    expect(await screen.findByRole('heading', { level: 2, name: /Gestión de Membresías/ })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { level: 1 })).not.toBeInTheDocument();
  });
});
