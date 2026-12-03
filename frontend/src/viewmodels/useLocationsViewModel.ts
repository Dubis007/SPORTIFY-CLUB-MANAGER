import { useState, useEffect, useCallback } from 'react';
import {
  locationService,
  type LocationDto,
  type LocationStatusResultDto,
} from '../services/api/locationService';
import { serverReason } from '../utils/apiError';

export const useLocationsViewModel = () => {
  const [locations, setLocations] = useState<LocationDto[]>([]);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);

  const fetchLocations = useCallback(async () => {
    setLoading(true);
    try {
      const data = await locationService.getAll();
      setLocations(data);
      setError(null);
    } catch (err) {
      setError(serverReason(err) ?? 'Error al cargar sedes');
    } finally {
      setLoading(false);
    }
  }, []);

  const createLocation = async (data: any) => {
    try {
      setFormError(null);
      await locationService.create(data);
      fetchLocations();
      return true;
    } catch (err) {
      setFormError(serverReason(err) ?? 'Error al crear sede');
      return false;
    }
  };

  const updateLocation = async (id: number, data: any) => {
    try {
      setFormError(null);
      await locationService.update(id, data);
      fetchLocations();
      return true;
    } catch (err) {
      setFormError(serverReason(err) ?? 'Error al actualizar sede');
      return false;
    }
  };

  const setLocationStatus = async (
    id: number,
    activo: boolean
  ): Promise<LocationStatusResultDto | true | false> => {
    try {
      const result = await locationService.setStatus(id, activo);
      fetchLocations();
      return result ?? true;
    } catch (err) {
      setError(serverReason(err) ?? 'Error al cambiar el estado de la sede');
      return false;
    }
  };

  const deleteLocation = async (id: number) => {
    try {
      await locationService.delete(id);
      fetchLocations();
      return true;
    } catch (err) {
      setError(serverReason(err) ?? 'Error al eliminar sede');
      return false;
    }
  };

  const downloadReport = async () => {
    try {
      await locationService.downloadReport();
    } catch {
      setError('Error al descargar el reporte');
    }
  };

  useEffect(() => {
    fetchLocations();
  }, [fetchLocations]);

  return {
    locations,
    loading,
    error,
    formError,
    clearFormError: () => setFormError(null),
    createLocation,
    updateLocation,
    setLocationStatus,
    deleteLocation,
    downloadReport
  };
};
