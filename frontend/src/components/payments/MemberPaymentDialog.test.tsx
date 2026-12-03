import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import MemberPaymentDialog from './MemberPaymentDialog';
import type { OverdueMembershipDetail } from '../../models';

// Mismo contrato camelCase de OverdueMembershipDetailDto: dos cuotas vencidas y la más antigua abonada en parte
const debt: OverdueMembershipDetail = {
  membresiaId: 1,
  plan: 'Plan Premium',
  estado: 'VENCIDA',
  fechaFin: '2026-09-30T00:00:00',
  cuotasPorPagar: 0,
  porPagarCOP: 0,
  cuotasVencidas: 2,
  deudaCOP: 170000,
  periodoDesde: '2026-09-01T00:00:00',
  periodoHasta: '2026-09-30T00:00:00',
  fechaLimitePago: '2026-10-15T00:00:00',
  valorCuotaCOP: 100000,
  abonadoCuotaCOP: 30000,
  abonosPendientesCOP: 20000,
  saldoCuotaCOP: 70000,
  fechaCorteMora: '2026-11-20T00:00:00',
  moraCongelada: false,
  admitePagos: true,
};

const receipt = () => new File(['%PDF-1.4'], 'comprobante.pdf', { type: 'application/pdf' });

const renderDialog = (
  overrides: Partial<OverdueMembershipDetail> = {},
  onSubmit = vi.fn().mockResolvedValue(null)
) => {
  const onClose = vi.fn();
  render(
    <MemberPaymentDialog
      debt={{ ...debt, ...overrides }}
      submitting={false}
      onSubmit={onSubmit}
      onClose={onClose}
    />
  );
  const dialog = screen.getByRole('dialog', { name: /Reportar pago · Plan Premium/ });
  return { dialog, onSubmit, onClose };
};

const attachReceipt = (dialog: HTMLElement, file = receipt()) => {
  fireEvent.change(within(dialog).getByLabelText(/Comprobante de pago/), { target: { files: [file] } });
  return file;
};

const chooseAbono = (dialog: HTMLElement) => {
  fireEvent.click(within(dialog).getByRole('radio', { name: /Abono parcial/ }));
  return within(dialog).getByLabelText(/Valor del abono/);
};

describe('MemberPaymentDialog — reporte de pago o abono del deportista', () => {
  it('indica qué periodo paga y si lo está adelantando', () => {
    const { dialog } = renderDialog({ cuotasVencidas: 0, deudaCOP: 0 });

    expect(within(dialog).getByText('Periodo').nextElementSibling).toHaveTextContent('01/09/2026 al 30/09/2026');
    expect(within(dialog).getByText('Fecha límite de pago').nextElementSibling).toHaveTextContent('15/10/2026');
    expect(within(dialog).getByText(/este pago adelanta la cuota del periodo en curso/)).toBeInTheDocument();
  });

  it('muestra la frase de resumen en singular y plural cuando hay cuotas por pagar sin vencer', () => {
    const { dialog } = renderDialog({
      cuotasVencidas: 0,
      deudaCOP: 0,
      cuotasPorPagar: 1,
      porPagarCOP: 100000,
      fechaLimitePago: '2026-10-15T00:00:00',
    });

    expect(
      within(dialog).getByText(
        /Debes 1 cuota por pagar por \$\s?100\.000 hasta el 15\/10\/2026\. Este pago la cubre\./
      )
    ).toBeInTheDocument();
  });

  it('usa plural en la frase de resumen cuando hay más de una cuota por pagar', () => {
    const { dialog } = renderDialog({
      cuotasVencidas: 0,
      deudaCOP: 0,
      cuotasPorPagar: 2,
      porPagarCOP: 200000,
      fechaLimitePago: '2026-10-15T00:00:00',
    });

    expect(
      within(dialog).getByText(
        /Debes 2 cuotas por pagar por \$\s?200\.000 hasta el 15\/10\/2026\. Este pago cubre la más antigua\./
      )
    ).toBeInTheDocument();
  });

  it('se abre como <dialog> nativo con el saldo de la cuota y la mensualidad elegida', () => {
    const { dialog } = renderDialog();

    // El modal nativo ya trae la semántica: no se le agrega role ni aria-modal
    expect(dialog.tagName).toBe('DIALOG');
    expect(dialog).toHaveAttribute('open');
    expect(dialog).not.toHaveAttribute('role');
    expect(dialog).not.toHaveAttribute('aria-modal');

    expect(within(dialog).getByText(/Debes 2 cuotas vencidas por \$\s?170\.000/)).toBeInTheDocument();
    expect(within(dialog).getByText('Abonos aprobados').nextElementSibling).toHaveTextContent(/30\.000/);
    expect(within(dialog).getByText('Falta de esa cuota').nextElementSibling).toHaveTextContent(/70\.000/);
    // Los abonos por revisar van aparte: no descuentan de la cuota
    expect(within(dialog).getByText(/Abonos en revisión: \$\s?20\.000\. No descuentan/)).toBeInTheDocument();
    expect(within(dialog).getByText(/lo que sobre queda como saldo a favor/)).toBeInTheDocument();

    const opciones = within(dialog).getByRole('group', { name: '¿Qué vas a pagar?' });
    const mensualidad = within(opciones).getByRole('radio', { name: /Mensualidad completa: \$\s?100\.000/ });
    expect(mensualidad).toBeChecked();
    // showModal() enfoca el control con el atributo autofocus
    expect(mensualidad).toHaveAttribute('autofocus');
    expect(within(opciones).getByRole('radio', { name: /Abono parcial \(hasta \$\s?70\.000\)/ })).not.toBeChecked();
    expect(within(dialog).getByRole('button', { name: /Enviar pago de \$\s?100\.000/ })).toBeInTheDocument();
  });

  it('sin comprobante no envía: muestra el error y lleva el foco al campo', () => {
    const { dialog, onSubmit } = renderDialog();
    const archivo = within(dialog).getByLabelText(/Comprobante de pago/);
    expect(archivo).toHaveAttribute('aria-invalid', 'false');

    fireEvent.click(within(dialog).getByRole('button', { name: /Enviar pago/ }));

    expect(onSubmit).not.toHaveBeenCalled();
    expect(archivo).toHaveFocus();
    expect(archivo).toHaveAttribute('aria-invalid', 'true');
    expect(archivo).toHaveAccessibleDescription(/Error: Adjunta el comprobante del pago/);
  });

  it('la mensualidad envía el valor de la cuota que calcula el servidor', async () => {
    const { dialog, onSubmit, onClose } = renderDialog();
    const file = attachReceipt(dialog);

    fireEvent.click(within(dialog).getByRole('button', { name: /Enviar pago de/ }));

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith({
        membresiaId: 1,
        tipoPago: 'MENSUALIDAD_TOTAL',
        montoCOP: 100000,
        archivo: file,
      });
    });
    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(dialog).not.toHaveAttribute('open');
  });

  it('el error del abono sale al dejar el campo, no mientras se escribe, y se quita al corregirlo', () => {
    const { dialog } = renderDialog();
    const monto = chooseAbono(dialog);
    expect(monto).toHaveAttribute('aria-invalid', 'false');
    expect(monto).toHaveAccessibleDescription(/Entre \$\s?1\.000 y \$\s?70\.000/);

    fireEvent.change(monto, { target: { value: '80000' } });
    expect(within(dialog).queryByText(/no puede superar/)).not.toBeInTheDocument();

    fireEvent.blur(monto);
    expect(monto).toHaveAttribute('aria-invalid', 'true');
    expect(monto).toHaveAccessibleDescription(/Error: El abono no puede superar lo que falta de la cuota: \$\s?70\.000/);

    // Con puntos de miles también vale
    fireEvent.change(monto, { target: { value: '70.000' } });
    expect(monto).toHaveAttribute('aria-invalid', 'false');
    expect(within(dialog).queryByText(/no puede superar/)).not.toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: /Enviar abono de \$\s?70\.000/ })).toBeInTheDocument();
  });

  it('envía el abono con su comprobante y se cierra cuando el servidor lo acepta', async () => {
    const { dialog, onSubmit, onClose } = renderDialog();
    const monto = chooseAbono(dialog);
    fireEvent.change(monto, { target: { value: '25.000' } });
    const file = attachReceipt(dialog);

    fireEvent.click(within(dialog).getByRole('button', { name: /Enviar abono de \$\s?25\.000/ }));

    await waitFor(() => {
      expect(onSubmit).toHaveBeenCalledWith({
        membresiaId: 1,
        tipoPago: 'ABONO_PARCIAL',
        montoCOP: 25000,
        archivo: file,
      });
    });
    await waitFor(() => expect(onClose).toHaveBeenCalled());
  });

  it('un abono inválido no se envía y el foco vuelve al valor', () => {
    const { dialog, onSubmit } = renderDialog();
    const monto = chooseAbono(dialog);
    fireEvent.change(monto, { target: { value: '500' } });
    attachReceipt(dialog);

    fireEvent.click(within(dialog).getByRole('button', { name: 'Enviar abono' }));

    expect(onSubmit).not.toHaveBeenCalled();
    expect(monto).toHaveFocus();
    expect(monto).toHaveAccessibleDescription(/Error: El abono mínimo es de \$\s?1\.000/);
  });

  it('muestra el motivo del rechazo del servidor sin cerrarse', async () => {
    const motivo = 'El abono parcial (50.000 COP) supera el saldo pendiente de la cuota (30.000 COP).';
    const { dialog, onClose } = renderDialog({}, vi.fn().mockResolvedValue(motivo));
    const monto = chooseAbono(dialog);
    fireEvent.change(monto, { target: { value: '50000' } });
    attachReceipt(dialog);

    fireEvent.click(within(dialog).getByRole('button', { name: /Enviar abono de/ }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(motivo);
    expect(dialog).toHaveAttribute('open');
    expect(onClose).not.toHaveBeenCalled();
  });

  it('no ofrece el abono cuando la cuota ya quedó cubierta', () => {
    const { dialog } = renderDialog({ saldoCuotaCOP: 0 });
    const abono = within(dialog).getByRole('radio', { name: /Abono parcial/ });
    expect(abono).toBeDisabled();
    expect(abono).toHaveAccessibleDescription(/la cuota ya quedó cubierta con abonos aprobados\./);
  });

  it('explica por qué no se puede abonar un saldo menor que el mínimo', () => {
    const { dialog } = renderDialog({ saldoCuotaCOP: 800 });
    const abono = within(dialog).getByRole('radio', { name: /Abono parcial/ });
    expect(abono).toBeDisabled();
    expect(abono).toHaveAccessibleDescription(/es menor que el abono mínimo/);
  });

  it('rechaza al elegirlo un archivo que no es JPG, PNG ni PDF', () => {
    const { dialog } = renderDialog();
    const archivo = within(dialog).getByLabelText(/Comprobante de pago/);

    fireEvent.change(archivo, {
      target: { files: [new File(['MZ'], 'programa.exe', { type: 'application/x-msdownload' })] },
    });

    expect(archivo).toHaveAttribute('aria-invalid', 'true');
    expect(archivo).toHaveAccessibleDescription(/Error: Formato '\.exe' no permitido/);
  });

  it('Cancelar cierra el diálogo sin enviar nada', () => {
    const { dialog, onSubmit, onClose } = renderDialog();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancelar' }));

    expect(onClose).toHaveBeenCalled();
    expect(onSubmit).not.toHaveBeenCalled();
    expect(dialog).not.toHaveAttribute('open');
  });
});
