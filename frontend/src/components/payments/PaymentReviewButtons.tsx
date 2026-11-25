import { useId } from 'react';
import type { Payment } from '../../models';

interface PaymentReviewButtonsProps {
  payment: Payment;
  saving: boolean;
  onApprove: (pagoId: number) => void;
  onReject: (payment: Payment) => void;
}

/**
 * Revisión de un pago pendiente. Sin comprobante no se aprueba (HU-CONT-02 CA-01): el botón sigue recibiendo el foco para
 * que el lector de pantalla diga por qué.
 */
export default function PaymentReviewButtons({ payment, saving, onApprove, onReject }: PaymentReviewButtonsProps) {
  const reasonId = useId();
  const canApprove = payment.tieneComprobante;

  return (
    <>
      {!canApprove && (
        <span id={reasonId} className="text-[11px] text-slate-400">
          Sin comprobante: no se puede aprobar
        </span>
      )}
      <button
        type="button"
        aria-label={`Aprobar pago #${payment.id} de ${payment.nombreUsuario}`}
        aria-disabled={!canApprove}
        aria-describedby={canApprove ? undefined : reasonId}
        disabled={saving}
        onClick={() => canApprove && onApprove(payment.id)}
        className="px-3 py-1 bg-emerald-600 hover:bg-emerald-500 aria-disabled:opacity-50 aria-disabled:cursor-not-allowed text-white rounded-lg text-xs font-semibold transition-colors"
      >
        Aprobar
      </button>
      <button
        type="button"
        aria-label={`Rechazar pago #${payment.id} de ${payment.nombreUsuario}`}
        onClick={() => onReject(payment)}
        className="px-3 py-1 bg-rose-600 hover:bg-rose-500 text-white rounded-lg text-xs font-semibold transition-colors"
      >
        Rechazar
      </button>
    </>
  );
}
