import { useQuery } from '@tanstack/react-query';
import { BookOpen, CreditCard, FileCode2, FileText, GraduationCap, HelpCircle, Layers, Users } from 'lucide-react';
import { Link } from 'react-router-dom';
import { Button, Card, ErrorBanner, Skeleton } from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { AdminDashboardDto } from '../../../types/api';

export default function AdminDashboardPage() {
  const { t, formatCurrency } = useI18n();
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['dashboard', 'admin'],
    queryFn: async () => (await apiClient.get<AdminDashboardDto>('/dashboards/admin')).data,
  });

  if (isLoading) return <Skeleton height={320} />;
  if (error || !data) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  const metrics = [
    { label: t('totalStudents'), value: data.totalStudents, icon: Users },
    { label: t('totalInstructors'), value: data.totalInstructors, icon: GraduationCap },
    { label: t('totalTracks'), value: data.totalTracks, icon: Layers },
    { label: t('totalCourses'), value: data.totalCourses, icon: BookOpen },
    { label: t('totalMaterials'), value: data.totalMaterials, icon: FileText },
    { label: t('totalQuizzes'), value: data.totalQuizzes, icon: HelpCircle },
    { label: t('totalSubmissions'), value: data.totalSubmissions, icon: FileCode2 },
    { label: t('activeSubscriptions'), value: data.activeSubscriptions, icon: CreditCard },
  ];

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('adminConsole')}
          </span>
          <h1 className="page-title">{t('adminDashboardTitle')}</h1>
          <p className="page-subtitle">{t('adminDashSubtitle')}</p>
        </div>
        <div className="row-gap">
          <Link to="/app/admin/approvals">
            <Button variant="secondary" size="sm">{t('reviewApprovalsBtn')}</Button>
          </Link>
          <Link to="/app/admin/reports">
            <Button size="sm">{t('systemReportsBtn')}</Button>
          </Link>
        </div>
      </div>

      <div className="grid-4">
        {metrics.map((m) => {
          const Icon = m.icon;
          return (
            <Card key={m.label}>
              <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
                <span>{m.label}</span>
                <Icon size={15} />
              </div>
              <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
                {m.value}
              </div>
            </Card>
          );
        })}
      </div>

      <div className="grid-2">
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('totalPaymentsRecorded')}</div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 8 }}>
            {data.totalPayments}
          </div>
        </Card>
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('paidRevenueLabel')}</div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 8, color: 'var(--success)' }}>
            {formatCurrency(data.totalPaidRevenueEgp)}
          </div>
        </Card>
      </div>
    </div>
  );
}
