import { useState, useEffect, useCallback } from 'react';
import { paymentService, PaymentOptionsDto, ReceiptFile } from '../services/api/paymentService';
import { profileService } from '../services/profile/profileService';
import { Payment, PaymentSummary } from '../models';
import { serverReason } from '../utils/apiError';
import { CHANGE_PASSWORD_FAILED, PasswordChange } from '../utils/password';
import { usePaymentList } from './usePaymentList';

export const useAccountantViewModel = () => {
  const list = usePaymentList();
  const { page, setPage, setError, fetchPayments, replacePayment, runOnce } = list;
  const [summary, setSummary] = useState<PaymentSummary>({ pendientes: 0, totalAprobadoCOP: 0, totalPendienteCOP: 0 });
  const [options, setOptions] = useState<PaymentOptionsDto>({ members: [], memberships: [] });
  const [profile, setProfile] = useState<any>(null);

  const fetchSummary = useCallback(async () => {
    try {
      setSummary(await paymentService.getSummary());
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener el resumen de pagos');
    }
  }, [setError]);

  const fetchInitialData = useCallback(async () => {
    try {
      const [profData, optData] = await Promise.all([
        profileService.getProfile(),
        paymentService.getOptions()
      ]);
      setProfile(profData);
      setOptions(optData);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener datos');
    }
  }, [setError]);

  /** Devuelve el pago ya aprobado (trae lo que sobró como saldo a favor), o null si el servidor lo rechazó. */
  const approvePayment = (id: number): Promise<Payment | null> =>
    runOnce(async () => {
      try {
        setError(null);
        const updated = await paymentService.approve(id);
        replacePayment(updated);
        fetchSummary();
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
        fetchSummary();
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
        if (page === 1) fetchPayments();
        else setPage(1);
        fetchSummary();
        return created;
      } catch (err: any) {
        setError(err.response?.data?.message || 'Error al registrar pago');
        return null;
      }
    });

  const downloadReport = async () => {
    try {
      await paymentService.downloadPaymentsReport();
    } catch {
      setError('Error al generar el reporte PDF');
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

  // El comprobante se descarga con la sesión del usuario; no existe una URL pública del archivo.
  const getReceiptPreview = async (pagoId: number): Promise<ReceiptFile | null> => {
    try {
      return await paymentService.getReceiptFile(pagoId);
    } catch {
      return null;
    }
  };

  const downloadAttachment = async (pagoId: number): Promise<boolean> => {
    try {
      await paymentService.downloadReceiptAttachment(pagoId);
      return true;
    } catch {
      return false;
    }
  };

  /** Devuelve null si el servidor la cambió o el motivo del rechazo, que se muestra en el mismo formulario. */
  const changePassword = async (data: PasswordChange): Promise<string | null> => {
    try {
      await profileService.changePassword(data);
      return null;
    } catch (err: unknown) {
      return serverReason(err) ?? CHANGE_PASSWORD_FAILED;
    }
  };

  useEffect(() => {
    fetchInitialData();
    fetchSummary();
  }, [fetchInitialData, fetchSummary]);

  return {
    ...list,
    summary,
    profile,
    options,
    approvePayment,
    rejectPayment,
    registerManualPayment,
    downloadReport,
    getVoucherPreviewUrl,
    getReceiptPreview,
    downloadAttachment,
    changePassword,
    refresh: () => {
      fetchInitialData();
      fetchSummary();
      fetchPayments();
    }
  };
};
