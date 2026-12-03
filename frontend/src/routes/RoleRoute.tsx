import React from 'react';
import { Navigate, Outlet } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { ROLE_HOME_ROUTES, UserRole } from '../models';
import { readSupportClub } from '../utils/supportClubStore';

interface RoleRouteProps {
  roles: (UserRole | string)[];
}

export const RoleRoute: React.FC<RoleRouteProps> = ({ roles }) => {
  const { user, isAuthenticated } = useAuth();

  if (!isAuthenticated || !user) {
    return <Navigate to="/login" replace />;
  }

  const normalizedUserRole = String(user.rol ?? '').toUpperCase();
  const normalizedAllowedRoles = roles.map((r) => String(r).toUpperCase());

  if (!normalizedAllowedRoles.includes(normalizedUserRole)) {
    const safeHome =
      ROLE_HOME_ROUTES[normalizedUserRole as UserRole] ??
      ROLE_HOME_ROUTES[UserRole.MIEMBRO];
    return <Navigate to={safeHome} replace />;
  }

  return <Outlet />;
};

/**
 * Guard exclusivo para la consola SaaS global de SUPERADMIN.
 */
export const SuperAdminRouteGuard: React.FC = () => (
  <RoleRoute roles={[UserRole.SUPERADMIN]} />
);

/**
 * Guard específico para proteger el panel administrativo frente a usuarios normales.
 * Permite SUPERADMIN únicamente cuando ha activado el Modo Soporte Operativo sobre un club concreto.
 */
export const AdminRouteGuard: React.FC = () => {
  const { user, isAuthenticated } = useAuth();

  if (!isAuthenticated || !user) {
    return <Navigate to="/login" replace />;
  }

  const role = String(user.rol ?? '').toUpperCase();
  if (role === UserRole.SUPERADMIN) {
    if (!readSupportClub()) {
      return <Navigate to="/superadmin" replace />;
    }
    return <Outlet />;
  }

  return <RoleRoute roles={[UserRole.ADMIN, 'Admin']} />;
};
