import { useState, useEffect, useCallback } from 'react';
import { planService, PlanDto } from '../services/api/planService';
import { serverReason } from '../utils/apiError';

export const usePlansViewModel = () => {
  const [plans, setPlans] = useState<PlanDto[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);

  const fetchPlans = useCallback(async () => {
    setLoading(true);
    try {
      const data = await planService.getAll();
      setPlans(data);
      setError(null);
    } catch (err) {
      setError(serverReason(err) ?? 'Error al cargar planes');
    } finally {
      setLoading(false);
    }
  }, []);

  const createPlan = async (data: any) => {
    try {
      setFormError(null);
      await planService.create(data);
      fetchPlans();
      return true;
    } catch (err) {
      setFormError(serverReason(err) ?? 'Error al crear plan');
      return false;
    }
  };

  const updatePlan = async (id: number, data: any) => {
    try {
      setFormError(null);
      await planService.update(id, data);
      fetchPlans();
      return true;
    } catch (err) {
      setFormError(serverReason(err) ?? 'Error al actualizar plan');
      return false;
    }
  };

  const setPlanStatus = async (id: number, activo: boolean) => {
    try {
      await planService.setStatus(id, activo);
      fetchPlans();
      return true;
    } catch (err) {
      setError(serverReason(err) ?? 'Error al cambiar el estado del plan');
      return false;
    }
  };

  const deletePlan = async (id: number) => {
    try {
      await planService.delete(id);
      fetchPlans();
      return true;
    } catch (err) {
      setError(serverReason(err) ?? 'Error al eliminar plan');
      return false;
    }
  };

  useEffect(() => {
    fetchPlans();
  }, [fetchPlans]);

  return {
    plans,
    loading,
    error,
    formError,
    clearFormError: () => setFormError(null),
    createPlan,
    updatePlan,
    setPlanStatus,
    deletePlan
  };
};
