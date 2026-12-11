import { useQuery } from '@tanstack/react-query';
import { Award, CheckCircle2, Lock } from 'lucide-react';
import { Badge, Card, EmptyState, ErrorBanner, Skeleton } from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { StudentDashboardDto } from '../../../types/api';

export default function AchievementsPage() {
  const { t } = useI18n();
  const { data: dashboard, isLoading, error, refetch } = useQuery({
    queryKey: ['dashboard', 'student'],
    queryFn: async () => (await apiClient.get<StudentDashboardDto>('/dashboards/student')).data,
  });

  if (isLoading) return <Skeleton height={320} />;
  if (error || !dashboard) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  const completedTracks = dashboard.activeTracks.filter((t) => t.totalActivities > 0 && t.progressPercent >= 100);
  const unlockedBadges = dashboard.badges.filter((b) => b.isUnlocked);

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navYourSpace')}
          </span>
          <h1 className="page-title">{t('achievementsTitle')}</h1>
          <p className="page-subtitle">{t('achievementsSubtitle')}</p>
        </div>
      </div>

      <div className="grid-3">
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('overallProgress')}</div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 8 }}>
            {dashboard.overallProgressPercent}%
          </div>
        </Card>
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('completedTracksMetric')}</div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 8 }}>
            {completedTracks.length.toString().padStart(2, '0')}
          </div>
        </Card>
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('badgesEarnedMetric')}</div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 8 }}>
            {unlockedBadges.length.toString().padStart(2, '0')}
          </div>
        </Card>
      </div>

      <Card
        title={t('earnedBadgesTitle')}
        action={<Award size={16} color="var(--warning)" />}
      >
        <div className="grid-2">
          {dashboard.badges.map((b) => {
            const titleKey =
              b.code === 'first_lesson'
                ? 'badgeFirstLessonTitle'
                : b.code === 'first_deploy'
                  ? 'badgeFirstDeployTitle'
                  : b.code === 'quiz_ace'
                    ? 'badgeQuizAceTitle'
                    : b.code === 'streak_builder'
                      ? 'badgeStreakBuilderTitle'
                      : null;
            const descKey =
              b.code === 'first_lesson'
                ? 'badgeFirstLessonDesc'
                : b.code === 'first_deploy'
                  ? 'badgeFirstDeployDesc'
                  : b.code === 'quiz_ace'
                    ? 'badgeQuizAceDesc'
                    : b.code === 'streak_builder'
                      ? 'badgeStreakBuilderDesc'
                      : null;

            return (
              <div
                key={b.code}
                style={{
                  padding: '16px',
                  borderRadius: 'var(--radius-md)',
                  border: `1px solid ${b.isUnlocked ? 'var(--primary-border)' : 'var(--border)'}`,
                  background: b.isUnlocked ? 'var(--surface-secondary)' : 'var(--background)',
                  opacity: b.isUnlocked ? 1 : 0.65,
                }}
              >
                <div className="row-between" style={{ marginBottom: 6 }}>
                  <div className="row-gap">
                    {b.isUnlocked ? (
                      <CheckCircle2 size={16} color="var(--primary)" />
                    ) : (
                      <Lock size={16} color="var(--text-muted)" />
                    )}
                    <strong>{titleKey ? t(titleKey) : b.title}</strong>
                  </div>
                  <Badge tone={b.isUnlocked ? 'primary' : 'neutral'}>
                    {b.isUnlocked ? t('unlockedLabel') : t('lockedLabel')}
                  </Badge>
                </div>
                <p style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>
                  {descKey ? t(descKey) : b.description}
                </p>
              </div>
            );
          })}
        </div>
      </Card>

      <Card title={t('completedTracksMetric')}>
        {completedTracks.length === 0 ? (
          <EmptyState
            icon={Award}
            title={t('noCompletedTracksTitle')}
            description={t('noCompletedTracksDesc')}
          />
        ) : (
          <div className="stack-sm">
            {completedTracks.map((t) => (
              <div
                key={t.trackId}
                className="row-between"
                style={{
                  padding: '12px 14px',
                  borderRadius: 'var(--radius-md)',
                  border: '1px solid var(--border)',
                  background: 'var(--surface-secondary)',
                }}
              >
                <div className="row-gap">
                  <CheckCircle2 size={16} color="var(--success)" />
                  <span style={{ fontWeight: 600 }}>{t.trackName}</span>
                </div>
                <span className="tabular-nums" style={{ fontWeight: 600, color: 'var(--success)' }}>
                  100%
                </span>
              </div>
            ))}
          </div>
        )}
      </Card>
    </div>
  );
}
