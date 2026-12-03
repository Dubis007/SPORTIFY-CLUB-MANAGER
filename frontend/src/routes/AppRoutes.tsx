import { Routes, Route, Navigate } from 'react-router-dom';
import LoginPage from '../pages/auth/LoginPage';
import { ProtectedRoute } from './ProtectedRoute';
import { AdminRouteGuard, RoleRoute, SuperAdminRouteGuard } from './RoleRoute';
import { useAuth } from '../context/AuthContext';
import { UserRole, ROLE_HOME_ROUTES } from '../models';
import AdminLayout from '../layouts/AdminLayout';
import SuperAdminLayout from '../layouts/SuperAdminLayout';
import SuperAdminPage from '../pages/superadmin/SuperAdminPage';
import CompetitionsPage from '../pages/admin/CompetitionsPage';
import TrainingsPage from '../pages/admin/TrainingsPage';
import RegistrationsPage from '../pages/admin/RegistrationsPage';
import EvaluationsPage from '../pages/admin/EvaluationsPage';
import DashboardPage from '../pages/admin/DashboardPage';
import UsersPage from '../pages/admin/UsersPage';
import MembershipsPage from '../pages/admin/MembershipsPage';
import LocationsPage from '../pages/admin/LocationsPage';
import PlansPage from '../pages/admin/PlansPage';
import AdminPaymentsPage from '../pages/admin/AdminPaymentsPage';
import AuditLogsPage from '../pages/admin/AuditLogsPage';
import CalendarPage from '../pages/common/CalendarPage';
import VirtualCarnetPage from '../pages/common/VirtualCarnetPage';
import PublicCarnetVerifyPage from '../pages/common/PublicCarnetVerifyPage';

import AccountantDashboard from '../pages/accountant/AccountantDashboard';
import AccountantLayout from '../layouts/AccountantLayout';

import CoachDashboard from '../pages/coach/CoachDashboard';
import CoachProfile from '../pages/coach/CoachProfile';
import CoachLayout from '../layouts/CoachLayout';

import MemberDashboard from '../pages/member/MemberDashboard';
import MemberLayout from '../layouts/MemberLayout';

import ForgotPasswordPage from '../pages/auth/ForgotPasswordPage';

export default function AppRoutes() {
  const { user, isAuthenticated } = useAuth();

  const getHomeRedirect = () => {
    if (!isAuthenticated || !user) return '/login';
    return ROLE_HOME_ROUTES[user.rol] ?? ROLE_HOME_ROUTES[UserRole.MIEMBRO];
  };

  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      {/* Verificación pública sin sesión al escanear el código QR del carnet */}
      <Route path="/carnet/verify/:qrToken" element={<PublicCarnetVerifyPage />} />
      <Route path="/" element={<Navigate to={getHomeRedirect()} replace />} />

      <Route element={<ProtectedRoute />}>
        {/* Consola SaaS Global de SuperAdmin */}
        <Route element={<SuperAdminRouteGuard />}>
          <Route element={<SuperAdminLayout />}>
            <Route path="/superadmin" element={<SuperAdminPage />} />
            <Route path="/superadmin/audit-logs" element={<AuditLogsPage />} />
          </Route>
        </Route>

        {/* Rutas Admin protegidas con AdminRouteGuard (también accesibles por SUPERADMIN en Modo Soporte) */}
        <Route element={<AdminRouteGuard />}>
          <Route element={<AdminLayout />}>
            <Route path="/admin/dashboard" element={<DashboardPage />} />
            <Route path="/admin/users" element={<UsersPage />} />
            <Route path="/admin/memberships" element={<MembershipsPage />} />
            <Route path="/admin/calendar" element={<CalendarPage />} />
            <Route path="/admin/competitions" element={<CompetitionsPage />} />
            <Route path="/admin/trainings" element={<TrainingsPage />} />
            <Route path="/admin/registrations" element={<RegistrationsPage />} />
            <Route path="/admin/evaluations" element={<EvaluationsPage />} />
            <Route path="/admin/locations" element={<LocationsPage />} />
            <Route path="/admin/plans" element={<PlansPage />} />
            <Route path="/admin/payments" element={<AdminPaymentsPage />} />
            <Route path="/admin/audit-logs" element={<AuditLogsPage />} />
            <Route path="/admin/carnet" element={<VirtualCarnetPage />} />
          </Route>
        </Route>

        {/* Rutas Contador */}
        <Route element={<RoleRoute roles={[UserRole.CONTADOR]} />}>
          <Route element={<AccountantLayout />}>
            <Route path="/accountant/dashboard" element={<AccountantDashboard />} />
          </Route>
        </Route>

        {/* Rutas Entrenador */}
        <Route element={<RoleRoute roles={[UserRole.ENTRENADOR]} />}>
          <Route element={<CoachLayout />}>
            <Route path="/coach/dashboard" element={<CoachDashboard />} />
            <Route path="/coach/athletes" element={<UsersPage />} />
            <Route path="/coach/calendar" element={<CalendarPage />} />
            <Route path="/coach/trainings" element={<TrainingsPage />} />
            <Route path="/coach/registrations" element={<RegistrationsPage />} />
            <Route path="/coach/evaluations" element={<EvaluationsPage />} />
            <Route path="/coach/profile" element={<CoachProfile />} />
            <Route path="/coach/carnet" element={<VirtualCarnetPage />} />
          </Route>
        </Route>

        {/* Rutas Miembro */}
        <Route element={<RoleRoute roles={[UserRole.MIEMBRO]} />}>
          <Route element={<MemberLayout />}>
            <Route path="/member/dashboard" element={<MemberDashboard />} />
            <Route path="/member/calendar" element={<CalendarPage />} />
            <Route path="/member/carnet" element={<VirtualCarnetPage />} />
          </Route>
        </Route>
      </Route>

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
