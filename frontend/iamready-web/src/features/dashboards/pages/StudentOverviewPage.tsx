import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowUpRight, BookOpen, Check, Flame, Gauge, Layers, Megaphone } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { isSafeHttpUrl } from '../../../utils/formatters';
import {
  Badge,
  Button,
  Card,
  EmptyState,
  ErrorBanner,
  Modal,
  ProgressBar,
  Skeleton,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import type { AdCampaignDto, PagedResult, StudentDashboardDto, TrackSummary } from '../../../types/api';
import { useAuth } from '../../auth/AuthContext';
import { useI18n } from '../../../i18n/I18nContext';

export default function StudentOverviewPage() {
  const { user } = useAuth();
  const { locale, t } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const [tracksModalOpen, setTracksModalOpen] = useState(false);
  const [selectedTrackIds, setSelectedTrackIds] = useState<string[]>([]);

  const { data: dashboard, isLoading, error, refetch } = useQuery({
    queryKey: ['dashboard', 'student'],
    queryFn: async () => (await apiClient.get<StudentDashboardDto>('/dashboards/student')).data,
  });

  const { data: allTracks } = useQuery({
    queryKey: ['tracks', 'all'],
    queryFn: async () => (await apiClient.get<PagedResult<TrackSummary>>('/tracks?pageSize=50')).data,
    enabled: tracksModalOpen,
  });

  const { data: campaigns } = useQuery({
    queryKey: ['advertisements', 'active'],
    queryFn: async () => (await apiClient.get<PagedResult<AdCampaignDto>>('/advertisements/campaigns?pageSize=20')).data,
  });

  const updateTracksMutation = useMutation({
    mutationFn: async (trackIds: string[]) => apiClient.put('/tracks/my', { trackIds }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['dashboard', 'student'] });
      qc.invalidateQueries({ queryKey: ['tracks'] });
      setTracksModalOpen(false);
      pushToast(t('tracksUpdatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const recordedImpressionsRef = useRef<Set<string>>(new Set());
  const activeCampaign = campaigns?.items.find((c) =>
    dashboard?.activeTracks.some((t) => t.trackId === c.trackId),
  );

  useEffect(() => {
    if (!activeCampaign?.id || recordedImpressionsRef.current.has(activeCampaign.id)) return;
    recordedImpressionsRef.current.add(activeCampaign.id);
    apiClient
      .post('/advertisements/events', {
        adCampaignId: activeCampaign.id,
        eventType: 'Impression',
      })
      .catch(() => {});
  }, [activeCampaign?.id]);

  function openTracksModal() {
    setSelectedTrackIds(dashboard?.activeTracks.map((t) => t.trackId) ?? []);
    setTracksModalOpen(true);
  }

  function toggleTrack(id: string) {
    setSelectedTrackIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  }

  if (isLoading) {
    return (
      <div className="stack-lg">
        <Skeleton height={80} />
        <div className="grid-4">
          <Skeleton height={110} />
          <Skeleton height={110} />
          <Skeleton height={110} />
          <Skeleton height={110} />
        </div>
        <Skeleton height={240} />
      </div>
    );
  }

  if (error || !dashboard) {
    return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;
  }

  const todayLabel = new Date().toLocaleDateString(locale === 'ar' ? 'ar-EG' : 'en-US', {
    weekday: 'long',
    month: 'long',
    day: 'numeric',
    year: 'numeric',
  });

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {todayLabel}
          </span>
          <h1 className="page-title">{t('goodMorning', { name: user?.firstName ?? '' })}</h1>
          <p className="page-subtitle">{t('streakSubtitle', { days: dashboard.learningStreakDays })}</p>
        </div>
        <Button variant="secondary" onClick={openTracksModal}>
          {t('manageTracks')}
          <ArrowUpRight size={15} />
        </Button>
      </div>

      <div className="grid-4">
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('overallProgress')}</span>
            <Gauge size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 10 }}>
            {dashboard.overallProgressPercent}%
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--success)', marginTop: 4 }}>{t('weightedProgressNote')}</div>
        </Card>

        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('activeTracks')}</span>
            <Layers size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 10 }}>
            {dashboard.activeTracksCount.toString().padStart(2, '0')}
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4 }}>{t('joinedAcademicTracks')}</div>
        </Card>

        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('completedLessons')}</span>
            <Check size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 10 }}>
            {dashboard.completedMaterialsCount.toString().padStart(2, '0')}
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4 }}>{t('approvedMaterialsCompleted')}</div>
        </Card>

        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('learningStreak')}</span>
            <Flame size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 10 }}>
            {dashboard.learningStreakDays.toString().padStart(2, '0')}
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--success)', marginTop: 4 }}>{t('consistentDailyStudy')}</div>
        </Card>
      </div>

      <Card
        title={t('activeLearningTracks')}
        subtitle={t('yourTrackProgress')}
        action={<span style={{ fontSize: 12, color: 'var(--text-muted)' }}>{dashboard.activeTracks.length}</span>}
      >
        {dashboard.activeTracks.length === 0 ? (
          <EmptyState
            icon={Layers}
            title={t('noTracksTitle')}
            description={t('noTracksDesc')}
            action={<Button onClick={openTracksModal}>{t('chooseTracks')}</Button>}
          />
        ) : (
          <div className="stack-md">
            {dashboard.activeTracks.map((track) => (
              <div
                key={track.trackId}
                style={{
                  padding: '14px 16px',
                  borderRadius: 'var(--radius-md)',
                  border: '1px solid var(--border)',
                  background: 'var(--surface-secondary)',
                }}
              >
                <div className="row-between" style={{ marginBottom: 8 }}>
                  <div className="row-gap">
                    <BookOpen size={16} color="var(--primary)" />
                    <span style={{ fontWeight: 600 }}>{track.trackName}</span>
                    <Badge tone="neutral">{track.categoryLabel}</Badge>
                  </div>
                  <span className="tabular-nums" style={{ fontWeight: 600, fontSize: 13 }}>
                    {track.progressPercent}%
                  </span>
                </div>
                <ProgressBar value={track.progressPercent} />
                <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 6 }}>
                  {t('activitiesProgress', { completed: track.completedActivities, total: track.totalActivities })}
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      <div className="grid-2">
        <Card
          title={t('myEnrolledCourses')}
          subtitle={t('jumpBackCoursework')}
          action={
            <Link to="/app/student/learning" style={{ fontSize: 12.5, color: 'var(--primary)', fontWeight: 600 }}>
              {t('viewAll')}
            </Link>
          }
        >
          {dashboard.enrolledCourses.length === 0 ? (
            <EmptyState
              icon={BookOpen}
              title={t('noEnrolledCourses')}
              description={t('browseCatalogDesc')}
              action={
                <Link to="/app/student/learning">
                  <Button size="sm">{t('browseCourses')}</Button>
                </Link>
              }
            />
          ) : (
            <div className="stack-sm">
              {dashboard.enrolledCourses.slice(0, 4).map((c) => (
                <Link
                  key={c.id}
                  to={`/app/student/learning/${c.id}`}
                  className="row-between"
                  style={{
                    padding: '10px 12px',
                    borderRadius: 'var(--radius-md)',
                    border: '1px solid var(--border)',
                    background: 'var(--surface-secondary)',
                  }}
                >
                  <div>
                    <div style={{ fontWeight: 600 }}>{c.title}</div>
                    <div className="mono" style={{ fontSize: 11.5, color: 'var(--text-secondary)' }}>
                      {c.code} · {c.trackName}
                    </div>
                  </div>
                  <ArrowUpRight size={15} color="var(--text-secondary)" />
                </Link>
              ))}
            </div>
          )}
        </Card>

        {activeCampaign ? (
          <Card title={t('campusAnnouncement')} subtitle={t('targetedTo', { track: activeCampaign.trackName })}>
            <div className="stack-sm">
              <div className="row-gap">
                <Megaphone size={16} color="var(--primary)" />
                <strong>{activeCampaign.title}</strong>
              </div>
              <p style={{ color: 'var(--text-secondary)', fontSize: 13 }}>{activeCampaign.description}</p>
              {isSafeHttpUrl(activeCampaign.targetUrl) ? (
                <div>
                  <a
                    href={activeCampaign.targetUrl}
                    target="_blank"
                    rel="noreferrer"
                    onClick={() => {
                      apiClient.post('/advertisements/events', {
                        adCampaignId: activeCampaign.id,
                        eventType: 'Click',
                      }).catch(() => {});
                    }}
                  >
                    <Button variant="secondary" size="sm">
                      {t('learnMore')}
                      <ArrowUpRight size={14} />
                    </Button>
                  </a>
                </div>
              ) : null}
            </div>
          </Card>
        ) : (
          <Card title={t('quickActionsTitle')} subtitle={t('quickActionsSubtitle')}>
            <div className="row-gap">
              <Link to="/app/student/quizzes">
                <Button variant="secondary">{t('takeQuizBtn')}</Button>
              </Link>
              <Link to="/app/student/practical">
                <Button variant="secondary">{t('navPracticalWork')}</Button>
              </Link>
              <Link to="/app/student/library">
                <Button variant="secondary">{t('navResourceLibrary')}</Button>
              </Link>
            </div>
          </Card>
        )}
      </div>

      <Modal open={tracksModalOpen} title={t('manageTracksModalTitle')} onClose={() => setTracksModalOpen(false)}>
        <div className="stack-md">
          <p style={{ fontSize: 13, color: 'var(--text-secondary)' }}>
            {t('selectTracksPrompt')}
          </p>
          <div className="stack-sm">
            {allTracks?.items.map((tr) => {
              const checked = selectedTrackIds.includes(tr.id);
              return (
                <label
                  key={tr.id}
                  className="row-between"
                  style={{
                    padding: '10px 12px',
                    borderRadius: 'var(--radius-md)',
                    border: `1px solid ${checked ? 'var(--primary)' : 'var(--border)'}`,
                    background: checked ? 'var(--primary-muted)' : 'var(--surface-secondary)',
                    cursor: 'pointer',
                  }}
                >
                  <div className="row-gap">
                    <input type="checkbox" checked={checked} onChange={() => toggleTrack(tr.id)} />
                    <div>
                      <div style={{ fontWeight: 600 }}>{tr.name}</div>
                      <div style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{tr.description}</div>
                    </div>
                  </div>
                  <Badge>{t('coursesCountBadge', { count: tr.courseCount })}</Badge>
                </label>
              );
            })}
          </div>
          <div className="row-gap" style={{ justifyContent: 'flex-end' }}>
            <Button variant="secondary" onClick={() => setTracksModalOpen(false)}>
              {t('cancel')}
            </Button>
            <Button
              loading={updateTracksMutation.isPending}
              onClick={() => updateTracksMutation.mutate(selectedTrackIds)}
            >
              {t('saveTracksBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </div>
  );
}
