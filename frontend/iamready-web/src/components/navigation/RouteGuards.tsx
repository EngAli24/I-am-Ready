import { Navigate, Outlet } from 'react-router-dom';
import { Skeleton } from '../ui/UiPrimitives';
import { useAuth } from '../../features/auth/AuthContext';
import { AppShell } from '../../layouts/AppShell';
import type { UserRole } from '../../types/api';

export function ProtectedRoute() {
  const { isAuthenticated, isLoading } = useAuth();

  if (isLoading) {
    return (
      <div style={{ padding: 32, maxWidth: 960, margin: '0 auto' }} className="stack-md">
        <Skeleton height={48} />
        <Skeleton height={160} />
      </div>
    );
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }

  return (
    <AppShell>
      <Outlet />
    </AppShell>
  );
}

export function RoleRoute({ allowedRoles }: { allowedRoles: UserRole[] }) {
  const { user } = useAuth();
  if (!user) return <Navigate to="/login" replace />;
  if (!allowedRoles.includes(user.role)) return <Navigate to="/app" replace />;
  return <Outlet />;
}

export function RoleRedirect() {
  const { user, isLoading } = useAuth();
  if (isLoading) return null;
  if (!user) return <Navigate to="/login" replace />;
  if (user.role === 'Admin') return <Navigate to="/app/admin/dashboard" replace />;
  if (user.role === 'Instructor') return <Navigate to="/app/instructor/dashboard" replace />;
  return <Navigate to="/app/student/overview" replace />;
}
