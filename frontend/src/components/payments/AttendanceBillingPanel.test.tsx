import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import toast from 'react-hot-toast';
import AttendanceBillingPanel from './AttendanceBillingPanel';
import { attendanceBillingService } from '../../services/api/attendanceBillingService';

vi.mock('react-hot-toast', () => ({
  default: { success: vi.fn(), error: vi.fn() },
}));

vi.mock('../../services/api/attendanceBillingService', () => ({
  attendanceBillingService: {
    getMonthlyAudit: vi.fn(),
    settleMonthlyBilling: vi.fn(),
  },
}));

const sampleAuditItem = {
  usuarioId: 4,
  nombreCompleto: 'Camilo Patinador',
  tipoDocumento: 'TI',
  numeroDocumento: '10203040',
  modalidad: 'CLUB',
  categoria: 'MENORES',
  membresiaId: 1,
  planNombre: 'Mensualidad Club',
  precioBasePlanCOP: 120000,
  anio: 2026,
  mes: 11,
  asistenciasEfectivas: 15,
  totalPresente: 13,
  totalTarde: 2,
  totalAusente: 3,
  totalExcusa: 1,
  tipoLiquidacionSugerida: 'MITAD',
  montoSugeridoCOP: 60000,
  montoCasoEspecialSugeridoCOP: 60000,
  liquidacionGuardadaId: null,
  estadoLiquidacionActual: 'SUGERIDA',
  tipoLiquidacionAplicada: 'MITAD',
  montoFinalCobrarCOP: 60000,
  observacionLiquidacion: null,
  fechaLiquidacion: null,
};

describe('AttendanceBillingPanel — Auditoría de Asistencias para Cobros', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(attendanceBillingService.getMonthlyAudit).mockResolvedValue([sampleAuditItem]);
  });

  it('muestra las asistencias efectivas (Presente + Tarde), tarifa sugerida y exige observación en Caso Especial', async () => {
    vi.mocked(attendanceBillingService.settleMonthlyBilling).mockResolvedValue({
      ...sampleAuditItem,
      estadoLiquidacionActual: 'LIQUIDADA',
      tipoLiquidacionAplicada: 'CASO_ESPECIAL',
      montoFinalCobrarCOP: 60000,
      observacionLiquidacion: 'Ingreso a mitad de mes autorizado',
    });

    render(<AttendanceBillingPanel />);

    expect(await screen.findByText('Camilo Patinador')).toBeInTheDocument();
    expect(screen.getByText('15 días')).toBeInTheDocument();
    expect(
      screen.getByRole('table', { name: 'Liquidación mensual de asistencias por deportista' })
    ).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: 'Asistencias Efectivas' })).toHaveAttribute('scope', 'col');
    expect(screen.getByRole('rowheader', { name: /^Camilo Patinador/ })).toHaveAttribute('scope', 'row');

    fireEvent.click(screen.getByRole('button', { name: /Caso Especial \/ Ajustar/i }));

    // <dialog> nativo con nombre; las etiquetas nombran sus campos
    const dialog = screen.getByRole('dialog', { name: 'Liquidar Mes · Camilo Patinador' });
    expect(dialog.tagName).toBe('DIALOG');
    expect(screen.getByLabelText('Modalidad de Liquidación Mensual')).toHaveValue('CASO_ESPECIAL');
    expect(screen.getByRole('button', { name: 'Cerrar liquidación' })).toBeInTheDocument();

    // Intentar guardar Caso Especial sin observación debe ser bloqueado
    fireEvent.click(screen.getByRole('button', { name: /Confirmar Liquidación/i }));
    expect(toast.error).toHaveBeenCalled();
    expect(attendanceBillingService.settleMonthlyBilling).not.toHaveBeenCalled();

    // Con observación válida se guarda
    fireEvent.change(
      screen.getByLabelText(/Observación de Auditoría/),
      { target: { value: 'Ingreso a mitad de mes autorizado' } }
    );
    fireEvent.click(screen.getByRole('button', { name: /Confirmar Liquidación/i }));

    await waitFor(() => {
      expect(attendanceBillingService.settleMonthlyBilling).toHaveBeenCalledWith(
        expect.objectContaining({
          usuarioId: 4,
          tipoLiquidacion: 'CASO_ESPECIAL',
          observacion: 'Ingreso a mitad de mes autorizado',
        })
      );
    });
    // Al guardar se cierra el diálogo
    await waitFor(() => expect(dialog).not.toHaveAttribute('open'));
  });
});
