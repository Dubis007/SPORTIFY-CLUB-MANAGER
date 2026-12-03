import type {
  ClubAdminAccount,
  ClubCascadeStatusResult,
  ClubLicenseSummary,
  CreateClubAdminInput,
  CreateClubInput,
  AuditLogItem,
  LicensePayment,
  RegisterLicensePaymentInput,
  SetClubAdminStatusInput,
  SetClubCascadeStatusInput,
  SuperAdminPlatformOverview,
  UpdateClubLicenseInput,
} from '../../models';
import type { LocationDto } from './locationService';
import type { PlanDto } from './planService';
import { apiClient } from './apiClient';

export interface ClubDetailedInspection {
  club: ClubLicenseSummary;
  sedes: LocationDto[];
  planesMembresia: PlanDto[];
  membresiasActivas: number;
  membresiasPendientes: number;
  membresiasSuspendidas: number;
  pagosPendientesRevision: number;
  entrenamientosActivos: number;
  competenciasActivas: number;
  historialPagosLicencia: LicensePayment[];
  bitacoraReciente: AuditLogItem[];
}

export const superAdminService = {
  async getOverview(): Promise<SuperAdminPlatformOverview> {
    const res = await apiClient.get<SuperAdminPlatformOverview>('/api/superadmin/overview');
    return res.data;
  },

  async getClubInspection(clubId: number): Promise<ClubDetailedInspection> {
    const res = await apiClient.get<ClubDetailedInspection>(`/api/superadmin/clubs/${clubId}`);
    return res.data;
  },

  async createClub(payload: CreateClubInput): Promise<ClubLicenseSummary> {
    const res = await apiClient.post<ClubLicenseSummary>('/api/superadmin/clubs', payload);
    return res.data;
  },

  async updateClub(clubId: number, payload: UpdateClubLicenseInput): Promise<ClubLicenseSummary> {
    const res = await apiClient.put<ClubLicenseSummary>(`/api/superadmin/clubs/${clubId}`, payload);
    return res.data;
  },

  async setClubCascadeStatus(
    clubId: number,
    payload: SetClubCascadeStatusInput
  ): Promise<ClubCascadeStatusResult> {
    const res = await apiClient.patch<ClubCascadeStatusResult>(
      `/api/superadmin/clubs/${clubId}/status`,
      payload
    );
    return res.data;
  },

  async createClubAdmin(clubId: number, payload: CreateClubAdminInput): Promise<ClubAdminAccount> {
    const res = await apiClient.post<ClubAdminAccount>(
      `/api/superadmin/clubs/${clubId}/admins`,
      payload
    );
    return res.data;
  },

  async setClubAdminStatus(
    clubId: number,
    adminId: number,
    payload: SetClubAdminStatusInput
  ): Promise<ClubAdminAccount> {
    const res = await apiClient.patch<ClubAdminAccount>(
      `/api/superadmin/clubs/${clubId}/admins/${adminId}/status`,
      payload
    );
    return res.data;
  },

  async resetClubAdminPassword(
    clubId: number,
    adminId: number,
    nuevaContrasena: string
  ): Promise<void> {
    await apiClient.post(`/api/superadmin/clubs/${clubId}/admins/${adminId}/reset-password`, {
      nuevaContrasena,
    });
  },

  async getLicensePayments(clubId?: number): Promise<LicensePayment[]> {
    const res = await apiClient.get<LicensePayment[]>('/api/superadmin/license-payments', {
      params: clubId ? { clubId } : undefined,
    });
    return res.data;
  },

  async registerLicensePayment(
    clubId: number,
    payload: RegisterLicensePaymentInput
  ): Promise<LicensePayment> {
    const res = await apiClient.post<LicensePayment>(
      `/api/superadmin/clubs/${clubId}/license-payments`,
      payload
    );
    return res.data;
  },
};
