import { useMutation, useQuery } from '@tanstack/react-query';
import { Clock, HelpCircle, Play, Trophy } from 'lucide-react';
import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  DataTable,
  EmptyState,
  ErrorBanner,
  Select,
  Skeleton,
  StatusPill,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type {
  ActiveQuizAttempt,
  CourseSummary,
  PagedResult,
  QuizAttemptSummary,
  QuizSummary,
} from '../../../types/api';

export default function QuizzesListPage() {
  const navigate = useNavigate();
  const { t, translateEnum, formatDate } = useI18n();
  const { pushToast } = useToast();
  const [courseId, setCourseId] = useState('');
  const [kind, setKind] = useState('');
  const [difficulty, setDifficulty] = useState('');

  const { data: courses } = useQuery({
    queryKey: ['courses', 'mini'],
    queryFn: async () => (await apiClient.get<PagedResult<CourseSummary>>('/courses?pageSize=50')).data,
  });

  const { data: quizzes, isLoading, error, refetch } = useQuery({
    queryKey: ['quizzes', 'list', courseId, kind, difficulty],
    queryFn: async () => {
      const params = new URLSearchParams({ pageSize: '50' });
      if (courseId) params.set('courseId', courseId);
      if (kind) params.set('kind', kind);
      if (difficulty) params.set('difficulty', difficulty);
      return (await apiClient.get<PagedResult<QuizSummary>>(`/quizzes?${params.toString()}`)).data;
    },
  });

  const { data: attempts } = useQuery({
    queryKey: ['quiz-attempts', 'my'],
    queryFn: async () => (await apiClient.get<PagedResult<QuizAttemptSummary>>('/quiz-attempts/my?pageSize=20')).data,
  });

  const [startingQuizId, setStartingQuizId] = useState<string | null>(null);

  const startMutation = useMutation({
    mutationFn: async (quizId: string) =>
      (await apiClient.post<ActiveQuizAttempt>('/quiz-attempts/start', { quizId })).data,
    onMutate: (quizId) => setStartingQuizId(quizId),
    onSuccess: (attempt) => {
      navigate(`/app/student/quizzes/${attempt.quizId}/attempt`, { state: { attempt } });
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
    onSettled: () => setStartingQuizId(null),
  });

  if (isLoading) return <Skeleton height={300} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navWorkspace')}
          </span>
          <h1 className="page-title">{t('quizzesTitle')}</h1>
          <p className="page-subtitle">{t('quizzesSubtitle')}</p>
        </div>
      </div>

      <Card>
        <div className="grid-3">
          <Select id="q-course" value={courseId} onChange={(e) => setCourseId(e.target.value)}>
            <option value="">{t('allCourses')}</option>
            {courses?.items.map((c) => (
              <option key={c.id} value={c.id}>
                {c.code} · {c.title}
              </option>
            ))}
          </Select>
          <Select id="q-kind" value={kind} onChange={(e) => setKind(e.target.value)}>
            <option value="">{t('allKinds')}</option>
            <option value="Practice">{t('enumPractice')}</option>
            <option value="Official">{t('enumOfficial')}</option>
          </Select>
          <Select id="q-diff" value={difficulty} onChange={(e) => setDifficulty(e.target.value)}>
            <option value="">{t('allDifficulties')}</option>
            <option value="Easy">{t('enumEasy')}</option>
            <option value="Medium">{t('enumMedium')}</option>
            <option value="Hard">{t('enumHard')}</option>
          </Select>
        </div>
      </Card>

      {!quizzes || quizzes.items.length === 0 ? (
        <EmptyState
          icon={HelpCircle}
          title={t('noQuizzesFound')}
          description={t('noQuizzesFoundDesc')}
        />
      ) : (
        <div className="grid-2">
          {quizzes.items.map((q) => (
            <Card key={q.id}>
              <div className="stack-md">
                <div className="row-between">
                  <div className="row-gap">
                    <Badge tone="primary">{translateEnum(q.kind)}</Badge>
                    <Badge>{translateEnum(q.difficulty)}</Badge>
                  </div>
                  <span className="row-gap" style={{ fontSize: 12, color: 'var(--text-secondary)' }}>
                    <Clock size={14} />
                    {t('minutesLimit', { min: q.timeLimitMinutes })}
                  </span>
                </div>
                <div>
                  <h2 style={{ fontSize: 17, fontWeight: 700 }}>{q.title}</h2>
                  <p style={{ fontSize: 12.5, color: 'var(--text-secondary)', marginTop: 4 }}>
                    {q.courseCode} · {q.courseTitle} · {t('questionsCountText', { count: q.questionCount })}
                  </p>
                </div>
                <div>
                  <Button
                    size="sm"
                    loading={startingQuizId === q.id}
                    disabled={startMutation.isPending}
                    onClick={() => startMutation.mutate(q.id)}
                  >
                    <Play size={14} />
                    {t('startAttempt')}
                  </Button>
                </div>
              </div>
            </Card>
          ))}
        </div>
      )}

      {attempts && attempts.items.length > 0 ? (
        <Card title={t('recentQuizAttempts')} subtitle={t('recentQuizAttemptsDesc')}>
          <DataTable
            rowKey={(r) => r.attemptId}
            data={attempts.items}
            columns={[
              { key: 'title', header: t('quizHeader'), render: (r) => <strong>{r.quizTitle}</strong> },
              { key: 'course', header: t('courseLabel'), render: (r) => <span className="mono">{r.courseCode}</span> },
              { key: 'kind', header: t('kindHeader'), render: (r) => <Badge>{translateEnum(r.kind)}</Badge> },
              { key: 'status', header: t('statusLabel'), render: (r) => <StatusPill status={r.status} /> },
              {
                key: 'score',
                header: t('scoreHeader'),
                align: 'right',
                render: (r) => (
                  <span className="tabular-nums" style={{ fontWeight: 600 }}>
                    {r.score !== null && r.score !== undefined ? `${r.score}%` : '—'}
                  </span>
                ),
              },
              { key: 'date', header: t('dateLabel'), render: (r) => formatDate(r.submitTimeUtc ?? r.startTimeUtc) },
              {
                key: 'action',
                header: '',
                align: 'right',
                render: (r) => (
                  <Link to={`/app/student/quizzes/attempts/${r.attemptId}`}>
                    <Button variant="ghost" size="sm" style={{ color: 'var(--primary)' }}>
                      <Trophy size={14} />
                      {t('resultsBtn')}
                    </Button>
                  </Link>
                ),
              },
            ]}
          />
        </Card>
      ) : null}
    </div>
  );
}
