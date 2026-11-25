import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import CoachDashboard from './CoachDashboard';

const inDays = (days: number) => new Date(Date.now() + days * 86400e3).toISOString();
const session = (id: number, days: number) => ({
  id, titulo: `Sesión ${id}`, descripcion: '', fechaHora: inDays(days), fechaFin: inDays(days), capacidadMaxima: 20,
});

vi.mock('../../viewmodels/useCoachViewModel', () => ({
  useCoachViewModel: () => ({
    // Como las entrega la API: de la más lejana a la más cercana
    trainings: [session(7, 30), session(6, 25), session(5, 20), session(4, 15), session(3, 10), session(2, 5), session(1, 1), session(0, -3)],
    evaluations: [],
    evaluationsTotal: 0,
    loading: false,
    error: null,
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
});
