import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Clock, RotateCcw } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import { Badge, Button, Card, ErrorBanner, useToast } from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { ActiveQuizAttempt, QuizAttemptResult } from '../../../types/api';

export default function QuizRunnerPage() {
  const { quizId } = useParams<{ quizId: string }>();
  const location = useLocation();
  const navigate = useNavigate();
  const { t } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();

  const stateAttempt = (location.state as { attempt?: ActiveQuizAttempt } | null)?.attempt ?? null;
  const [attempt, setAttempt] = useState<ActiveQuizAttempt | null>(stateAttempt);
  const [selected, setSelected] = useState<Record<string, string[]>>({});
  const [currentIdx, setCurrentIdx] = useState(0);
  const [secondsLeft, setSecondsLeft] = useState(0);
  const [startError, setStartError] = useState<string | null>(null);
  const autoSubmittedRef = useRef(false);
  const submittingRef = useRef(false);
  const startedQuizRef = useRef<string | null>(null);
  const selectedRef = useRef(selected);

  useEffect(() => {
    selectedRef.current = selected;
  }, [selected]);

  useEffect(() => {
    if (attempt || !quizId || startedQuizRef.current === quizId) return;
    startedQuizRef.current = quizId;
    apiClient
      .post<ActiveQuizAttempt>('/quiz-attempts/start', { quizId })
      .then((res) => setAttempt(res.data))
      .catch((err) => {
        startedQuizRef.current = null;
        setStartError(parseApiError(err));
      });
  }, [attempt, quizId]);

  const submitMutation = useMutation({
    mutationFn: async () => {
      if (!attempt) throw new Error('No active attempt');
      submittingRef.current = true;
      const answers = Object.entries(selectedRef.current).map(([questionId, selectedChoiceIds]) => ({
        questionId,
        selectedChoiceIds,
      }));
      return (await apiClient.post<QuizAttemptResult>(`/quiz-attempts/${attempt.attemptId}/submit`, { answers })).data;
    },
    onSuccess: (res) => {
      qc.invalidateQueries({ queryKey: ['quiz-attempts'] });
      qc.invalidateQueries({ queryKey: ['dashboard', 'student'] });
      qc.invalidateQueries({ queryKey: ['notifications'] });
      pushToast(t('quizSubmittedToast', { score: res.score ?? 0 }), 'success');
      navigate(`/app/student/quizzes/attempts/${res.attemptId}`, { replace: true });
    },
    onError: (err) => {
      submittingRef.current = false;
      const msg = parseApiError(err);
      pushToast(msg, 'error');
      const status = (err as { response?: { status?: number } })?.response?.status;
      if (status === 409 && attempt) {
        qc.invalidateQueries({ queryKey: ['quiz-attempts'] });
        qc.invalidateQueries({ queryKey: ['dashboard', 'student'] });
        navigate(`/app/student/quizzes/attempts/${attempt.attemptId}`, { replace: true });
      }
    },
  });

  const triggerSubmitRef = useRef(submitMutation.mutate);
  useEffect(() => {
    triggerSubmitRef.current = submitMutation.mutate;
  }, [submitMutation.mutate]);

  useEffect(() => {
    if (!attempt) return;
    const expiresMs = new Date(attempt.expiresAtUtc).getTime();
    const updateTimer = () => {
      const diff = Math.max(0, Math.floor((expiresMs - Date.now()) / 1000));
      setSecondsLeft(diff);
      if (diff === 0 && !autoSubmittedRef.current && !submittingRef.current) {
        autoSubmittedRef.current = true;
        submittingRef.current = true;
        pushToast(t('quizTimeExpiredAutoSubmit'), 'info');
        triggerSubmitRef.current();
      }
    };
    updateTimer();
    const timer = window.setInterval(updateTimer, 1000);
    return () => window.clearInterval(timer);
  }, [attempt, pushToast, t]);

  if (startError) {
    return (
      <div className="stack-md">
        <ErrorBanner message={startError} />
        <div>
          <Button variant="secondary" onClick={() => navigate('/app/student/quizzes')}>
            {t('backToQuizzes')}
          </Button>
        </div>
      </div>
    );
  }

  if (!attempt) return null;

  const question = attempt.questions[currentIdx];
  const mins = Math.floor(secondsLeft / 60).toString().padStart(2, '0');
  const secs = (secondsLeft % 60).toString().padStart(2, '0');
  const currentSelected = question ? selected[question.questionId] ?? [] : [];

  function toggleChoice(choiceId: string) {
    if (!question) return;
    setSelected((prev) => {
      const existing = prev[question.questionId] ?? [];
      if (!question.allowMultiple) {
        return { ...prev, [question.questionId]: [choiceId] };
      }
      const next = existing.includes(choiceId)
        ? existing.filter((id) => id !== choiceId)
        : [...existing, choiceId];
      return { ...prev, [question.questionId]: next };
    });
  }

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('knowledgeCheckEyebrow', {
              current: (currentIdx + 1).toString().padStart(2, '0'),
              total: attempt.questions.length.toString().padStart(2, '0'),
            })}
          </span>
          <h1 className="page-title">{attempt.quizTitle}</h1>
          <p className="page-subtitle">
            {question?.allowMultiple ? t('selectAllApply') : t('selectBestAnswer')}
          </p>
        </div>
      </div>

      {/* Quiz Card matching SRS Page 20 */}
      <Card>
        <div className="row-between" style={{ paddingBottom: 16, borderBottom: '1px solid var(--border)', marginBottom: 20 }}>
          <span className="row-gap mono" style={{ fontSize: 14, fontWeight: 600 }}>
            <Clock size={15} color={secondsLeft < 60 ? 'var(--danger)' : 'var(--text-secondary)'} />
            {mins}:{secs}
          </span>

          <Badge tone="primary">
            {attempt.isUnlimitedPractice
              ? t('unlimitedProAttempts')
              : t('practiceLeftToday', { count: attempt.remainingDailyPracticeAttempts })}
          </Badge>
        </div>

        {question ? (
          <div className="stack-md">
            <h2 style={{ fontSize: 17, fontWeight: 600 }}>{question.text}</h2>

            <div className="stack-sm">
              {question.choices.map((c) => {
                const isChecked = currentSelected.includes(c.id);
                return (
                  <label
                    key={c.id}
                    className="row-gap"
                    style={{
                      padding: '13px 16px',
                      borderRadius: 'var(--radius-md)',
                      border: `1px solid ${isChecked ? 'var(--primary)' : 'var(--border)'}`,
                      background: isChecked ? 'var(--primary-muted)' : 'var(--surface-secondary)',
                      cursor: 'pointer',
                    }}
                  >
                    <input
                      type={question.allowMultiple ? 'checkbox' : 'radio'}
                      name={`q-${question.questionId}`}
                      checked={isChecked}
                      onChange={() => toggleChoice(c.id)}
                    />
                    <span style={{ fontSize: 14 }}>{c.text}</span>
                  </label>
                );
              })}
            </div>
          </div>
        ) : null}

        <div className="row-between" style={{ marginTop: 24, paddingTop: 16, borderTop: '1px solid var(--border)' }}>
          <div className="row-gap">
            <Button
              variant="ghost"
              size="sm"
              onClick={() => setSelected({})}
            >
              <RotateCcw size={14} />
              {t('resetAnswers')}
            </Button>
            {attempt.questions.length > 1 ? (
              <div className="row-gap">
                <Button
                  variant="secondary"
                  size="sm"
                  disabled={currentIdx === 0}
                  onClick={() => setCurrentIdx((i) => Math.max(0, i - 1))}
                >
                  {t('previous')}
                </Button>
                <Button
                  variant="secondary"
                  size="sm"
                  disabled={currentIdx >= attempt.questions.length - 1}
                  onClick={() => setCurrentIdx((i) => Math.min(attempt.questions.length - 1, i + 1))}
                >
                  {t('next')}
                </Button>
              </div>
            ) : null}
          </div>

          <Button loading={submitMutation.isPending} onClick={() => submitMutation.mutate()}>
            {t('submitAttempt')}
          </Button>
        </div>
      </Card>
    </div>
  );
}
