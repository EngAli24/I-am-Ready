import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRight, BookOpen, Search } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  EmptyState,
  ErrorBanner,
  Input,
  Select,
  Skeleton,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { CourseSummary, EnrollmentDto, PagedResult, TrackSummary } from '../../../types/api';

export default function MyLearningPage() {
  const { t, isRtl, formatMinutesLabel } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const [search, setSearch] = useState('');
  const [trackId, setTrackId] = useState('');

  const { data: tracks } = useQuery({
    queryKey: ['tracks', 'all'],
    queryFn: async () => (await apiClient.get<PagedResult<TrackSummary>>('/tracks?pageSize=50')).data,
  });

  const { data: courses, isLoading, error, refetch } = useQuery({
    queryKey: ['courses', 'catalog', search, trackId],
    queryFn: async () => {
      const params = new URLSearchParams({ pageSize: '50' });
      if (search.trim()) params.set('search', search.trim());
      if (trackId) params.set('trackId', trackId);
      return (await apiClient.get<PagedResult<CourseSummary>>(`/courses?${params.toString()}`)).data;
    },
  });

  const { data: myEnrollments } = useQuery({
    queryKey: ['enrollments', 'my'],
    queryFn: async () => (await apiClient.get<PagedResult<EnrollmentDto>>('/enrollments/my?pageSize=50')).data,
  });

  const enrollMutation = useMutation({
    mutationFn: async (courseId: string) => apiClient.post('/enrollments', { courseId }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['courses'] });
      qc.invalidateQueries({ queryKey: ['enrollments'] });
      qc.invalidateQueries({ queryKey: ['dashboard', 'student'] });
      pushToast(t('enrolledToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  if (isLoading) return <Skeleton height={320} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navWorkspace')}
          </span>
          <h1 className="page-title">{t('myLearningTitle')}</h1>
          <p className="page-subtitle">{t('myLearningSubtitle')}</p>
        </div>
      </div>

      <Card>
        <div className="grid-2">
          <div style={{ position: 'relative' }}>
            <Input
              id="course-search"
              placeholder={t('searchCoursesPlaceholder')}
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          <Select id="course-track" value={trackId} onChange={(e) => setTrackId(e.target.value)}>
            <option value="">{t('allTracks')}</option>
            {tracks?.items.map((tr) => (
              <option key={tr.id} value={tr.id}>
                {tr.name}
              </option>
            ))}
          </Select>
        </div>
      </Card>

      {!courses || courses.items.length === 0 ? (
        <EmptyState
          icon={Search}
          title={t('noMatchingCourses')}
          description={t('noMatchingCoursesDesc')}
        />
      ) : (
        <div className="grid-2">
          {courses.items.map((c) => {
            const enrollment = myEnrollments?.items.find((e) => e.courseId === c.id);
            return (
              <Card key={c.id}>
                <div className="stack-md">
                  <div className="row-between">
                    <div className="row-gap">
                      <Badge tone="primary">{c.code}</Badge>
                      <Badge>{c.trackName}</Badge>
                    </div>
                    <span style={{ fontSize: 12, color: 'var(--text-muted)' }}>
                      {t('yearLabel', { n: c.academicYear })} · {t('semesterLabel', { n: c.semester })}
                    </span>
                  </div>

                  <div>
                    <h2 style={{ fontSize: 17, fontWeight: 700 }}>{c.title}</h2>
                    <p style={{ fontSize: 13, color: 'var(--text-secondary)', marginTop: 4 }}>{c.description}</p>
                  </div>

                  <div className="row-between" style={{ fontSize: 12, color: 'var(--text-muted)' }}>
                    <span>
                      {t('creditsShort', {
                        credits: c.creditHours,
                        chapters: c.chapterCount,
                        time: formatMinutesLabel(c.estimatedMinutes),
                      })}
                    </span>
                    {enrollment ? <span>{t('enrolled')}</span> : null}
                  </div>

                  <div className="row-between">
                    {c.isEnrolled ? (
                      <Link to={`/app/student/learning/${c.id}`}>
                        <Button size="sm">
                          <BookOpen size={14} />
                          {t('openCourse')}
                          <ArrowRight size={14} style={isRtl ? { transform: 'scaleX(-1)' } : undefined} />
                        </Button>
                      </Link>
                    ) : (
                      <Button
                        size="sm"
                        variant="secondary"
                        loading={enrollMutation.isPending}
                        onClick={() => enrollMutation.mutate(c.id)}
                      >
                        {t('enrollNow')}
                      </Button>
                    )}
                    <Link to={`/app/student/learning/${c.id}`} style={{ fontSize: 12.5, color: 'var(--primary)' }}>
                      {t('viewSyllabus')}
                    </Link>
                  </div>
                </div>
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );
}
