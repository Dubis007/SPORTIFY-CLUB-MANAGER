import { useState, useEffect } from 'react';
import { memberService, MemberPaymentsData } from '../services/members/memberService';
import { paymentService, MemberPaymentReport, ReceiptFile } from '../services/api/paymentService';
import { OverduePortfolioItem } from '../models';

export const BALANCE_ERROR_MESSAGE = 'No fue posible consultar tu saldo pendiente.';

/** Error de apiClient: el cuerpo llega normalizado y el motivo queda en `message`. */
type ApiFailure = { response?: { data?: { message?: unknown } } };

const serverReason = (err: unknown): string | null => {
  const message = (err as ApiFailure | null | undefined)?.response?.data?.message;
  return typeof message === 'string' && message.trim() ? message : null;
};

/**
 * Estado de cuenta del socio: la cartera en mora filtrada por el servidor a quien inició sesión, con el detalle de
 * cada membresía. Si la consulta falla el resto del portal sigue funcionando; solo los pagos quedan sin ofrecer.
 */
const loadBalance = async (): Promise<{ item: OverduePortfolioItem | null; failed: boolean }> => {
  try {
    const items = await paymentService.getOverduePortfolio();
    return { item: items?.[0] ?? null, failed: false };
  } catch {
    return { item: null, failed: true };
  }
};

export const useMemberViewModel = () => {
  const [profile, setProfile] = useState<any>(null);
  const [paymentsData, setPaymentsData] = useState<MemberPaymentsData>({ memberships: [], payments: [] });
  const [activitiesData, setActivitiesData] = useState<any>({ UpcomingTrainings: [], Attendances: [], Competitions: [] });
  const [balance, setBalance] = useState<OverduePortfolioItem | null>(null);
  const [balanceError, setBalanceError] = useState<string | null>(null);
  const [loading, setLoading] = useState<boolean>(true);
  const [uploading, setUploading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const applyBalance = (result: { item: OverduePortfolioItem | null; failed: boolean }) => {
    setBalance(result.item);
    setBalanceError(result.failed ? BALANCE_ERROR_MESSAGE : null);
  };

  const fetchAllData = async () => {
    setLoading(true);
    setError(null);
    try {
      const [prof, pay, act, saldo] = await Promise.all([
        memberService.getProfile(),
        memberService.getPayments(),
        memberService.getActivities(),
        loadBalance()
      ]);
      setProfile(prof);
      setPaymentsData(pay);
      setActivitiesData(act);
      applyBalance(saldo);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al cargar datos del miembro.');
    } finally {
      setLoading(false);
    }
  };

  const changePassword = async (data: any) => {
    try {
      await memberService.changePassword(data);
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al cambiar contraseña.');
      return false;
    }
  };

  const updateBirthDate = async (fechaNacimiento: string | null) => {
    try {
      await memberService.updateBirthDate(fechaNacimiento);
      await fetchAllData();
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'No se pudo actualizar la fecha de nacimiento.');
      return false;
    }
  };

  // Después de un pago cambian el historial y el saldo; se recargan sin volver a mostrar todo el portal en carga
  const refreshPayments = async () => {
    const [pay, saldo] = await Promise.all([memberService.getPayments(), loadBalance()]);
    setPaymentsData(pay);
    applyBalance(saldo);
  };

  const refreshBalance = async () => applyBalance(await loadBalance());

  /**
   * Reporta la mensualidad completa o un abono con su comprobante. Devuelve null si el servidor lo aceptó o el motivo
   * del rechazo, que el formulario muestra sin cerrarse (el aviso general de la página queda detrás del diálogo).
   */
  const reportPayment = async (report: MemberPaymentReport): Promise<string | null> => {
    // Sigue en envío hasta recargar el historial: el diálogo se cierra al final y antes no se puede volver a enviar
    setUploading(true);
    try {
      try {
        await paymentService.reportWithReceipt(report);
      } catch (err: unknown) {
        const motivo = serverReason(err);
        if (motivo) return motivo;
        // reportWithReceipt valida el archivo antes de enviarlo y lanza un Error con el motivo
        if (err instanceof Error && !('isAxiosError' in err) && !('response' in err)) return err.message;
        return 'No fue posible enviar el pago. Revisa tu conexión e intenta de nuevo.';
      }

      try {
        await refreshPayments();
      } catch {
        // El pago ya quedó registrado: se avisa para que no lo reporte dos veces creyendo que no llegó
        setError('Tu pago quedó registrado, pero no se pudo actualizar el historial. Recarga la página para verlo.');
      }
      return null;
    } finally {
      setUploading(false);
    }
  };

  // El deportista vuelve a ver el comprobante que envió. El backend solo entrega los de sus propios pagos.
  const getReceiptPreview = async (pagoId: number): Promise<ReceiptFile | null> => {
    try {
      return await paymentService.getReceiptFile(pagoId);
    } catch {
      return null;
    }
  };

  // Convocatoria a torneo: el personal convoca y el deportista decide. Aceptar la confirma; rechazar la cancela.
  const respondToInvitation = async (inscripcionId: number, accept: boolean) => {
    setError(null);
    try {
      if (accept) {
        await memberService.acceptInvitation(inscripcionId);
      } else {
        await memberService.declineInvitation(inscripcionId);
      }
      await fetchAllData();
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'No se pudo registrar tu respuesta a la convocatoria.');
      return false;
    }
  };

  // Baja voluntaria: solo se informa éxito cuando el servidor confirmó el cambio de estado.
  const cancelMembership = async (membresiaId: number) => {
    setError(null);
    try {
      await memberService.cancelMembership(membresiaId);
      await fetchAllData();
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'No se pudo cancelar la membresía. Intenta de nuevo.');
      return false;
    }
  };

  useEffect(() => {
    fetchAllData();
  }, []);

  return {
    profile,
    paymentsData,
    activitiesData,
    balance,
    balanceError,
    loading,
    uploading,
    error,
    changePassword,
    updateBirthDate,
    reportPayment,
    refreshBalance,
    getReceiptPreview,
    respondToInvitation,
    cancelMembership,
    refresh: fetchAllData
  };
};
