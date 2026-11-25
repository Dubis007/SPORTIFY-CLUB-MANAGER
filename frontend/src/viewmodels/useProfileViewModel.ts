import { useState, useEffect, useCallback } from 'react';
import { profileService } from '../services/profile/profileService';
import { serverReason } from '../utils/apiError';
import { CHANGE_PASSWORD_FAILED, PasswordChange } from '../utils/password';

export const useProfileViewModel = () => {
  const [profile, setProfile] = useState<any>(null);
  const [loading, setLoading] = useState<boolean>(true);
  const [error, setError] = useState<string | null>(null);

  const fetchProfile = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await profileService.getProfile();
      setProfile(data);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al obtener perfil');
    } finally {
      setLoading(false);
    }
  }, []);

  /** Devuelve null si el servidor la cambió o el motivo del rechazo, que se muestra en el mismo formulario. */
  const changePassword = async (data: PasswordChange): Promise<string | null> => {
    try {
      await profileService.changePassword(data);
      return null;
    } catch (err: unknown) {
      return serverReason(err) ?? CHANGE_PASSWORD_FAILED;
    }
  };

  const updateBirthDate = async (fechaNacimiento: string | null) => {
    try {
      setError(null);
      await profileService.updateBirthDate(fechaNacimiento);
      await fetchProfile();
      return true;
    } catch (err: any) {
      setError(err.response?.data?.message || 'Error al guardar fecha de nacimiento.');
      return false;
    }
  };

  useEffect(() => {
    fetchProfile();
  }, [fetchProfile]);

  return {
    profile,
    loading,
    error,
    changePassword,
    updateBirthDate,
    refresh: fetchProfile,
  };
};
