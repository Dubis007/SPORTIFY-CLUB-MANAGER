import { useState, useEffect, useCallback } from 'react';
import { paymentService, PaymentOptionsDto, ReceiptFile } from '../services/api/paymentService';
import { profileService } from '../services/profile/profileService';
import { Payment, PaymentSummary } from '../models';
import { serverReason } from '../utils/apiError';
import { CHANGE_PASSWORD_FAILED, PasswordChange } from '../utils/password';

const DEFAULT_PAGE_SIZE = 10;

export const useAccountantViewModel = () => {
  const [payments, setPayments] = useState<Payment[]>([]);
  const [summary, setSummary] = useState<PaymentSummary>({ pendientes: 0, totalAprobadoCOP: 0 });
  const [options, setOptions] = useState<PaymentOptionsDto>({ members: [], memberships: [] });
  const [profile, setProfile] = useState<any>(null);

  const [page, setPage] = useState<number>(1);
  const [pageSize, setPageSize] = useState<number>(DEFAULT_PAGE_SIZE);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [totalPages, setTotalPages] = useState<number>(0);

  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const fetchPayments = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await paymentService.getAll(page, pageSize);
      setPayments(result.items);
      setTotalCount(result.totalCount);
      setTotalPages(result.totalPages);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener pagos');
    } finally {
      setLoading(false);
    }
  }, [page, pageSize]);

  const fetchSummary = useCallback(async () => {
    try {
      setSummary(await paymentService.getSummary());
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener el resumen de pagos');
    }
  }, []);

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
  }, []);

  /** Devuelve el pago ya aprobado (trae lo que sobró como saldo a favor), o null si el servidor lo rechazó. */
  const approvePayment = async (id: number): Promise<Payment | null> => {
    try {
      const updated = await paymentService.approve(id);
      setPayments(prev => prev.map(p => p.id === id ? updated : p));
      fetchSummary();
      return updated;
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al aprobar pago');
      return null;
    }
  };

  const rejectPayment = async (id: number, comentario: string) => {
    try {
      const updated = await paymentService.reject(id, { comentarioRechazo: comentario });
      setPayments(prev => prev.map(p => p.id === id ? updated : p));
      fetchSummary();
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al rechazar pago');
      return false;
    }
  };

  const registerManualPayment = async (data: {
    usuarioId: number;
    membresiaId?: number;
    competenciaId?: number;
    tipoPago?: string;
    descripcionConcepto?: string;
    montoCOP: number;
  }): Promise<Payment | null> => {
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
  };

  const changePageSize = (size: number) => {
    setPageSize(size);
    setPage(1);
  };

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

  useEffect(() => {
    fetchPayments();
  }, [fetchPayments]);

  return {
    payments,
    summary,
    profile,
    options,
    loading,
    error,
    page,
    pageSize,
    totalCount,
    totalPages,
    setPage,
    changePageSize,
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
