import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { HelpCircle, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
  DataTable,
  EmptyState,
  ErrorBanner,
  Input,
  Modal,
  Select,
  Skeleton,
  StatusPill,
  Textarea,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { CourseSummary, PagedResult, QuestionDifficulty, QuestionDto, QuestionStatus } from '../../../types/api';

interface ChoiceInput {
  text: string;
  isCorrect: boolean;
}

export default function QuestionBankPage() {
  const { t, translateEnum } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();

  const [courseFilter, setCourseFilter] = useState('');
  const [diffFilter, setDiffFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [modalOpen, setModalOpen] = useState(false);

  const [courseId, setCourseId] = useState('');
  const [text, setText] = useState('');
  const [difficulty, setDifficulty] = useState<QuestionDifficulty>('Medium');
  const [explanation, setExplanation] = useState('');
  const [deleteTarget, setDeleteTarget] = useState<QuestionDto | null>(null);
  const [choices, setChoices] = useState<ChoiceInput[]>([
    { text: '', isCorrect: true },
    { text: '', isCorrect: false },
    { text: '', isCorrect: false },
  ]);

  const { data: courses } = useQuery({
    queryKey: ['courses', 'qb'],
    queryFn: async () => (await apiClient.get<PagedResult<CourseSummary>>('/courses?pageSize=50')).data,
  });

  const { data: questions, isLoading, error, refetch } = useQuery({
    queryKey: ['questions', courseFilter, diffFilter, statusFilter],
    queryFn: async () => {
      const p = new URLSearchParams({ pageSize: '50' });
      if (courseFilter) p.set('courseId', courseFilter);
      if (diffFilter) p.set('difficulty', diffFilter);
      if (statusFilter) p.set('status', statusFilter);
      return (await apiClient.get<PagedResult<QuestionDto>>(`/questions?${p.toString()}`)).data;
    },
  });

  const createMutation = useMutation({
    mutationFn: async () =>
      apiClient.post('/questions', {
        courseId: courseId || courses?.items[0]?.id,
        chapterId: null,
        text,
        difficulty,
        explanation: explanation || null,
        choices: choices.map((c, idx) => ({ text: c.text, isCorrect: c.isCorrect, displayOrder: idx + 1 })),
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['questions'] });
      setModalOpen(false);
      setText('');
      setExplanation('');
      setChoices([
        { text: '', isCorrect: true },
        { text: '', isCorrect: false },
        { text: '', isCorrect: false },
      ]);
      pushToast(t('questionCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: string) => apiClient.delete(`/questions/${id}`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['questions'] });
      setDeleteTarget(null);
      pushToast(t('questionDeletedToast'), 'info');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const handleCreateQuestion = () => {
    const resolvedCourseId = courseId || courses?.items[0]?.id;
    const validChoices = choices.filter((c) => c.text.trim().length > 0);
    if (!resolvedCourseId || !text.trim() || validChoices.length < 2 || validChoices.length !== choices.length || !validChoices.some((c) => c.isCorrect)) {
      pushToast(t('questionInvalidError'), 'error');
      return;
    }
    createMutation.mutate();
  };

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('assessmentBankEyebrow')}
          </span>
          <h1 className="page-title">{t('questionBankTitle')}</h1>
          <p className="page-subtitle">{t('questionBankSubtitle')}</p>
        </div>
        <Button onClick={() => setModalOpen(true)}>
          <Plus size={15} /> {t('createQuestionBtn')}
        </Button>
      </div>

      <Card>
        <div className="grid-3">
          <Select value={courseFilter} onChange={(e) => setCourseFilter(e.target.value)}>
            <option value="">{t('allCourses')}</option>
            {courses?.items.map((c) => (
              <option key={c.id} value={c.id}>
                {c.code} · {c.title}
              </option>
            ))}
          </Select>
          <Select value={diffFilter} onChange={(e) => setDiffFilter(e.target.value)}>
            <option value="">{t('allDifficulties')}</option>
            <option value="Easy">{t('enumEasy')}</option>
            <option value="Medium">{t('enumMedium')}</option>
            <option value="Hard">{t('enumHard')}</option>
          </Select>
          <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value as QuestionStatus | '')}>
            <option value="">{t('allStatuses')}</option>
            <option value="Draft">{t('enumDraft')}</option>
            <option value="Approved">{t('enumApproved')}</option>
          </Select>
        </div>
      </Card>

      {isLoading ? (
        <Skeleton height={240} />
      ) : error ? (
        <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />
      ) : !questions || questions.items.length === 0 ? (
        <EmptyState icon={HelpCircle} title={t('noQuestionsTitle')} description={t('noQuestionsDesc')} />
      ) : (
        <Card>
          <DataTable
            rowKey={(q) => q.id}
            data={questions.items}
            columns={[
              { key: 'course', header: t('courseLabel'), render: (q) => <Badge tone="primary">{q.courseCode}</Badge> },
              { key: 'text', header: t('questionHeader'), render: (q) => <strong>{q.text}</strong> },
              { key: 'diff', header: t('difficultyHeader'), render: (q) => <Badge>{translateEnum(q.difficulty)}</Badge> },
              { key: 'choices', header: t('choicesHeader'), align: 'right', render: (q) => q.choiceCount },
              { key: 'status', header: t('statusLabel'), render: (q) => <StatusPill status={q.status} /> },
              {
                key: 'del',
                header: '',
                align: 'right',
                render: (q) => (
                  <Button variant="ghost" size="sm" onClick={() => setDeleteTarget(q)} aria-label={t('delete')}>
                    <Trash2 size={14} color="var(--danger)" />
                  </Button>
                ),
              },
            ]}
          />
        </Card>
      )}

      <Modal open={modalOpen} title={t('createQuestionModal')} wide onClose={() => setModalOpen(false)}>
        <div className="stack-md">
          <div className="grid-2">
            <Select label={t('courseLabel')} value={courseId || courses?.items[0]?.id || ''} onChange={(e) => setCourseId(e.target.value)}>
              {courses?.items.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.code} · {c.title}
                </option>
              ))}
            </Select>
            <Select label={t('difficultyHeader')} value={difficulty} onChange={(e) => setDifficulty(e.target.value as QuestionDifficulty)}>
              <option value="Easy">{t('enumEasy')}</option>
              <option value="Medium">{t('enumMedium')}</option>
              <option value="Hard">{t('enumHard')}</option>
            </Select>
          </div>

          <Textarea label={t('questionTextLabel')} value={text} onChange={(e) => setText(e.target.value)} />
          <Input label={t('explanationAfterSubmitLabel')} value={explanation} onChange={(e) => setExplanation(e.target.value)} />

          <div className="stack-sm">
            <div className="row-between">
              <strong style={{ fontSize: 13 }}>{t('choicesInstructionLabel')}</strong>
              {choices.length < 5 ? (
                <Button
                  size="sm"
                  variant="secondary"
                  onClick={() => setChoices((p) => [...p, { text: '', isCorrect: false }])}
                >
                  {t('addChoiceBtn')}
                </Button>
              ) : null}
            </div>

            {choices.map((ch, idx) => (
              <div key={idx} className="row-gap">
                <input
                  type="checkbox"
                  checked={ch.isCorrect}
                  onChange={(e) =>
                    setChoices((prev) =>
                      prev.map((item, i) => (i === idx ? { ...item, isCorrect: e.target.checked } : item)),
                    )
                  }
                  aria-label={t('choicePlaceholder', { n: idx + 1 })}
                />
                <div style={{ flex: 1 }}>
                  <Input
                    placeholder={t('choicePlaceholder', { n: idx + 1 })}
                    value={ch.text}
                    onChange={(e) =>
                      setChoices((prev) =>
                        prev.map((item, i) => (i === idx ? { ...item, text: e.target.value } : item)),
                      )
                    }
                  />
                </div>
                {choices.length > 3 ? (
                  <Button
                    size="sm"
                    variant="ghost"
                    onClick={() => setChoices((prev) => prev.filter((_, i) => i !== idx))}
                    aria-label={t('delete')}
                  >
                    <Trash2 size={14} />
                  </Button>
                ) : null}
              </div>
            ))}
          </div>

          <Button onClick={handleCreateQuestion} loading={createMutation.isPending}>
            {t('saveQuestionBtn')}
          </Button>
        </div>
      </Modal>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        danger
        title={t('deleteQuestionModal')}
        message={t('deleteQuestionConfirmMsg', { text: deleteTarget?.text ?? '' })}
        confirmLabel={t('delete')}
        loading={deleteMutation.isPending}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={() => {
          if (deleteTarget) deleteMutation.mutate(deleteTarget.id);
        }}
      />
    </div>
  );
}
