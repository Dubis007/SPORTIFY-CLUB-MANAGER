import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/react';
import TrainingsPage from './TrainingsPage';
import { trainingService } from '../../services/trainings/trainingService';

const ENTRENADOR = { id: 3, nombre: 'Eduardo', apellido: 'Entrenador', rol: 'ENTRENADOR' };
const ADMIN = { id: 1, nombre: 'Ana', apellido: 'Admin', rol: 'ADMIN' };
let mockUser = ENTRENADOR;

vi.mock('../../context/AuthContext', () => ({
  useAuth: () => ({ user: mockUser }),
}));

vi.mock('../../services/trainings/trainingService', () => ({
  trainingService: {
    getAll: vi.fn(),
    getFormOptions: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    delete: vi.fn(),
    closeTraining: vi.fn(),
    getAttendance: vi.fn(),
    markAttendance: vi.fn(),
  },
}));

describe('TrainingsPage — Estados de Asistencia y Comentarios Opcionales (TAREA-P1-02)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mockUser = ENTRENADOR;
    vi.mocked(trainingService.getFormOptions).mockResolvedValue({
      sedes: [{ id: 1, nombre: 'Sede Principal Norte' }],
      entrenadores: [{ id: 3, nombre: 'Eduardo Entrenador' }],
    });
    vi.mocked(trainingService.getAll).mockResolvedValue([
      {
        id: 10,
        entrenadorId: 3,
        sedeId: 1,
        titulo: 'Entrenamiento Táctico Sub-20',
        descripcion: 'Presión alta y salida limpia',
        fechaHora: '2026-11-01T16:00:00Z',
        fechaFin: '2026-11-01T18:00:00Z',
        capacidadMaxima: 22,
        estado: 'PENDIENTE',
      },
    ]);
    vi.mocked(trainingService.getAttendance).mockResolvedValue([
      {
        id: 4,
        nombre: 'Mario',
        apellido: 'Miembro',
        asistio: false,
        estado: null,
        observaciones: null,
      },
    ]);
    vi.mocked(trainingService.markAttendance).mockResolvedValue(undefined);
  });

  it('permite marcar los 4 estados (Presente, Ausente, Tarde, Excusa) y guardar comentario opcional', async () => {
    render(<TrainingsPage />);

    await waitFor(() => {
      expect(screen.getByText('Entrenamiento Táctico Sub-20')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: /Asistencia/i }));

    await waitFor(() => {
      expect(screen.getByText('Mario Miembro')).toBeInTheDocument();
    });

    // Probar marcado de estado TARDE
    fireEvent.click(screen.getByLabelText('Marcar Tarde a Mario Miembro'));
    await waitFor(() => {
      expect(trainingService.markAttendance).toHaveBeenCalledWith(10, 4, 'TARDE', '');
    });
    expect(screen.getByText('Tarde: 1')).toBeInTheDocument();

    // Probar marcado de estado EXCUSA y comentario opcional
    fireEvent.click(screen.getByLabelText('Marcar Excusa a Mario Miembro'));
    await waitFor(() => {
      expect(trainingService.markAttendance).toHaveBeenCalledWith(10, 4, 'EXCUSA', '');
    });

    fireEvent.click(screen.getByLabelText('Comentario opcional para Mario Miembro'));
    const commentInput = screen.getByLabelText('Texto de comentario para Mario Miembro');
    fireEvent.change(commentInput, { target: { value: 'Cita médica justificada' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar nota' }));

    await waitFor(() => {
      expect(trainingService.markAttendance).toHaveBeenCalledWith(
        10,
        4,
        'EXCUSA',
        'Cita médica justificada'
      );
    });
  });
});

describe('TrainingsPage — lo que se ve es lo que quedó guardado', () => {
  const member = (id: number, nombre: string) => ({
    id, nombre, apellido: 'Prueba', edad: 10 + id, asistio: false, estado: null, observaciones: null,
  });
  const training = (id: number, titulo: string) => ({
    id, titulo, entrenadorId: 3, sedeId: 1, descripcion: '', fechaHora: '2026-11-20T16:00:00',
    fechaFin: '2026-11-20T18:00:00', capacidadMaxima: 22, estado: 'PENDIENTE',
  });

  beforeEach(() => {
    vi.clearAllMocks();
    mockUser = ENTRENADOR;
    vi.mocked(trainingService.getFormOptions).mockResolvedValue({ sedes: [], entrenadores: [] });
    vi.mocked(trainingService.getAll).mockResolvedValue([training(10, 'Curvas'), training(11, 'Fondo')]);
    vi.mocked(trainingService.getAttendance).mockResolvedValue([member(1, 'Ana'), member(2, 'Bruno')]);
    vi.mocked(trainingService.markAttendance).mockReset().mockResolvedValue(undefined);
  });

  const open = async (index = 0) => {
    fireEvent.click(screen.getAllByRole('button', { name: /Asistencia/ })[index]);
    await screen.findByText('Ana Prueba');
  };
  const start = async () => {
    render(<TrainingsPage />);
    await screen.findByText('Curvas');
    await open();
  };
  const pressed = (name: string) => screen.getByRole('button', { name }).getAttribute('aria-pressed');

  it('una nota no marca la asistencia de quien está sin marcar', async () => {
    await start();
    fireEvent.click(screen.getByRole('button', { name: 'Comentario opcional para Ana Prueba' }));
    fireEvent.change(screen.getByLabelText('Texto de comentario para Ana Prueba'), { target: { value: 'Llega tarde' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar nota' }));

    expect(screen.getByText(/Marca primero Presente, Ausente, Tarde o Excusa/)).toBeInTheDocument();
    expect(trainingService.markAttendance).not.toHaveBeenCalled();

    fireEvent.click(screen.getByLabelText('Marcar Tarde a Ana Prueba'));
    await waitFor(() => expect(trainingService.markAttendance).toHaveBeenCalledWith(10, 1, 'TARDE', 'Llega tarde'));
    expect(screen.queryByText(/Marca primero/)).not.toBeInTheDocument();
  });

  it('si una de varias marcas falla, solo esa vuelve atrás', async () => {
    vi.mocked(trainingService.markAttendance).mockImplementation((_id, userId) =>
      userId === 2 ? Promise.reject(new Error('sin red')) : Promise.resolve()
    );
    await start();
    fireEvent.click(screen.getByRole('button', { name: 'Marcar pendientes como Presente' }));

    await waitFor(() => expect(pressed('Marcar Presente a Bruno Prueba')).toBe('false'));
    expect(pressed('Marcar Presente a Ana Prueba')).toBe('true');
  });

  it('las marcas de un deportista se envían en orden y queda la última', async () => {
    let finishFirst: () => void = () => {};
    vi.mocked(trainingService.markAttendance).mockImplementationOnce(() => new Promise((resolve) => (finishFirst = resolve)));
    await start();
    fireEvent.click(screen.getByLabelText('Marcar Presente a Ana Prueba'));
    fireEvent.click(screen.getByLabelText('Marcar Ausente a Ana Prueba'));
    await waitFor(() => expect(trainingService.markAttendance).toHaveBeenCalledTimes(1));
    finishFirst();

    await waitFor(() => expect(trainingService.markAttendance).toHaveBeenLastCalledWith(10, 1, 'AUSENTE', ''));
    await waitFor(() => expect(screen.queryByText('Guardando...')).not.toBeInTheDocument());
    expect(pressed('Marcar Ausente a Ana Prueba')).toBe('true');
  });

  it('si la lista de otra sesión no carga, no muestra la anterior y deja reintentar', async () => {
    await start();
    fireEvent.click(screen.getByRole('button', { name: 'Listo' }));
    vi.mocked(trainingService.getAttendance).mockRejectedValueOnce(new Error('sin red'));
    fireEvent.click(screen.getAllByRole('button', { name: /Asistencia/ })[1]);

    expect(await screen.findByText('No fue posible cargar la lista de asistencia.')).toBeInTheDocument();
    expect(screen.queryByText('Ana Prueba')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Reintentar' }));
    expect(await screen.findByText('Ana Prueba')).toBeInTheDocument();
  });

  it('el llamado a lista que abre el enlace del panel no vuelve a abrirse al cerrar la sesión', async () => {
    window.history.replaceState({}, '', '/coach/trainings?attendance=10');
    vi.mocked(trainingService.closeTraining).mockResolvedValue({ ...training(10, 'Curvas'), estado: 'CERRADO' });
    render(<TrainingsPage />);
    expect(await screen.findByText('Control de Asistencia · Curvas')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Listo' }));

    fireEvent.click(screen.getByRole('button', { name: 'Cerrar sesión Curvas' }));
    fireEvent.click(screen.getByRole('button', { name: 'Cerrar sesión' }));

    expect(await screen.findByText('CERRADO')).toBeInTheDocument();
    expect(screen.queryByText('Control de Asistencia · Curvas')).not.toBeInTheDocument();
    window.history.replaceState({}, '', '/');
  });

  it('filtra por las edades que hay en el club y dice qué categorías están elegidas', async () => {
    await start();
    const age = screen.getByLabelText('Filtrar planilla por edad exacta');
    expect([...age.querySelectorAll('option')].map((o) => o.textContent)).toEqual(['Todas las edades', '11 años', '12 años']);

    vi.mocked(trainingService.getAttendance).mockResolvedValueOnce([]);
    fireEvent.click(screen.getByRole('button', { name: 'MAYORES' }));
    expect(screen.getByRole('button', { name: 'MAYORES' })).toHaveAttribute('aria-pressed', 'true');
    expect(await screen.findByText('Ningún deportista activo cumple con esos filtros.')).toBeInTheDocument();
    expect(trainingService.getAttendance).toHaveBeenLastCalledWith(10, { categorias: 'MAYORES', edad: undefined });
  });
});

describe('TrainingsPage — sede y entrenador de la sesión', () => {
  const sesionGuardada = {
    id: 11,
    entrenadorId: 7,
    entrenadorNombre: 'Bruno Suárez',
    sedeId: 2,
    sedeNombre: 'Sede Sur',
    titulo: 'Técnica de carrera',
    descripcion: '',
    fechaHora: '2026-11-20T16:00:00',
    fechaFin: '2026-11-20T18:00:00',
    capacidadMaxima: 20,
    estado: 'PENDIENTE',
  };

  beforeEach(() => {
    vi.clearAllMocks();
    mockUser = ADMIN;
    vi.mocked(trainingService.getAll).mockResolvedValue([
      {
        id: 10,
        entrenadorId: 3,
        entrenadorNombre: 'Eduardo Entrenador',
        sedeId: 1,
        sedeNombre: 'Sede Principal Norte',
        titulo: 'Entrenamiento Táctico Sub-20',
        descripcion: 'Presión alta y salida limpia',
        fechaHora: '2026-11-01T16:00:00',
        fechaFin: '2026-11-01T18:00:00',
        capacidadMaxima: 22,
        estado: 'PENDIENTE',
      },
    ]);
    vi.mocked(trainingService.getFormOptions).mockResolvedValue({
      sedes: [
        { id: 1, nombre: 'Sede Principal Norte' },
        { id: 2, nombre: 'Sede Sur' },
      ],
      entrenadores: [
        { id: 7, nombre: 'Bruno Suárez' },
        { id: 3, nombre: 'Eduardo Entrenador' },
      ],
    });
    vi.mocked(trainingService.create).mockResolvedValue(sesionGuardada);
    vi.mocked(trainingService.update).mockResolvedValue(sesionGuardada);
  });

  const abrirNuevaSesion = async () => {
    render(<TrainingsPage />);
    await screen.findByText('Entrenamiento Táctico Sub-20');
    // Las opciones de los selectores llegan en una petición aparte del listado
    await waitFor(() => expect(trainingService.getFormOptions).toHaveBeenCalled());
    fireEvent.click(screen.getByRole('button', { name: /Nueva Sesión/i }));
    await screen.findByRole('heading', { name: 'Programar Nueva Sesión' });
  };

  it('muestra en el listado la sede y el entrenador de cada sesión', async () => {
    render(<TrainingsPage />);

    expect(await screen.findByText('Sede Principal Norte')).toBeInTheDocument();
    expect(screen.getByText('Eduardo Entrenador')).toBeInTheDocument();
  });

  it('el administrador debe elegir sede y entrenador, y la sesión se guarda con los que eligió', async () => {
    await abrirNuevaSesion();

    const sede = screen.getByLabelText(/^Sede/);
    const entrenador = screen.getByLabelText(/^Entrenador responsable/);
    fireEvent.change(screen.getByLabelText(/^Título de la sesión/), {
      target: { value: 'Técnica de carrera' },
    });

    // Sin elegir, el formulario explica qué falta junto a cada selector y no envía nada
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Sesión' }));
    expect(await screen.findByText('Selecciona una sede')).toBeInTheDocument();
    expect(screen.getByText('Selecciona un entrenador')).toBeInTheDocument();
    expect(sede).toHaveAttribute('aria-invalid', 'true');
    expect(sede).toHaveAttribute('aria-describedby', 'training-sede-error');
    expect(trainingService.create).not.toHaveBeenCalled();

    fireEvent.change(sede, { target: { value: '2' } });
    fireEvent.change(entrenador, { target: { value: '7' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Sesión' }));

    await waitFor(() => {
      expect(trainingService.create).toHaveBeenCalledWith(
        expect.objectContaining({ titulo: 'Técnica de carrera', sedeId: 2, entrenadorId: 7 })
      );
    });
    // La sesión nueva aparece en el listado con su sede y su entrenador
    expect(await screen.findByText('Sede Sur')).toBeInTheDocument();
    expect(screen.getByText('Bruno Suárez')).toBeInTheDocument();
  });

  it('el entrenador no elige responsable: la sesión queda a su nombre y la única sede llega elegida', async () => {
    mockUser = ENTRENADOR;
    vi.mocked(trainingService.getFormOptions).mockResolvedValue({
      sedes: [{ id: 1, nombre: 'Sede Principal Norte' }],
      entrenadores: [{ id: 3, nombre: 'Eduardo Entrenador' }],
    });
    await abrirNuevaSesion();

    expect(
      screen.queryByRole('combobox', { name: /Entrenador responsable/ })
    ).not.toBeInTheDocument();
    expect(screen.getByLabelText('Entrenador responsable')).toHaveValue('Eduardo Entrenador');
    expect(screen.getByLabelText(/^Sede/)).toHaveValue('1');

    fireEvent.change(screen.getByLabelText(/^Título de la sesión/), {
      target: { value: 'Fuerza' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Sesión' }));

    await waitFor(() => {
      expect(trainingService.create).toHaveBeenCalledWith(
        expect.objectContaining({ titulo: 'Fuerza', sedeId: 1, entrenadorId: 3 })
      );
    });
  });

  it('al editar conserva la sede y el responsable que la sesión ya tenía aunque hoy no se puedan elegir', async () => {
    vi.mocked(trainingService.getAll).mockResolvedValue([
      {
        id: 12,
        entrenadorId: 1,
        entrenadorNombre: 'Ana Admin',
        sedeId: 9,
        sedeNombre: 'Sede Antigua',
        titulo: 'Sesión heredada',
        descripcion: '',
        fechaHora: '2026-11-05T16:00:00',
        fechaFin: '2026-11-05T18:00:00',
        capacidadMaxima: 18,
        estado: 'PENDIENTE',
      },
    ]);
    render(<TrainingsPage />);
    await screen.findByText('Sesión heredada');
    await waitFor(() => expect(trainingService.getFormOptions).toHaveBeenCalled());

    fireEvent.click(screen.getByRole('button', { name: 'Editar sesión Sesión heredada' }));
    await screen.findByRole('heading', { name: 'Editar Sesión' });

    expect(screen.getByRole('option', { name: 'Sede Antigua (inactiva)' })).toBeInTheDocument();
    expect(
      screen.getByRole('option', { name: 'Ana Admin (ya no es entrenador activo)' })
    ).toBeInTheDocument();
    expect(screen.getByLabelText(/^Sede/)).toHaveValue('9');
    expect(screen.getByLabelText(/^Entrenador responsable/)).toHaveValue('1');

    fireEvent.click(screen.getByRole('button', { name: 'Guardar Sesión' }));

    await waitFor(() => {
      expect(trainingService.update).toHaveBeenCalledWith(
        12,
        expect.objectContaining({ sedeId: 9, entrenadorId: 1, capacidadMaxima: 18 })
      );
    });
  });

  it('el motivo por el que no se guardó sale solo en el formulario y no vuelve al reabrirlo', async () => {
    vi.mocked(trainingService.create).mockRejectedValueOnce({
      response: { data: { message: 'Selecciona una sede activa para el entrenamiento.' } },
    });
    await abrirNuevaSesion();
    fireEvent.change(screen.getByLabelText(/^Título de la sesión/), { target: { value: 'Fuerza' } });
    fireEvent.change(screen.getByLabelText(/^Sede/), { target: { value: '2' } });
    fireEvent.change(screen.getByLabelText(/^Entrenador responsable/), { target: { value: '7' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Sesión' }));

    const aviso = await screen.findByRole('alert');
    expect(aviso).toHaveTextContent('Selecciona una sede activa para el entrenamiento.');
    expect(aviso.closest('form')).not.toBeNull();
    expect(screen.getAllByRole('alert')).toHaveLength(1); // No se repite al inicio de la página

    fireEvent.click(screen.getByRole('button', { name: 'Cancelar' }));
    fireEvent.click(screen.getByRole('button', { name: 'Editar sesión Entrenamiento Táctico Sub-20' }));
    await screen.findByRole('heading', { name: 'Editar Sesión' });
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('el error de una eliminación no sale en el formulario y se quita cuando la siguiente sale bien', async () => {
    vi.mocked(trainingService.delete)
      .mockRejectedValueOnce({ response: { data: { message: 'La sesión ya no existe.' } } })
      .mockResolvedValueOnce(undefined);
    render(<TrainingsPage />);
    const eliminar = async () => {
      fireEvent.click(await screen.findByRole('button', { name: 'Eliminar sesión Entrenamiento Táctico Sub-20' }));
      fireEvent.click(screen.getByRole('button', { name: 'Sí, eliminar' }));
    };

    await eliminar();
    expect(await screen.findByRole('alert')).toHaveTextContent('La sesión ya no existe.');

    fireEvent.click(screen.getByRole('button', { name: /Nueva Sesión/i }));
    const form = screen.getByRole('button', { name: 'Guardar Sesión' }).closest('form')!;
    expect(within(form).queryByRole('alert')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar' }));

    await eliminar();
    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument());
    expect(screen.queryByText('Entrenamiento Táctico Sub-20')).not.toBeInTheDocument();
  });

  it('abre el formulario de sesión y la planilla de asistencia en <dialog> nativos con autofocus y devolución de foco', async () => {
    render(<TrainingsPage />);
    await screen.findByText('Entrenamiento Táctico Sub-20');

    const nuevaBtn = screen.getByRole('button', { name: /Nueva Sesión/i });
    nuevaBtn.focus();
    fireEvent.click(nuevaBtn);

    const formDialog = screen.getByRole('dialog', { name: 'Programar Nueva Sesión' });
    expect(formDialog.tagName).toBe('DIALOG');
    expect(screen.getByLabelText(/^Título de la sesión/)).toHaveAttribute('autofocus');

    fireEvent.click(within(formDialog).getByRole('button', { name: 'Cancelar' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(nuevaBtn).toHaveFocus();

    const asistenciaBtn = screen.getByRole('button', { name: /Asistencia/i });
    asistenciaBtn.focus();
    fireEvent.click(asistenciaBtn);

    const attendanceDialog = await screen.findByRole('dialog', {
      name: /Control de Asistencia · Entrenamiento Táctico Sub-20/,
    });
    expect(attendanceDialog.tagName).toBe('DIALOG');
    expect(
      within(attendanceDialog).getByRole('button', { name: 'Cerrar control de asistencia' })
    ).toHaveAttribute('autofocus');

    fireEvent.click(within(attendanceDialog).getByRole('button', { name: 'Listo' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(asistenciaBtn).toHaveFocus();
  });
});
