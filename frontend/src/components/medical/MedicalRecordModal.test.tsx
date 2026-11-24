import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import MedicalRecordModal from './MedicalRecordModal';
import { medicalRecordService } from '../../services/api/medicalRecordService';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

vi.mock('../../services/api/medicalRecordService', () => ({
  BLOOD_TYPES: ['O+', 'O-', 'A+', 'A-', 'B+', 'B-', 'AB+', 'AB-'],
  medicalRecordService: {
    getMyRecord: vi.fn(),
    getByUserId: vi.fn(),
    upsertMyRecord: vi.fn(),
    upsertByUserId: vi.fn(),
  },
}));

const sampleRecord = {
  id: 1,
  usuarioId: 4,
  nombresMiembro: 'Mario',
  apellidos: 'Gómez',
  tipoDocumento: 'TI',
  identificacion: '1098765432',
  tipoSangre: 'O+',
  eps: 'Sanitas EPS',
  polizaSeguro: 'Allianz Escolar',
  actualizadoEn: '2026-11-23T10:00:00',
  acudientes: [
    {
      orden: 1,
      nombres: 'Claudia',
      apellidos: 'Gómez',
      telefono: '3001112233',
      tipoDocumento: 'CC',
      identificacion: '52111222',
      tipoSangre: 'A+',
    },
  ],
};

describe('MedicalRecordModal — Ficha Médica y Acudientes (Permisos por Rol)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(medicalRecordService.getByUserId).mockResolvedValue(sampleRecord);
    vi.mocked(medicalRecordService.getMyRecord).mockResolvedValue(sampleRecord);
  });

  it('en modo lectura (ENTRENADOR) muestra los datos clínicos y acudientes sin permitir edición', async () => {
    render(
      <MedicalRecordModal
        open={true}
        targetUser={{ id: 4, nombre: 'Mario', apellido: 'Gómez' }}
        readOnly={true}
        onClose={vi.fn()}
      />
    );

    expect(await screen.findByDisplayValue('Sanitas EPS')).toBeDisabled();
    expect(screen.getByDisplayValue('Claudia')).toBeDisabled();
    expect(
      screen.queryByRole('button', { name: /Guardar Ficha Médica/i })
    ).not.toBeInTheDocument();
  });

  it('en modo edición (ADMIN o propio MIEMBRO) permite agregar un 2.º acudiente y guardar', async () => {
    vi.mocked(medicalRecordService.upsertMyRecord).mockResolvedValue(sampleRecord);

    render(
      <MedicalRecordModal
        open={true}
        targetUser={{ id: 4, nombre: 'Mario', apellido: 'Gómez' }}
        readOnly={false}
        isOwnRecord={true}
        onClose={vi.fn()}
      />
    );

    expect(await screen.findByDisplayValue('Sanitas EPS')).not.toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: /Agregar 2\.º Acudiente/i }));
    expect(screen.getByText(/Acudiente #2/i)).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Quitar/i }));
    expect(screen.queryByText(/Acudiente #2/i)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Guardar Ficha Médica/i }));

    await waitFor(() => {
      expect(medicalRecordService.upsertMyRecord).toHaveBeenCalledWith(
        expect.objectContaining({
          eps: 'Sanitas EPS',
          tipoDocumento: 'TI',
        })
      );
    });
  });

  it('no recarga la ficha ni borra lo escrito cuando el padre vuelve a pintar con otro objeto targetUser', async () => {
    const props = { open: true, readOnly: false, isOwnRecord: true, onClose: vi.fn() };
    const { rerender } = render(
      <MedicalRecordModal {...props} targetUser={{ id: 4, nombre: 'Mario', apellido: 'Gómez' }} />
    );

    fireEvent.change(await screen.findByDisplayValue('Sanitas EPS'), { target: { value: 'Compensar' } });

    // MemberDashboard arma un objeto nuevo en cada render, con los mismos datos
    rerender(<MedicalRecordModal {...props} targetUser={{ id: 4, nombre: 'Mario', apellido: 'Gómez' }} />);
    await act(async () => {});

    expect(screen.getByDisplayValue('Compensar')).toBeInTheDocument();
    expect(medicalRecordService.getMyRecord).toHaveBeenCalledTimes(1);
  });
});
