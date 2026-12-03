import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import CoachDashboard from './CoachDashboard';

const inDays = (days: number) => new Date(Date.now() + days * 86400e3).toISOString();
const inMinutes = (minutes: number) => new Date(Date.now() + minutes * 60e3).toISOString();
const session = (id: number, days: number) => ({
  id, titulo: `Sesión ${id}`, descripcion: '', fechaHora: inDays(days), fechaFin: inDays(days), capacidadMaxima: 20,
});

const defaultTrainings = [
  session(7, 30), session(6, 25), session(5, 20), session(4, 15),
  session(3, 10), session(2, 5), session(1, 1), session(0, -3),
];

const state = vi.hoisted(() => ({
  error: null as string | null,
  trainings: null as Array<{
    id: number;
    titulo: string;
    descripcion: string;
    fechaHora: string;
    fechaFin?: string;
    capacidadMaxima: number;
  }> | null,
}));

vi.mock('../../viewmodels/useCoachViewModel', () => ({
  useCoachViewModel: () => ({
    // Como las entrega la API: de la más lejana a la más cercana
    trainings: state.trainings ?? defaultTrainings,
    evaluations: [],
    evaluationsTotal: 0,
    loading: false,
    error: state.error,
    downloadReport: () => {},
  }),
}));
vi.mock('../../services/users/userService', () => ({ userService: { getUpcomingBirthdays: () => Promise.resolve([]) } }));

describe('CoachDashboard', () => {
  it('los próximos entrenamientos son los cinco más cercanos, primero el que sigue', () => {
    render(<CoachDashboard />, { wrapper: MemoryRouter });

    expect(screen.getAllByRole('listitem').map((item) => item.textContent?.match(/Sesión \d/)?.[0])).toEqual([
      'Sesión 1', 'Sesión 2', 'Sesión 3', 'Sesión 4', 'Sesión 5',
    ]);
  });

  it('cada sesión es un título de su panel y las cifras no son títulos', () => {
    render(<CoachDashboard />, { wrapper: MemoryRouter });

    expect(screen.getByRole('heading', { level: 2, name: 'Mis Próximos Entrenamientos' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 3, name: 'Sesión 1' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: /^\d+$/ })).not.toBeInTheDocument();
  });

  it('anuncia por qué no cargó', () => {
    state.error = 'No fue posible cargar tus sesiones.';
    render(<CoachDashboard />, { wrapper: MemoryRouter });

    expect(screen.getByRole('alert')).toHaveTextContent('No fue posible cargar tus sesiones.');
    state.error = null;
  });

  it('mantiene una sesión en curso en Mis Próximos Entrenamientos hasta su hora de fin', () => {
    state.trainings = [
      {
        id: 90,
        titulo: 'Sesión en curso',
        descripcion: 'Práctica actual',
        fechaHora: inMinutes(-30),
        fechaFin: inMinutes(45),
        capacidadMaxima: 20,
      },
      {
        id: 91,
        titulo: 'Sesión ya terminada',
        descripcion: 'Terminó hace 10 minutos',
        fechaHora: inMinutes(-90),
        fechaFin: inMinutes(-10),
        capacidadMaxima: 20,
      },
    ];
    render(<CoachDashboard />, { wrapper: MemoryRouter });

    expect(screen.getByRole('heading', { level: 3, name: 'Sesión en curso' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { level: 3, name: 'Sesión ya terminada' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Tomar asistencia/i })).toHaveAttribute(
      'href',
      '/coach/trainings?attendance=90'
    );
    state.trainings = null;
  });
});
