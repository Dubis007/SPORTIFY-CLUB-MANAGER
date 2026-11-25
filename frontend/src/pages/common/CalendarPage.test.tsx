import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it, vi, beforeEach } from 'vitest';
import CalendarPage from './CalendarPage';
import { trainingService } from '../../services/trainings/trainingService';
import { competitionService } from '../../services/competitions/competitionService';
import { userService } from '../../services/users/userService';

vi.mock('../../services/trainings/trainingService', () => ({
  trainingService: {
    getAll: vi.fn(),
  },
}));

vi.mock('../../services/competitions/competitionService', () => ({
  competitionService: {
    getAll: vi.fn(),
  },
}));

vi.mock('../../services/users/userService', () => ({
  userService: {
    getUpcomingBirthdays: vi.fn(),
  },
}));

describe('CalendarPage', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(userService.getUpcomingBirthdays).mockResolvedValue([]);
  });

  it('muestra estados vacíos amigables cuando no hay eventos en el mes (VID2-RNF-005)', async () => {
    vi.mocked(trainingService.getAll).mockResolvedValue([]);
    vi.mocked(competitionService.getAll).mockResolvedValue([]);

    render(<CalendarPage />);

    await waitFor(() => {
      expect(
        screen.getByText('Sin eventos programados este mes.')
      ).toBeInTheDocument();
    });
    expect(
      screen.getByText('Sin eventos programados para el día seleccionado.')
    ).toBeInTheDocument();
  });

  it('renderiza entrenamientos y competencias del mes actual y permite abrir enlace a Google Calendar', async () => {
    const now = new Date();
    const year = now.getFullYear();
    const month = String(now.getMonth() + 1).padStart(2, '0');
    const day = String(now.getDate()).padStart(2, '0');
    const todayIso = `${year}-${month}-${day}T15:00:00`;
    const todayEndIso = `${year}-${month}-${day}T17:00:00`;

    vi.mocked(trainingService.getAll).mockResolvedValue([
      {
        id: 1,
        sedeId: 1,
        sedeNombre: 'Sede Principal Norte',
        entrenadorId: 3,
        titulo: 'Sesión Velocidad Patinaje',
        descripcion: 'Trabajo de series en pista',
        fechaHora: todayIso,
        fechaFin: todayEndIso,
        capacidadMaxima: 25,
        estado: 'PENDIENTE',
      },
    ]);

    vi.mocked(competitionService.getAll).mockResolvedValue([
      {
        id: 2,
        nombre: 'Copa Departamental Otoño',
        descripcion: 'Torneo oficial federado',
        fechaInicio: todayIso,
        fechaFin: todayEndIso,
        ubicacion: 'Patinódromo Norte',
        creadoEn: todayIso,
      },
    ]);

    render(<CalendarPage />);

    await waitFor(() => {
      expect(screen.getAllByText('Sesión Velocidad Patinaje').length).toBeGreaterThan(0);
    });
    expect(screen.getAllByText('Copa Departamental Otoño').length).toBeGreaterThan(0);

    // El entrenamiento muestra el nombre de la sede, no su identificador interno
    expect(screen.getAllByText(/Sede Principal Norte/).length).toBeGreaterThan(0);
    expect(screen.queryByText(/Sede #1/)).not.toBeInTheDocument();

    fireEvent.click(screen.getAllByText('Copa Departamental Otoño')[0]);

    // Diálogo nativo con el nombre del evento; el foco empieza en su botón de cerrar
    const dialog = await screen.findByRole('dialog', { name: 'Copa Departamental Otoño' });
    expect(dialog.tagName).toBe('DIALOG');
    expect(within(dialog).getByRole('button', { name: 'Cerrar detalle' })).toHaveAttribute('autofocus');
    const gcalLink = within(dialog).getByRole('link', { name: /Añadir a Google Calendar/i });
    expect(gcalLink).toHaveAttribute(
      'href',
      expect.stringContaining('https://calendar.google.com/calendar/render?')
    );

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cerrar' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('los días y los eventos son botones separados que dicen cuál es el día elegido', async () => {
    const hoy = new Date();
    const dia = (n: number) =>
      `${hoy.getFullYear()}-${String(hoy.getMonth() + 1).padStart(2, '0')}-${String(n).padStart(2, '0')}`;
    const nombre = (n: number) =>
      new Date(`${dia(n)}T12:00:00`).toLocaleDateString('es-CO', {
        weekday: 'short', day: 'numeric', month: 'long', year: 'numeric',
      });
    vi.mocked(trainingService.getAll).mockResolvedValue([]);
    vi.mocked(competitionService.getAll).mockResolvedValue([
      {
        id: 2, nombre: 'Copa Mitad de Mes', descripcion: '', fechaInicio: `${dia(15)}T15:00:00`,
        fechaFin: `${dia(15)}T17:00:00`, ubicacion: 'Pista', creadoEn: `${dia(1)}T08:00:00`,
      },
    ]);
    const { container } = render(<CalendarPage />);

    const quince = await screen.findByRole('button', { name: `${nombre(15)}, 1 evento` });
    expect(screen.getByRole('button', { name: `${nombre(16)}, sin eventos` })).toBeInTheDocument();
    expect(container.querySelectorAll('[role="button"], button button')).toHaveLength(0);

    fireEvent.click(quince);
    expect(quince).toHaveAttribute('aria-pressed', 'true');
    expect(container.querySelectorAll('[aria-current="date"]')).toHaveLength(1);
    expect(screen.getByRole('heading', { name: `Agenda del Día (${nombre(15)})` })).toBeInTheDocument();

    // El tipo no depende del color: en la celda lo dice el nombre y en las listas, la etiqueta
    expect(screen.getByRole('button', { name: 'COMPETENCIA: Copa Mitad de Mes' })).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: /Copa Mitad de Mes.*COMPETENCIA$/ })).toHaveLength(2);

    const filtros = within(screen.getByRole('group', { name: 'Vista del calendario' }));
    fireEvent.click(filtros.getByRole('button', { name: 'Lista' }));
    expect(filtros.getByRole('button', { name: 'Lista' })).toHaveAttribute('aria-pressed', 'true');
    expect(filtros.getByRole('button', { name: 'Mes' })).toHaveAttribute('aria-pressed', 'false');
    fireEvent.click(screen.getByRole('button', { name: 'Cumpleaños' }));
    expect(screen.getByRole('button', { name: 'Cumpleaños' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'Todos' })).toHaveAttribute('aria-pressed', 'false');
    expect(screen.getByText('Sin eventos programados este mes.')).toBeInTheDocument();
  });

  it('anuncia que no se pudo cargar la programación', async () => {
    vi.mocked(trainingService.getAll).mockRejectedValue({ response: { data: { message: 'Servidor ocupado.' } } });
    vi.mocked(competitionService.getAll).mockResolvedValue([]);
    render(<CalendarPage />);

    expect(await screen.findByRole('alert')).toHaveTextContent('Servidor ocupado.');
  });

  it('muestra aviso de próximos cumpleaños y marca el evento de cumpleaños en el calendario (TAREA-P2-06C)', async () => {
    const now = new Date();
    const year = now.getFullYear();
    const monthNum = now.getMonth() + 1;
    const dayNum = Math.min(now.getDate(), 25);
    const nextDay = dayNum + 3;
    const proxIso = `${year}-${String(monthNum).padStart(2, '0')}-${String(nextDay).padStart(2, '0')}T00:00:00Z`;

    vi.mocked(trainingService.getAll).mockResolvedValue([]);
    vi.mocked(competitionService.getAll).mockResolvedValue([]);
    vi.mocked(userService.getUpcomingBirthdays).mockResolvedValue([
      {
        usuarioId: 4,
        nombreCompleto: 'Mario Miembro',
        rol: 'MIEMBRO',
        mes: monthNum,
        dia: nextDay,
        proximaFecha: proxIso,
        diasFaltantes: 3,
      },
    ]);

    render(<CalendarPage />);

    await waitFor(() => {
      expect(screen.getByTestId('calendar-birthday-notice')).toBeInTheDocument();
    });

    expect(screen.getByText('Aviso de Próximos Cumpleaños')).toBeInTheDocument();
    expect(screen.getByText('En 3 días')).toBeInTheDocument();
    expect(screen.getAllByText('Cumpleaños: Mario Miembro').length).toBeGreaterThan(0);

    // Al hacer clic en el aviso enfoca ese día en la agenda diaria
    fireEvent.click(
      within(screen.getByTestId('calendar-birthday-notice')).getByRole('button', {
        name: /Mario Miembro/i,
      })
    );
    expect(screen.getAllByText('Cumpleaños: Mario Miembro').length).toBeGreaterThanOrEqual(2);
  });
});
