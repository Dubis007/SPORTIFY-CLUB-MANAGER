import { useState, useEffect, useCallback } from 'react';
import {
  membershipService,
  MembershipDto,
  MembershipDeleteCheckDto,
  PlanMembresiaDto,
  CreateMembershipDto,
} from '../services/api/membershipService';

export const useMembershipsViewModel = () => {
  const [memberships, setMemberships] = useState<MembershipDto[]>([]);
  const [plans, setPlans] = useState<PlanMembresiaDto[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);

  const fetchMemberships = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await membershipService.getAllMemberships();
      setMemberships(data);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener membresías');
    } finally {
      setLoading(false);
    }
  }, []);

  const fetchPlans = useCallback(async () => {
    try {
      const data = await membershipService.getPlans();
      setPlans(data);
    } catch (err: any) {
      console.error('Error fetching plans:', err);
    }
  }, []);

  /** Devuelve el motivo del fallo, para mostrarlo junto al formulario, o null si se guardó. */
  const createMembership = async (data: CreateMembershipDto): Promise<string | null> => {
    try {
      const newMembership = await membershipService.createMembership(data);
      setMemberships(prev => [newMembership, ...prev]);
      return null;
    } catch (err: any) {
      return err.response?.data?.message || 'Error al crear membresía';
    }
  };

  /** Devuelve el motivo del fallo, para mostrarlo junto al estado que se quiso guardar, o null si se guardó. */
  const updateStatus = async (id: number, estado: string): Promise<string | null> => {
    try {
      const updated = await membershipService.updateMembershipStatus(id, estado);
      setMemberships(prev => prev.map(m => m.id === id ? updated : m));
      return null;
    } catch (err: any) {
      return err.response?.data?.message || 'Error al actualizar estado de la membresía';
    }
  };

  const checkDeleteMembership = async (id: number): Promise<MembershipDeleteCheckDto | null> => {
    if (typeof membershipService.getDeleteCheck !== 'function') return null;
    try {
      const check = await membershipService.getDeleteCheck(id);
      if (!check.puedeEliminarse) {
        setMemberships((prev) =>
          prev.map((m) =>
            m.id === id
              ? {
                  ...m,
                  puedeEliminarse: false,
                  montoPendienteCOP: check.montoPendienteCOP,
                  pagosEnRevision: check.pagosEnRevision,
                  motivoNoEliminable: check.motivo ?? m.motivoNoEliminable,
                }
              : m
          )
        );
      }
      return check;
    } catch (err: any) {
      setError(err.response?.data?.message || 'No fue posible verificar si la membresía está al día');
      return null;
    }
  };

  const deleteMembershipHard = async (id: number) => {
    try {
      setError(null);
      await membershipService.deleteMembershipHard(id);
      setMemberships(prev => prev.filter(m => m.id !== id));
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'No fue posible eliminar físicamente la membresía');
      return false;
    }
  };

  useEffect(() => {
    fetchMemberships();
    fetchPlans();
  }, [fetchMemberships, fetchPlans]);

  return {
    memberships,
    plans,
    loading,
    error,
    fetchMemberships,
    createMembership,
    updateStatus,
    checkDeleteMembership,
    deleteMembershipHard,
  };
};
