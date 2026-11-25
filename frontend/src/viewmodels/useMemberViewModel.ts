import { useState, useEffect } from 'react';
import { memberService, MemberPaymentsData } from '../services/members/memberService';
import { paymentService, MemberPaymentReport, ReceiptFile } from '../services/api/paymentService';
import { OverduePortfolioItem } from '../models';
import { serverReason } from '../utils/apiError';
import { CHANGE_PASSWORD_FAILED, PasswordChange } from '../utils/password';

export const BALANCE_ERROR_MESSAGE = 'No fue posible consultar tu saldo pendiente.';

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

  /** Sin volver a mostrar el portal en carga, que después de cada acción perdía la posición y el foco. */
  const refresh = async () => {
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
    }
  };

  /** Devuelve null si el servidor aceptó la acción o el motivo del rechazo. Recarga en ambos casos: si falló porque ya se
   *  había hecho en otro dispositivo, la pantalla queda al día. */
  const runAndRefresh = async (action: () => Promise<unknown>, fallback: string): Promise<string | null> => {
    let reason: string | null = null;
    try {
      await action();
    } catch (err: unknown) {
      reason = serverReason(err) ?? fallback;
    }
    await refresh();
    return reason;
  };

  /** Devuelve null si el servidor la cambió o el motivo del rechazo, que se muestra en el mismo formulario. */
  const changePassword = async (data: PasswordChange): Promise<string | null> => {
    try {
      await memberService.changePassword(data);
      return null;
    } catch (err: unknown) {
      return serverReason(err) ?? CHANGE_PASSWORD_FAILED;
    }
  };

  const updateBirthDate = (fechaNacimiento: string | null) =>
    runAndRefresh(
      () => memberService.updateBirthDate(fechaNacimiento),
      'No se pudo actualizar la fecha de nacimiento. Revisa tu conexión e intenta de nuevo.'
    );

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
  const respondToInvitation = (inscripcionId: number, accept: boolean) =>
    runAndRefresh(
      () => (accept ? memberService.acceptInvitation(inscripcionId) : memberService.declineInvitation(inscripcionId)),
      'No se pudo registrar tu respuesta. Revisa tu conexión e intenta de nuevo.'
    );

  // Baja voluntaria: solo se informa éxito cuando el servidor confirmó el cambio de estado.
  const cancelMembership = (membresiaId: number) =>
    runAndRefresh(
      () => memberService.cancelMembership(membresiaId),
      'No se pudo cancelar la membresía. Revisa tu conexión e intenta de nuevo.'
    );

  useEffect(() => {
    refresh().finally(() => setLoading(false));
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
    refresh
  };
};
