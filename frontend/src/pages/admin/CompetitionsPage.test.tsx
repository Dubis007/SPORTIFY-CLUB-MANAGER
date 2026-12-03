import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/react';
import CompetitionsPage from './CompetitionsPage';

const competitionsVm = {
  competitions: [] as Array<{
    id: number;
    nombre: string;
    fechaInicio: string;
    fechaFin: string;
    ubicacion: string;
    costoInscripcionCOP: number;
    descripcion?: string;
  }>,
  loading: false,
  error: null as string | null,
  formError: null as string | null,
  clearFormError: vi.fn(),
  createCompetition: vi.fn(async () => true),
  updateCompetition: vi.fn(async () => true),
  deleteCompetition: vi.fn(async () => true),
};

vi.mock('../../viewmodels/useCompetitionsViewModel', () => ({
  useCompetitionsViewModel: () => competitionsVm,
}));

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

describe('CompetitionsPage: diálogo nativo y costo mínimo', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    competitionsVm.competitions = [];
  });

  it('abre el formulario en un <dialog> nativo con autofocus y devuelve el foco al cerrar', async () => {
    render(<CompetitionsPage />);
    const openBtn = screen.getByRole('button', { name: /Nueva Competencia/i });
    openBtn.focus();
    fireEvent.click(openBtn);

    const dialog = screen.getByRole('dialog', { name: 'Nueva Competencia' });
    expect(dialog.tagName).toBe('DIALOG');
    expect(screen.getByLabelText('Nombre del Torneo')).toHaveAttribute('autofocus');

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancelar' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(openBtn).toHaveFocus();
  });

  it('valida el mínimo de 1.000 COP en costo de inscripción enlazando el error con aria-describedby', async () => {
    render(<CompetitionsPage />);
    fireEvent.click(screen.getByRole('button', { name: /Nueva Competencia/i }));

    fireEvent.change(screen.getByLabelText('Nombre del Torneo'), { target: { value: 'Copa Prueba' } });
    fireEvent.change(screen.getByLabelText('Inicio'), { target: { value: '2026-12-10T08:00' } });
    fireEvent.change(screen.getByLabelText('Cierre'), { target: { value: '2026-12-10T18:00' } });
    fireEvent.change(screen.getByLabelText('Lugar / Escenario'), { target: { value: 'Pista Norte' } });

    const costoInput = screen.getByLabelText('Costo Inscripción (COP)');
    fireEvent.change(costoInput, { target: { value: '500' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Competencia' }));

    await waitFor(() => expect(costoInput).toHaveAttribute('aria-invalid', 'true'));
    expect(costoInput).toHaveAccessibleDescription(/1\.000 COP/);
    expect(competitionsVm.createCompetition).not.toHaveBeenCalled();
  });
});
