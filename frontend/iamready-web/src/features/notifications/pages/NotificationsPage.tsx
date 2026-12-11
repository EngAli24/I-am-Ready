import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, CheckCheck } from 'lucide-react';
import {
  Badge,
  Button,
  Card,
  EmptyState,
  ErrorBanner,
  Skeleton,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { NotificationDto, PagedResult } from '../../../types/api';

export default function NotificationsPage() {
  const { t, formatDate } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['notifications', 'list'],
    queryFn: async () => (await apiClient.get<PagedResult<NotificationDto>>('/notifications?pageSize=50')).data,
  });

  const markReadMutation = useMutation({
    mutationFn: async (id: string) => apiClient.patch(`/notifications/${id}/read`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['notifications'] });
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const markAllMutation = useMutation({
    mutationFn: async () => apiClient.patch('/notifications/read-all'),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['notifications'] });
      pushToast(t('allReadToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  if (isLoading) return <Skeleton height={240} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('engagementEyebrow')}
          </span>
          <h1 className="page-title">{t('notificationsTitle')}</h1>
          <p className="page-subtitle">{t('notificationsSubtitle')}</p>
        </div>
        <Button variant="secondary" onClick={() => markAllMutation.mutate()} loading={markAllMutation.isPending}>
          <CheckCheck size={15} />
          {t('markAllRead')}
        </Button>
      </div>

      <Card>
        {!data || data.items.length === 0 ? (
          <EmptyState
            icon={Bell}
            title={t('allCaughtUpTitle')}
            description={t('allCaughtUpDesc')}
          />
        ) : (
          <div className="stack-sm">
            {data.items.map((n) => (
              <div
                key={n.id}
                className="row-between"
                style={{
                  padding: '14px 16px',
                  borderRadius: 'var(--radius-md)',
                  border: `1px solid ${n.isRead ? 'var(--border)' : 'var(--primary-border)'}`,
                  background: n.isRead ? 'var(--surface-secondary)' : 'var(--primary-muted)',
                }}
              >
                <div className="stack-sm" style={{ gap: 4 }}>
                  <div className="row-gap">
                    <Badge tone={n.isRead ? 'neutral' : 'primary'}>{n.type}</Badge>
                    <strong>{n.title}</strong>
                    <span style={{ fontSize: 12, color: 'var(--text-muted)' }}>{formatDate(n.createdAtUtc)}</span>
                  </div>
                  <p style={{ fontSize: 13, color: 'var(--text-secondary)' }}>{n.body}</p>
                </div>
                {!n.isRead ? (
                  <Button size="sm" variant="secondary" onClick={() => markReadMutation.mutate(n.id)}>
                    {t('markRead')}
                  </Button>
                ) : null}
              </div>
            ))}
          </div>
        )}
      </Card>
    </div>
  );
}
