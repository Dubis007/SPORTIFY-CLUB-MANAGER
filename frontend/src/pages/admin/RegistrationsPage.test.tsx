import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import toast from 'react-hot-toast';
import RegistrationsPage from './RegistrationsPage';
import { registrationService } from '../../services/registrations/registrationService';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

vi.mock('../../services/registrations/registrationService', () => ({
  registrationService: {
    getAll: vi.fn(),
    getOptions: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    delete: vi.fn(),
  },
}));

describe('RegistrationsPage — convocatoria de deportistas a torneos', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(registrationService.getAll).mockResolvedValue([
      {
        id: 1,
        usuarioId: 4,
        competenciaId: 9,
        estado: 'PENDIENTE',
        fechaInscripcion: '2026-11-11T10:00:00',
        usuarioNombre: 'Mario Miembro',
        competenciaNombre: 'Copa Regional',
      },
    ] as any);
    vi.mocked(registrationService.getOptions).mockResolvedValue({
      members: [{ id: 5, nombre: 'Laura', apellido: 'Prueba' }],
      competitions: [{ id: 9, nombre: 'Copa Regional', fechaInicio: '2026-12-05T09:00:00' }],
    });
    vi.mocked(registrationService.create).mockResolvedValue({ id: 2 } as any);
    vi.mocked(registrationService.update).mockResolvedValue({ id: 1 } as any);
  });

  it('muestra en el diálogo por qué no se pudo convocar', async () => {
    vi.mocked(registrationService.create).mockRejectedValue({
      response: { data: { message: 'El deportista ya está inscrito en esta competencia.' } },
    });
    render(<RegistrationsPage />);
    await screen.findByText('Mario Miembro');
    fireEvent.click(screen.getByRole('button', { name: /Convocar Deportista/ }));
    const dialogo = screen.getByRole('dialog', { name: 'Convocar Deportista' });
    expect(dialogo.tagName).toBe('DIALOG');
    expect(screen.getByRole('combobox', { name: 'Deportista' })).toHaveAttribute('autofocus');

    const [memberSelect, competitionSelect] = screen.getAllByRole('combobox');
    fireEvent.change(memberSelect, { target: { value: '5' } });
    fireEvent.change(competitionSelect, { target: { value: '9' } });
    const enviar = screen.getByRole('button', { name: 'Enviar Convocatoria' });
    fireEvent.click(enviar);

    const aviso = await screen.findByRole('alert');
    expect(aviso).toHaveTextContent('El deportista ya está inscrito en esta competencia.');
    expect(enviar.closest('form')).toContainElement(aviso);
  });

  it('convoca sin enviar estado: la inscripción queda pendiente hasta que el deportista responda', async () => {
    render(<RegistrationsPage />);
    await screen.findByText('Mario Miembro');

    fireEvent.click(screen.getByRole('button', { name: /Convocar Deportista/ }));
    const dialogo = screen.getByRole('dialog', { name: 'Convocar Deportista' });
    expect(dialogo.tagName).toBe('DIALOG');
    expect(screen.getByRole('combobox', { name: 'Deportista' })).toHaveAttribute('autofocus');

    expect(screen.getByText(/hasta que el\s+deportista la acepte o la rechace/)).toBeInTheDocument();
    expect(screen.queryByLabelText('Estado')).not.toBeInTheDocument();

    fireEvent.change(screen.getByRole('combobox', { name: 'Deportista' }), { target: { value: '5' } });
    fireEvent.change(screen.getByRole('combobox', { name: 'Competencia' }), { target: { value: '9' } });
    fireEvent.click(screen.getByRole('button', { name: 'Enviar Convocatoria' }));

    await waitFor(() => {
      expect(registrationService.create).toHaveBeenCalledWith({ usuarioId: 5, competenciaId: 9 });
    });
    await waitFor(() => {
      expect(toast.success).toHaveBeenCalledWith('Convocatoria enviada al deportista.');
    });
  });

  it('al eliminar dice a quién retira y advierte si se pierde su observación', async () => {
    const registration = { competenciaId: 9, competenciaNombre: 'Copa Regional', estado: 'CONFIRMADA', fechaInscripcion: '2026-11-11T10:00:00' };
    vi.mocked(registrationService.getAll).mockResolvedValue([
      { ...registration, id: 1, usuarioId: 4, usuarioNombre: 'Mario Miembro', tieneEvaluacion: true },
      { ...registration, id: 2, usuarioId: 5, usuarioNombre: 'Laura Prueba', tieneEvaluacion: false },
    ]);
    render(<RegistrationsPage />);

    fireEvent.click(await screen.findByRole('button', { name: 'Eliminar inscripción de Mario Miembro a Copa Regional' }));
    expect(screen.getByRole('alertdialog')).toHaveTextContent(
      '¿Deseas retirar a Mario Miembro de Copa Regional? También se elimina su observación técnica'
    );
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar' }));

    fireEvent.click(screen.getByRole('button', { name: 'Eliminar inscripción de Laura Prueba a Copa Regional' }));
    expect(screen.getByRole('alertdialog')).not.toHaveTextContent('observación');
    expect(registrationService.delete).not.toHaveBeenCalled();
  });

  it('permite al personal corregir el estado de una inscripción existente', async () => {
    render(<RegistrationsPage />);
    await screen.findByText('Mario Miembro');

    fireEvent.click(screen.getByTitle('Cambiar estado'));
    fireEvent.change(screen.getByLabelText('Estado'), { target: { value: 'CANCELADA' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar' }));

    await waitFor(() => {
      expect(registrationService.update).toHaveBeenCalledWith(1, {
        usuarioId: 4,
        competenciaId: 9,
        estado: 'CANCELADA',
      });
    });
  });
});
