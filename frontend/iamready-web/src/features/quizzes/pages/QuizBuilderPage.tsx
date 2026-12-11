import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckSquare, Plus, Send } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  DataTable,
  EmptyState,
  ErrorBanner,
  Input,
  Modal,
  Select,
  Skeleton,
  StatusPill,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type {
  CourseSummary,
  PagedResult,
  QuestionDifficulty,
  QuestionDto,
  QuizDetail,
  QuizKind,
  QuizSummary,
} from '../../../types/api';

export default function QuizBuilderPage() {
  const { t, translateEnum } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();

  const [createOpen, setCreateOpen] = useState(false);
  const [courseId, setCourseId] = useState('');
  const [title, setTitle] = useState('');
  const [kind, setKind] = useState<QuizKind>('Practice');
  const [difficulty, setDifficulty] = useState<QuestionDifficulty>('Medium');
  const [timeLimit, setTimeLimit] = useState('20');

  const [assignQuiz, setAssignQuiz] = useState<QuizSummary | null>(null);
  const [draftQuestionIds, setDraftQuestionIds] = useState<string[] | null>(null);
  const [publishingQuizId, setPublishingQuizId] = useState<string | null>(null);

  const { data: courses } = useQuery({
    queryKey: ['courses', 'qb'],
    queryFn: async () => (await apiClient.get<PagedResult<CourseSummary>>('/courses?pageSize=50')).data,
  });

  const { data: quizzes, isLoading, error, refetch } = useQuery({
    queryKey: ['quizzes', 'builder'],
    queryFn: async () => (await apiClient.get<PagedResult<QuizSummary>>('/quizzes?pageSize=50')).data,
  });

  const { data: approvedQuestions } = useQuery({
    queryKey: ['questions', 'approved', assignQuiz?.courseId],
    queryFn: async () =>
      (await apiClient.get<PagedResult<QuestionDto>>(`/questions?status=Approved&courseId=${assignQuiz!.courseId}&pageSize=50`)).data,
    enabled: !!assignQuiz,
  });

  const { data: assignQuizDetail } = useQuery({
    queryKey: ['quizzes', 'detail', assignQuiz?.id],
    queryFn: async () => (await apiClient.get<QuizDetail>(`/quizzes/${assignQuiz!.id}`)).data,
    enabled: !!assignQuiz,
  });

  const selectedQuestionIds = draftQuestionIds ?? assignQuizDetail?.questions.map((q) => q.questionId) ?? [];

  const handleCreateQuiz = () => {
    const resolvedCourseId = courseId || courses?.items[0]?.id;
    const minutes = Number(timeLimit);
    if (!resolvedCourseId || !title.trim()) {
      pushToast(t('quizTitleRequired'), 'error');
      return;
    }
    if (!Number.isInteger(minutes) || minutes < 1 || minutes > 300) {
      pushToast(t('quizTimeLimitInvalid'), 'error');
      return;
    }
    createQuizMutation.mutate();
  };

  const createQuizMutation = useMutation({
    mutationFn: async () =>
      apiClient.post('/quizzes', {
        courseId: courseId || courses?.items[0]?.id,
        title: title.trim(),
        kind,
        difficulty,
        timeLimitMinutes: Number(timeLimit),
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['quizzes'] });
      setCreateOpen(false);
      setTitle('');
      pushToast(t('quizCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const setQuestionsMutation = useMutation({
    mutationFn: async () => {
      if (!assignQuiz) return;
      const items = selectedQuestionIds.map((questionId, idx) => ({ questionId, order: idx + 1 }));
      return apiClient.put(`/quizzes/${assignQuiz.id}/questions`, { items });
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['quizzes'] });
      setAssignQuiz(null);
      pushToast(t('quizQuestionsUpdatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const publishMutation = useMutation({
    mutationFn: async (quizId: string) => apiClient.post(`/quizzes/${quizId}/publish`),
    onMutate: (quizId) => setPublishingQuizId(quizId),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['quizzes'] });
      pushToast(t('quizPublishedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
    onSettled: () => setPublishingQuizId(null),
  });

  if (isLoading) return <Skeleton height={280} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('assessmentBuilderEyebrow')}
          </span>
          <h1 className="page-title">{t('quizBuilderTitle')}</h1>
          <p className="page-subtitle">{t('quizBuilderSubtitle')}</p>
        </div>
        <Button onClick={() => setCreateOpen(true)}>
          <Plus size={15} /> {t('createQuizBtn')}
        </Button>
      </div>

      {!quizzes || quizzes.items.length === 0 ? (
        <EmptyState icon={CheckSquare} title={t('noQuizzesCreatedTitle')} description={t('noQuizzesCreatedDesc')} />
      ) : (
        <Card>
          <DataTable
            rowKey={(q) => q.id}
            data={quizzes.items}
            columns={[
              { key: 'course', header: t('courseLabel'), render: (q) => <Badge tone="primary">{q.courseCode}</Badge> },
              { key: 'title', header: t('titleLabel'), render: (q) => <div className="row-gap"><strong>{q.title}</strong><Badge>{t('quizVersionBadge', { v: q.version ?? 1 })}</Badge></div> },
              { key: 'kind', header: t('kindHeader'), render: (q) => <Badge>{translateEnum(q.kind)}</Badge> },
              { key: 'limit', header: t('timeHeader'), render: (q) => t('minutesLimit', { min: q.timeLimitMinutes }) },
              { key: 'qs', header: t('questionsHeader'), align: 'right', render: (q) => q.questionCount },
              {
                key: 'pub',
                header: t('statusLabel'),
                render: (q) => <StatusPill status={q.isPublished ? 'Approved' : 'Draft'} />,
              },
              {
                key: 'actions',
                header: '',
                align: 'right',
                render: (q) => (
                  <div className="row-gap" style={{ justifyContent: 'flex-end' }}>
                    <Button
                      size="sm"
                      variant="secondary"
                      onClick={() => {
                        setDraftQuestionIds(null);
                        setAssignQuiz(q);
                      }}
                    >
                      {t('questionsHeader')}
                    </Button>
                    {!q.isPublished ? (
                      <Button size="sm" onClick={() => publishMutation.mutate(q.id)} loading={publishingQuizId === q.id}>
                        <Send size={13} /> {t('publishBtn')}
                      </Button>
                    ) : null}
                  </div>
                ),
              },
            ]}
          />
        </Card>
      )}

      <Modal open={createOpen} title={t('createQuizModal')} onClose={() => setCreateOpen(false)}>
        <div className="stack-md">
          <Select label={t('courseLabel')} value={courseId || courses?.items[0]?.id || ''} onChange={(e) => setCourseId(e.target.value)}>
            {courses?.items.map((c) => (
              <option key={c.id} value={c.id}>
                {c.code} · {c.title}
              </option>
            ))}
          </Select>
          <Input label={t('quizTitleLabel')} value={title} onChange={(e) => setTitle(e.target.value)} />
          <div className="grid-3">
            <Select label={t('kindHeader')} value={kind} onChange={(e) => setKind(e.target.value as QuizKind)}>
              <option value="Practice">{t('enumPractice')}</option>
              <option value="Official">{t('enumOfficial')}</option>
            </Select>
            <Select label={t('difficultyHeader')} value={difficulty} onChange={(e) => setDifficulty(e.target.value as QuestionDifficulty)}>
              <option value="Easy">{t('enumEasy')}</option>
              <option value="Medium">{t('enumMedium')}</option>
              <option value="Hard">{t('enumHard')}</option>
            </Select>
            <Input label={t('timeLimitMinutesLabel')} type="number" min={1} value={timeLimit} onChange={(e) => setTimeLimit(e.target.value)} />
          </div>
          <Button onClick={handleCreateQuiz} loading={createQuizMutation.isPending}>
            {t('saveQuizBtn')}
          </Button>
        </div>
      </Modal>

      <Modal open={!!assignQuiz} title={t('selectQuestionsModal', { title: assignQuiz?.title ?? '' })} wide onClose={() => setAssignQuiz(null)}>
        <div className="stack-md">
          {!approvedQuestions || approvedQuestions.items.length === 0 ? (
            <p style={{ color: 'var(--text-secondary)' }}>
              {t('noApprovedQuestionsMsg')}
            </p>
          ) : (
            <div className="stack-sm">
              {approvedQuestions.items.map((q) => {
                const checked = selectedQuestionIds.includes(q.id);
                return (
                  <label
                    key={q.id}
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
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={() =>
                          setDraftQuestionIds(
                            checked
                              ? selectedQuestionIds.filter((id) => id !== q.id)
                              : [...selectedQuestionIds, q.id],
                          )
                        }
                      />
                      <span>{q.text}</span>
                    </div>
                    <Badge>{translateEnum(q.difficulty)}</Badge>
                  </label>
                );
              })}
            </div>
          )}
          <div className="row-gap" style={{ justifyContent: 'flex-end' }}>
            <Button variant="secondary" onClick={() => setAssignQuiz(null)}>
              {t('cancel')}
            </Button>
            <Button
              onClick={() => {
                if (selectedQuestionIds.length === 0) {
                  pushToast(t('selectQuizQuestionsFirst'), 'error');
                  return;
                }
                setQuestionsMutation.mutate();
              }}
              loading={setQuestionsMutation.isPending}
            >
              {t('saveQuizQuestionsBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </div>
  );
}
