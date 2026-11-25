import { apiClient } from './apiClient';
import { MemberCredit } from '../../models';

/** Saldo a favor. El deportista consulta el suyo; administración y contabilidad lo consultan y lo aplican. */
export const memberCreditService = {
  get: async (usuarioId: number): Promise<MemberCredit> => {
    const response = await apiClient.get<MemberCredit>(`/api/payments/credit/${usuarioId}`);
    return response.data;
  },

  /** Aplica el saldo a la cuota más antigua sin pagar, hasta lo que falte de ella. */
  apply: async (usuarioId: number): Promise<MemberCredit> => {
    const response = await apiClient.post<MemberCredit>(`/api/payments/credit/${usuarioId}/apply`);
    return response.data;
  },
};
