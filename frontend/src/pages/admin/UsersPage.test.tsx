import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/react';
import UsersPage from './UsersPage';
import { userService } from '../../services/users/userService';
import { locationService } from '../../services/api/locationService';
import { buildUsersExcelCsv } from '../../viewmodels/useUsersViewModel';
import { User, UserRole } from '../../models';
import toast from 'react-hot-toast';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

// El directorio de usuarios es del administrador: solo ese rol consulta las sedes
vi.mock('../../context/AuthContext', () => ({
  useAuth: () => ({
    user: { id: 1, nombre: 'Ana', apellido: 'Admin', correo: 'admin@sportify.com', activo: true, rol: 'ADMIN' },
  }),
}));

vi.mock('../../services/users/userService', () => ({
  userService: {
    getAllUsers: vi.fn(),
    createUser: vi.fn(),
    updateUser: vi.fn(),
    updateUserStatus: vi.fn(),
    resetPassword: vi.fn(),
    deleteUser: vi.fn(),
    assignCategory: vi.fn(),
    promoteToClub: vi.fn(),
  },
}));

vi.mock('../../services/api/locationService', () => ({
  locationService: {
    getAll: vi.fn(),
  },
}));

const sampleUsers = [
  {
    id: 1,
    nombre: 'Ana',
    apellido: 'Administradora',
    correo: 'admin@sportify.com',
    activo: true,
    roles: ['ADMIN'],
    rol: UserRole.ADMIN,
    sedeId: 1,
    sedeNombre: 'Sede Norte',
    creadoEn: '2026-09-01T10:00:00Z',
  },
  {
    id: 2,
    nombre: 'Carlos',
    apellido: 'Contador',
    correo: 'contador@sportify.com',
    activo: true,
    roles: ['CONTADOR'],
    rol: UserRole.CONTADOR,
    sedeId: 1,
    sedeNombre: 'Sede Norte',
    creadoEn: '2026-09-02T10:00:00Z',
  },
  {
    id: 3,
    nombre: 'Elena',
    apellido: 'Entrenadora',
    correo: 'coach@sportify.com',
    activo: true,
    roles: ['ENTRENADOR'],
    rol: UserRole.ENTRENADOR,
    sedeId: 2,
    sedeNombre: 'Sede Sur',
    creadoEn: '2026-09-03T10:00:00Z',
  },
  {
    id: 4,
    nombre: 'Mario',
    apellido: 'Gómez',
    correo: 'mario@sportify.com',
    activo: true,
    roles: ['MIEMBRO'],
    rol: UserRole.MIEMBRO,
    sedeId: 1,
    sedeNombre: 'Sede Norte',
    creadoEn: '2026-09-05T10:00:00Z',
  },
  {
    id: 5,
    nombre: 'Lucía',
    apellido: 'Peña',
    correo: 'lucia@sportify.com',
    activo: false,
    roles: ['MIEMBRO'],
    rol: UserRole.MIEMBRO,
    sedeId: 2,
    sedeNombre: 'Sede Sur',
    creadoEn: '2026-09-06T10:00:00Z',
  },
];

describe('UsersPage & Directory Excel Export (TAREA-P2-06B)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(userService.getAllUsers).mockResolvedValue(sampleUsers as any);
    vi.mocked(locationService.getAll).mockResolvedValue([
      { id: 1, nombre: 'Sede Norte', direccion: 'Calle 100', ciudad: 'Bogotá', activo: true },
      { id: 2, nombre: 'Sede Sur', direccion: 'Cra 30', ciudad: 'Bogotá', activo: true },
    ]);
  });

  it('renderiza contadores exactos por rol y separa deportistas activos vs inactivos', async () => {
    render(<UsersPage />);

    await waitFor(() => {
      expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
    });

    expect(screen.getByTestId('counter-total')).toHaveTextContent('5');
    expect(screen.getByTestId('counter-total')).toHaveTextContent('4 activas · 1 inactivas');
    expect(screen.getByTestId('counter-miembros')).toHaveTextContent('2');
    expect(screen.getByTestId('counter-miembros')).toHaveTextContent('1 activos · 1 inactivos');
    expect(screen.getByTestId('counter-entrenadores')).toHaveTextContent('1');
    expect(screen.getByTestId('counter-contadores')).toHaveTextContent('1');
    expect(screen.getByTestId('counter-admins')).toHaveTextContent('1');
  });

  it('los botones de icono de cada fila se nombran con la acción y la persona, sin depender de title', async () => {
    render(<UsersPage />);
    await screen.findByText('Mario Gómez');

    expect(screen.getByRole('button', { name: 'Editar usuario Mario Gómez' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Desactivar usuario Mario Gómez' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Activar usuario Lucía Peña' })).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: 'Eliminar permanentemente al usuario Mario Gómez' })
    ).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Ver o editar ficha médica de Mario Gómez' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Reasignar categoría deportiva de Mario Gómez' })).toBeInTheDocument();

    // Ningún botón de solo icono queda nombrado únicamente por title
    for (const button of screen.getAllByRole('button')) {
      if (button.hasAttribute('title') && !button.textContent?.trim()) {
        expect(button).toHaveAttribute('aria-label');
      }
    }
  });

  it('reasigna la categoría en un <dialog> nativo con nombre que se cierra al guardar', async () => {
    const promoted: User = { ...sampleUsers[3], sedeId: 2, modalidad: 'CLUB', categoria: 'TRANSICION' };
    vi.mocked(userService.assignCategory).mockResolvedValue(promoted);
    render(<UsersPage />);
    await screen.findByText('Mario Gómez');

    fireEvent.click(screen.getByRole('button', { name: 'Reasignar categoría deportiva de Mario Gómez' }));

    // Diálogo nativo abierto con showModal(), nombrado por su título; el primer campo lleva autofocus
    const dialog = screen.getByRole('dialog', { name: 'Reasignar Categoría · Mario Gómez' });
    expect(dialog.tagName).toBe('DIALOG');
    expect(dialog).toHaveAttribute('open');
    expect(dialog).not.toHaveAttribute('aria-modal');
    expect(screen.getByLabelText('Modalidad Destino')).toHaveAttribute('autofocus');
    expect(screen.getByRole('button', { name: 'Cerrar reasignación de categoría' })).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Modalidad Destino'), { target: { value: '2' } });
    expect(screen.getByLabelText('Categoría Deportiva', { selector: '#modality-dialog-categoria' })).toHaveValue(
      'TRANSICION'
    );
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Categoría' }));

    await waitFor(() => expect(dialog).not.toHaveAttribute('open'));
    expect(userService.assignCategory).toHaveBeenCalledWith(4, 'TRANSICION', 2);
    expect(toast.success).toHaveBeenCalledWith('Categoría actualizada a TRANSICION.');
  });

  describe('categoría en el formulario', () => {
    const hugo = {
      ...sampleUsers[0],
      id: 8,
      nombre: 'Hugo',
      apellido: 'Herrera',
      correo: 'hugo@sportify.com',
      roles: ['MIEMBRO'],
      rol: UserRole.MIEMBRO,
      sedeId: 2,
      sedeNombre: 'CLUB',
      categoria: 'MENORES',
      fechaNacimiento: '2013-08-08T00:00:00',
    };

    const abrir = async (user?: typeof hugo & { categoriaAsignadaManualmente?: boolean }) => {
      vi.mocked(userService.getAllUsers).mockResolvedValue(user ? [user as never] : []);
      vi.mocked(userService.createUser).mockResolvedValue(hugo as never);
      vi.mocked(userService.updateUser).mockResolvedValue(hugo as never);
      vi.mocked(locationService.getAll).mockResolvedValue([
        { id: 1, nombre: 'ESCUELA', activo: true },
        { id: 2, nombre: 'CLUB', activo: true },
      ] as never);
      render(<UsersPage />);
      if (user) {
        fireEvent.click(await screen.findByRole('button', { name: 'Editar usuario Hugo Herrera' }));
      } else {
        await waitFor(() => expect(locationService.getAll).toHaveBeenCalled());
        fireEvent.click(screen.getByRole('button', { name: 'Nuevo Usuario' }));
        // El filtro de modalidad también tiene una opción CLUB
        await within(document.getElementById('user-form-sede')!).findByRole('option', { name: 'CLUB' });
      }
    };

    const escribir = (id: string, value: string) =>
      fireEvent.change(document.getElementById(id)!, { target: { value } });
    const opciones = () =>
      Array.from(screen.getByLabelText<HTMLSelectElement>('Categoría Deportiva').options, (o) => o.text);

    it('en CLUB queda según la edad si no se elige una, y solo ofrece las de esa modalidad', async () => {
      await abrir();
      escribir('user-form-nombre', 'Hugo');
      escribir('user-form-apellido', 'Herrera');
      escribir('user-form-email', 'hugo@sportify.com');
      escribir('user-form-password', 'Club2026!');
      expect(opciones()).toEqual(['PRINCIPIANTE', 'INTERMEDIO', 'AVANZADO']);

      escribir('user-form-sede', '2');
      expect(opciones()).toEqual([
        'Según la edad (automática)',
        'PRECLUB',
        'MENORES',
        'TRANSICION',
        'PREJUVENIL',
        'JUVENIL',
        'MAYORES',
      ]);
      expect(screen.getByLabelText('Categoría Deportiva')).toHaveAccessibleDescription(/fecha de nacimiento/);

      fireEvent.click(screen.getByRole('button', { name: 'Crear Usuario' }));
      await waitFor(() => expect(userService.createUser).toHaveBeenCalled());
      expect(vi.mocked(userService.createUser).mock.calls[0][0]).toMatchObject({ sedeId: 2, categoria: undefined });
    });

    it('una cuenta del personal no lleva categoría', async () => {
      await abrir();
      escribir('user-form-nombre', 'Sofía');
      escribir('user-form-apellido', 'Suárez');
      escribir('user-form-email', 'sofia@sportify.com');
      escribir('user-form-password', 'Club2026!');
      escribir('user-form-rol', UserRole.ENTRENADOR);

      expect(screen.queryByLabelText('Categoría Deportiva')).not.toBeInTheDocument();
      fireEvent.click(screen.getByRole('button', { name: 'Crear Usuario' }));
      await waitFor(() => expect(userService.createUser).toHaveBeenCalled());
      expect(vi.mocked(userService.createUser).mock.calls[0][0].categoria).toBeUndefined();
    });

    it('al editar otro dato no envía la categoría, para no dejarla como asignada a mano', async () => {
      await abrir(hugo);
      expect(screen.getByLabelText('Categoría Deportiva')).toHaveValue('');

      escribir('user-form-apellido', 'Herrera Díaz');
      fireEvent.click(screen.getByRole('button', { name: 'Guardar Cambios' }));
      await waitFor(() => expect(userService.updateUser).toHaveBeenCalled());
      expect(vi.mocked(userService.updateUser).mock.calls[0][1].categoria).toBeUndefined();
    });

    it('una asignada a mano se puede volver a dejar según la edad', async () => {
      await abrir({ ...hugo, categoriaAsignadaManualmente: true });
      expect(screen.getByLabelText('Categoría Deportiva')).toHaveValue('MENORES');

      escribir('user-form-categoria', '');
      fireEvent.click(screen.getByRole('button', { name: 'Guardar Cambios' }));
      await waitFor(() => expect(userService.updateUser).toHaveBeenCalled());
      expect(vi.mocked(userService.updateUser).mock.calls[0][1].categoria).toBe('');
    });
  });

  it('muestra dentro del formulario por qué no se guardó y lo quita al volver a abrirlo', async () => {
    vi.mocked(userService.createUser).mockRejectedValue({
      response: { data: { message: 'El documento 1010 ya está registrado en otra cuenta.' } },
    });
    render(<UsersPage />);
    await screen.findByText('Mostrando', { exact: false });

    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Usuario' }));
    const form = document.getElementById('user-form-nombre')!.closest('form')!;
    fireEvent.submit(form);

    const aviso = await within(form).findByRole('alert');
    expect(aviso).toHaveTextContent('El documento 1010 ya está registrado en otra cuenta.');
    expect(screen.getAllByRole('alert')).toHaveLength(1); // No se repite al inicio de la página

    fireEvent.click(within(form).getByRole('button', { name: 'Cancelar' }));
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Usuario' }));
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('no envía dos veces la cuenta si se pulsa otra vez mientras se guarda', async () => {
    vi.mocked(userService.createUser).mockReturnValue(new Promise(() => {}));
    render(<UsersPage />);
    fireEvent.click(await screen.findByRole('button', { name: 'Nuevo Usuario' }));

    fireEvent.submit(document.getElementById('user-form-nombre')!.closest('form')!);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Crear Usuario' })).toBeDisabled());
    fireEvent.click(screen.getByRole('button', { name: 'Crear Usuario' }));
    expect(userService.createUser).toHaveBeenCalledTimes(1);
  });

  it('solo ofrece sedes activas, y la inactiva en la que ya está el usuario', async () => {
    vi.mocked(locationService.getAll).mockResolvedValue([
      { id: 1, nombre: 'Sede Norte', direccion: 'Calle 100', ciudad: 'Bogotá', activo: true },
      { id: 2, nombre: 'Sede Sur', direccion: 'Cra 30', ciudad: 'Bogotá', activo: false },
      { id: 3, nombre: 'Sede Cerrada', direccion: 'Cra 40', ciudad: 'Bogotá', activo: false },
    ]);
    render(<UsersPage />);
    await screen.findByText('Lucía Peña');
    const ofrecidas = () =>
      [...document.querySelectorAll('#user-form-sede option')].map((o) => o.textContent);

    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Usuario' }));
    await waitFor(() => expect(ofrecidas()).toEqual(['Sin sede', 'Sede Norte']));

    fireEvent.click(screen.getByRole('button', { name: 'Editar usuario Lucía Peña' }));
    expect(ofrecidas()).toEqual(['Sin sede', 'Sede Norte', 'Sede Sur (inactiva)']);
  });

  it('anuncia la promoción a CLUB con un texto que vale para cualquier deportista', async () => {
    const valentina: User = {
      id: 6,
      nombre: 'Valentina',
      apellido: 'Ruiz',
      correo: 'valentina@sportify.com',
      activo: true,
      roles: ['MIEMBRO'],
      rol: UserRole.MIEMBRO,
      sedeId: 1,
      sedeNombre: 'Sede Norte',
      creadoEn: '2026-09-07T10:00:00Z',
    };
    vi.mocked(userService.getAllUsers).mockResolvedValue([...sampleUsers, valentina]);
    vi.mocked(userService.promoteToClub).mockResolvedValue({ ...valentina, sedeId: 2, modalidad: 'CLUB', categoria: 'PREJUVENIL' });
    render(<UsersPage />);
    await screen.findByText('Valentina Ruiz');

    fireEvent.click(screen.getByRole('button', { name: 'Promover a Valentina Ruiz de ESCUELA a CLUB' }));
    fireEvent.click(screen.getByRole('button', { name: 'Promover a CLUB' }));

    await waitFor(() => expect(toast.success).toHaveBeenCalledWith('Valentina Ruiz pasó a la modalidad CLUB.'));
    expect(userService.promoteToClub).toHaveBeenCalledWith(6, undefined);
  });

  it('permite combinar filtros de rol, estado, sede y búsqueda textual', async () => {
    render(<UsersPage />);

    await waitFor(() => {
      expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
    });

    fireEvent.change(screen.getByLabelText('Filtrar por rol'), {
      target: { value: UserRole.MIEMBRO },
    });
    expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
    expect(screen.getByText('Lucía Peña')).toBeInTheDocument();
    expect(screen.queryByText('Ana Administradora')).not.toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Filtrar por estado'), {
      target: { value: 'INACTIVE' },
    });
    expect(screen.queryByText('Mario Gómez')).not.toBeInTheDocument();
    expect(screen.getByText('Lucía Peña')).toBeInTheDocument();

    fireEvent.click(screen.getByText('Restablecer filtros'));
    expect(screen.getByText('Ana Administradora')).toBeInTheDocument();
    expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
  });

  it('no anuncia la eliminación ni quita la fila cuando el servidor rechaza el borrado', async () => {
    vi.mocked(userService.deleteUser).mockRejectedValue({
      response: { status: 500, data: { message: 'No fue posible eliminar el usuario.' } },
    });

    render(<UsersPage />);
    await waitFor(() => {
      expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
    });

    fireEvent.click(screen.getAllByTitle('Eliminar usuario permanentemente')[3]);
    fireEvent.click(screen.getByRole('button', { name: 'Sí, eliminar' }));

    await waitFor(() => {
      expect(screen.getByText('No fue posible eliminar el usuario.')).toBeInTheDocument();
    });
    expect(userService.deleteUser).toHaveBeenCalledWith(4);
    expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
    expect(toast.success).not.toHaveBeenCalled();
  });

  it('quita la fila cuando el borrado se confirma en el servidor', async () => {
    vi.mocked(userService.deleteUser).mockResolvedValue(undefined);

    render(<UsersPage />);
    await waitFor(() => {
      expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
    });

    fireEvent.click(screen.getAllByTitle('Eliminar usuario permanentemente')[3]);
    fireEvent.click(screen.getByRole('button', { name: 'Sí, eliminar' }));

    await waitFor(() => {
      expect(screen.queryByText('Mario Gómez')).not.toBeInTheDocument();
    });
    expect(toast.success).toHaveBeenCalledWith('Usuario eliminado.');
  });

  it('genera y descarga CSV con BOM UTF-8 compatible con Microsoft Excel en español', async () => {
    const csv = buildUsersExcelCsv(sampleUsers as any);
    expect(csv.startsWith('\uFEFF')).toBe(true);
    expect(csv).toContain('ID;Nombre;Apellido;Correo Electrónico;Rol;Estado;Sede;Fecha Registro');
    expect(csv).toContain('4;Mario;Gómez;mario@sportify.com;MIEMBRO;Activo;Sede Norte;2026-09-05');
    expect(csv).toContain('5;Lucía;Peña;lucia@sportify.com;MIEMBRO;Inactivo;Sede Sur;2026-09-06');

    const createObjectUrlSpy = vi.fn(() => 'blob:mock-excel-url');
    const revokeObjectUrlSpy = vi.fn();
    Object.defineProperty(window.URL, 'createObjectURL', {
      value: createObjectUrlSpy,
      writable: true,
    });
    Object.defineProperty(window.URL, 'revokeObjectURL', {
      value: revokeObjectUrlSpy,
      writable: true,
    });
    const clickSpy = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});

    render(<UsersPage />);
    await waitFor(() => {
      expect(screen.getByText('Mario Gómez')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('Exportar Excel (.csv)'));

    expect(createObjectUrlSpy).toHaveBeenCalledTimes(1);
    expect(clickSpy).toHaveBeenCalledTimes(1);
    expect(revokeObjectUrlSpy).toHaveBeenCalledWith('blob:mock-excel-url');
    clickSpy.mockRestore();
  });

  it('abre el formulario de creación/edición de usuario en un <dialog> nativo con autofocus y devolución de foco', async () => {
    render(<UsersPage />);
    await screen.findByText('Mario Gómez');

    const crearBtn = screen.getByRole('button', { name: /Nuevo Usuario/i });
    crearBtn.focus();
    fireEvent.click(crearBtn);

    const dialog = screen.getByRole('dialog', { name: 'Nuevo Usuario' });
    expect(dialog.tagName).toBe('DIALOG');
    expect(screen.getByLabelText('Nombre')).toHaveAttribute('autofocus');

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cerrar formulario de usuario' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(crearBtn).toHaveFocus();
  });
});
