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

  it('se abre en un <dialog> nativo con nombre y etiquetas asociadas a cada campo', async () => {
    render(
      <MedicalRecordModal
        open={true}
        targetUser={{ id: 4, nombre: 'Mario', apellido: 'Gómez' }}
        isOwnRecord={true}
        onClose={vi.fn()}
      />
    );

    const dialog = await screen.findByRole('dialog', { name: /Ficha Médica y Acudientes · Mario Gómez/ });
    expect(dialog.tagName).toBe('DIALOG');
    expect(dialog).toHaveAttribute('open');
    expect(dialog).not.toHaveAttribute('aria-modal');

    expect(await screen.findByLabelText('EPS Vigente *')).toHaveValue('Sanitas EPS');
    expect(screen.getByLabelText('Grupo Sanguíneo y RH *')).toHaveValue('O+');
    // Cada acudiente es un grupo con leyenda; su teléfono abre el teclado telefónico
    const acudiente = screen.getByRole('group', { name: /Acudiente #1/ });
    expect(acudiente.tagName).toBe('FIELDSET');
    expect(screen.getByLabelText('Teléfono Contacto *')).toHaveAttribute('type', 'tel');
    // Tras cargar, el foco queda en el primer campo
    await waitFor(() => expect(screen.getByLabelText('Apellidos *', { selector: '#medical-member-apellidos' })).toHaveFocus());
  });

  it('Esc con cambios sin guardar no cierra la ficha: avisa y ofrece descartar', async () => {
    const onClose = vi.fn();
    render(
      <MedicalRecordModal
        open={true}
        targetUser={{ id: 4, nombre: 'Mario', apellido: 'Gómez' }}
        isOwnRecord={true}
        onClose={onClose}
      />
    );

    const dialog = await screen.findByRole('dialog', { name: /Ficha Médica y Acudientes/ });
    fireEvent.change(await screen.findByLabelText('EPS Vigente *'), { target: { value: 'Compensar' } });

    const esc = new Event('cancel', { cancelable: true });
    act(() => {
      dialog.dispatchEvent(esc);
    });

    expect(esc.defaultPrevented).toBe(true);
    const discard = await screen.findByRole('button', { name: 'Descartar cambios' });
    expect(discard).toHaveAccessibleDescription(/Hay cambios sin guardar/);
    expect(discard).toHaveFocus();
    expect(onClose).not.toHaveBeenCalled();

    fireEvent.click(discard);
    expect(onClose).toHaveBeenCalledTimes(1);
    expect(dialog).not.toHaveAttribute('open');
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
