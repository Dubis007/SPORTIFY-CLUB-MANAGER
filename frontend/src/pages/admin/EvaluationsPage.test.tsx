import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import EvaluationsPage from './EvaluationsPage';
import {
  DEFAULT_PRESET_OBSERVATIONS,
  evaluationService,
} from '../../services/evaluations/evaluationService';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

vi.mock('../../services/evaluations/evaluationService', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../services/evaluations/evaluationService')>();
  return {
    ...actual,
    evaluationService: {
      getAll: vi.fn(),
      getOptions: vi.fn(),
      getPresetObservations: vi.fn(),
      create: vi.fn(),
      update: vi.fn(),
      delete: vi.fn(),
    },
  };
});

describe('EvaluationsPage — Regla Excluyente 1 de 2 (Catálogo 10 Observaciones vs Propia)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(evaluationService.getAll).mockResolvedValue({
      items: [
        {
          id: 1,
          inscripcionId: 5,
          puntaje: 9.2,
          desempeno: 'Excelente',
          observacionPredeterminadaId: 3,
          tipoObservacion: 'PREDETERMINADA',
          comentarios: DEFAULT_PRESET_OBSERVATIONS[2].texto,
          evaluadoEn: '2026-11-23T12:00:00',
          evaluadoPorId: 3,
          usuarioNombre: 'Mario Miembro',
          competenciaNombre: 'Copa Nacional',
        },
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1,
      totalPages: 1,
    });
    vi.mocked(evaluationService.getOptions).mockResolvedValue([
      {
        id: 5,
        usuarioNombre: 'Mario Miembro',
        competenciaNombre: 'Copa Nacional',
        fechaInicio: '2026-11-20T08:00:00',
      },
    ]);
    vi.mocked(evaluationService.getPresetObservations).mockResolvedValue(
      DEFAULT_PRESET_OBSERVATIONS
    );
  });

  it('permite registrar evaluación con 1 de las 10 observaciones predeterminadas O con observación propia (XOR)', async () => {
    vi.mocked(evaluationService.create).mockResolvedValue({
      id: 2,
      inscripcionId: 5,
      puntaje: 8.5,
      evaluadoEn: '2026-11-23T12:00:00',
      evaluadoPorId: 3,
    });

    render(<EvaluationsPage />);

    expect(await screen.findByText('Catálogo #3')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Nueva Observación/i }));

    // Seleccionar inscripción y enviar con Observación Predeterminada #5
    const inscripcionSelect = screen.getByLabelText(/Participación \/ Deportista/i);
    fireEvent.change(inscripcionSelect, { target: { value: '5' } });
    fireEvent.change(screen.getByLabelText(/Observación Predeterminada de Patinaje/i), {
      target: { value: '5' },
    });

    fireEvent.click(screen.getByRole('button', { name: /Guardar Observación/i }));

    await waitFor(() => {
      expect(evaluationService.create).toHaveBeenCalledWith(
        expect.objectContaining({
          inscripcionId: 5,
          observacionPredeterminadaId: 5,
          observacionPropia: null,
        })
      );
    });
  });
});
