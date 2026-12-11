import { useQuery } from '@tanstack/react-query';
import { Card, DataTable, ErrorBanner, Skeleton, StatusPill } from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { SubmissionReviewDto } from '../../../types/api';

interface InstructorReportDto {
  studentPerformance: {
    studentId: string;
    studentName: string;
    courseCode: string;
    attemptsCount: number;
    averageQuizScore?: number | null;
    acceptedSubmissions: number;
  }[];
  quizResults: { quizId: string; quizTitle: string; attemptCount: number; averageScore: number }[];
  submissionScoresBreakdown: { status: string; count: number }[];
  reviewHistory: SubmissionReviewDto[];
}

export default function InstructorReportsPage() {
  const { t, formatDate } = useI18n();
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['reports', 'instructor'],
    queryFn: async () => (await apiClient.get<InstructorReportDto>('/reports/instructor/overview')).data,
  });

  if (isLoading) return <Skeleton height={320} />;
  if (error || !data) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('analyticsEyebrow')}
          </span>
          <h1 className="page-title">{t('instructorReportsTitle')}</h1>
          <p className="page-subtitle">{t('instructorReportsSubtitle')}</p>
        </div>
      </div>

      <Card title={t('studentPerformanceTitle')}>
        <DataTable
          rowKey={(r) => `${r.studentId}-${r.courseCode}`}
          data={data.studentPerformance}
          columns={[
            { key: 'name', header: t('studentLabel'), render: (r) => <strong>{r.studentName}</strong> },
            { key: 'course', header: t('courseLabel'), render: (r) => <span className="mono">{r.courseCode}</span> },
            { key: 'att', header: t('quizAttemptsHeader'), align: 'right', render: (r) => r.attemptsCount },
            {
              key: 'avg',
              header: t('avgQuizScoreHeader'),
              align: 'right',
              render: (r) => (r.averageQuizScore !== null && r.averageQuizScore !== undefined ? `${r.averageQuizScore.toFixed(1)}%` : '—'),
            },
            { key: 'acc', header: t('acceptedExercisesHeader'), align: 'right', render: (r) => r.acceptedSubmissions },
          ]}
        />
      </Card>

      <div className="grid-2">
        <Card title={t('quizResultsTitle')}>
          <DataTable
            rowKey={(q) => q.quizId}
            data={data.quizResults}
            columns={[
              { key: 'title', header: t('quizHeader'), render: (q) => q.quizTitle },
              { key: 'cnt', header: t('attemptsHeader'), align: 'right', render: (q) => q.attemptCount },
              { key: 'avg', header: t('avgScoreHeader'), align: 'right', render: (q) => `${q.averageScore}%` },
            ]}
          />
        </Card>

        <Card title={t('recentReviewsTitle')}>
          <DataTable
            rowKey={(r) => r.id}
            data={data.reviewHistory}
            columns={[
              { key: 'score', header: t('scoreHeader'), render: (r) => `${r.score}%` },
              { key: 'status', header: t('decisionLabel'), render: (r) => <StatusPill status={r.resultStatus} /> },
              { key: 'date', header: t('reviewedHeader'), render: (r) => formatDate(r.reviewDateUtc) },
            ]}
          />
        </Card>
      </div>
    </div>
  );
}
