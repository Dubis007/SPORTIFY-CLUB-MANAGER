import { useState, useEffect, useCallback } from 'react';
import { paymentService, PaymentFilters, PaymentOptionsDto, ReceiptFile } from '../services/api/paymentService';
import { Payment, PaymentSummary } from '../models';
import { usePaymentList } from './usePaymentList';

export const useAdminPaymentsViewModel = (initialFilters?: PaymentFilters) => {
  const list = usePaymentList(initialFilters);
  const { page, setPage, setError, fetchPayments, replacePayment, runOnce } = list;
  const [summary, setSummary] = useState<PaymentSummary>({ pendientes: 0, totalAprobadoCOP: 0, totalPendienteCOP: 0 });
  const [options, setOptions] = useState<PaymentOptionsDto>({ members: [], memberships: [] });

  const fetchSummary = useCallback(async () => {
    try {
      setSummary(await paymentService.getSummary());
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener el resumen de pagos');
    }
  }, [setError]);

  const fetchOptions = useCallback(async () => {
    try {
      const optData = await paymentService.getOptions();
      setOptions(optData);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener opciones de pago');
    }
  }, [setError]);

  /** Devuelve el pago ya aprobado (trae lo que sobró como saldo a favor), o null si el servidor lo rechazó. */
  const approvePayment = (id: number): Promise<Payment | null> =>
    runOnce(async () => {
      try {
        setError(null);
        const updated = await paymentService.approve(id);
        replacePayment(updated);
        await fetchSummary();
        return updated;
      } catch (err: any) {
        setError(err.response?.data?.message || 'Error al aprobar pago');
        return null;
      }
    });

  const rejectPayment = async (id: number, comentario: string): Promise<boolean> => {
    const rejected = await runOnce(async () => {
      try {
        const updated = await paymentService.reject(id, { comentarioRechazo: comentario });
        replacePayment(updated);
        await fetchSummary();
        return true;
      } catch (err: any) {
        setError(err.response?.data?.message || 'Error al rechazar pago');
        return false;
      }
    });
    return rejected ?? false;
  };

  const registerManualPayment = (data: {
    usuarioId: number;
    membresiaId?: number;
    competenciaId?: number;
    tipoPago?: string;
    descripcionConcepto?: string;
    montoCOP: number;
  }): Promise<Payment | null> =>
    runOnce(async () => {
      try {
        const created = await paymentService.registerManual(data);
        if (page === 1) await fetchPayments();
        else setPage(1);
        await fetchSummary();
        return created;
      } catch (err: any) {
        setError(err.response?.data?.message || 'Error al registrar pago');
        return null;
      }
    });

  const downloadAttachment = async (pagoId: number): Promise<boolean> => {
    try {
      await paymentService.downloadReceiptAttachment(pagoId);
      return true;
    } catch {
      return false;
    }
  };

  // El comprobante se descarga con la sesión del usuario; no existe una URL pública del archivo.
  const getReceiptPreview = async (pagoId: number): Promise<ReceiptFile | null> => {
    try {
      return await paymentService.getReceiptFile(pagoId);
    } catch {
      return null;
    }
  };

  const getVoucherPreviewUrl = async (pagoId: number): Promise<string | null> => {
    try {
      return await paymentService.getPaymentVoucherBlobUrl(pagoId);
    } catch {
      setError('Error al generar la colilla PDF oficial del pago');
      return null;
    }
  };

  const downloadReport = async (): Promise<boolean> => {
    try {
      await paymentService.downloadPaymentsReport();
      return true;
    } catch {
      setError('Error al generar el reporte PDF');
      return false;
    }
  };

  useEffect(() => {
    fetchOptions();
    fetchSummary();
  }, [fetchOptions, fetchSummary]);

  return {
    ...list,
    summary,
    options,
    approvePayment,
    rejectPayment,
    registerManualPayment,
    downloadAttachment,
    getReceiptPreview,
    getVoucherPreviewUrl,
    downloadReport,
    refresh: () => {
      fetchOptions();
      fetchSummary();
      fetchPayments();
    }
  };
};
