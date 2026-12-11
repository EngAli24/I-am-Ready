import { useQuery } from '@tanstack/react-query';
import { BookOpen, CheckCircle2, Clock, FileCode2, FileText, HelpCircle } from 'lucide-react';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  DataTable,
  EmptyState,
  ErrorBanner,
  Skeleton,
  StatusPill,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { InstructorDashboardDto } from '../../../types/api';

export default function InstructorDashboardPage() {
  const { t, formatDate } = useI18n();
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['dashboard', 'instructor'],
    queryFn: async () => (await apiClient.get<InstructorDashboardDto>('/dashboards/instructor')).data,
  });

  if (isLoading) return <Skeleton height={320} />;
  if (error || !data) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('instructorPortal')}
          </span>
          <h1 className="page-title">{t('instructorDashboardTitle')}</h1>
          <p className="page-subtitle">{t('instructorDashSubtitle')}</p>
        </div>
        <div className="row-gap">
          <Link to="/app/instructor/courses">
            <Button variant="secondary" size="sm">{t('manageCoursesBtn')}</Button>
          </Link>
          <Link to="/app/instructor/submissions">
            <Button size="sm">{t('reviewQueueBtn')}</Button>
          </Link>
        </div>
      </div>

      <div className="grid-4">
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('navMyCourses')}</span>
            <BookOpen size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {data.myCourses.length}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('myMaterialsMetric')}</span>
            <FileText size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {data.myMaterialsCount}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('questionsAndQuizzesMetric')}</span>
            <HelpCircle size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {data.myQuestionsCount} / {data.myQuizzesCount}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('pendingReviewedMetric')}</span>
            <Clock size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {data.pendingSubmissionsCount} / {data.reviewedSubmissionsCount}
          </div>
        </Card>
      </div>

      <Card title={t('myAssignedCoursesTitle')}>
        {data.myCourses.length === 0 ? (
          <EmptyState icon={BookOpen} title={t('noAssignedCoursesTitle')} description={t('noAssignedCoursesDesc')} />
        ) : (
          <DataTable
            rowKey={(c) => c.id}
            data={data.myCourses}
            columns={[
              { key: 'code', header: t('codeLabel'), render: (c) => <Badge tone="primary">{c.code}</Badge> },
              { key: 'title', header: t('courseLabel'), render: (c) => <strong>{c.title}</strong> },
              { key: 'track', header: t('trackLabel'), render: (c) => c.trackName },
              { key: 'chapters', header: t('chapters'), align: 'right', render: (c) => c.chapterCount },
              { key: 'students', header: t('enrolled'), align: 'right', render: (c) => c.enrolledStudentsCount },
            ]}
          />
        )}
      </Card>

      <Card
        title={t('pendingSubmissionsQueueTitle')}
        action={
          <Link to="/app/instructor/submissions" style={{ fontSize: 12.5, color: 'var(--primary)', fontWeight: 600 }}>
            {t('openFullQueue')}
          </Link>
        }
      >
        {data.pendingSubmissionsQueue.length === 0 ? (
          <EmptyState icon={CheckCircle2} title={t('queueClearTitle')} description={t('queueClearDesc')} />
        ) : (
          <DataTable
            rowKey={(s) => s.id}
            data={data.pendingSubmissionsQueue}
            columns={[
              { key: 'student', header: t('studentLabel'), render: (s) => <strong>{s.studentName}</strong> },
              { key: 'exercise', header: t('exerciseHeader'), render: (s) => `${s.courseCode} · ${s.exerciseTitle}` },
              { key: 'lang', header: t('languageHeader'), render: (s) => <Badge>{s.language}</Badge> },
              { key: 'status', header: t('statusLabel'), render: (s) => <StatusPill status={s.status} /> },
              { key: 'date', header: t('submittedHeader'), render: (s) => formatDate(s.submittedAtUtc) },
              {
                key: 'go',
                header: '',
                align: 'right',
                render: () => (
                  <Link to="/app/instructor/submissions">
                    <Button size="sm" variant="secondary">
                      <FileCode2 size={14} />
                      {t('reviewAction')}
                    </Button>
                  </Link>
                ),
              },
            ]}
          />
        )}
      </Card>
    </div>
  );
}
